#include "physics/PhysicsWorld.h"
#include "physics/HighwaySpline.h"

// Jolt must always be included first.
#include <Jolt/Jolt.h>
#include <Jolt/Core/Factory.h>
#include <Jolt/Core/JobSystemThreadPool.h>
#include <Jolt/Core/TempAllocator.h>
#include <Jolt/Physics/Body/BodyActivationListener.h>
#include <Jolt/Physics/Body/BodyCreationSettings.h>
#include <Jolt/Physics/Collision/BroadPhase/BroadPhaseLayer.h>
#include <Jolt/Physics/Collision/Shape/BoxShape.h>
#include <Jolt/Physics/Collision/Shape/MeshShape.h>
#include <Jolt/Physics/Collision/Shape/OffsetCenterOfMassShape.h>
#include <Jolt/Physics/Constraints/SixDOFConstraint.h>
#include <Jolt/Physics/PhysicsSettings.h>
#include <Jolt/Physics/PhysicsSystem.h>
#include <Jolt/Physics/Vehicle/VehicleCollisionTester.h>
#include <Jolt/Physics/Vehicle/VehicleConstraint.h>
#include <Jolt/Physics/Vehicle/WheeledVehicleController.h>
#include <Jolt/RegisterTypes.h>

#include <algorithm>
#include <android/log.h>
#include <cmath>
#include <mutex>
#include <thread>

namespace trucksim::physics {

namespace {

constexpr const char* kTag = "TruckBrasilPhysics";

namespace Layers {
    static constexpr JPH::ObjectLayer NON_MOVING = 0;
    static constexpr JPH::ObjectLayer MOVING = 1;
    static constexpr JPH::ObjectLayer NUM_LAYERS = 2;
} // namespace Layers

namespace BroadPhaseLayers {
    static constexpr JPH::BroadPhaseLayer NON_MOVING(0);
    static constexpr JPH::BroadPhaseLayer MOVING(1);
    static constexpr uint32_t NUM_LAYERS = 2;
} // namespace BroadPhaseLayers

class ObjectLayerPairFilterImpl final : public JPH::ObjectLayerPairFilter {
public:
    bool ShouldCollide(JPH::ObjectLayer inObject1, JPH::ObjectLayer inObject2) const override {
        switch (inObject1) {
            case Layers::NON_MOVING:
                return inObject2 == Layers::MOVING;
            case Layers::MOVING:
                return true;
            default:
                return false;
        }
    }
};

class BPLayerInterfaceImpl final : public JPH::BroadPhaseLayerInterface {
public:
    BPLayerInterfaceImpl() {
        mObjectToBroadPhase[Layers::NON_MOVING] = BroadPhaseLayers::NON_MOVING;
        mObjectToBroadPhase[Layers::MOVING] = BroadPhaseLayers::MOVING;
    }

    JPH::uint GetNumBroadPhaseLayers() const override {
        return BroadPhaseLayers::NUM_LAYERS;
    }

    JPH::BroadPhaseLayer GetBroadPhaseLayer(JPH::ObjectLayer inLayer) const override {
        return mObjectToBroadPhase[inLayer];
    }

#if defined(JPH_EXTERNAL_PROFILE) || defined(JPH_PROFILE_ENABLED)
    const char* GetBroadPhaseLayerName(JPH::BroadPhaseLayer inLayer) const override {
        switch (static_cast<JPH::BroadPhaseLayer::Type>(inLayer)) {
            case static_cast<JPH::BroadPhaseLayer::Type>(BroadPhaseLayers::NON_MOVING): return "NON_MOVING";
            case static_cast<JPH::BroadPhaseLayer::Type>(BroadPhaseLayers::MOVING): return "MOVING";
            default: return "INVALID";
        }
    }
#endif

private:
    JPH::BroadPhaseLayer mObjectToBroadPhase[Layers::NUM_LAYERS];
};

class ObjectVsBroadPhaseLayerFilterImpl final : public JPH::ObjectVsBroadPhaseLayerFilter {
public:
    bool ShouldCollide(JPH::ObjectLayer inLayer1, JPH::BroadPhaseLayer inLayer2) const override {
        switch (inLayer1) {
            case Layers::NON_MOVING:
                return inLayer2 == BroadPhaseLayers::MOVING;
            case Layers::MOVING:
                return true;
            default:
                return false;
        }
    }
};

void ensureJoltInitialized() {
    static std::once_flag sInitFlag;
    std::call_once(sInitFlag, []() {
        JPH::RegisterDefaultAllocator();
        JPH::Factory::sInstance = new JPH::Factory();
        JPH::RegisterTypes();
        __android_log_print(ANDROID_LOG_INFO, kTag, "Jolt Physics v5.7.0 initialized");
    });
}

Pose matToPose(const JPH::RMat44& mat) {
    Pose p;
    const JPH::RVec3 pos = mat.GetTranslation();
    const JPH::Quat rot = mat.GetQuaternion().Normalized();
    p.pos[0] = static_cast<float>(pos.GetX());
    p.pos[1] = static_cast<float>(pos.GetY());
    p.pos[2] = static_cast<float>(pos.GetZ());
    p.rot[0] = rot.GetX();
    p.rot[1] = rot.GetY();
    p.rot[2] = rot.GetZ();
    p.rot[3] = rot.GetW();
    return p;
}

} // namespace

struct PhysicsWorld::Impl {
    BPLayerInterfaceImpl broadPhaseLayerInterface;
    ObjectVsBroadPhaseLayerFilterImpl objectVsBroadPhaseLayerFilter;
    ObjectLayerPairFilterImpl objectLayerPairFilter;

    std::unique_ptr<JPH::TempAllocatorImpl> tempAllocator;
    std::unique_ptr<JPH::JobSystemThreadPool> jobSystem;
    JPH::PhysicsSystem physicsSystem;

    JPH::Body* truckBody = nullptr;
    JPH::BodyID truckBodyId;
    JPH::Ref<JPH::VehicleConstraint> vehicleConstraint;
    JPH::RefConst<JPH::VehicleCollisionTester> collisionTester;
    JPH::WheeledVehicleController* controller = nullptr;

    JPH::BodyID trailerBodyId;
    JPH::Ref<JPH::VehicleConstraint> trailerVehicleConstraint;
    JPH::WheeledVehicleController* trailerController = nullptr;
    JPH::Ref<JPH::SixDOFConstraint> fifthWheelConstraint;

    DriverInput input;
    bool prevBrakeActive = false;
    bool airBrakePending = false;
    float fuelPercent = 96.5f;
    float airPressureBar = 8.5f;
    float smoothedRpm = 650.0f;
    float currentSteering = 0.0f;

    Impl() {
        ensureJoltInitialized();

        tempAllocator = std::make_unique<JPH::TempAllocatorImpl>(16 * 1024 * 1024);
        const uint32_t hwThreads = std::thread::hardware_concurrency();
        const int workerCount = std::max(1, static_cast<int>(hwThreads > 2 ? hwThreads - 1 : 1));
        jobSystem = std::make_unique<JPH::JobSystemThreadPool>(
            JPH::cMaxPhysicsJobs,
            JPH::cMaxPhysicsBarriers,
            workerCount
        );

        constexpr JPH::uint cMaxBodies = 1024;
        constexpr JPH::uint cNumBodyMutexes = 0;
        constexpr JPH::uint cMaxBodyPairs = 2048;
        constexpr JPH::uint cMaxContactConstraints = 2048;

        physicsSystem.Init(
            cMaxBodies,
            cNumBodyMutexes,
            cMaxBodyPairs,
            cMaxContactConstraints,
            broadPhaseLayerInterface,
            objectVsBroadPhaseLayerFilter,
            objectLayerPairFilter
        );
        physicsSystem.SetGravity(JPH::Vec3(0.0f, -9.81f, 0.0f));

        buildHighwayEnvironment();
        buildTruck6x4();
        buildTrailer();
        physicsSystem.OptimizeBroadPhase();
    }

    ~Impl() {
        if (fifthWheelConstraint) {
            physicsSystem.RemoveConstraint(fifthWheelConstraint);
        }
        if (trailerVehicleConstraint) {
            physicsSystem.RemoveStepListener(trailerVehicleConstraint);
            physicsSystem.RemoveConstraint(trailerVehicleConstraint);
        }
        if (vehicleConstraint) {
            physicsSystem.RemoveStepListener(vehicleConstraint);
            physicsSystem.RemoveConstraint(vehicleConstraint);
        }
    }

    void buildHighwayEnvironment() {
        JPH::BodyInterface& bodyInterface = physicsSystem.GetBodyInterface();

        // Continuous curved & elevated BR-116 Serra highway + shoulders via Jolt MeshShape.
        constexpr float stepS = 6.0f;
        constexpr float roadHalfWidth = 7.8f; // Covers 5.5m asphalt + 2.3m dirt shoulder per side
        constexpr float shoulderOuterWidth = 14.0f;
        JPH::TriangleList triangles;
        const int segments = static_cast<int>((HighwaySpline::kEndS - HighwaySpline::kStartS) / stepS);
        triangles.reserve(segments * 6);

        for (int i = 0; i < segments; ++i) {
            const float s0 = HighwaySpline::kStartS + i * stepS;
            const float s1 = s0 + stepS;
            const SplineSample a = HighwaySpline::sample(s0);
            const SplineSample b = HighwaySpline::sample(s1);

            auto makePt = [](const SplineSample& sp, float lat, float yOff) {
                return JPH::Float3(sp.x + sp.lx * lat, sp.y + yOff, sp.z + sp.lz * lat);
            };

            // Center flat road + dirt shoulder deck.
            const JPH::Float3 aL = makePt(a, roadHalfWidth, 0.0f);
            const JPH::Float3 aR = makePt(a, -roadHalfWidth, 0.0f);
            const JPH::Float3 bL = makePt(b, roadHalfWidth, 0.0f);
            const JPH::Float3 bR = makePt(b, -roadHalfWidth, 0.0f);
            // Upward-facing CCW winding (+Y): (aR, bR, bL) and (aR, bL, aL)
            triangles.push_back(JPH::Triangle(aR, bR, bL));
            triangles.push_back(JPH::Triangle(aR, bL, aL));

            // Slightly banked outer verge on left & right sides (acts as natural soft shoulder).
            const JPH::Float3 aLO = makePt(a, shoulderOuterWidth, 1.2f);
            const JPH::Float3 bLO = makePt(b, shoulderOuterWidth, 1.2f);
            triangles.push_back(JPH::Triangle(aL, bL, bLO));
            triangles.push_back(JPH::Triangle(aL, bLO, aLO));

            const JPH::Float3 aRO = makePt(a, -shoulderOuterWidth, 1.2f);
            const JPH::Float3 bRO = makePt(b, -shoulderOuterWidth, 1.2f);
            triangles.push_back(JPH::Triangle(aRO, bRO, bR));
            triangles.push_back(JPH::Triangle(aRO, bR, aR));
        }

        JPH::MeshShapeSettings roadMeshSettings(triangles);
        JPH::ShapeSettings::ShapeResult roadResult = roadMeshSettings.Create();
        if (roadResult.IsValid()) {
            JPH::BodyCreationSettings roadBody(
                roadResult.Get(),
                JPH::RVec3::sZero(),
                JPH::Quat::sIdentity(),
                JPH::EMotionType::Static,
                Layers::NON_MOVING
            );
            roadBody.mFriction = 0.92f;
            roadBody.mRestitution = 0.02f;
            bodyInterface.CreateAndAddBody(roadBody, JPH::EActivation::DontActivate);
        }

        // Low safety ground plane far below the valley so nothing ever falls into infinity.
        JPH::BoxShapeSettings safetySettings(JPH::Vec3(1200.0f, 1.0f, 2200.0f));
        JPH::BodyCreationSettings safetyBody(
            safetySettings.Create().Get(),
            JPH::RVec3(0.0, -15.0, 900.0),
            JPH::Quat::sIdentity(),
            JPH::EMotionType::Static,
            Layers::NON_MOVING
        );
        bodyInterface.CreateAndAddBody(safetyBody, JPH::EActivation::DontActivate);

        // Two gentle Brazilian highway speed bumps ("lombadas") on the straight launch zone.
        const float bumpPositionsZ[] = {28.0f};
        for (float z : bumpPositionsZ) {
            JPH::BoxShapeSettings bumpSettings(JPH::Vec3(5.6f, 0.12f, 1.1f));
            JPH::BodyCreationSettings bumpBody(
                bumpSettings.Create().Get(),
                JPH::RVec3(0.0, -0.02, z),
                JPH::Quat::sIdentity(),
                JPH::EMotionType::Static,
                Layers::NON_MOVING
            );
            bumpBody.mFriction = 0.85f;
            bodyInterface.CreateAndAddBody(bumpBody, JPH::EActivation::DontActivate);
        }
    }

    void buildTruck6x4() {
        JPH::BodyInterface& bodyInterface = physicsSystem.GetBodyInterface();

        // Tractor chassis frame collision shape (local +Z = forward, +Y = up, +X = left).
        constexpr float halfWidth = 1.20f;
        constexpr float halfHeight = 0.65f;
        constexpr float halfLength = 3.55f;

        JPH::RefConst<JPH::Shape> chassisShape = JPH::OffsetCenterOfMassShapeSettings(
            JPH::Vec3(0.0f, -0.65f, 0.25f),
            new JPH::BoxShape(JPH::Vec3(halfWidth, halfHeight, halfLength))
        ).Create().Get();

        JPH::BodyCreationSettings truckSettings(
            chassisShape,
            JPH::RVec3(0.0, 1.50, 0.0),
            JPH::Quat::sIdentity(),
            JPH::EMotionType::Dynamic,
            Layers::MOVING
        );
        truckSettings.mOverrideMassProperties = JPH::EOverrideMassProperties::CalculateInertia;
        truckSettings.mMassPropertiesOverride.mMass = 8200.0f; // 6x4 Brazilian tractor
        truckSettings.mLinearDamping = 0.04f;
        truckSettings.mAngularDamping = 0.16f;

        truckBody = bodyInterface.CreateBody(truckSettings);
        truckBodyId = truckBody->GetID();
        bodyInterface.AddBody(truckBodyId, JPH::EActivation::Activate);

        JPH::VehicleConstraintSettings vehicle;
        vehicle.mUp = JPH::Vec3(0.0f, 1.0f, 0.0f);
        vehicle.mForward = JPH::Vec3(0.0f, 0.0f, 1.0f);
        vehicle.mMaxPitchRollAngle = JPH::DegreesToRadians(50.0f);

        constexpr float wheelRadius = 0.52f;
        constexpr float wheelWidth = 0.30f;
        constexpr float trackHalfX = 1.12f;
        constexpr float attachY = -0.50f;
        const float axleZ[3] = {2.35f, -1.25f, -2.55f};

        for (int axle = 0; axle < 3; ++axle) {
            for (int side = 0; side < 2; ++side) {
                const bool isFront = (axle == 0);
                const float xSign = (side == 0) ? -1.0f : 1.0f;

                JPH::WheelSettingsWV* w = new JPH::WheelSettingsWV();
                w->mPosition = JPH::Vec3(xSign * trackHalfX, attachY, axleZ[axle]);
                w->mSuspensionDirection = JPH::Vec3(0.0f, -1.0f, 0.0f);
                w->mSteeringAxis = JPH::Vec3(0.0f, 1.0f, 0.0f);
                w->mWheelUp = JPH::Vec3(0.0f, 1.0f, 0.0f);
                w->mWheelForward = JPH::Vec3(0.0f, 0.0f, 1.0f);
                w->mSuspensionMinLength = 0.25f;
                w->mSuspensionMaxLength = 0.65f;
                w->mSuspensionPreloadLength = 0.05f;
                w->mSuspensionSpring.mFrequency = isFront ? 1.75f : 2.10f;
                w->mSuspensionSpring.mDamping = 0.78f;
                w->mRadius = wheelRadius;
                w->mWidth = wheelWidth;
                w->mInertia = 4.8f;
                w->mAngularDamping = 0.14f;
                w->mMaxSteerAngle = isFront ? JPH::DegreesToRadians(36.0f) : 0.0f;
                w->mMaxBrakeTorque = isFront ? 11000.0f : 14000.0f;
                w->mMaxHandBrakeTorque = isFront ? 0.0f : 20000.0f;

                vehicle.mWheels.push_back(w);
            }
        }

        for (int axle = 0; axle < 3; ++axle) {
            JPH::VehicleAntiRollBar arb;
            arb.mLeftWheel = axle * 2;
            arb.mRightWheel = axle * 2 + 1;
            arb.mStiffness = 4200.0f;
            vehicle.mAntiRollBars.push_back(arb);
        }

        auto* controllerSettings = new JPH::WheeledVehicleControllerSettings();
        controllerSettings->mEngine.mMinRPM = 650.0f;
        controllerSettings->mEngine.mMaxRPM = 2250.0f;
        controllerSettings->mEngine.mMaxTorque = 2600.0f; // Sized to haul the 9.5t semi-trailer up the Serra
        controllerSettings->mEngine.mInertia = 2.0f;
        controllerSettings->mEngine.mAngularDamping = 0.25f;

        controllerSettings->mTransmission.mMode = JPH::ETransmissionMode::Auto;
        controllerSettings->mTransmission.mGearRatios = {
            6.80f, 4.90f, 3.55f, 2.58f, 1.90f, 1.40f, 1.06f, 0.82f
        };
        controllerSettings->mTransmission.mReverseGearRatios = {-6.50f};
        controllerSettings->mTransmission.mShiftUpRPM = 1850.0f;
        controllerSettings->mTransmission.mShiftDownRPM = 1000.0f;
        controllerSettings->mTransmission.mSwitchTime = 0.18f;
        controllerSettings->mTransmission.mClutchReleaseTime = 0.14f;
        controllerSettings->mTransmission.mSwitchLatency = 0.35f;
        controllerSettings->mTransmission.mClutchStrength = 95.0f;

        controllerSettings->mDifferentials.resize(2);
        controllerSettings->mDifferentials[0].mLeftWheel = 2;
        controllerSettings->mDifferentials[0].mRightWheel = 3;
        controllerSettings->mDifferentials[0].mDifferentialRatio = 3.25f;
        controllerSettings->mDifferentials[0].mEngineTorqueRatio = 0.5f;

        controllerSettings->mDifferentials[1].mLeftWheel = 4;
        controllerSettings->mDifferentials[1].mRightWheel = 5;
        controllerSettings->mDifferentials[1].mDifferentialRatio = 3.25f;
        controllerSettings->mDifferentials[1].mEngineTorqueRatio = 0.5f;

        vehicle.mController = controllerSettings;

        vehicleConstraint = new JPH::VehicleConstraint(*truckBody, vehicle);
        collisionTester = new JPH::VehicleCollisionTesterRay(Layers::MOVING);
        vehicleConstraint->SetVehicleCollisionTester(collisionTester);

        physicsSystem.AddConstraint(vehicleConstraint);
        physicsSystem.AddStepListener(vehicleConstraint);

        controller = static_cast<JPH::WheeledVehicleController*>(vehicleConstraint->GetController());
    }

    void buildTrailer() {
        JPH::BodyInterface& bodyInterface = physicsSystem.GetBodyInterface();

        // 11.2m Brazilian 3-axle cargo box semi-trailer ("Carreta Baú") coupled behind tractor.
        constexpr float trailerHalfW = 1.22f;
        constexpr float trailerHalfH = 1.20f;
        constexpr float trailerHalfL = 5.60f;
        constexpr float trailerSpawnY = 2.68f;
        constexpr float trailerSpawnZ = -6.75f; // Front face at z=-1.15, kingpin at z=-1.85

        // Collision box sits safely above the tractor frame so kingpin articulates cleanly.
        JPH::RefConst<JPH::Shape> trailerShape = JPH::OffsetCenterOfMassShapeSettings(
            JPH::Vec3(0.0f, -1.0f, -0.8f),
            new JPH::BoxShape(JPH::Vec3(trailerHalfW, trailerHalfH, trailerHalfL))
        ).Create().Get();

        JPH::BodyCreationSettings trailerSettings(
            trailerShape,
            JPH::RVec3(0.0, trailerSpawnY, trailerSpawnZ),
            JPH::Quat::sIdentity(),
            JPH::EMotionType::Dynamic,
            Layers::MOVING
        );
        trailerSettings.mOverrideMassProperties = JPH::EOverrideMassProperties::CalculateInertia;
        trailerSettings.mMassPropertiesOverride.mMass = 9500.0f;
        trailerSettings.mLinearDamping = 0.04f;
        trailerSettings.mAngularDamping = 0.18f;

        JPH::Body* trailerBody = bodyInterface.CreateBody(trailerSettings);
        trailerBodyId = trailerBody->GetID();
        bodyInterface.AddBody(trailerBodyId, JPH::EActivation::Activate);

        // Couple trailer kingpin to tractor fifth-wheel via SixDOFConstraint.
        JPH::SixDOFConstraintSettings fw;
        fw.mSpace = JPH::EConstraintSpace::WorldSpace;
        fw.mPosition1 = JPH::RVec3(0.0, 1.88, -1.85);
        fw.mPosition2 = JPH::RVec3(0.0, 1.88, -1.85);
        fw.MakeFixedAxis(JPH::SixDOFConstraintSettings::EAxis::TranslationX);
        fw.MakeFixedAxis(JPH::SixDOFConstraintSettings::EAxis::TranslationY);
        fw.MakeFixedAxis(JPH::SixDOFConstraintSettings::EAxis::TranslationZ);
        fw.SetLimitedAxis(
            JPH::SixDOFConstraintSettings::EAxis::RotationX,
            JPH::DegreesToRadians(-18.0f),
            JPH::DegreesToRadians(18.0f)
        );
        fw.SetLimitedAxis(
            JPH::SixDOFConstraintSettings::EAxis::RotationY,
            JPH::DegreesToRadians(-72.0f),
            JPH::DegreesToRadians(72.0f)
        );
        fw.SetLimitedAxis(
            JPH::SixDOFConstraintSettings::EAxis::RotationZ,
            JPH::DegreesToRadians(-8.0f),
            JPH::DegreesToRadians(8.0f)
        );
        fifthWheelConstraint = static_cast<JPH::SixDOFConstraint*>(fw.Create(*truckBody, *trailerBody));
        physicsSystem.AddConstraint(fifthWheelConstraint);

        // 3-axle unpowered rear bogie (6 rolling suspended wheels with synchronized air brakes).
        JPH::VehicleConstraintSettings tv;
        tv.mUp = JPH::Vec3(0.0f, 1.0f, 0.0f);
        tv.mForward = JPH::Vec3(0.0f, 0.0f, 1.0f);
        tv.mMaxPitchRollAngle = JPH::DegreesToRadians(45.0f);

        constexpr float wheelRadius = 0.50f;
        constexpr float wheelWidth = 0.30f;
        constexpr float trackHalfX = 1.12f;
        constexpr float attachY = -1.72f; // Relative to trailer center y=2.68 -> world y=0.96 -> resting cleanly at y=0
        const float axleZ[3] = {-2.25f, -3.55f, -4.85f};

        for (int axle = 0; axle < 3; ++axle) {
            for (int side = 0; side < 2; ++side) {
                const float xSign = (side == 0) ? -1.0f : 1.0f;
                JPH::WheelSettingsWV* w = new JPH::WheelSettingsWV();
                w->mPosition = JPH::Vec3(xSign * trackHalfX, attachY, axleZ[axle]);
                w->mSuspensionDirection = JPH::Vec3(0.0f, -1.0f, 0.0f);
                w->mSteeringAxis = JPH::Vec3(0.0f, 1.0f, 0.0f);
                w->mWheelUp = JPH::Vec3(0.0f, 1.0f, 0.0f);
                w->mWheelForward = JPH::Vec3(0.0f, 0.0f, 1.0f);
                w->mSuspensionMinLength = 0.20f;
                w->mSuspensionMaxLength = 0.65f;
                w->mSuspensionPreloadLength = 0.05f;
                w->mSuspensionSpring.mFrequency = 1.95f;
                w->mSuspensionSpring.mDamping = 0.80f;
                w->mRadius = wheelRadius;
                w->mWidth = wheelWidth;
                w->mInertia = 4.5f;
                w->mAngularDamping = 0.12f;
                w->mMaxSteerAngle = 0.0f;
                w->mMaxBrakeTorque = 9500.0f;
                w->mMaxHandBrakeTorque = 16000.0f;
                tv.mWheels.push_back(w);
            }
        }

        for (int axle = 0; axle < 3; ++axle) {
            JPH::VehicleAntiRollBar arb;
            arb.mLeftWheel = axle * 2;
            arb.mRightWheel = axle * 2 + 1;
            arb.mStiffness = 4000.0f;
            tv.mAntiRollBars.push_back(arb);
        }

        auto* tcSettings = new JPH::WheeledVehicleControllerSettings();
        tcSettings->mEngine.mMinRPM = 500.0f;
        tcSettings->mEngine.mMaxRPM = 2000.0f;
        tcSettings->mEngine.mMaxTorque = 0.0f;
        tcSettings->mTransmission.mMode = JPH::ETransmissionMode::Manual;
        tcSettings->mTransmission.mGearRatios = {1.0f};
        tcSettings->mTransmission.mReverseGearRatios = {-1.0f};
        tcSettings->mTransmission.mShiftDownRPM = 600.0f;
        tcSettings->mTransmission.mShiftUpRPM = 1500.0f;
        tcSettings->mTransmission.mClutchStrength = 1.0f;
        tcSettings->mDifferentials.resize(1);
        tcSettings->mDifferentials[0].mLeftWheel = 0;
        tcSettings->mDifferentials[0].mRightWheel = 1;
        tcSettings->mDifferentials[0].mDifferentialRatio = 1.0f;
        tcSettings->mDifferentials[0].mEngineTorqueRatio = 1.0f;
        tv.mController = tcSettings;

        trailerVehicleConstraint = new JPH::VehicleConstraint(*trailerBody, tv);
        trailerVehicleConstraint->SetVehicleCollisionTester(collisionTester);

        physicsSystem.AddConstraint(trailerVehicleConstraint);
        physicsSystem.AddStepListener(trailerVehicleConstraint);

        trailerController = static_cast<JPH::WheeledVehicleController*>(trailerVehicleConstraint->GetController());
    }
};

PhysicsWorld::PhysicsWorld() : mImpl(std::make_unique<Impl>()) {}
PhysicsWorld::~PhysicsWorld() = default;

void PhysicsWorld::setDriverInput(const DriverInput& input) {
    mImpl->input = input;
}

void PhysicsWorld::step(float fixedDt) {
    if (!mImpl || !mImpl->controller) {
        return;
    }

    const DriverInput& in = mImpl->input;
    JPH::BodyInterface& bodyInterface = mImpl->physicsSystem.GetBodyInterface();
    const JPH::Vec3 vel = bodyInterface.GetLinearVelocity(mImpl->truckBodyId);
    const JPH::Quat rot = bodyInterface.GetRotation(mImpl->truckBodyId);
    const JPH::Vec3 forwardAxis = rot * JPH::Vec3::sAxisZ();
    const float forwardSpeedKmh = vel.Dot(forwardAxis) * 3.6f;

    const float targetSteer = std::clamp(in.steering, -1.0f, 1.0f);
    const float steerRate = (std::fabs(targetSteer) > 0.01f) ? 2.4f : 3.8f;
    const float steerDelta = targetSteer - mImpl->currentSteering;
    const float maxSteerStep = steerRate * fixedDt;
    if (std::fabs(steerDelta) <= maxSteerStep) {
        mImpl->currentSteering = targetSteer;
    } else {
        mImpl->currentSteering += (steerDelta > 0.0f ? maxSteerStep : -maxSteerStep);
    }
    const float speedRatio = std::clamp(std::fabs(forwardSpeedKmh) / 90.0f, 0.0f, 1.0f);
    const float speedSteerScale = 1.0f - 0.58f * speedRatio;
    const float effectiveSteer = mImpl->currentSteering * speedSteerScale;

    float effectiveThrottle = in.engineRunning ? std::clamp(in.throttle, -1.0f, 1.0f) : 0.0f;
    float effectiveBrake = std::clamp(in.brake, 0.0f, 1.0f);
    if (in.engineRunning && !in.handbrake && in.throttle <= 0.01f && in.brake > 0.1f && forwardSpeedKmh <= 1.2f) {
        effectiveThrottle = -0.65f;
        effectiveBrake = 0.0f;
    } else if (in.throttle > 0.1f && forwardSpeedKmh < -1.2f) {
        effectiveThrottle = 0.0f;
        effectiveBrake = 1.0f;
    }
    const float effectiveHandBrake = in.handbrake ? 1.0f : 0.0f;

    mImpl->controller->SetDriverInput(effectiveThrottle, effectiveSteer, effectiveBrake, effectiveHandBrake);
    if (mImpl->trailerController) {
        mImpl->trailerController->SetDriverInput(0.0f, 0.0f, effectiveBrake, effectiveHandBrake);
    }

    if (std::fabs(effectiveThrottle) > 0.01f || std::fabs(targetSteer) > 0.01f || effectiveBrake > 0.01f) {
        bodyInterface.ActivateBody(mImpl->truckBodyId);
        bodyInterface.ActivateBody(mImpl->trailerBodyId);
    }

    const bool brakeActive = effectiveBrake > 0.25f || in.handbrake;
    if (mImpl->prevBrakeActive && !brakeActive) {
        mImpl->airBrakePending = true;
        mImpl->airPressureBar = std::max(5.5f, mImpl->airPressureBar - 0.35f);
    }
    mImpl->prevBrakeActive = brakeActive;

    if (in.engineRunning && mImpl->airPressureBar < 8.8f) {
        mImpl->airPressureBar = std::min(8.8f, mImpl->airPressureBar + fixedDt * 0.22f);
    }

    if (in.engineRunning) {
        const float loadFactor = 0.2f + 0.8f * std::fabs(effectiveThrottle);
        mImpl->fuelPercent = std::max(0.0f, mImpl->fuelPercent - fixedDt * 0.008f * loadFactor);
    }

    mImpl->physicsSystem.Update(
        fixedDt,
        1,
        mImpl->tempAllocator.get(),
        mImpl->jobSystem.get()
    );

    const float rawRpm = in.engineRunning
        ? std::max(650.0f, mImpl->controller->GetEngine().GetCurrentRPM())
        : 0.0f;
    mImpl->smoothedRpm += (rawRpm - mImpl->smoothedRpm) * 0.15f;
}

Pose PhysicsWorld::getChassisPose() const {
    const JPH::BodyInterface& bodyInterface = mImpl->physicsSystem.GetBodyInterface();
    return matToPose(bodyInterface.GetWorldTransform(mImpl->truckBodyId));
}

Pose PhysicsWorld::getWheelPose(uint32_t wheelIndex) const {
    if (wheelIndex >= kTruckWheelCount || !mImpl->vehicleConstraint) {
        return Pose{};
    }
    return matToPose(mImpl->vehicleConstraint->GetWheelWorldTransform(
        wheelIndex,
        JPH::Vec3::sAxisX(),
        JPH::Vec3::sAxisY()
    ));
}

Pose PhysicsWorld::getTrailerPose() const {
    const JPH::BodyInterface& bodyInterface = mImpl->physicsSystem.GetBodyInterface();
    return matToPose(bodyInterface.GetWorldTransform(mImpl->trailerBodyId));
}

Pose PhysicsWorld::getTrailerWheelPose(uint32_t wheelIndex) const {
    if (wheelIndex >= kTrailerWheelCount || !mImpl->trailerVehicleConstraint) {
        return Pose{};
    }
    return matToPose(mImpl->trailerVehicleConstraint->GetWheelWorldTransform(
        wheelIndex,
        JPH::Vec3::sAxisX(),
        JPH::Vec3::sAxisY()
    ));
}

ecs::TruckTelemetryComponent PhysicsWorld::getTelemetry() const {
    ecs::TruckTelemetryComponent t;
    const JPH::BodyInterface& bodyInterface = mImpl->physicsSystem.GetBodyInterface();
    const JPH::Vec3 vel = bodyInterface.GetLinearVelocity(mImpl->truckBodyId);
    const JPH::Quat rot = bodyInterface.GetRotation(mImpl->truckBodyId);
    const JPH::Vec3 forwardAxis = rot * JPH::Vec3::sAxisZ();
    t.speedKmh = std::fabs(vel.Dot(forwardAxis) * 3.6f);
    t.rpm = mImpl->smoothedRpm;
    t.gear = mImpl->controller ? mImpl->controller->GetTransmission().GetCurrentGear() : 0;
    t.throttle = std::fabs(mImpl->input.throttle);
    t.brake = mImpl->input.brake;
    t.steering = mImpl->currentSteering;
    t.engineRunning = mImpl->input.engineRunning;
    t.fuelPercent = mImpl->fuelPercent;
    t.airPressureBar = mImpl->airPressureBar;
    return t;
}

bool PhysicsWorld::consumeAirBrakeTrigger() {
    const bool triggered = mImpl->airBrakePending;
    mImpl->airBrakePending = false;
    return triggered;
}

} // namespace trucksim::physics

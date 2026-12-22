#include "physics/PhysicsWorld.h"

// Jolt must always be included first.
#include <Jolt/Jolt.h>
#include <Jolt/Core/Factory.h>
#include <Jolt/Core/JobSystemThreadPool.h>
#include <Jolt/Core/TempAllocator.h>
#include <Jolt/Physics/Body/BodyActivationListener.h>
#include <Jolt/Physics/Body/BodyCreationSettings.h>
#include <Jolt/Physics/Collision/BroadPhase/BroadPhaseLayer.h>
#include <Jolt/Physics/Collision/Shape/BoxShape.h>
#include <Jolt/Physics/Collision/Shape/OffsetCenterOfMassShape.h>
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

    JPH::BodyID truckBodyId;
    JPH::Ref<JPH::VehicleConstraint> vehicleConstraint;
    JPH::RefConst<JPH::VehicleCollisionTester> collisionTester;
    JPH::WheeledVehicleController* controller = nullptr;

    DriverInput input;
    bool prevBrakeActive = false;
    bool airBrakePending = false;
    float fuelPercent = 96.5f;
    float airPressureBar = 8.5f;
    float smoothedRpm = 650.0f;
    float currentSteering = 0.0f;

    Impl() {
        ensureJoltInitialized();

        tempAllocator = std::make_unique<JPH::TempAllocatorImpl>(10 * 1024 * 1024);
        const uint32_t hwThreads = std::thread::hardware_concurrency();
        const int workerCount = std::max(1, static_cast<int>(hwThreads > 2 ? hwThreads - 1 : 1));
        jobSystem = std::make_unique<JPH::JobSystemThreadPool>(
            JPH::cMaxPhysicsJobs,
            JPH::cMaxPhysicsBarriers,
            workerCount
        );

        constexpr JPH::uint cMaxBodies = 1024;
        constexpr JPH::uint cNumBodyMutexes = 0;
        constexpr JPH::uint cMaxBodyPairs = 1024;
        constexpr JPH::uint cMaxContactConstraints = 1024;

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
        physicsSystem.OptimizeBroadPhase();
    }

    ~Impl() {
        if (vehicleConstraint) {
            physicsSystem.RemoveStepListener(vehicleConstraint);
            physicsSystem.RemoveConstraint(vehicleConstraint);
        }
    }

    void buildHighwayEnvironment() {
        JPH::BodyInterface& bodyInterface = physicsSystem.GetBodyInterface();

        // Large static highway ground plane (top surface at y = 0).
        JPH::BoxShapeSettings groundSettings(JPH::Vec3(1200.0f, 1.0f, 2000.0f));
        JPH::ShapeSettings::ShapeResult groundResult = groundSettings.Create();
        JPH::BodyCreationSettings groundBody(
            groundResult.Get(),
            JPH::RVec3(0.0, -1.0, 0.0),
            JPH::Quat::sIdentity(),
            JPH::EMotionType::Static,
            Layers::NON_MOVING
        );
        groundBody.mFriction = 0.9f;
        groundBody.mRestitution = 0.05f;
        bodyInterface.CreateAndAddBody(groundBody, JPH::EActivation::DontActivate);

        // Two gentle Brazilian highway speed bumps ("lombadas") to showcase suspension physics.
        const float bumpPositionsZ[] = {32.0f, 75.0f};
        for (float z : bumpPositionsZ) {
            JPH::BoxShapeSettings bumpSettings(JPH::Vec3(6.0f, 0.14f, 1.1f));
            JPH::ShapeSettings::ShapeResult bumpResult = bumpSettings.Create();
            JPH::BodyCreationSettings bumpBody(
                bumpResult.Get(),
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

        // Tractor chassis frame collision shape (local +Z = forward, +Y = up).
        constexpr float halfWidth = 1.20f;
        constexpr float halfHeight = 0.65f;
        constexpr float halfLength = 3.55f;

        JPH::RefConst<JPH::Shape> chassisShape = JPH::OffsetCenterOfMassShapeSettings(
            JPH::Vec3(0.0f, -0.65f, 0.15f),
            new JPH::BoxShape(JPH::Vec3(halfWidth, halfHeight, halfLength))
        ).Create().Get();

        JPH::BodyCreationSettings truckSettings(
            chassisShape,
            JPH::RVec3(0.0, 1.55, 0.0),
            JPH::Quat::sIdentity(),
            JPH::EMotionType::Dynamic,
            Layers::MOVING
        );
        truckSettings.mOverrideMassProperties = JPH::EOverrideMassProperties::CalculateInertia;
        truckSettings.mMassPropertiesOverride.mMass = 7500.0f; // Typical 6x4 Brazilian tractor (~7.5t)
        truckSettings.mLinearDamping = 0.05f;
        truckSettings.mAngularDamping = 0.15f;

        JPH::Body* truckBody = bodyInterface.CreateBody(truckSettings);
        truckBodyId = truckBody->GetID();
        bodyInterface.AddBody(truckBodyId, JPH::EActivation::Activate);

        // Configure Jolt WheeledVehicleController (6x4: front steer axle + rear tandem drive axles).
        JPH::VehicleConstraintSettings vehicle;
        vehicle.mUp = JPH::Vec3(0.0f, 1.0f, 0.0f);
        vehicle.mForward = JPH::Vec3(0.0f, 0.0f, 1.0f);
        vehicle.mMaxPitchRollAngle = JPH::DegreesToRadians(55.0f);

        constexpr float wheelRadius = 0.52f;
        constexpr float wheelWidth = 0.30f;
        constexpr float trackHalfX = 1.12f;
        constexpr float attachY = -0.50f;
        const float axleZ[3] = {2.35f, -1.25f, -2.55f}; // Front steer, Drive 1, Drive 2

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
                w->mSuspensionSpring.mFrequency = isFront ? 1.65f : 1.85f;
                w->mSuspensionSpring.mDamping = 0.72f;
                w->mRadius = wheelRadius;
                w->mWidth = wheelWidth;
                w->mInertia = 4.5f;
                w->mAngularDamping = 0.15f;
                w->mMaxSteerAngle = isFront ? JPH::DegreesToRadians(36.0f) : 0.0f;
                w->mMaxBrakeTorque = isFront ? 9000.0f : 12000.0f;
                w->mMaxHandBrakeTorque = isFront ? 0.0f : 18000.0f;

                vehicle.mWheels.push_back(w);
            }
        }

        // Anti-roll bars on all 3 axles keep the tall cab stable through highway curves.
        for (int axle = 0; axle < 3; ++axle) {
            JPH::VehicleAntiRollBar arb;
            arb.mLeftWheel = axle * 2;
            arb.mRightWheel = axle * 2 + 1;
            arb.mStiffness = 3200.0f;
            vehicle.mAntiRollBars.push_back(arb);
        }

        auto* controllerSettings = new JPH::WheeledVehicleControllerSettings();

        // Heavy-duty inline-6 turbo diesel engine tuned for smooth bobtail 6x4 response.
        controllerSettings->mEngine.mMinRPM = 650.0f;
        controllerSettings->mEngine.mMaxRPM = 2250.0f;
        controllerSettings->mEngine.mMaxTorque = 1800.0f;
        controllerSettings->mEngine.mInertia = 2.0f;
        controllerSettings->mEngine.mAngularDamping = 0.25f;

        // 8 well-spaced automated highway gears (reduces shift stuttering while bobtail).
        controllerSettings->mTransmission.mMode = JPH::ETransmissionMode::Auto;
        controllerSettings->mTransmission.mGearRatios = {
            5.80f, 4.10f, 2.95f, 2.15f, 1.58f, 1.18f, 0.90f, 0.72f
        };
        controllerSettings->mTransmission.mReverseGearRatios = {-6.00f};
        controllerSettings->mTransmission.mShiftUpRPM = 1850.0f;
        controllerSettings->mTransmission.mShiftDownRPM = 1000.0f;
        controllerSettings->mTransmission.mSwitchTime = 0.18f;
        controllerSettings->mTransmission.mClutchReleaseTime = 0.14f;
        controllerSettings->mTransmission.mSwitchLatency = 0.35f;
        controllerSettings->mTransmission.mClutchStrength = 80.0f;

        // 6x4 tandem rear drive differentials (wheels 2-3 and 4-5).
        controllerSettings->mDifferentials.resize(2);
        controllerSettings->mDifferentials[0].mLeftWheel = 2;
        controllerSettings->mDifferentials[0].mRightWheel = 3;
        controllerSettings->mDifferentials[0].mDifferentialRatio = 3.08f;
        controllerSettings->mDifferentials[0].mEngineTorqueRatio = 0.5f;

        controllerSettings->mDifferentials[1].mLeftWheel = 4;
        controllerSettings->mDifferentials[1].mRightWheel = 5;
        controllerSettings->mDifferentials[1].mDifferentialRatio = 3.08f;
        controllerSettings->mDifferentials[1].mEngineTorqueRatio = 0.5f;

        vehicle.mController = controllerSettings;

        vehicleConstraint = new JPH::VehicleConstraint(*truckBody, vehicle);
        collisionTester = new JPH::VehicleCollisionTesterRay(Layers::MOVING);
        vehicleConstraint->SetVehicleCollisionTester(collisionTester);

        physicsSystem.AddConstraint(vehicleConstraint);
        physicsSystem.AddStepListener(vehicleConstraint);

        controller = static_cast<JPH::WheeledVehicleController*>(vehicleConstraint->GetController());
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
    const JPH::BodyInterface& bodyInterface = mImpl->physicsSystem.GetBodyInterface();
    const JPH::Vec3 vel = bodyInterface.GetLinearVelocity(mImpl->truckBodyId);
    const JPH::Quat rot = bodyInterface.GetRotation(mImpl->truckBodyId);
    const JPH::Vec3 forwardAxis = rot * JPH::Vec3::sAxisZ();
    const float forwardSpeedKmh = vel.Dot(forwardAxis) * 3.6f;

    // Smooth steering ramp with self-centering and gentle speed-sensitive clamp.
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

    // Auto-reverse when holding brake while stopped; brake first when switching direction.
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

    // Wake body whenever the driver presses throttle, brake, or steering.
    if (std::fabs(effectiveThrottle) > 0.01f || std::fabs(targetSteer) > 0.01f || effectiveBrake > 0.01f) {
        mImpl->physicsSystem.GetBodyInterface().ActivateBody(mImpl->truckBodyId);
    }

    // Air brake release hiss when brake pedal is released after strong braking or parking brake toggles.
    const bool brakeActive = effectiveBrake > 0.25f || in.handbrake;
    if (mImpl->prevBrakeActive && !brakeActive) {
        mImpl->airBrakePending = true;
        mImpl->airPressureBar = std::max(5.5f, mImpl->airPressureBar - 0.35f);
    }
    mImpl->prevBrakeActive = brakeActive;

    // Compressor refills air tanks while diesel engine is running.
    if (in.engineRunning && mImpl->airPressureBar < 8.8f) {
        mImpl->airPressureBar = std::min(8.8f, mImpl->airPressureBar + fixedDt * 0.22f);
    }

    // Gradual fuel consumption proportional to RPM and throttle load.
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
    // Right = +X, Up = +Y aligns the cylinder axle along local +X.
    const JPH::RMat44 wheelMat = mImpl->vehicleConstraint->GetWheelWorldTransform(
        wheelIndex,
        JPH::Vec3::sAxisX(),
        JPH::Vec3::sAxisY()
    );
    return matToPose(wheelMat);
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

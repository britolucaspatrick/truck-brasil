#include "sim/SimulationEngine.h"

#include "audio/OboeAudioEngine.h"

#include <algorithm>

namespace trucksim::sim {

namespace {
constexpr float kFixedDt = 1.0f / 60.0f;
constexpr float kMaxFrameDt = 0.1f;
constexpr int kMaxSubSteps = 4;
} // namespace

SimulationEngine::SimulationEngine()
    : mAudioEngine(std::make_unique<audio::OboeAudioEngine>()) {
    // Register truck chassis entity (slot 0).
    mChassisEntity = mRegistry.create();
    mRegistry.emplace<ecs::TransformComponent>(mChassisEntity);
    mRegistry.emplace<ecs::RenderSlotComponent>(mChassisEntity, ecs::RenderSlotComponent{0});
    mRegistry.emplace<ecs::TruckTelemetryComponent>(mChassisEntity);

    // Register 6 tractor wheel entities (slots 1..6).
    for (uint32_t i = 0; i < physics::kTruckWheelCount; ++i) {
        mWheelEntities[i] = mRegistry.create();
        mRegistry.emplace<ecs::TransformComponent>(mWheelEntities[i]);
        mRegistry.emplace<ecs::RenderSlotComponent>(mWheelEntities[i], ecs::RenderSlotComponent{1 + i});
        mRegistry.emplace<ecs::WheelStateComponent>(
            mWheelEntities[i],
            ecs::WheelStateComponent{i, 0.52f, 0.30f}
        );
    }

    // Register semi-trailer body (slot 7) and 6 trailer wheel entities (slots 8..13).
    mTrailerEntity = mRegistry.create();
    mRegistry.emplace<ecs::TransformComponent>(mTrailerEntity);
    mRegistry.emplace<ecs::RenderSlotComponent>(mTrailerEntity, ecs::RenderSlotComponent{7});

    for (uint32_t i = 0; i < physics::kTrailerWheelCount; ++i) {
        mTrailerWheelEntities[i] = mRegistry.create();
        mRegistry.emplace<ecs::TransformComponent>(mTrailerWheelEntities[i]);
        mRegistry.emplace<ecs::RenderSlotComponent>(mTrailerWheelEntities[i], ecs::RenderSlotComponent{8 + i});
        mRegistry.emplace<ecs::WheelStateComponent>(
            mTrailerWheelEntities[i],
            ecs::WheelStateComponent{i, 0.50f, 0.30f}
        );
    }

    syncEcsFromPhysics();
}

SimulationEngine::~SimulationEngine() {
    stopAudio();
}

void SimulationEngine::startAudio() {
    if (mAudioEngine) {
        mAudioEngine->start();
    }
}

void SimulationEngine::stopAudio() {
    if (mAudioEngine) {
        mAudioEngine->stop();
    }
}

void SimulationEngine::setAudioEnabled(bool enabled) {
    if (mAudioEngine) {
        mAudioEngine->setEnabled(enabled);
    }
}

void SimulationEngine::setInput(
    float throttle,
    float steering,
    float brake,
    bool handbrake,
    bool engineRunning
) {
    physics::DriverInput input;
    input.throttle = throttle;
    input.steering = steering;
    input.brake = brake;
    input.handbrake = handbrake;
    input.engineRunning = engineRunning;
    mPhysicsWorld.setDriverInput(input);
}

void SimulationEngine::step(float deltaSeconds) {
    const float clampedDt = std::clamp(deltaSeconds, 0.0f, kMaxFrameDt);
    mAccumulator += clampedDt;

    int subSteps = 0;
    while (mAccumulator >= kFixedDt && subSteps < kMaxSubSteps) {
        mPhysicsWorld.step(kFixedDt);
        mAccumulator -= kFixedDt;
        ++subSteps;
    }

    if (subSteps >= kMaxSubSteps) {
        mAccumulator = 0.0f;
    }

    syncEcsFromPhysics();

    if (mAudioEngine) {
        const auto& telemetry = mRegistry.get<ecs::TruckTelemetryComponent>(mChassisEntity);
        audio::EngineAudioState audioState;
        audioState.rpm = telemetry.rpm;
        audioState.throttle = telemetry.throttle;
        audioState.speedKmh = telemetry.speedKmh;
        audioState.engineRunning = telemetry.engineRunning;
        audioState.airBrakeTrigger = mPhysicsWorld.consumeAirBrakeTrigger();
        mAudioEngine->updateEngineState(audioState);
    }
}

void SimulationEngine::syncEcsFromPhysics() {
    const physics::Pose chassisPose = mPhysicsWorld.getChassisPose();
    auto& chassisTransform = mRegistry.get<ecs::TransformComponent>(mChassisEntity);
    std::copy_n(chassisPose.pos, 3, chassisTransform.pos);
    std::copy_n(chassisPose.rot, 4, chassisTransform.rot);

    auto& telemetry = mRegistry.get<ecs::TruckTelemetryComponent>(mChassisEntity);
    telemetry = mPhysicsWorld.getTelemetry();

    for (uint32_t i = 0; i < physics::kTruckWheelCount; ++i) {
        const physics::Pose wheelPose = mPhysicsWorld.getWheelPose(i);
        auto& wheelTransform = mRegistry.get<ecs::TransformComponent>(mWheelEntities[i]);
        std::copy_n(wheelPose.pos, 3, wheelTransform.pos);
        std::copy_n(wheelPose.rot, 4, wheelTransform.rot);
    }

    const physics::Pose trailerPose = mPhysicsWorld.getTrailerPose();
    auto& trailerTransform = mRegistry.get<ecs::TransformComponent>(mTrailerEntity);
    std::copy_n(trailerPose.pos, 3, trailerTransform.pos);
    std::copy_n(trailerPose.rot, 4, trailerTransform.rot);

    for (uint32_t i = 0; i < physics::kTrailerWheelCount; ++i) {
        const physics::Pose wheelPose = mPhysicsWorld.getTrailerWheelPose(i);
        auto& wheelTransform = mRegistry.get<ecs::TransformComponent>(mTrailerWheelEntities[i]);
        std::copy_n(wheelPose.pos, 3, wheelTransform.pos);
        std::copy_n(wheelPose.rot, 4, wheelTransform.rot);
    }
}

int SimulationEngine::writePoses(float* outPoses, int maxFloats) const {
    if (!outPoses || maxFloats < kPoseBufferFloats) {
        return 0;
    }

    const auto view = mRegistry.view<const ecs::RenderSlotComponent, const ecs::TransformComponent>();
    for (auto [entity, slot, transform] : view.each()) {
        if (slot.slotIndex >= kPoseEntityCount) {
            continue;
        }
        const int base = static_cast<int>(slot.slotIndex) * kFloatsPerPose;
        outPoses[base + 0] = transform.pos[0];
        outPoses[base + 1] = transform.pos[1];
        outPoses[base + 2] = transform.pos[2];
        outPoses[base + 3] = transform.rot[0];
        outPoses[base + 4] = transform.rot[1];
        outPoses[base + 5] = transform.rot[2];
        outPoses[base + 6] = transform.rot[3];
    }

    return static_cast<int>(kPoseEntityCount);
}

int SimulationEngine::writeTelemetry(float* outTelemetry, int maxFloats) const {
    if (!outTelemetry || maxFloats < kTelemetryFloats) {
        return 0;
    }

    const auto& t = mRegistry.get<ecs::TruckTelemetryComponent>(mChassisEntity);
    outTelemetry[0] = t.speedKmh;
    outTelemetry[1] = t.rpm;
    outTelemetry[2] = static_cast<float>(t.gear);
    outTelemetry[3] = t.throttle;
    outTelemetry[4] = t.brake;
    outTelemetry[5] = t.steering;
    outTelemetry[6] = t.engineRunning ? 1.0f : 0.0f;
    outTelemetry[7] = t.fuelPercent;
    outTelemetry[8] = t.airPressureBar;
    return kTelemetryFloats;
}

} // namespace trucksim::sim

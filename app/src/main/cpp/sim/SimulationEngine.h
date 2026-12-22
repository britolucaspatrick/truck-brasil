#pragma once

#include "audio/AudioEngine.h"
#include "ecs/Components.h"
#include "physics/PhysicsWorld.h"

#include <entt/entt.hpp>
#include <memory>

namespace trucksim::sim {

constexpr uint32_t kPoseEntityCount = 1 + physics::kTruckWheelCount + 1 + physics::kTrailerWheelCount; // 14: tractor + 6 + trailer + 6
constexpr int kFloatsPerPose = 7;                                    // pos(3) + quat(4)
constexpr int kPoseBufferFloats = static_cast<int>(kPoseEntityCount) * kFloatsPerPose;
constexpr int kTelemetryFloats = 9;

class SimulationEngine {
public:
    SimulationEngine();
    ~SimulationEngine();

    SimulationEngine(const SimulationEngine&) = delete;
    SimulationEngine& operator=(const SimulationEngine&) = delete;

    void startAudio();
    void stopAudio();
    void setAudioEnabled(bool enabled);

    void setInput(float throttle, float steering, float brake, bool handbrake, bool engineRunning);
    void step(float deltaSeconds);

    int writePoses(float* outPoses, int maxFloats) const;
    int writeTelemetry(float* outTelemetry, int maxFloats) const;

private:
    void syncEcsFromPhysics();

    entt::registry mRegistry;
    entt::entity mChassisEntity = entt::null;
    entt::entity mWheelEntities[physics::kTruckWheelCount]{};
    entt::entity mTrailerEntity = entt::null;
    entt::entity mTrailerWheelEntities[physics::kTrailerWheelCount]{};

    physics::PhysicsWorld mPhysicsWorld;
    std::unique_ptr<audio::AudioEngine> mAudioEngine;
    float mAccumulator = 0.0f;
};

} // namespace trucksim::sim

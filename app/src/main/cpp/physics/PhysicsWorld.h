#pragma once

#include "ecs/Components.h"

#include <cstdint>
#include <memory>

namespace trucksim::physics {

constexpr uint32_t kTruckWheelCount = 6;
constexpr uint32_t kTrailerWheelCount = 6;

struct DriverInput {
    float throttle = 0.0f;    // -1.0 (reverse) .. 1.0 (forward)
    float steering = 0.0f;    // -1.0 (left) .. 1.0 (right)
    float brake = 0.0f;       // 0.0 .. 1.0
    bool handbrake = false;
    bool engineRunning = true;
};

struct Pose {
    float pos[3] = {0.0f, 0.0f, 0.0f};
    float rot[4] = {0.0f, 0.0f, 0.0f, 1.0f}; // x, y, z, w
};

class PhysicsWorld {
public:
    PhysicsWorld();
    ~PhysicsWorld();

    PhysicsWorld(const PhysicsWorld&) = delete;
    PhysicsWorld& operator=(const PhysicsWorld&) = delete;

    void setDriverInput(const DriverInput& input);
    void step(float fixedDt);

    Pose getChassisPose() const;
    Pose getWheelPose(uint32_t wheelIndex) const;
    Pose getTrailerPose() const;
    Pose getTrailerWheelPose(uint32_t wheelIndex) const;
    ecs::TruckTelemetryComponent getTelemetry() const;
    bool consumeAirBrakeTrigger();

private:
    struct Impl;
    std::unique_ptr<Impl> mImpl;
};

} // namespace trucksim::physics

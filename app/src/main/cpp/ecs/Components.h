#pragma once

#include <cstdint>

namespace trucksim::ecs {

struct TransformComponent {
    float pos[3] = {0.0f, 0.0f, 0.0f};
    float rot[4] = {0.0f, 0.0f, 0.0f, 1.0f}; // x, y, z, w quaternion
};

struct RenderSlotComponent {
    uint32_t slotIndex = 0;
};

struct TruckTelemetryComponent {
    float speedKmh = 0.0f;
    float rpm = 600.0f;
    int32_t gear = 0;
    float throttle = 0.0f;
    float brake = 0.0f;
    float steering = 0.0f;
    bool engineRunning = true;
    float fuelPercent = 100.0f;
    float airPressureBar = 8.5f;
};

struct WheelStateComponent {
    uint32_t wheelIndex = 0;
    float radius = 0.52f;
    float width = 0.30f;
};

} // namespace trucksim::ecs

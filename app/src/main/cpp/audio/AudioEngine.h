#pragma once

namespace trucksim::audio {

struct EngineAudioState {
    float rpm = 600.0f;
    float throttle = 0.0f;
    float speedKmh = 0.0f;
    bool engineRunning = true;
    bool airBrakeTrigger = false;
};

/**
 * Abstract audio backend interface.
 *
 * Phase 1 uses OboeAudioEngine (100% open-source, low-latency real-time synthesis).
 * In Phase 3, FMOD can implement this exact interface without touching simulation
 * or physics code.
 */
class AudioEngine {
public:
    virtual ~AudioEngine() = default;

    virtual void start() = 0;
    virtual void stop() = 0;
    virtual void setEnabled(bool enabled) = 0;
    virtual void updateEngineState(const EngineAudioState& state) = 0;
};

} // namespace trucksim::audio

#pragma once

#include "audio/AudioEngine.h"

#include <atomic>
#include <cstdint>
#include <memory>
#include <oboe/Oboe.h>

namespace trucksim::audio {

class OboeAudioEngine final : public AudioEngine, public oboe::AudioStreamDataCallback {
public:
    OboeAudioEngine() = default;
    ~OboeAudioEngine() override;

    OboeAudioEngine(const OboeAudioEngine&) = delete;
    OboeAudioEngine& operator=(const OboeAudioEngine&) = delete;

    void start() override;
    void stop() override;
    void setEnabled(bool enabled) override;
    void updateEngineState(const EngineAudioState& state) override;

    oboe::DataCallbackResult onAudioReady(
        oboe::AudioStream* audioStream,
        void* audioData,
        int32_t numFrames
    ) override;

private:
    std::shared_ptr<oboe::AudioStream> mStream;

    // Lock-free state written by the simulation thread and read by the real-time audio thread.
    std::atomic<bool> mEnabled{true};
    std::atomic<bool> mEngineRunning{true};
    std::atomic<float> mTargetRpm{600.0f};
    std::atomic<float> mTargetThrottle{0.0f};
    std::atomic<float> mTargetSpeedKmh{0.0f};
    std::atomic<uint32_t> mAirBrakeCounter{0};

    // Audio-thread-only synthesizer state.
    double mPhase = 0.0;
    double mSubPhase = 0.0;
    float mCurrentRpm = 600.0f;
    float mCurrentThrottle = 0.0f;
    float mCurrentGain = 0.0f;
    float mAirBrakeEnv = 0.0f;
    float mNoiseLP = 0.0f;
    uint32_t mLastAirBrakeCounter = 0;
    uint32_t mRngState = 0x13579BDFu;
    int32_t mSampleRate = 48000;
};

} // namespace trucksim::audio

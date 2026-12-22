#include "audio/OboeAudioEngine.h"

#include <algorithm>
#include <android/log.h>
#include <cmath>

namespace trucksim::audio {

namespace {
constexpr const char* kTag = "TruckBrasilAudio";
constexpr double kTwoPi = 6.28318530717958647692;
} // namespace

OboeAudioEngine::~OboeAudioEngine() {
    stop();
}

void OboeAudioEngine::start() {
    if (mStream && mStream->getState() == oboe::StreamState::Started) {
        return;
    }

    stop();

    oboe::AudioStreamBuilder builder;
    builder.setDirection(oboe::Direction::Output)
           ->setPerformanceMode(oboe::PerformanceMode::LowLatency)
           ->setSharingMode(oboe::SharingMode::Shared)
           ->setFormat(oboe::AudioFormat::Float)
           ->setChannelCount(oboe::ChannelCount::Mono)
           ->setUsage(oboe::Usage::Game)
           ->setContentType(oboe::ContentType::Sonification)
           ->setDataCallback(this);

    oboe::Result result = builder.openStream(mStream);
    if (result != oboe::Result::OK || !mStream) {
        __android_log_print(ANDROID_LOG_WARN, kTag, "Failed to open Oboe stream: %s", oboe::convertToText(result));
        mStream.reset();
        return;
    }

    mSampleRate = mStream->getSampleRate() > 0 ? mStream->getSampleRate() : 48000;
    result = mStream->requestStart();
    if (result != oboe::Result::OK) {
        __android_log_print(ANDROID_LOG_WARN, kTag, "Failed to start Oboe stream: %s", oboe::convertToText(result));
        mStream->close();
        mStream.reset();
        return;
    }

    __android_log_print(
        ANDROID_LOG_INFO,
        kTag,
        "Oboe stream started (%d Hz, buffer %d frames, API %s)",
        mSampleRate,
        mStream->getBufferSizeInFrames(),
        oboe::convertToText(mStream->getAudioApi())
    );
}

void OboeAudioEngine::stop() {
    if (!mStream) {
        return;
    }
    mStream->requestStop();
    mStream->close();
    mStream.reset();
}

void OboeAudioEngine::setEnabled(bool enabled) {
    mEnabled.store(enabled, std::memory_order_relaxed);
}

void OboeAudioEngine::updateEngineState(const EngineAudioState& state) {
    mTargetRpm.store(std::clamp(state.rpm, 0.0f, 3000.0f), std::memory_order_relaxed);
    mTargetThrottle.store(std::clamp(state.throttle, 0.0f, 1.0f), std::memory_order_relaxed);
    mTargetSpeedKmh.store(std::max(0.0f, state.speedKmh), std::memory_order_relaxed);
    mEngineRunning.store(state.engineRunning, std::memory_order_relaxed);
    if (state.airBrakeTrigger) {
        mAirBrakeCounter.fetch_add(1u, std::memory_order_relaxed);
    }
}

oboe::DataCallbackResult OboeAudioEngine::onAudioReady(
    oboe::AudioStream* /*audioStream*/,
    void* audioData,
    int32_t numFrames
) {
    auto* out = static_cast<float*>(audioData);
    if (!out || numFrames <= 0) {
        return oboe::DataCallbackResult::Continue;
    }

    const bool enabled = mEnabled.load(std::memory_order_relaxed);
    const bool running = mEngineRunning.load(std::memory_order_relaxed);
    const float targetRpm = running ? mTargetRpm.load(std::memory_order_relaxed) : 0.0f;
    const float targetThrottle = running ? mTargetThrottle.load(std::memory_order_relaxed) : 0.0f;
    const float targetGain = (enabled && running) ? (0.14f + 0.16f * targetThrottle) : 0.0f;

    const uint32_t airCount = mAirBrakeCounter.load(std::memory_order_relaxed);
    if (airCount != mLastAirBrakeCounter) {
        mLastAirBrakeCounter = airCount;
        if (enabled) {
            mAirBrakeEnv = 0.85f;
        }
    }

    const double invSampleRate = 1.0 / static_cast<double>(std::max(mSampleRate, 8000));
    const float rpmSmooth = 0.0018f;
    const float gainSmooth = 0.0025f;
    const float airDecay = 0.99982f;

    for (int32_t i = 0; i < numFrames; ++i) {
        mCurrentRpm += (targetRpm - mCurrentRpm) * rpmSmooth;
        mCurrentThrottle += (targetThrottle - mCurrentThrottle) * 0.002f;
        mCurrentGain += (targetGain - mCurrentGain) * gainSmooth;

        // 6-cylinder 4-stroke diesel firing frequency: 3 combustion events per revolution.
        const double firingHz = std::max(18.0, (static_cast<double>(mCurrentRpm) / 60.0) * 3.0);
        const double subHz = firingHz * 0.5;

        mPhase += firingHz * invSampleRate;
        if (mPhase >= 1.0) mPhase -= 1.0;

        mSubPhase += subHz * invSampleRate;
        if (mSubPhase >= 1.0) mSubPhase -= 1.0;

        const float fundamental = std::sin(static_cast<float>(mPhase * kTwoPi));
        const float crankSub = std::sin(static_cast<float>(mSubPhase * kTwoPi));
        const float harmonic2 = std::sin(static_cast<float>(mPhase * kTwoPi * 2.0));
        const float harmonic3 = std::sin(static_cast<float>(mPhase * kTwoPi * 3.0));
        const float turboWhine = (mCurrentRpm > 1100.0f)
            ? std::sin(static_cast<float>(mPhase * kTwoPi * 11.0)) *
                  std::clamp((mCurrentRpm - 1100.0f) / 1100.0f, 0.0f, 1.0f) *
                  (0.03f + 0.07f * mCurrentThrottle)
            : 0.0f;

        // Lightweight xorshift32 noise source for diesel roughness & air-brake hiss.
        uint32_t x = mRngState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        mRngState = x;
        const float whiteNoise = (static_cast<float>(x & 0xFFFFu) / 32768.0f) - 1.0f;
        mNoiseLP += (whiteNoise - mNoiseLP) * 0.12f;

        const float dieselBody =
            fundamental * 0.50f +
            crankSub * 0.32f +
            harmonic2 * (0.18f + 0.14f * mCurrentThrottle) +
            harmonic3 * (0.08f + 0.10f * mCurrentThrottle) +
            mNoiseLP * (0.08f + 0.09f * mCurrentThrottle) +
            turboWhine;

        float airBrakeSample = 0.0f;
        if (mAirBrakeEnv > 0.001f) {
            airBrakeSample = (whiteNoise - mNoiseLP * 0.7f) * mAirBrakeEnv * 0.20f;
            mAirBrakeEnv *= airDecay;
        } else {
            mAirBrakeEnv = 0.0f;
        }

        // Soft saturation (tanh) prevents clipping while keeping warm low-end punch.
        const float mixed = dieselBody * mCurrentGain + airBrakeSample;
        out[i] = std::tanh(mixed * 1.4f);
    }

    return oboe::DataCallbackResult::Continue;
}

} // namespace trucksim::audio

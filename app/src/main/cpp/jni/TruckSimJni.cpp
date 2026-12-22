#include "sim/SimulationEngine.h"

#include <jni.h>

namespace {

inline trucksim::sim::SimulationEngine* fromHandle(jlong handle) {
    return reinterpret_cast<trucksim::sim::SimulationEngine*>(handle);
}

} // namespace

extern "C" {

JNIEXPORT jlong JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeCreate(
    JNIEnv* /*env*/,
    jobject /*thiz*/
) {
    auto* engine = new trucksim::sim::SimulationEngine();
    return reinterpret_cast<jlong>(engine);
}

JNIEXPORT void JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeDestroy(
    JNIEnv* /*env*/,
    jobject /*thiz*/,
    jlong handle
) {
    delete fromHandle(handle);
}

JNIEXPORT void JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeStartAudio(
    JNIEnv* /*env*/,
    jobject /*thiz*/,
    jlong handle
) {
    if (auto* engine = fromHandle(handle)) {
        engine->startAudio();
    }
}

JNIEXPORT void JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeStopAudio(
    JNIEnv* /*env*/,
    jobject /*thiz*/,
    jlong handle
) {
    if (auto* engine = fromHandle(handle)) {
        engine->stopAudio();
    }
}

JNIEXPORT void JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeSetAudioEnabled(
    JNIEnv* /*env*/,
    jobject /*thiz*/,
    jlong handle,
    jboolean enabled
) {
    if (auto* engine = fromHandle(handle)) {
        engine->setAudioEnabled(enabled == JNI_TRUE);
    }
}

JNIEXPORT void JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeSetInput(
    JNIEnv* /*env*/,
    jobject /*thiz*/,
    jlong handle,
    jfloat throttle,
    jfloat steering,
    jfloat brake,
    jboolean handbrake,
    jboolean engineRunning
) {
    if (auto* engine = fromHandle(handle)) {
        engine->setInput(throttle, steering, brake, handbrake == JNI_TRUE, engineRunning == JNI_TRUE);
    }
}

JNIEXPORT void JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeStep(
    JNIEnv* /*env*/,
    jobject /*thiz*/,
    jlong handle,
    jfloat deltaSeconds
) {
    if (auto* engine = fromHandle(handle)) {
        engine->step(deltaSeconds);
    }
}

JNIEXPORT jint JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeReadPoses(
    JNIEnv* env,
    jobject /*thiz*/,
    jlong handle,
    jfloatArray outPoses
) {
    auto* engine = fromHandle(handle);
    if (!engine || !outPoses) {
        return 0;
    }

    const jsize length = env->GetArrayLength(outPoses);
    if (length < trucksim::sim::kPoseBufferFloats) {
        return 0;
    }

    jfloat buffer[trucksim::sim::kPoseBufferFloats];
    const int count = engine->writePoses(buffer, trucksim::sim::kPoseBufferFloats);
    env->SetFloatArrayRegion(outPoses, 0, trucksim::sim::kPoseBufferFloats, buffer);
    return count;
}

JNIEXPORT jint JNICALL
Java_com_insight_truckbrasil_sim_NativeSimBridge_nativeReadTelemetry(
    JNIEnv* env,
    jobject /*thiz*/,
    jlong handle,
    jfloatArray outTelemetry
) {
    auto* engine = fromHandle(handle);
    if (!engine || !outTelemetry) {
        return 0;
    }

    const jsize length = env->GetArrayLength(outTelemetry);
    if (length < trucksim::sim::kTelemetryFloats) {
        return 0;
    }

    jfloat buffer[trucksim::sim::kTelemetryFloats];
    const int count = engine->writeTelemetry(buffer, trucksim::sim::kTelemetryFloats);
    env->SetFloatArrayRegion(outTelemetry, 0, trucksim::sim::kTelemetryFloats, buffer);
    return count;
}

} // extern "C"

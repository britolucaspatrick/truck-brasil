# Filament keeps
-keep class com.google.android.filament.** { *; }

# Native simulation JNI bridge
-keepclasseswithmembernames class com.insight.truckbrasil.sim.NativeSimBridge {
    native <methods>;
}

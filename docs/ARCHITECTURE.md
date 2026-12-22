# Arquitetura — Truck Brasil

## Visão Geral

O **Truck Brasil** separa claramente a camada Android/renderização em Kotlin da simulação determinística em C++20 (`libtrucksim.so`), evitando pausas de *Garbage Collector* no *game loop* de física e áudio.

```
┌──────────────────────────────────────────────────────────┐
│  Android / Kotlin (com.insight.truckbrasil)              │
│  ┌─────────────────────┐  ┌───────────────────────────┐  │
│  │ Jetpack Compose HUD │  │ DataStore Preferences     │  │
│  │ (Telemetria/Pedais) │  │ (Áudio / Câmera)          │  │
│  └──────────┬──────────┘  └───────────────────────────┘  │
│             │                                            │
│  ┌──────────▼─────────────────────────────────────────┐  │
│  │ FilamentSceneRenderer (Vulkan / OpenGL ES 3.0)     │  │
│  │ Choreographer → Ubershader PBR → TransformManager  │  │
│  └──────────┬─────────────────────────────────────────┘  │
│             │ JNI zero-allocation (FloatArray fixos)     │
├─────────────┼────────────────────────────────────────────┤
│  C++20 NDK  ▼ (libtrucksim.so)                           │
│  ┌────────────────────────────────────────────────────┐  │
│  │ SimulationEngine (fixed timestep 60 Hz)            │  │
│  │  ├─ EnTT v3.16.0 (Transform, RenderSlot, Telemetry)│  │
│  │  ├─ Jolt Physics v5.7.0 (6x4 WheeledVehicle)       │  │
│  │  └─ AudioEngine (interface abstrata)               │  │
│  │      └─ OboeAudioEngine (Oboe 1.11.2, lock-free)   │  │
│  └────────────────────────────────────────────────────┘  │
└──────────────────────────────────────────────────────────┘
```

## Organização de Pastas

- `app/src/main/java/com/insight/truckbrasil/`
  - `MainActivity.kt` — ciclo de vida fullscreen landscape, entrada de controles e coordenação entre `NativeSimBridge`, `FilamentSceneRenderer` e `PreferencesRepository`.
  - `sim/NativeSimBridge.kt` — bridge JNI com buffers `FloatArray` reutilizáveis (zero alocação por frame).
  - `render/FilamentSceneRenderer.kt` — engine PBR Filament, câmera (`CHASE`, `CAB`, `ORBIT`), cena da rodovia e sincronização com poses físicas.
  - `render/ProceduralMeshBuilder.kt` — gerador de malhas PBR com *packed tangent frames* via `MathUtils.packTangentFrame`.
  - `ui/` — `TruckSimScreen.kt`, `HudOverlay.kt` e `theme/Theme.kt` (Compose).
  - `data/PreferencesRepository.kt` — persistência via `DataStore<Preferences>`.
- `app/src/main/cpp/`
  - `CMakeLists.txt` — integra **Jolt Physics v5.7.0**, **EnTT v3.16.0** (`FetchContent`) e **Oboe 1.11.2** (Prefab).
  - `audio/AudioEngine.h` — interface desacoplada para trocar/camar **FMOD** futuramente.
  - `audio/OboeAudioEngine.{h,cpp}` — sintetizador diesel 6 cilindros em tempo real com estado atômico *lock-free* (sem mutex/alocação na thread de áudio).
  - `ecs/Components.h` — componentes EnTT (`TransformComponent`, `RenderSlotComponent`, `TruckTelemetryComponent`, `WheelStateComponent`).
  - `physics/PhysicsWorld.{h,cpp}` — mundo físico Jolt com caminhão 6x4 (`WheeledVehicleController`, 12 marchas, barras estabilizadoras, dois diferenciais traseiros) e rodovia com lombadas.
  - `sim/SimulationEngine.{h,cpp}` — loop fixo a 60 Hz com acumulador, sincronização Física → ECS → Áudio.
  - `jni/TruckSimJni.cpp` — bindings JNI para `NativeSimBridge`.

## Decisões Técnicas

1. **Filament via AAR Kotlin + `UbershaderProvider`:** os AARs oficiais do Filament não incluem Prefab C++. Usar a API Kotlin oficial evita compilar o Filament inteiro do código-fonte (mantendo o build rápido) enquanto ainda executa o engine nativo C++ Vulkan/OpenGL ES 3.0.
2. **Jolt Physics com `-fno-exceptions -fno-rtti`:** todo o alvo `trucksim` compartilha as mesmas flags para evitar incompatibilidades de ABI/linkagem e reduzir overhead em CPUs ARM mobile.
3. **Alinhamento de páginas flexível (16 KB):** habilitado via `-DANDROID_SUPPORT_FLEXIBLE_PAGE_SIZES=ON` para compatibilidade com dispositivos Android 15+.
4. **Áudio desacoplado (`AudioEngine`):** Oboe entrega baixíssima latência e build 100% open-source na Fase 1; na Fase 3, um `FmodAudioEngine` pode implementar a mesma interface sem refatoração do simulador.
5. **Rebase de origem (*Floating Origin*) na Fase 4:** planejado para rodovias brasileiras com dezenas/centenas de quilômetros sem perda de precisão `float`.

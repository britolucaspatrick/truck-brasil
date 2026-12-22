# Truck Brasil

Simulador 3D realista de caminhões nas rodovias brasileiras, desenvolvido **100% nativo para Android** (`com.insight.truckbrasil`, `minSdk 26`).

## Stack da Fase 1

| Camada | Tecnologia | Versão |
| :--- | :--- | :--- |
| Linguagens | Kotlin + C++20 (NDK `27.1.12297006`) | Kotlin `2.4.21` |
| UI / HUD | Jetpack Compose + Material 3 + DataStore | Compose BOM `2025.05.00` |
| Renderização 3D PBR | Google Filament (Vulkan + fallback OpenGL ES 3.0) | `1.82.0` |
| Física Veicular | Jolt Physics (`WheeledVehicleController`, 6x4, 12 marchas) | `v5.7.0` |
| ECS | EnTT | `v3.16.0` |
| Áudio Baixa Latência | Oboe (via Prefab, atrás da interface `AudioEngine`) | `1.11.2` |
| Suporte a Controles | Android Game Controller (`games-controller`) | `2.0.2` |

> **Nota sobre áudio:** o backend atual utiliza **Oboe** puro (open-source, síntese em tempo real de motor diesel 6 cilindros + descarga de freio a ar). A interface `AudioEngine` em C++ foi projetada para permitir plugar **FMOD** na Fase 3 sem alterar física ou simulação.

## Requisitos de Build

- **JDK 17** (`JAVA_HOME` apontando para JDK 17)
- **Android SDK** com:
  - `platforms/android-36`
  - `build-tools/36.0.0`
  - `ndk/27.1.12297006`
  - `cmake/3.22.1`
- Acesso à internet na primeira compilação para baixar `JoltPhysics v5.7.0` e `EnTT v3.16.0` via CMake `FetchContent`.

## Como Compilar e Testar

```bash
./gradlew testDebugUnitTest assembleDebug
```

No Windows PowerShell:

```powershell
.\gradlew.bat testDebugUnitTest assembleDebug
```

O APK de debug é gerado em `app/build/outputs/apk/debug/app-debug.apk`.

## Roadmap

1. **Fase 1 (Atual) — Fundação Nativa:** Filament PBR + Jolt Physics 6x4 + EnTT + Oboe + HUD Compose + DataStore.
2. **Fase 2 — Física Avançada:** quinta-roda articulada (`SixDOFConstraint`), carreta/bitrem/rodotrem, curva real de torque diesel e eixo erguível.
3. **Fase 3 — Imersão de Cabine:** modelo `.glb` detalhado via Blender, volante 900°, retrovisores render-to-texture, ciclo dia/noite, chuva e áudio avançado (Oboe DSP ou FMOD).
4. **Fase 4 — Rodovia Brasileira:** streaming por *chunks* com *Floating Origin*, sinalização DNIT/Mercosul, pedágios, postos, balanças e tráfego IA.

Mais detalhes técnicos em [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

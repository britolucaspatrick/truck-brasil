# Guia de Configuração Unity 6 & Alta Qualidade para Emulador Android

Este documento detalha a arquitetura implementada para o simulador **Truck Brasil** em **Unity 6 (v6000.0.41f1)** e as diretrizes de configuração para **alta qualidade de renderização e desempenho no Emulador Android**.

---

## 1. Scripts de Runtime Implementados (`Assets/Scripts/Runtime/`)

- **Core/**:
  - `HighwaySpline.cs`: Curva determinística de 1.8 km da Serra da BR-116 em coordenadas esquerdas Unity (+Z frente, +Y cima, +X direita).
  - `TruckTelemetry.cs`: Estruturas de telemetria, marchas e modos de câmera/clima.
  - `GamePreferences.cs`: Persistência de preferências do usuário via `PlayerPrefs` (Câmera, Direção, Hora do Dia, Áudio).
- **Input/** (`TruckBrasil.Input`):
  - `TruckInput.cs`: Gerenciamento unificado de entradas (Teclado, Botões de UI, Acelerômetro e Volante Virtual).
- **Vehicle/** (`TruckBrasil.Vehicle`):
  - `TruckVehicleController.cs`: Simulação física de caminhão 6x4, torque diesel, RPM, frenagem e direção.
- **Camera/** (`TruckBrasil.Camera`):
  - `TruckCameraController.cs`: Câmera suave com os modos **Cabine**, **Perseguição** e **Externa (Orbit)**.
- **Environment/** (`TruckBrasil.Environment`):
  - `TimeOfDayManager.cs`: Sistema de iluminação dinâmica e HDRI para **Dia**, **Tarde (Sunset)** e **Noite**.
  - `HighwayProceduralRenderer.cs`: Geração procedural da malha da rodovia e colisores baseados no `HighwaySpline` com texturas PBR.
- **UI/** (`TruckBrasil.UI`):
  - `TruckHudController.cs`: HUD em tempo real exibindo Velocidade, RPM, Marcha e controles interativos.
- **Audio/** (`TruckBrasil.Audio`):
  - `TruckAudioManager.cs`: Síntese de som do motor diesel modulada por RPM e acelerador.

---

## 2. Configurações para Alta Qualidade no Emulador Android

Para garantir máxima fidelidade visual (PBR, sombras dinâmicas, anti-aliasing) e alta taxa de quadros (60 FPS) ao testar no **Android Emulator** (Pixel 6/7/8 ou dispositivos x86_64/ARM64 com aceleração GPU HAXM/Hyper-V):

### A. Universal Render Pipeline (URP) Asset
1. Vá em **Project Settings > Graphics / Quality** e certifique-se de que o URP Asset principal está configurado com:
   - **Rendering Path**: Forward+ ou Deferred.
   - **HDR**: Ativado (High Dynamic Range).
   - **Anti Aliasing (MSAA)**: 4x para eliminar serrilhados no emulador.
   - **Anisotropic Filtering**: Per Texture / Forced On.
   - **Shadows**: Cascaded Shadow Maps (4 Cascades), Soft Shadows ativadas, Shadow Resolution alta (2048).

### B. Configurações de Build para Android (Player Settings)
1. **Target Architecture**: `ARM64` e `x86_64` (permite execução nativa rápida em emuladores x86_64).
2. **Graphics APIs**: Vulkan (primário) com fallback para OpenGL ES 3.0.
3. **Minimum API Level**: Android 8.0 (API 26) ou superior.
4. **Target API Level**: Android 35 / 36.
5. **Color Space**: Linear (essencial para renderização PBR realista com as texturas de asfalto e grama em `Assets/Art/Textures/`).

---

## 3. Como Executar

1. Abra o projeto na **Unity 6 (v6000.0.41f1)**.
2. Certifique-se de que a cena principal em `Assets/Scenes/` está carregada.
3. Pressione **Play** no Editor Unity para testar com controles de teclado (WASD / Setas, E/Q para marchas, C para câmera, T para clima).
4. Para gerar o APK Android: **File > Build Settings > Android > Build & Run**.

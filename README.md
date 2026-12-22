# Truck Brasil

Simulador 3D realista de caminhões nas rodovias brasileiras, desenvolvido em **Unity 6** (`6000.0.41f1`) com otimização para **alta qualidade no Emulador Android** (`minSdk 26`).

## Stack Tecnológica (Unity 6)

| Camada | Tecnologia | Versão / Descrição |
| :--- | :--- | :--- |
| Engine | Unity 6 | `6000.0.41f1` (C# / .NET 9) |
| Renderização 3D | Universal Render Pipeline (URP) | PBR, HDR, MSAA 4x, Cascaded Shadows |
| Física Veicular | Rigidbody / Custom Truck Physics | 6x4 drivetrain, 12 marchas, suspensão |
| Geração de Rodovia | Unity Splines | Curva determinística BR-116 Serra (`HighwaySpline`) |
| Iluminação / Clima | HDRI Skyboxes & Light Manager | Dia, Tarde (Sunset) e Noite (`TimeOfDayManager`) |
| UI / HUD | Unity UI / UGUI / TextMeshPro | Telemetria em tempo real e controles táteis |
| Áudio | Unity AudioSource / DSP | Síntese de motor diesel modulada por RPM |

## Requisitos de Desenvolvimento

- **Unity 6 (v6000.0.41f1)** instalado via Unity Hub.
- **Android Build Support** (SDK, NDK e OpenJDK inclusos via Unity Editor).
- Suporte a arquiteturas **ARM64** e **x86_64** (para emuladores Android de alta performance).

## Como Executar e Testar

1. Abra o projeto na **Unity 6**.
2. Abra a cena principal em `Assets/Scenes/`.
3. Pressione **Play** no Editor Unity para testar (Controles: `WASD`/`Setas` para dirigir, `E`/`Q` para marchas, `C` para alternar câmera, `T` para alternar clima).
4. Para gerar o APK Android com alta qualidade para emulador/dispositivo:
   - **File > Build Settings > Android**
   - Selecione arquitetura `ARM64` ou `x86_64`
   - Clique em **Build & Run**.

## Roadmap

1. **Fase 1 (Atual) — Fundação Unity 6:** URP PBR + Física de Caminhão 6x4 + Splines BR-116 + Sistema de Clima e HUD.
2. **Fase 2 — Física Avançada:** Quinta-roda articulada, carretas (bitrem/rodotrem), curva real de torque diesel e eixo erguível.
3. **Fase 3 — Imersão de Cabine:** Modelos `.glb` detalhados, volante 900°, retrovisores render-to-texture e áudio avançado.
4. **Fase 4 — Rodovia Brasileira:** Streaming por *chunks*, sinalização DNIT/Mercosul, pedágios, postos e tráfego IA.

Mais detalhes técnicos em [docs/UNITY_EMULATOR_GUIDE.md](docs/UNITY_EMULATOR_GUIDE.md).

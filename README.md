# Truck Brasil

Simulador 3D realista de caminhões nas rodovias brasileiras, desenvolvido em **Unity 6** (`6000.7.1f1`) com otimização para Android (`minSdk 26`).

## Premissas de Realismo (Prioridade Absoluta)

> **Realismo acima de tudo:** qualquer mecânica *arcade*, atalho físico ou representação artificial que fuja da realidade de uma simulação de caminhão pesado **não é aceita** neste projeto. Performance no Android é obtida por otimização técnica (LODs, *chunk streaming*, *GPU instancing*, ASTC), nunca sacrificando a simulação.

Consulte as **10 premissas inegociáveis** e a auditoria técnica do código atual em [docs/REALISM_PREMISES.md](docs/REALISM_PREMISES.md).

## Stack Tecnológica (Unity 6)

| Camada | Tecnologia | Versão / Descrição |
| :--- | :--- | :--- |
| Engine | Unity 6 | `6000.7.1f1` |
| Renderização 3D | Universal Render Pipeline (URP) | PBR, HDR, MSAA 4x, Cascaded Shadows |
| Física Veicular | Rigidbody / Custom Truck Physics | 6x4 + carreta 3 eixos articulada, 12 marchas, freio a ar |
| Rodovia Principal | BR-101 Completa (`BR101ChunkStreamer`) | 4.650 km (RN ao RS, 12 estados, *Floating Origin*) |
| Iluminação / Clima | HDRI Skyboxes & Light Manager | Dia, Tarde (Sunset) e Noite (`TimeOfDayManager`) |
| UI / HUD | Unity UI / UGUI | Telemetria em tempo real, minimapa GPS e Release Notes |
| Áudio | Unity AudioSource / DSP | Síntese de motor diesel (em migração para camadas reais) |

## Requisitos de Desenvolvimento

- **Unity 6 (v6000.7.1f1)** instalado via Unity Hub.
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

## Roadmap (Foco Atual: BR-101 + Realismo Estrito)

1. **Fase R1 — Física Veicular Real:** `WheelCollider` em todos os eixos (6x4 + 3 eixos), curva real de torque diesel, ré explícita, freio pneumático (`8–10 bar`), maneco, freio motor e zero paredes invisíveis.
2. **Fase R2 — Operação Real & Áudio:** abastecimento com parada + maneco + motor desligado, cancelas físicas de pedágio, fadiga (Lei 13.103/2015) e áudio diesel multicamadas.
3. **Fase R3 — Tráfego Real & CTB:** veículos IA com colisores físicos, setas de ultrapassagem, radares e multas reais do CTB.
4. **Fase R4 — Cabine & Modelos 3D PBR:** modelos `.glb`/`.fbx` (LOD0–LOD2), volante `900°`, retrovisores `RenderTexture`, faróis completos e clima físico.
5. **Fase R5 — BR-101 Real (OSM + DEM + DNIT):** traçado/altimetria reais de Touros/RN a São José do Norte/RS, superelevação e sinalização DNIT legível.

Veja o detalhamento completo em [docs/REALISM_PREMISES.md](docs/REALISM_PREMISES.md), futuras rodovias em [docs/BACKLOG.md](docs/BACKLOG.md) e detalhes técnicos de emulador em [docs/UNITY_EMULATOR_GUIDE.md](docs/UNITY_EMULATOR_GUIDE.md).

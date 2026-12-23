# Premissas de Realismo — Truck Brasil

> **Princípio Fundamental (Regra de Ouro):**  
> **Realismo é a prioridade absoluta do Truck Brasil.** Qualquer mecânica *arcade*, atalho físico, parede invisível ou representação artificial que fuja da realidade de dirigir um caminhão pesado nas rodovias brasileiras **não será aceita**.  
> A performance de 60 FPS no Android deve ser alcançada exclusivamente por engenharia e otimização técnica (`LOD0–LOD2`, *chunk streaming*, *GPU instancing*, compressão ASTC, *object pooling*, Burst/Jobs) — **nunca** simplificando ou falseando a simulação.

---

## As 10 Premissas Inegociáveis

### P1 — Física Veicular Realista
- Todos os eixos do conjunto (**6x4 no cavalo mecânico + 3 eixos na carreta**) devem operar com física real de rodas (`WheelCollider` ou modelo equivalente de contato pneu-asfalto), incluindo suspensão com curso, mola, amortecimento e barra estabilizadora.
- Massa, distribuição de peso e centro de gravidade devem refletir o **PBTC real (~45 toneladas carregado)**; o centro de gravidade deve variar conforme o tipo e o peso da carga embarcada.
- **Proibido travar rotação lateral (`RigidbodyConstraints.FreezeRotationZ`):** o conjunto deve inclinar, balançar na suspensão e tombar caso entre acima da velocidade segura em curvas fechadas.
- Articulação real na quinta-roda com possibilidade física de **efeito "L" (*jackknife*)** em frenagens bruscas ou curvas mal calculadas.
- **Proibido usar contenção/paredes invisíveis** (ex.: `ApplyRoadGuardrailContainment`): apenas colisores físicos reais de defensas metálicas, muretas New Jersey, acostamento e terreno devem reter o veículo (com impacto e dano reais).

### P2 — Trem de Força Diesel e Freios Pneumáticos
- Motor diesel com **curva real de torque (`Nm × RPM`)** e faixa útil realista (ex.: torque máximo entre `1.000` e `1.450 RPM`, corte em `~2.100–2.200 RPM`).
- Relações reais de câmbio de **12 ou 16 marchas** (incluindo reduzida/simples) e diferencial compatível, com **marcha à ré (`R`) explícita** — **proibido** engatar ré automaticamente ao segurar o freio parado.
- Sistema pneumático real: pressão operacional entre **`8,0` e `10,0 bar`**, carregamento gradual pelo compressor com motor ligado, queda proporcional a cada pedalada de freio e **acionamento automático do freio de emergência (trava mola)** abaixo de `~4,0 bar`.
- **Freio motor / Retarder** funcional para descidas de serra e simulação de **superaquecimento de lonas (*brake fade*)** sob uso contínuo excessivo.

### P3 — Engenharia Rodoviária Brasileira (DNIT / CONTRAN)
- Dimensões oficiais de rodovia federal: faixas com **`3,60 m`**, acostamento pavimentado com **`2,50 m`**, gabarito vertical livre **`≥ 5,50 m`** em túneis/viadutos e **superelevação** real em curvas.
- Sinalização vertical e horizontal legível conforme normas DNIT/CONTRAN: placas de quilometragem, velocidade máxima para veículos leves e pesados, curvas acentuadas, aclives/declives e tachões refletivos.
- Traçado horizontal e altimetria da **BR-101** extraídos de dados geográficos reais (**OpenStreetMap + SRTM / Copernicus DEM**) — sem curvas senoidais genéricas.
- **Proibido teletransporte ou salto entre estados/regiões em qualquer modo:** a única forma de chegar a outras regiões e estados da BR-101 é dirigindo pela rodovia.

### P4 — Fidelidade Visual 3D, Cabine e Materiais PBR
- **Eliminação total de primitivas geométricas** (cubos, cilindros e cones) no caminhão, carreta, tráfego, vegetação e marcos rodoviários.
- Modelos **`.glb`/`.fbx`** otimizados com **LOD0–LOD2** e materiais PBR completos (`BaseColor`, `Normal`, `Roughness/Smoothness`, `Metallic`, `AO`) em compressão ASTC no Android.
- **Cabine em escala 1:1** com volante `900°–1080°`, mostradores reais (velocímetro, conta-giros, ar primário/secundário, temperatura do motor, combustível), **retrovisores com `RenderTexture` real** e coluna de direção funcional.
- Iluminação automotiva realista 24h: **farol baixo, farol alto, farol de neblina, luz de posição, setas direcionais, pisca-alerta, luz de freio e luz de ré**.

### P5 — Tráfego IA e Regras do CTB
- Todo veículo de tráfego IA deve possuir **colisor físico real** (proibido atravessar carros ou caminhões como fantasmas).
- Comportamento plausível: distância de segurança, redução de velocidade em aclives e curvas fechadas, uso de seta em ultrapassagens e passagem controlada por praças de pedágio.
- **Radares de velocidade** sinalizados e aplicação de **multas reais conforme o CTB** (excesso de velocidade, farol apagado em rodovia/túnel, avanço de cancela de pedágio).

### P6 — Operação Logística e Manutenção Real
- **Proibido reabastecimento automático em movimento:** para abastecer, o jogador deve entrar no pátio do posto, parar alinhado à bomba, acionar o **freio estacionário (maneco)**, **desligar o motor**, abastecer Diesel S10 e pagar o valor real por litro.
- **Pedágios reais:** cancelas físicas móveis; passagem por faixa **TAG eletrônica** respeitando o limite de **`40 km/h`** ou parada completa na cabine manual.
- **Consumo realista de combustível** (`1,8–2,8 km/L` carregado), desgaste gradual de pneus e pastilhas/lonas de freio e custo de manutenção descontado em **R\$**.
- **Controle de fadiga e descanso** conforme a **Lei do Motorista (Lei 13.103/2015)** (paradas obrigatórias em postos/pontos de parada).

### P7 — Áudio Automotivo Autêntico
- Substituição da síntese senoidal simples por **camadas de áudio gravadas/realistas** moduladas por RPM e carga: marcha lenta diesel, motor em carga, assobio de turbina, freio motor, espirro de válvula de alívio pneumático, descarga de ar do maneco, buzina a ar, tique-taque de seta e rolagem de pneu em asfalto seco/molhado.

### P8 — Clima e Atmosfera Brasileiros Reais
- Ciclos realistas de sol, **vento lateral** (com força física na carreta baú em pontes como a Rio-Niterói e Anita Garibaldi), **chuva tropical** e **neblina densa de serra**.
- Impacto físico real na aderência dos pneus (asfalto molhado aumenta distância de frenagem) e na visibilidade — exigindo uso de **limpadores de para-brisa** e **farol de neblina**.

### P9 — HUD Não-Intrusivo e Controles Proporcionais
- Na visão de cabine, a telemetria primária deve vir do **painel real do caminhão**; o HUD sobreposto deve ser minimalista e totalmente ocultável.
- Acelerador e freio **progressivos/modulares** (nunca apenas 0% ou 100%) e **volante virtual `900°`** proporcional ao esterçamento real.
- Comandos completos acessíveis sem poluir a tela: **maneco (freio estacionário), freio motor, marcha à ré explícita, faróis (baixo/alto/neblina), setas, pisca-alerta, limpador e buzina a ar**.

### P10 — Critério de Aceite de Código e Pull Requests
Antes de aprovar qualquer PR ou nova funcionalidade, confirme:
- [ ] Não introduz paredes invisíveis, teleporte/salto entre regiões, ré automática ao frear ou abastecimento em movimento?
- [ ] Usa unidades e escalas físicas reais (`m`, `kg`, `Nm`, `bar`, `km/h`, `L`)?
- [ ] Não substitui física ou colisores reais por atalhos puramente visuais?
- [ ] Mantém performance estável no Android via otimização técnica (sem sacrificar o realismo)?
- [ ] Está documentado em `Assets/Resources/Community/release_notes.json` com o `@handle` do GitHub?
- [ ] Não contém nomes, logotipos, pinturas comerciais ou marcas registradas de empresas reais do mercado?

---

## Auditoria Honesta do Código Atual vs. Realismo Estrito

| Arquivo Atual | O que viola as premissas hoje | Substituição técnica planejada | Fase |
| :--- | :--- | :--- | :--- |
| `TruckVehicleController.cs` | `FreezeRotationZ`, sem `WheelCollider`, aceleração por `AddForce` simplificada, ré automática ao segurar freio, contenção invisível (`ApplyRoadGuardrailContainment`), `StabilizeTrailer` artificial e consumo irreal | `WheelCollider` em todos os eixos (6x4 + 3 eixos carreta), PBTC ~45 t, curva real de torque diesel (`Nm × RPM`), ré explícita, maneco, freio motor/retarder, *brake fade*, ar `8–10 bar` e zero paredes invisíveis | **R1** |
| `TruckInput.cs` | Volante e pedais essencialmente binários (0/1), sem controles de seta, farol, maneco, freio motor, limpador e buzina | Volante virtual `900°`, pedais progressivos e bindings completos de cabine | **R1 / R4** |
| `TruckAudioManager.cs` | Onda senoidal procedural básica em um único `AudioSource` | Camadas de áudio diesel reais (idle, carga, turbina, freio motor, ar pneumático, seta, buzina, pneu) | **R2** |
| `BR101FreightManager.cs` | Abastecimento instantâneo 100% ao passar perto do posto em alta velocidade e cobrança de pedágio sem cancela/limite | Entrada no pátio, parada na bomba + maneco + motor desligado + preço/L; cancela física + limite `40 km/h` na TAG; desgaste e fadiga | **R2** |
| `HighwayTrafficManager.cs` | Veículos feitos de cubos, sem colisor físico e reciclando próximos ao jogador sem lógica de CTB | Modelos `.glb` LOD0–LOD2 com `BoxCollider`/física, distância de segurança, setas, respeito a pedágio e radares/multas CTB | **R3** |
| `TruckSceneBuilder.cs` | Caminhão, carreta e cabine montados com primitivas (`Cube`/`Cylinder`), sem retrovisores `RenderTexture`, sem setas/limpador | Modelos `.glb`/`.fbx` reais (LOD0–LOD2), cabine 1:1 com retrovisores `RenderTexture`, painel analógico/digital real e faróis completos | **R4** |
| `Tools/generate_br101_dataset.py` & `BR101ChunkStreamer.cs` | Curvas senoidais sintéticas e árvores de cone/cilindro; sem superelevação ou sinalização DNIT legível | Extração real OSM (`ref="BR-101"`) + elevação SRTM/Copernicus DEM, geometria DNIT (`3,60 m` / `2,50 m`), placas legíveis e vegetação PBR instanciada | **R5** |

---

## Ordem de Execução (Fases de Realismo)

1. **Fase R1 — Física Veicular Real:** `WheelCollider` (6x4 + 3 eixos), curva de torque diesel, ré explícita, freio pneumático real (`8–10 bar`), maneco, freio motor, remoção de `FreezeRotationZ` e remoção total de paredes invisíveis.
2. **Fase R2 — Operação Real & Áudio:** Postos com parada + maneco + motor desligado, cancelas físicas de pedágio, consumo `1,8–2,8 km/L`, fadiga (Lei 13.103/2015) e áudio diesel multicamadas.
3. **Fase R3 — Tráfego Real & CTB:** Colisores físicos na IA, ultrapassagens com seta, radares e multas reais do CTB.
4. **Fase R4 — Cabine & Modelos 3D PBR:** Substituição de todas as primitivas por `.glb`/`.fbx` (LOD0–LOD2), volante `900°`, retrovisores `RenderTexture`, iluminação 24h e clima físico (chuva/vento/neblina).
5. **Fase R5 — BR-101 Real (OSM + DEM + DNIT):** Traçado e altimetria reais do RN ao RS, superelevação, dimensões oficiais DNIT e sinalização rodoviária legível.

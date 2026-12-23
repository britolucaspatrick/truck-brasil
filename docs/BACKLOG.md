# Backlog — Truck Brasil

## Foco Atual (Ativo): BR-101 Completa + Realismo Estrito
- **BR-101 Completa (KM 0 Touros/RN até KM 4.650 São José do Norte/RS)** — 12 estados, 3 biomas brasileiros, streaming por chunks de 400m, *Floating Origin* e mapa GPS interativo.
- **Diretriz inegociável:** seguir integralmente [docs/REALISM_PREMISES.md](REALISM_PREMISES.md).

### Refatoração para Realismo Estrito (Prioridade Máxima)
1. **Fase R1 — Física Veicular Real**
   - Substituir `AddForce` simplificado por `WheelCollider` em todos os eixos (6x4 + 3 eixos da carreta), PBTC real (~45 t) e centro de gravidade variável pela carga.
   - Remover `FreezeRotationZ`, `ApplyRoadGuardrailContainment` e `StabilizeTrailer` artificiais (permitir tombamento real e *jackknife*).
   - Curva real de torque diesel (`Nm × RPM`), câmbio 12/16 marchas, ré explícita, maneco (freio estacionário), freio motor/retarder, pressão de ar real (`8–10 bar`) e *brake fade*.
2. **Fase R2 — Operação Real & Áudio**
   - Abastecimento apenas parado na bomba do posto, com maneco acionado, motor desligado e pagamento por litro de Diesel S10.
   - Cancelas físicas de pedágio e limite de `40 km/h` em faixas TAG eletrônica.
   - Consumo real (`1,8–2,8 km/L`), desgaste de pneus/freios e fadiga conforme Lei do Motorista (Lei 13.103/2015).
   - Áudio diesel em camadas reais (marcha lenta, carga, turbina, freio motor, descarga de ar, buzina a ar, seta, rolagem de pneu).
3. **Fase R3 — Tráfego Real & CTB**
   - Colisores físicos reais em todo o tráfego IA (zero veículos fantasmas).
   - Distância de segurança, frenagem em aclives, setas de ultrapassagem, respeito a pedágios, radares e multas do CTB.
4. **Fase R4 — Cabine 1:1, Modelos 3D PBR & Clima Físico**
   - Substituir todas as primitivas (cubos/cilindros/cones) por modelos `.glb`/`.fbx` otimizados (LOD0–LOD2) e materiais PBR.
   - Cabine 1:1 com volante `900°–1080°`, mostradores funcionais e retrovisores com `RenderTexture`.
   - Faróis baixo/alto/neblina, setas, pisca-alerta, luz de ré e limpadores de para-brisa.
   - Vento lateral (pontes), chuva tropical (reduzindo aderência) e neblina densa de serra.
5. **Fase R5 — BR-101 Geográfica Real (OSM + DEM + DNIT)**
   - Extrair traçado real da BR-101 (`ref="BR-101"`) do OpenStreetMap e elevação real SRTM/Copernicus DEM (sem curvas senoidais genéricas).
   - Dimensões oficiais DNIT (faixas `3,60 m`, acostamento `2,50 m`, gabarito `≥ 5,50 m`, superelevação) e sinalização vertical/horizontal legível.

---

## Rodovias Futuras (Backlog — após concluir 100% da BR-101)
- **BR-116 — Serra das Araras (RJ) & Serra do Cafezal / Régis Bittencourt (SP/PR)**
- **SP-160 — Rodovia dos Imigrantes (Serra do Mar / SP)**
- **BR-376 — Serra de Guaratuba (PR/SC)**
- **BR-040 — Serra de Petrópolis (RJ/MG)**
- **BR-381 — Rodovia Fernão Dias / Serra da Mantiqueira (SP/MG)**

## Evoluções Futuras (Backlog)
- Variantes originais de caminhões pesados brasileiros (cabover e bicudo 6x2/6x4, design 100% autoral sem marcas reais) e carretas bitrem/rodotrem.
- Sistema de garagem, compra/personalização de caminhões e economia persistente.

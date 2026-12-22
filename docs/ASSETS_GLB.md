# Modelos 3D `.glb` (glTF 2.0) — Truck Brasil

O `GltfTruckLoader` ([GltfTruckLoader.kt](../app/src/main/java/com/insight/truckbrasil/render/GltfTruckLoader.kt)) carrega automaticamente um caminhão realista em formato **glTF 2.0 binário (`.glb`)** usando o `gltfio` oficial do Google Filament.

## Onde colocar o arquivo `truck.glb`

O loader verifica nesta ordem:

1. **Armazenamento externo do app (ideal para testar sem recompilar):**
   ```
   /sdcard/Android/data/com.insight.truckbrasil/files/models/truck.glb
   ```
   Você pode enviar direto via USB com:
   ```powershell
   adb shell mkdir -p /sdcard/Android/data/com.insight.truckbrasil/files/models
   adb push seu_caminhao.glb /sdcard/Android/data/com.insight.truckbrasil/files/models/truck.glb
   ```
2. **Assets embutidos no APK (para distribuir junto ao jogo):**
   ```
   app/src/main/assets/models/truck.glb
   ```

Se nenhum `truck.glb` for encontrado, o simulador usa automaticamente o **cavalo mecânico 6x4 PBR de fallback** (pintura metálica *Clear Coat*, cromado refletivo real via IBL, faróis `SPOT`, lanternas de freio emissivas e pneus com *normal map* de sulcos).

## Convenção de eixos e nomes de rodas (Blender → glTF 2.0)

- **Escala:** o loader normaliza automaticamente o maior eixo horizontal do modelo para **~7,0 m** de comprimento e alinha o piso do caminhão com o chassi do Jolt Physics.
- **Orientação:** frente do caminhão voltada para **`+Z`** (no Blender, exporte com `+Y Up` ativado).
- **Rodas independentes (opcional):** se o seu `.glb` tiver os 6 nós nomeados exatamente assim, o Jolt Physics controla rotação, esterçamento e suspensão de cada roda:
  - `wheel_fl` (dianteira esquerda)
  - `wheel_fr` (dianteira direita)
  - `wheel_rl1` (tração 1 esquerda)
  - `wheel_rr1` (tração 1 direita)
  - `wheel_rl2` (tração 2 esquerda)
  - `wheel_rr2` (tração 2 direita)

## Dicas de performance para Android (ex.: Moto G8 Plus)

- Mantenha o cavalo mecânico entre **30k e 80k triângulos** para rodar acima de 45–60 FPS.
- Prefira texturas **1024×1024** ou **2048×2048** (idealmente **KTX2 / ASTC** no pipeline de produção).
- Use materiais **Principled BSDF** no Blender com `Base Color`, `Metallic`, `Roughness`, `Normal Map` e `Clearcoat` (para lataria automotiva).

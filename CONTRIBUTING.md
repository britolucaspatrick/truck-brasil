# Como Contribuir — Truck Brasil

Obrigado por ajudar a construir o **Truck Brasil**! Toda contribuição aceita recebe créditos com seu **`@handle` do GitHub** diretamente dentro do aplicativo, na área de **Configurações (ícone de engrenagem no canto superior direito) → Release Notes da Comunidade**.

## Como seu `@handle` aparece no jogo

Existem duas formas de aparecer nos créditos:

1. **Sincronização automática ao vivo (GitHub API):**
   Quando o usuário abre a área de Configurações com internet, o app busca os últimos commits da branch `main` em `https://api.github.com/repos/britolucaspatrick/truck-brasil/commits` e exibe automaticamente seu `@login` do GitHub com a data e o resumo da mudança.
2. **Release Notes offline embutidas no app:**
   Ao abrir um Pull Request com uma nova feature ou correção, adicione uma entrada em [`Assets/Resources/Community/release_notes.json`](Assets/Resources/Community/release_notes.json) dentro da versão atual:

   ```json
   {
     "author": "@seu_usuario_github",
     "summary": "Resumo curto e claro do que voce adicionou ou corrigiu."
   }
   ```

   Assim, mesmo quando o jogador estiver sem internet, seu crédito continuará visível nas notas de versão!

## Premissas Obrigatórias de Realismo

Antes de abrir qualquer Pull Request, leia **[`docs/REALISM_PREMISES.md`](docs/REALISM_PREMISES.md)**.

A prioridade absoluta do **Truck Brasil** é o **realismo de simulação**. Pull Requests que introduzam atalhos *arcade* ou que fujam da realidade de um caminhão pesado **não serão aceitos**, incluindo:

- Paredes ou contenções invisíveis para segurar o caminhão na pista.
- Ré automática ao segurar o freio ou travamento artificial de tombamento (`FreezeRotationZ`).
- Abastecimento instantâneo em movimento ou passagem livre em pedágio sem cancela/limite real.
- Novos ativos finais baseados em primitivas geométricas (cubos, cilindros, cones) no lugar de modelos `.glb`/`.fbx` com LODs e materiais PBR.

Performance no Android deve ser buscada com otimização técnica (LOD0–LOD2, *chunk streaming*, *GPU instancing*, ASTC), nunca simplificando a física ou a veracidade da simulação.

## Propriedade Intelectual, Direitos Autorais e Marcas (Obrigatório)

De forma alguma serão aceitas contribuições que contenham **citações diretas, nomes, logotipos, identidade visual (*trade dress*), pinturas comerciais ou designs protegidos** de **qualquer empresa real do mercado brasileiro ou internacional**, evitando qualquer risco jurídico ao projeto e aos mantenedores (inclusive remoção no GitHub ou na Google Play).

### É estritamente proibido incluir:
- Marcas, nomes, emblemas ou modelos licenciados de **fabricantes de caminhões, carros, pneus ou implementos rodoviários**.
- Redes de **postos de combustível, distribuidoras, lojas de conveniência ou paradas rodoviárias** reais.
- **Concessionárias de rodovias**, sistemas comerciais de **pedágio eletrônico / TAG** e **transportadoras / operadoras logísticas** reais.
- Marcas comerciais de **cargas, varejistas ou quaisquer empresas privadas**.
- Assets extraídos (*ripped*) de outros jogos, *mods* de terceiros ou pacotes pagos sem licença compatível.

### Como manter o realismo com segurança jurídica:
- Utilize **nomes 100% fictícios/autorais** ou **termos genéricos de domínio público** (ex.: *"Posto Rodoviário"*, *"Pedágio TAG Eletrônica"*, *"Transportadora"*).
- Referências reais devem se limitar exclusivamente a **dados geográficos e padrões públicos brasileiros** (nomes de rodovias federais como `BR-101`, cidades, estados e normas técnicas públicas DNIT/CONTRAN).
- Todo modelo 3D, textura, áudio, fonte ou trecho de código enviado deve ser **autoral** ou possuir **licença aberta compatível** (`CC0`, `MIT`, `Apache-2.0`, `BSD`), com atribuição devidamente registrada em [`ATTRIBUTION.md`](ATTRIBUTION.md).

Pull Requests que violem direitos autorais, marcas registradas ou termos de licença serão **rejeitados imediatamente**.

## Fluxo de Pull Request

1. Faça um *fork* do repositório e crie uma branch descritiva (ex.: `feat/retrovisores-cabine`).
2. Abra o projeto no **Unity 6 (`6000.7.1f1`)** e verifique se não há erros de compilação.
3. Evite commitar arquivos temporários, logs, keystores ou tokens pessoais (confira o `.gitignore`).
4. Caso altere a UI ou estrutura da cena em `TruckSceneBuilder.cs`, rode **`Truck Brasil > Setup Realistic Scene`** para manter a `MainScene.unity` sincronizada.
5. Adicione sua linha em `Assets/Resources/Community/release_notes.json` com seu `@handle` do GitHub.
6. Envie o Pull Request descrevendo o que mudou e, se possível, inclua uma captura de tela do Editor ou do Android.

## Licença

Ao contribuir, você concorda que sua contribuição será licenciada sob a licença **MIT** ([`LICENSE`](LICENSE)).

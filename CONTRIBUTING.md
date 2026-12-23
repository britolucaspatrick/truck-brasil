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

## Fluxo de Pull Request

1. Faça um *fork* do repositório e crie uma branch descritiva (ex.: `feat/retrovisores-cabine`).
2. Abra o projeto no **Unity 6 (`6000.7.1f1`)** e verifique se não há erros de compilação.
3. Evite commitar arquivos temporários, logs, keystores ou tokens pessoais (confira o `.gitignore`).
4. Caso altere a UI ou estrutura da cena em `TruckSceneBuilder.cs`, rode **`Truck Brasil > Setup Realistic Scene`** para manter a `MainScene.unity` sincronizada.
5. Adicione sua linha em `Assets/Resources/Community/release_notes.json` com seu `@handle` do GitHub.
6. Envie o Pull Request descrevendo o que mudou e, se possível, inclua uma captura de tela do Editor ou do Android.

## Licença

Ao contribuir, você concorda que sua contribuição será licenciada sob a licença **MIT** ([`LICENSE`](LICENSE)).

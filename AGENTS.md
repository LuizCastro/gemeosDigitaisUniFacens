# AGENTS.md – Gêmeo Digital FACENS (Fase 1)

Instruções para assistentes de IA (Claude Code, Codex, Cursor etc.) que trabalham neste repositório.
Para humanos, a documentação completa está no [README.md](README.md).

## Metodologia de trabalho: Planejar → Aceite → Executar → Verificar → Registrar
Este projeto usa um ciclo explícito. O objetivo é que o usuário decida *o quê* e *como* antes de qualquer alteração na cena ou nos assets: mudanças no Unity são caras de desfazer (cena salva, malhas regeneradas, commits publicados).

1. **Planejar (modo planejamento).** Para qualquer mudança que não seja trivial (mais de um arquivo, regenerar algo, mexer na cena, adicionar asset ou pacote), comece em **modo planejamento**. No Claude Code, o modo planejamento é ativado com `Shift+Tab` até aparecer *plan mode*.
   - Só leia, investigue (código, cena via MCP somente-leitura, screenshots) e monte o plano com a skill **`planejar-mudanca`**.
   - Não altere arquivos, a cena nem o Git nesta etapa.
2. **Aceite.** Apresente o plano e **espere o aceite explícito** do usuário ("pode", "ok", "aprovado").
   - Se o usuário ajustar o plano, refaça o plano.
   - Aceite de um plano não vale para outro.
   - Perguntas e respostas curtas ("o que é isso?", "por que ficou assim?") não precisam de plano: responda e, se surgir uma mudança, proponha o plano.
3. **Executar (modo normal).** Só depois do aceite, saia do modo planejamento e execute **exatamente o escopo aprovado**.
   - Se descobrir algo que muda o escopo (por exemplo, a geometria não é a esperada ou uma licença é desconhecida), pare, explique e peça um novo aceite.
   - Para operar o Editor, siga a skill **`unity-mcp`**.
4. **Verificar.** Confirme o resultado com evidência: console sem erros, screenshot e, quando houver comportamento, teste no Play (entrando e saindo pelo MCP).
   - Diga claramente o que foi e o que não foi verificado.
   - Nunca declare "funciona" sem ter visto.
5. **Registrar.**
   - Restaure o estado (escala da maquete 0,1513 e `DayNight` em HoraReal) e salve a cena fora do Play.
   - Atualize o **[TODO.md](TODO.md)** e, se mudar algo de uso, o README.
   - Faça commit e push quando o usuário pedir (ou quando ele já tiver pedido para "salvar e publicar" esse trabalho).

**Skills do projeto** (em `.claude/skills/`):

| Skill | Use quando |
|---|---|
| `planejar-mudanca` | Antes de qualquer mudança não trivial: modelo do plano para aceite |
| `unity-mcp` | Para operar o Editor do Unity pelo MCP (ler, alterar a cena, Play, screenshots, salvar) |
| `regenerar-maquete` | Para refazer árvores, carros, pessoas, trânsito, rotina, letras etc. |
| `preparar-entrega` | Para gerar os arquivos da entrega (zip das 3 pastas, PDF, remover o MCP) |

## Projeto
- Maquete do campus **FACENS** em **Realidade Mista** (Meta Quest, passthrough), em **Unity 6000.3.29f1** com URP 17.3.
- Requisitos da Fase 1:
  - maquete manipulável (mover, girar, escalar);
  - **pin** da câmera de segurança real, filho da maquete, no poste 6, junto à faixa do anel viário;
  - **painel com o feed MJPEG** ao selecionar o pin.
- Entrega até **15/12/2026** pelo SharePoint: projeto, vídeo curto e descrição das tecnologias (`Docs/Descricao_Tecnologias.md`).
- **Só as pastas `Assets`, `Packages` e `ProjectSettings` são entregues.** Tudo que o projeto usa precisa estar dentro delas.
- Público da documentação e dos commits: português do Brasil.

## Estrutura
- Cena principal: `Assets/Scenes/MR_Maquete.unity`.
- Runtime: `Assets/Scripts/Feed/` (pin, painel, stream) e `Assets/Scripts/MR/`:
  - `DayNightController`, `CampusLife`, `TrafficController`, `ParkingLife`, `FootballMatch`;
  - `PathFollower`, `FaceCamera`, `EditorSimulatorFallback`, `YawOnlyGrabTransformer`.
- Mãos: XR Hands + objetos `Left Hand`/`Right Hand`/`Hand Visualizer` (do exemplo *Hands Interaction Demo*) dentro do `Camera Offset` do rig.
- Interação só pelo XR Interaction Toolkit (Quest). O modo mouse e o XR Interaction Simulator foram removidos porque conflitavam com o óculos: não os recoloque.
- Editor: `Assets/Editor/`. Todos os geradores ficam no menu **Gemeo Digital → Maquete**.
- Shaders próprios: `Assets/Shaders/Fachada.shader` e `TerrenoPlanar.shader` (URP, compatíveis com estéreo e com o Quest).
- Terceiros: `Assets/ThirdParty/Renderpeople` (pessoas) e `Assets/ThirdParty/Rgsdev_Vehicles` (carros, CC0).

## Convenções
- **Escala:** 1 m real ≈ **0,0129 unidades** do modelo (`Modelo_Campus`). A `Maquete` tem escala 0,1513 (cerca de 80 cm de largura).
- **Coordenadas:** os objetos gerados são filhos de `Modelo_Campus` e usam coordenadas **locais**, por isso acompanham a maquete quando ela é movida, girada ou escalada.
- **Elementos gerados:** árvores, carros, pessoas, coberturas, trânsito, futebol, rotina e letras vêm de geradores. Para mudar, edite o **gerador** e rode de novo; não edite as malhas geradas à mão.
- **Ordem ao regenerar tudo:**
  1. árvores
  2. coberturas
  3. preparar Renderpeople
  4. pessoas
  5. trânsito
  6. carros (também cria as vagas vivas)
  7. partida de futebol
  8. rotina do campus (rede de caminhos e faixas do trânsito)
  9. ícone do pin
  10. letras dos prédios
- **Desempenho no Quest:**
  - texturas ≤ 1K;
  - sem pós-processamento;
  - sem luzes dinâmicas extras (usar emissivos);
  - malhas combinadas por material;
  - total hoje em torno de 550 mil triângulos.
- **Mudanças visuais:** confirme com screenshot. Para ver de perto, amplie a maquete temporariamente e **volte a escala para 0,1513** antes de salvar.

## Cuidados (aprendidos na prática)
- **Não salve a cena durante o Play.** `EditorSceneManager.MarkSceneDirty`/`SaveOpenScenes` falham no Play. Verifique `EditorApplication.isPlaying` antes. O usuário costuma deixar o Play ligado.
- **Restaure o estado antes de salvar:** escala da `Maquete` = 0,1513, `DayNight.mode` = HoraReal.
- **Unity por linha de comando** (`-batchmode`) precisa rodar **fora do sandbox**, porque dentro dele a licença do Hub não é encontrada. E não rode o batchmode com o Editor aberto no mesmo projeto.
- **MCP for Unity:** `execute_code` bloqueia `AssetDatabase.DeleteAsset`; para apagar, use o sistema de arquivos e depois `refresh`. O compilador é CodeDom (C# 7): não use `default` literal nem recursos novos.
- **Faixas de pedestre** ficam coladas ao asfalto: em raycasts, considere todas as superfícies coincidentes e dê prioridade à faixa.
- **Texturas originais do FBX não existem.** Os materiais foram recriados em `Assets/Models/Maquete/Materials/` e ligados ao FBX por remap.
- **Feed:** `http://174.129.246.105:5000/video_feed`. O professor só libera nas demonstrações; fora disso o servidor mostra "transmissão bloqueada", e isso é normal.
- **Licenças:** os modelos da Renderpeople não podem ser redistribuídos. Antes de adicionar qualquer asset de terceiros, confirme origem e licença com o usuário.
- **Rede:** o antivírus e a inspeção SSL podem bloquear downloads. Em caso de erro de certificado, avise o usuário; não desligue a verificação.

## MCP (Claude Code ↔ Unity)
- O servidor `UnityMCP` está registrado em `.mcp.json` (HTTP `127.0.0.1:8090/mcp`; neste PC a 8080 está ocupada por um Jenkins).
- No Unity: **Window → MCP for Unity → Start Server** (HTTP Local).
- Passo a passo completo e problemas comuns na seção 8 do [README](README.md#8-desenvolvimento-com-o-claude-code-via-mcp).

## Git
- Branch `main`; o remoto é o GitHub do usuário.
- Faça commit e push quando o usuário pedir. O push pode falhar por rede; tente de novo.
- Mensagens de commit em português, descrevendo o que mudou.

## Pendências
- A lista única de pendências é o **[TODO.md](TODO.md)**. Consulte-o antes de propor trabalho.
- Ao concluir um item, marque-o com `[x]` (e mova para "Concluído" quando fizer sentido).
- **Antes da entrega:** remover `com.coplaydev.unity-mcp` do `Packages/manifest.json`. Já foi verificado que o projeto compila sem ele.

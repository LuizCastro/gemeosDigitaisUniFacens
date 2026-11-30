---
name: unity-mcp
description: Como operar o Editor do Unity deste projeto (Gêmeo Digital FACENS) pelo MCP for Unity com segurança — ler a cena, executar código no Editor, entrar/sair do Play, tirar screenshots de verificação, ampliar a maquete temporariamente e salvar sem estragar o estado. Use sempre que for usar ferramentas mcp__UnityMCP__* (execute_code, manage_scene, manage_editor, manage_camera, read_console, refresh_unity) ou precisar mudar/inspecionar a cena MR_Maquete, mesmo para algo pequeno.
---

# Operar o Unity via MCP

O servidor `UnityMCP` fica em `http://127.0.0.1:8090/mcp` (ver `.mcp.json`). Se as ferramentas `mcp__UnityMCP__*` não aparecerem:
- peça ao usuário: **Window → MCP for Unity → Start Server**;
- depois peça para recarregar o VS Code (*Developer: Reload Window*);
- detalhes na seção 8 do README.

## Antes de alterar qualquer coisa
1. **Confira se o Editor está em Play.** Use `execute_code` retornando `EditorApplication.isPlaying`, ou o recurso `mcpforunity://editor/state`.
   - O usuário costuma deixar o Play ligado.
   - No Play, `MarkSceneDirty`/`SaveOpenScenes` falham, e tudo o que for alterado se perde ao sair.
   - Se estiver em Play e a tarefa exigir salvar, peça para o usuário parar, ou pare você mesmo (`manage_editor stop`) se ele já tiver autorizado.
2. **Confira se está pronto:** `mcpforunity://editor/state` → `data.advice.ready_for_tools`. Depois de criar ou editar scripts, use `refresh_unity` com `compile: request` e confira `read_console` (erros).

## Executar código no Editor (`execute_code`)
- O compilador padrão é **CodeDom (C# 7)**. Não use `default` literal, `is not`, ranges e outros recursos novos. Use `new RaycastHit()` em vez de `default`.
- `UnityEngine.Object` é ambíguo com `object`: escreva `UnityEngine.Object.DestroyImmediate`.
- `AssetDatabase.DeleteAsset` é **bloqueado** pela trava de segurança. Para apagar assets, apague pelo sistema de arquivos (o arquivo e o `.meta`) e rode `refresh_unity`.
- Para lógica reutilizável, prefira criar um **script de Editor** (`Assets/Editor/`, com `[MenuItem("Gemeo Digital/...")]`) em vez de código solto. Ele fica versionado e o usuário pode rodar de novo.
- Rode geradores e mudanças estruturais **fora do Play**.

## Verificar com screenshots
- Use `manage_camera` com `action: screenshot`, `view_position`/`view_target` (coordenadas de mundo) e `include_image: true`.
- A câmera da foto corta objetos muito próximos. Para ver detalhes, **amplie a maquete temporariamente**: `Maquete.localScale = 1.513129` (10×). Com isso as coordenadas de mundo mudam: recalcule a partir de `transform.position`.
- Para fotos de dia, use `DayNightController.SetManualHour(10..14)`.
- Use `capture_source: scene_view` para ver o que o usuário vê na aba Scene.
- Rótulos com `FaceCamera` viram para a câmera da aba Scene. Para a foto, desligue o componente e oriente os rótulos para o ponto da câmera, depois **religue**.

## Testar comportamento no Play
- Entre com `manage_editor play`. A primeira chamada logo depois pode voltar vazia; repita.
- Para acelerar o tempo: `dn.manualHour = X; dn.hoursPerSecond = 0.02f; dn.enabled = false; dn.enabled = true; dn.mode = Acelerado`.
- **Run In Background** já está ligado, então o tempo corre mesmo sem foco na janela.
- Para testar regras raras, force a condição. Exemplo: `TrafficController.PedestrianNear = (p, r) => ...` para simular um pedestre na faixa. Depois restaure o delegate original (`CampusLife.PedestrianNear`).
- Campos privados podem ser lidos por reflexão para medir, como `_vel`, `_dist` e `_agents`.
- Saia com `manage_editor stop`: as mudanças feitas no Play são descartadas.

## Salvar (fora do Play)
Antes de `SaveOpenScenes`, **restaure o estado padrão**:
- escala da `Maquete` = **0.1513129**;
- `DayNightController.mode = HoraReal`;
- `FaceCamera` habilitados;
- objetos temporários de depuração (com `HideFlags.DontSave`, como `_PathDebug`, `_RingDebug`, `_Preview` e `_PosteLabels`) removidos.

Depois: `EditorUtility.SetDirty` nos componentes alterados, `EditorSceneManager.MarkSceneDirty(...)`, `SaveOpenScenes()` e `AssetDatabase.SaveAssets()`.

## Unity por linha de comando
- `Unity.exe -batchmode` só funciona **fora do sandbox** (`dangerouslyDisableSandbox`), porque dentro dele a licença do Hub não é encontrada.
- **Nunca** rode no mesmo projeto com o Editor aberto. Use para validar uma **cópia** (ver skill `preparar-entrega`).

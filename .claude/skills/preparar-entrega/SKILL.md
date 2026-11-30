---
name: preparar-entrega
description: Gera os arquivos da entrega da Fase 1 do Gêmeo Digital FACENS — .zip somente com Assets, Packages e ProjectSettings (sem o pacote do MCP), validação de que a cópia compila num Unity limpo, e a descrição das tecnologias em PDF. Use quando o usuário falar em entregar, enviar no SharePoint, zipar/compactar o projeto, gerar o PDF da descrição, ou "preparar os arquivos finais".
---

# Preparar a entrega (Fase 1)

Entregáveis: **projeto** (só `Assets`, `Packages` e `ProjectSettings`), **vídeo curto** e **descrição das tecnologias**. O prazo e o checklist estão no `TODO.md`.
O vídeo é feito pelo usuário. Esta skill cuida do zip e do PDF.

Siga o ciclo do `AGENTS.md`: apresente o plano (o que será gerado e onde) e espere o aceite.

## 1. Pré-checagens
- Cena salva, fora do Play, estado padrão restaurado (ver `unity-mcp`).
- `git status` limpo, ou pergunte se as mudanças pendentes entram na entrega.
- Confirme com o usuário **onde salvar** os arquivos. Sugestão: uma pasta fora do repositório, como `C:\Projetos\Entrega_Fase1\`.

## 2. Cópia de entrega sem o MCP
Não remova o MCP do projeto de trabalho sem pedir: ele é usado no desenvolvimento. Trabalhe numa **cópia**:
1. Copie `Assets`, `Packages` e `ProjectSettings` para `<destino>/GemeoDigital_FACENS/`.
2. Na cópia, remova `com.coplaydev.unity-mcp` de `Packages/manifest.json` **e** de `Packages/packages-lock.json`. Edite com Python/JSON, não com sed.
3. **Valide** abrindo a cópia num Unity limpo, **fora do sandbox** e com outro caminho de projeto:
   ```bash
   "/c/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe" -batchmode -nographics -quit \
     -projectPath "<destino>/GemeoDigital_FACENS" -logFile "<scratchpad>/entrega.log"
   grep -E "error CS|Compilation failed|An error occurred while resolving packages" "<scratchpad>/entrega.log"
   ```
   O resultado esperado é **0 erros**. Isso já foi validado antes.
4. Apague da cópia as pastas que o Unity criou ao abrir (`Library`, `Logs`, `Temp`, `UserSettings`): elas não vão na entrega.

## 3. Zip
- Zipe só as 3 pastas, por exemplo `GemeoDigital_FACENS_Fase1.zip`. Use Python `zipfile` ou `Compress-Archive` no PowerShell.
- O tamanho esperado é de cerca de 110 MB sem compressão.
- Informe o caminho completo do arquivo gerado.

## 4. PDF da descrição
- A fonte é `Docs/Descricao_Tecnologias.md`.
- Gere o PDF com a skill de PDF disponível, ou converta de Markdown para HTML e depois para PDF.
- Mantenha tabelas e títulos.
- Salve ao lado do zip.

## 5. Registrar
- Marque os itens no `TODO.md` (seção 1).
- Lembre o usuário do que ainda depende dele: o **vídeo**, o **envio no SharePoint** e a confirmação sobre o "Relatório da Fase 1".
- Se o usuário quiser entregar o próprio projeto de trabalho (sem cópia), faça só o passo 2.2 no projeto, com o aceite dele, e avise que o MCP vai parar de funcionar até a linha voltar.

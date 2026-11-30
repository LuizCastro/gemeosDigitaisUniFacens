# TODO – Gêmeo Digital FACENS

Marque `[x]` ao concluir. Esta é a lista única de pendências do projeto: o README e o AGENTS.md apontam para cá.

## 1. Entrega da Fase 1 (prazo: 15/12/2026, via SharePoint)
- [ ] Gravar o **vídeo** seguindo o [roteiro](Docs/Roteiro_Video.md), pedindo antes ao professor para liberar o feed da câmera
- [ ] **Testar no Meta Quest:**
  - [ ] passthrough funcionando via Link (*Pass-through over Meta Horizon Link* ativado)
  - [ ] pegar, girar e escalar a maquete com controles e com as mãos
  - [ ] selecionar o pin e abrir o feed
  - [ ] desempenho com toda a simulação rodando; se travar, reduzir árvores, pessoas ou carros nos geradores
- [ ] Remover `com.coplaydev.unity-mcp` do `Packages/manifest.json`
- [ ] Compactar **só** as pastas `Assets`, `Packages` e `ProjectSettings` (.zip)
- [ ] Converter a [descrição das tecnologias](Docs/Descricao_Tecnologias.md) para **PDF**
- [ ] Confirmar com o professor se o **"Relatório da Fase 1"** (citado na primeira orientação) ainda é exigido
- [ ] Enviar tudo no SharePoint

## 2. Ajustes a confirmar
- [ ] **Norte da maquete:** conferir se as sombras batem com o campus real; se não baterem, ajustar *North Offset* no objeto `DayNight`
- [ ] **Horários reais** das aulas e intervalos, para ajustar *Periods* no `CampusLife`
- [ ] **Uso de cada prédio:** hoje a cantina está no G e a biblioteca no H, e os demais são salas; confirmar laboratórios e cursos
- [ ] **Texturas originais** da maquete (pasta `tex/` de quem fez o modelo), se um dia estiverem disponíveis
- [ ] **Licença / repositório:** os modelos Renderpeople e dois FBX antigos estão no histórico; avaliar deixar o repositório privado

## 3. Melhorias opcionais
- [ ] **Pins de informação nos prédios:** rótulo clicável com nome, ocupação simulada e aula/intervalo
- [ ] Carros das **vagas vivas** interagindo com o trânsito do anel e parando nas faixas
- [ ] **Controle de horário dentro do óculos**, útil para o vídeo
- [ ] **Animação de caminhada** das pessoas, que hoje deslizam
- [ ] Ciprestes e palmeiras das fotos (avenida da frente e estacionamento coberto)
- [ ] Pin da câmera posicionado por coordenadas GPS reais

## 4. Próximas fases (ideias)
- [ ] Mais câmeras e sensores sobre a mesma base (o `CameraPin` aceita outras URLs)
- [ ] Dados em tempo real (ocupação, energia, clima) no painel dos prédios
- [ ] Build Android para rodar direto no Quest, sem PC (instalar o módulo *Android Build Support*)

## 5. Concluído
- [x] Projeto Unity 6 + URP + OpenXR/Meta (passthrough) + XR Interaction Toolkit
- [x] Maquete em MR com mover, girar e escalar (duas mãos)
- [x] Removidos o modo mouse e o XR Interaction Simulator (conflitavam com o Quest)
- [x] Rotação da maquete só no eixo Y (`YawOnlyGrabTransformer`)
- [x] Hand tracking: XR Hands 1.10, mãos do *Hands Interaction Demo* no rig, recursos OpenXR de mão (PC/Link). Falta testar no Quest
- [ ] Carros tocando o chão: trânsito e vagas vivas com rodas afundadas ou flutuando (altura 0 no anel do `TrafficGenerator`)
- [x] Pin com ícone de câmera no **poste 6**, acompanhando a maquete
- [x] Painel com o **feed MJPEG** da câmera (script do professor, adaptado)
- [x] Visual reconstruído: materiais pelas fotos, shaders de fachada e terreno, texturas CC0
- [x] Árvores, carros CC0, pessoas escaneadas, coberturas, faixas, campo de futebol, letras flutuantes dos prédios
- [x] Iluminação por horário (sol real para Sorocaba, noite com janelas, postes e faróis)
- [x] Rotina do campus (aulas, intervalos, professores), trânsito com parada na faixa, carros chegando e saindo, futebol 11 × 11
- [x] Documentação: README, AGENTS.md/CLAUDE.md, descrição das tecnologias, roteiro do vídeo
- [x] Verificado: as 3 pastas compilam sem erros sem o pacote do MCP

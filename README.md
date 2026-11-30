# Gêmeo Digital FACENS – Fase 1 (Realidade Mista)

Maquete virtual do campus da **FACENS** em **Realidade Mista** (Meta Quest, passthrough). A maquete pode ser **movida, girada e escalada**. Um **pin** marca uma câmera de segurança real do campus e, ao ser selecionado, abre um **painel com o feed ao vivo** da câmera.

Além dos requisitos da fase, a maquete segue o **horário real** (sol, noite, janelas e postes acesos) e simula a **rotina do campus**: pessoas indo às aulas, intervalos, trânsito em sentido único, carros chegando e saindo e uma partida de futebol.

> Entrega da Fase 1: projeto (pastas `Assets`, `Packages` e `ProjectSettings`), vídeo curto e descrição das tecnologias.
> Documentos: [Descrição das tecnologias](Docs/Descricao_Tecnologias.md) · [Roteiro do vídeo](Docs/Roteiro_Video.md)

---

## Sumário
1. [Requisitos](#1-requisitos)
2. [Como abrir e executar](#2-como-abrir-e-executar)
3. [Controles](#3-controles)
4. [O que foi feito](#4-o-que-foi-feito)
5. [Estrutura do projeto](#5-estrutura-do-projeto)
6. [Geradores (menu Gemeo Digital)](#6-geradores-menu-gemeo-digital)
7. [Configurações úteis](#7-configurações-úteis)
8. [Desenvolvimento com o Claude Code via MCP](#8-desenvolvimento-com-o-claude-code-via-mcp)
9. [Recursos de terceiros e licenças](#9-recursos-de-terceiros-e-licenças)
10. [Limitações conhecidas e próximos passos](#10-limitações-conhecidas-e-próximos-passos)

---

## 1. Requisitos
| Item | Versão |
|---|---|
| Unity | **6000.3.29f1** (Unity 6.3 LTS) |
| Render pipeline | URP 17.3.0 |
| XR | OpenXR 1.19.0 · Unity OpenXR: Meta 2.7.0 · AR Foundation 6.7.1 · XR Interaction Toolkit 3.7.0 · Input System 1.20.1 |
| Óculos | Meta Quest 2/3/3S/Pro (pelo PC via **Meta Horizon Link** ou build Android) |
| Opcional | Módulo **Android Build Support** no Unity Hub, para gerar o app direto no Quest |

## 2. Como abrir e executar
1. Clone o repositório e abra a pasta no **Unity Hub** (*Add → Add project from disk*).
2. Abra a cena **`Assets/Scenes/MR_Maquete.unity`**.
3. Escolha como testar:
   - **Com o Quest (Link):**
     1. Instale o app **Meta Horizon Link** no PC e conecte o óculos.
     2. Em *Settings → Developer*, ative **Developer runtime features** e **Pass-through over Meta Horizon Link**.
     3. Para usar as mãos, ative o **hand tracking** no Quest (*Settings → Movement tracking → Hand and body tracking*).
     4. Dê **Play** no Unity. A maquete aparece sobre o ambiente real.
   - **Sem óculos:** o **Play** só mostra a cena (fundo sólido, câmera enquadrando a maquete, sem interação). A manipulação e o feed são testados no Quest.
4. O feed da câmera vem de `http://174.129.246.105:5000/video_feed`, um servidor do professor. A transmissão só é liberada nas demonstrações. Fora delas aparece a tela *"Transmissão bloqueada pelo administrador"*.

## 3. Controles
**No Quest (controles ou mãos):**
| Ação | Como |
|---|---|
| Mover / girar | Apontar para o **chão** da maquete e segurar (grip ou pinça). O giro é só em torno do eixo vertical: a maquete nunca inclina |
| Escalar | Segurar com as **duas mãos** e afastar/aproximar |
| Abrir o feed | Apontar para o **pin** (câmera com losango vermelho) e selecionar (gatilho ou pinça), ou tocar nele com o dedo |
| Fechar o feed | Selecionar o pin de novo ou o **X** do painel |

> Não há modo mouse nem XR Interaction Simulator. Os dois foram removidos porque disputavam a entrada com o Quest (câmera desalinhada e falha ao manipular ou abrir o feed). A interação é só pelo XR Interaction Toolkit.

## 4. O que foi feito
### Requisitos da Fase 1
- **Maquete em MR:** passthrough do Meta via AR Foundation (câmera com fundo transparente), origem do rastreamento no chão e maquete em tamanho de mesa (~80 cm).
- **Manipulação:** `XRGrabInteractable` com transformador de duas mãos (escala de 0,1× a 5×) e `YawOnlyGrabTransformer` (rotação só no eixo Y).
- **Mãos:** XR Hands 1.10 + mãos do exemplo *Hands Interaction Demo* do XRI no rig (pinça, toque e malha da mão do Quest). A caixa de "pegar" cobre só a base do terreno, para não atrapalhar a seleção do pin.
- **Pin da câmera:** ícone de câmera de segurança no **poste real** (junto à faixa de pedestres do anel viário), filho da maquete, por isso acompanha mover, girar e escalar.
- **Feed:** stream **MJPEG** (script do professor, adaptado) num `RawImage` em painel World Space. Só baixa vídeo com o painel aberto.

### Visual (reconstruído, pois as texturas originais do FBX não estavam disponíveis)
- Materiais refeitos com base em **fotos aéreas** do campus (`Docs/referencias/`).
- Shader **`Facens/Fachada`**: paredes de concreto, faixas de janela por andar, telhado em chapa ondulada e reflexo do céu nos vidros. À noite, parte das janelas acende.
- Shader **`Facens/TerrenoPlanar`**: texturas reais (asfalto, grama, bloquete) projetadas de cima, com redução da repetição visível.
- Faixas de pedestre vermelhas com listras brancas, campo de futebol com marcações oficiais, vidros esverdeados no prédio Profª Heloísa Wey Beldi.
- Árvores (copas irregulares e árvores altas/estreitas), carros low-poly CC0, pessoas escaneadas (Renderpeople) e coberturas do estacionamento com carros embaixo.

### Horário e iluminação
- **`DayNightController`:** posição do sol para Sorocaba (−23,47°, −47,43°) pela data e hora (algoritmo NOAA), luz ambiente em gradiente e "lua" à noite.
- À noite: **janelas**, **postes** e **faróis/lanternas** dos carros circulando, com facho de luz na pista.
- Modos: **HoraReal**, **Manual** e **Acelerado**.

### Simulação do campus
- **Rotina (`CampusLife`):** grade horária com chegada, aula (pessoa dentro do prédio, oculta), intervalo (cantina, parque, banheiro) e saída.
  - Manhã 7h40–12h10 (intervalo 9h50–10h10).
  - Tarde 13h30–17h30 (intervalo 15h20–15h40).
  - Noite 19h–22h40 (intervalo 20h40–21h).
  - **Professores** circulam entre prédios e às vezes param para conversar com alunos.
- **Rede de caminhos:** cerca de 3.500 pontos sobre calçadas, parque, estacionamentos e **faixas de pedestre**, com A*.
- **Trânsito (`TrafficController`):** 10 carros no anel em **sentido único** (entra pela portaria e vira à direita), a 20 km/h. Mantêm distância do carro da frente e **param antes da faixa** quando há pedestre.
- **Chegada e saída de carro (`ParkingLife`):** 12 vagas vivas. O carro entra pela portaria, estaciona e o motorista vai à aula. Na saída, a pessoa volta, o carro sai de ré e vai embora.
- **Futebol (`FootballMatch`):** 11 × 11 em 4-4-2, com passes, roubadas, chutes a gol e bola rolando.

### Desempenho (Quest)
Cerca de 550 mil triângulos no total, texturas de 1K, sem pós-processamento e sem luzes dinâmicas extras (faróis e janelas são emissivos). Pessoas escaneadas usam **Mesh LOD** (Unity 6). **Ainda não foi testado no Quest.**

## 5. Estrutura do projeto
```
Assets/
├─ Scenes/MR_Maquete.unity        # cena principal
├─ Scripts/
│  ├─ Feed/                       # MjpegStream, CameraPin, CameraFeedPanel
│  └─ MR/                         # DayNightController, CampusLife, TrafficController,
│                                 # ParkingLife, FootballMatch, PathFollower,
│                                 # EditorSimulatorFallback, FacadeSetup
├─ Editor/                        # geradores (menu "Gemeo Digital")
├─ Shaders/                       # Fachada.shader, TerrenoPlanar.shader
├─ Models/Maquete/                # FBX do campus, materiais, texturas e malhas geradas
├─ ThirdParty/                    # Renderpeople (pessoas) e Rgsdev_Vehicles (carros)
├─ Settings/                      # URP (MR_URP, MR_Renderer)
└─ Samples/                       # amostras do XR Interaction Toolkit
Docs/                             # template do plano, descrição, roteiro, fotos de referência
.mcp.json                         # registro do servidor MCP do Unity no Claude Code
```

## 6. Geradores (menu Gemeo Digital)
Os elementos da maquete são gerados por scripts de Editor e podem ser refeitos pelo menu **Gemeo Digital → Maquete**. Ordem recomendada ao regenerar tudo:
1. **Gerar árvores**
2. **Gerar coberturas do estacionamento**
3. **Preparar pessoas Renderpeople**, depois **Gerar pessoas**
4. **Gerar trânsito**
5. **Gerar carros** (também cria as vagas vivas)
6. **Gerar partida de futebol**
7. **Gerar rotina do campus** (rede de caminhos, portas dos prédios e faixas do trânsito)
8. **Ícone de câmera no pin**

Também há **Gemeo Digital → Setup → Instalar pacotes XR**, que instala os pacotes base.

> Os geradores alteram a cena. Rode-os **fora do Play** e salve a cena depois.

## 7. Configurações úteis
| Onde | Campo | Efeito |
|---|---|---|
| `DayNight` (objeto) | *Mode* | HoraReal / Manual / Acelerado |
| `DayNight` | *Hours Per Second* | Velocidade do modo acelerado (0,1 = dia em 4 min) |
| `DayNight` | *North Offset* | Ajusta o norte da maquete para as sombras baterem com o real |
| `Pessoas` → `CampusLife` | *Periods* | Horários das aulas e intervalos |
| `Transito` → `TrafficController` | *Speed* | Velocidade dos carros |
| `CameraPin_01` → `CameraPin` | *Stream Url* / *Camera Name* | URL do feed e título do painel |
| Player Settings | *Run In Background* | Ligado: a simulação continua sem foco na janela |

## 8. Desenvolvimento com o Claude Code via MCP
O projeto foi desenvolvido com o **Claude Code** (assistente de programação da Anthropic, extensão do VS Code) controlando o Editor do Unity pelo **MCP for Unity** ([CoplayDev/unity-mcp](https://github.com/CoplayDev/unity-mcp)). Com isso, o Claude cria objetos, roda código no Editor, lê o Console, tira screenshots e entra/sai do Play. Isso só serve para desenvolvimento e **não faz parte do aplicativo**.

### 8.1 Pré-requisitos
- **Unity 6000.3** com o projeto aberto.
- **VS Code** com a extensão **Claude Code**.
- **git** no PATH (o Package Manager baixa o pacote pelo GitHub).
- **Python 3.10+** e **uv** (o servidor MCP roda em Python via `uvx`).

### 8.2 Instalar o `uv`
No PowerShell:
```powershell
winget install --id=astral-sh.uv -e
```
Depois **feche e reabra** o Unity Hub, o Unity e o VS Code, para que o PATH seja atualizado.

> **Antivírus / rede corporativa:** se aparecer `CERTIFICATE_VERIFY_FAILED` ou a conexão com `pypi.org` / `files.pythonhosted.org` for bloqueada, libere essas URLs no antivírus. Aqui o problema era o antivírus bloqueando a URL do Python.

### 8.3 Pacote do MCP no Unity
O pacote já está no `Packages/manifest.json`:
```json
"com.coplaydev.unity-mcp": "https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main"
```
Num projeto novo, adicione pelo *Window → Package Manager → + → Add package from git URL* com a URL acima.

### 8.4 Iniciar o servidor
1. No Unity: **Window → MCP for Unity → Toggle MCP Window** (`Ctrl+Shift+M`).
2. **Transport:** `HTTP Local` · **HTTP URL:** `http://127.0.0.1:8090`. A 8080, padrão do pacote, pode estar ocupada por outro serviço (no PC do laboratório, um Jenkins).
3. Clique em **Start Server**. Na primeira vez ele baixa o servidor Python; espere a sessão ficar ativa.
4. Se pedir o caminho do `uvx`, use o executável instalado pelo winget, por exemplo:
   `C:\Users\<usuário>\AppData\Local\Microsoft\WinGet\Packages\astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe\uvx.exe`

### 8.5 Conectar o Claude Code
O registro já está no arquivo **`.mcp.json`** na raiz do projeto:
```json
{
  "mcpServers": {
    "UnityMCP": { "type": "http", "url": "http://127.0.0.1:8090/mcp" }
  }
}
```
1. Abra a pasta do projeto no VS Code.
2. Com o servidor rodando no Unity, recarregue a janela: `Ctrl+Shift+P` → **Developer: Reload Window**.
3. Quando o Claude Code perguntar, **aceite** o servidor `UnityMCP` do projeto.
4. Teste pedindo ao Claude para "listar os objetos da cena". Ele deve responder com a hierarquia da `MR_Maquete`.

> O botão **Configure** da janela do MCP (seção *Client Configuration*) não é necessário: ele depende do comando `claude` no PATH, e o `.mcp.json` já faz o registro.

### 8.6 Dicas e problemas comuns
| Situação | Solução |
|---|---|
| "Projeto já está aberto" ao abrir pelo Hub | Outro Unity (por exemplo, em modo batch) está usando o projeto; feche-o e tente de novo |
| Claude não consegue salvar a cena | O Editor está em **Play**; saia do Play (cena não salva durante o Play) |
| Servidor não sobe | Confira `uv --version` no terminal e se a porta **8090** está livre. Se estiver ocupada, troque a porta na janela do MCP **e** no `.mcp.json` |
| Ferramentas do Unity não aparecem no Claude | Servidor parado ou VS Code não recarregado depois de iniciar o servidor |
| Unity em linha de comando falha com licença | Rodar fora do sandbox do Claude Code; a licença do Hub não é visível dentro do sandbox |

### 8.7 Antes de entregar
Para o professor abrir o projeto sem precisar de git/internet para o pacote de desenvolvimento, **remova a linha `com.coplaydev.unity-mcp`** do `Packages/manifest.json`. Já foi verificado que as 3 pastas compilam sem erros sem esse pacote.

## 9. Recursos de terceiros e licenças
| Recurso | Origem | Licença |
|---|---|---|
| Modelo 3D do campus (`Predios_Mesh.fbx`) | Fornecido pela instituição | Uso acadêmico |
| Texturas (asfalto, grama, bloquete, concreto, chapa) | [ambientCG](https://ambientcg.com) | CC0 |
| Veículos | *Free Low Poly Vehicles Pack*, Rgsdev | CC0 (`Assets/ThirdParty/Rgsdev_Vehicles/License.txt`) |
| Pessoas escaneadas | [Renderpeople](https://renderpeople.com) (modelos gratuitos) | Licença Renderpeople: uso no projeto, **sem redistribuição dos modelos** |
| Script do stream MJPEG | Professor da disciplina | Uso acadêmico |
| Fotos de referência | Fotos aéreas do campus | Uso acadêmico |

## 10. Limitações conhecidas e próximos passos
> A lista de pendências, com checklist, está no **[TODO.md](TODO.md)**.

- **Ainda não testado no Quest:** passthrough e desempenho com toda a simulação rodando.
- Pessoas e jogadores **deslizam** (sem animação de caminhada).
- Carros das vagas vivas **não interagem** com os carros do anel nem param nas faixas.
- O pin está num poste escolhido pela equipe; as coordenadas reais (GPS) ainda não são usadas.
- Próximas fases: mais câmeras/sensores sobre a mesma base (`CameraPin` aceita outras URLs), dados em tempo real e interações adicionais.

---
name: regenerar-maquete
description: Ordem e verificação para regenerar os elementos procedurais da maquete do Gêmeo Digital FACENS (árvores, coberturas, pessoas Renderpeople, trânsito, carros e vagas vivas, futebol, rotina do campus/rede de caminhos, ícone do pin, letras dos prédios). Use sempre que o usuário pedir para mudar quantidade, tamanho, cor, posição ou comportamento desses elementos, ou quando um gerador em Assets/Editor for alterado — pois vários dependem uns dos outros.
---

# Regenerar a maquete

Os elementos da maquete são **gerados por scripts de Editor**, em `Assets/Editor/`, menu **Gemeo Digital → Maquete**. Para mudar algo, edite o **gerador** (parâmetros no topo da classe) e rode de novo. Não edite as malhas geradas à mão: a próxima regeneração apaga a edição.

## Dependências (rode nesta ordem)
| # | Menu / método | Gera | Depende de |
|---|---|---|---|
| 1 | Gerar árvores (`TreeGenerator.Generate`) | `Modelo_Campus/Arvores` | gramados do FBX |
| 2 | Gerar coberturas (`CanopyGenerator.Generate`) | `Coberturas`, oculta os blocos antigos | — |
| 3 | Preparar pessoas Renderpeople (`RenderpeopleBaker.BakeAll`) | malhas em pose + LOD | FBX em `ThirdParty/Renderpeople` |
| 4 | Gerar pessoas (`PeopleGenerator.Generate`) | `Pessoas` (pessoas escaneadas) | 3 |
| 5 | Gerar trânsito (`TrafficGenerator.Generate`) | `Transito` + `TrafficController` | anel viário |
| 6 | Gerar carros (`CarGenerator.Generate`) | `Carros` fixos + `Estacionamento_Vivo` | 2 (vagas sob as coberturas), 5 (anel) |
| 7 | Gerar partida de futebol (`FootballGenerator.Generate`) | `Campo_de_Futebol/Partida` | — |
| 8 | Gerar rotina do campus (`CampusNavBuilder.Build`) | `CampusLife` (rede de caminhos), faixas do trânsito, pontos das vagas vivas | **4, 5 e 6** |
| 9 | Ícone de câmera no pin (`PinIconBuilder.Build`) | visual do pin; ajusta a caixa de pegar | — |
| 10 | Letras dos prédios (`BuildingLetters.Build`) | `Letras_Predios` (rótulos flutuantes) | — |

Regras práticas:
- **Pessoas (4) apagam os trajetos e a rotina.** Depois de 4, sempre rode **8**.
- **Trânsito (5) ou carros (6) mudaram?** Rode **8**: ele liga as faixas e as vagas à rede de pedestres.
- `WalkerPathGenerator` é antigo (vai-e-vem simples). A rotina (8) o substitui e remove os `PathFollower` das pessoas.

## Como executar
- Siga a skill `unity-mcp`: **fora do Play**, depois `SaveOpenScenes`.
- Execute pelo `execute_code` chamando os métodos estáticos na ordem acima, ou peça ao usuário para usar o menu.
- Confira as mensagens no console. Cada gerador registra contagens, como `[CarGenerator] ... carros fixos + 12 vagas vivas` e `[CampusNavBuilder] N pontos, ... 8 faixas`.

## Verificar
- **Console sem erros** e contagens coerentes com antes: cerca de 1.000 árvores, cerca de 140 pessoas, 10 carros no anel, 8 faixas, 12 vagas vivas, 22 jogadores.
- **Desempenho:** some os triângulos (`GetIndexCount`) dos `MeshRenderer` da `Maquete`. Referência atual: cerca de 550 mil. Mais que isso pesa no Quest.
- **Screenshots:** de cima para a distribuição e de perto (maquete ampliada) para a escala. Lembre: 1 m ≈ 0,0129 unidade; carro ≈ 0,056; pessoa ≈ 0,022.
- **Play:** se mexeu em trânsito, carros ou rotina, faça um teste rápido no Play (ver `unity-mcp`).

## Parâmetros úteis
- `TreeGenerator`: `Spacing`, `NoiseThreshold`, `TallTreeShare`.
- `CarGenerator`: `Occupancy`, `AngledTilt` (45°), `CarLength`/`CarWidth`, `DynamicCount`.
- `PeopleGenerator`: `Pedestrians`, `RealPeopleCount`.
- `TrafficGenerator`: `CarCount`, `SpeedKmh`.
- `BuildingLetters`: `LabelSize`, `FloatHeight`.
- `CanopyGenerator`: `EaveHeight`, `ApexHeight`.

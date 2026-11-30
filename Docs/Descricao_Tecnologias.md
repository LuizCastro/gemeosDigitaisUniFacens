# Gêmeo Digital FACENS – Fase 1
## Descrição das tecnologias e ferramentas utilizadas

### 1. Objetivo
Experiência em **Realidade Mista (MR)** com a maquete virtual do campus da FACENS sobre o espaço físico do usuário. A maquete pode ser **movida, girada e escalada**. Um **pin** marca a câmera de segurança real do campus (poste junto à faixa de pedestres do anel viário). Ao selecionar o pin, abre um **painel com o feed ao vivo** da câmera. Essa é a primeira ligação entre o mundo físico e o virtual.

### 2. Plataforma e motor
| Item | Versão / detalhe |
|---|---|
| Motor | **Unity 6.3 LTS** (6000.3.29f1) |
| Renderização | **Universal Render Pipeline (URP)** 17.3.0, configurado para Meta Quest (sem HDR e sem pós-processamento, fundo transparente para o passthrough) |
| Dispositivo-alvo | **Meta Quest** (passthrough), pelo PC via Meta Horizon Link ou em build Android |
| Linguagem | C# |

### 3. Pacotes de XR
| Pacote | Versão | Uso |
|---|---|---|
| OpenXR Plugin | 1.19.0 | Padrão aberto de XR |
| Unity OpenXR: Meta | 2.7.0 | Passthrough (câmera do Quest) e sessão MR |
| AR Foundation | 6.7.1 | Sessão e câmera de realidade mista |
| XR Interaction Toolkit | 3.7.0 | Pegar a maquete (mover/girar e escalar com as duas mãos), raio para selecionar o pin, UI em XR |
| Input System | 1.20.1 | Entrada dos controles e das mãos |
| XR Hands | 1.10.0 | Rastreamento das mãos (pinça e toque) e malha da mão do Quest |

### 4. Funcionalidades e como foram feitas
- **Maquete:** modelo FBX do campus fornecido pela instituição. As texturas originais não estavam disponíveis, então os materiais foram refeitos com base em fotos aéreas do campus.
- **Manipulação:** `XRGrabInteractable` com transformador de duas mãos (escala de 0,1× a 5×), pelos controles ou pelas mãos (hand tracking com XR Hands). A rotação é limitada ao eixo vertical por um transformador próprio, para a maquete nunca inclinar.
- **Pin da câmera:** ícone de câmera de segurança, filho da maquete, por isso acompanha mover, girar e escalar. A seleção é feita com `XRSimpleInteractable`.
- **Feed da câmera:** stream **MJPEG** via HTTP (`UnityWebRequest` com `DownloadHandlerScript`), baseado no script fornecido pelo professor. O vídeo é exibido em um `RawImage` num painel em World Space e só é baixado com o painel aberto.
- **Iluminação por horário:** posição do sol calculada para Sorocaba (algoritmo simplificado da NOAA) pela data e hora. À noite as janelas, os postes e os faróis dos carros acendem. Há modos hora real, manual e acelerado.
- **Visual:** shaders próprios em HLSL para URP: fachadas procedurais (janelas por andar, reflexo do céu) e terreno com textura projetada. Árvores, carros, pessoas e coberturas são gerados por scripts de Editor.
- **Simulação do campus:** rotina por grade horária (chegada, aulas, intervalos, cantina, saída), rede de caminhos com A*, trânsito em sentido único que para nas faixas com pedestre, carros que chegam e saem das vagas, e uma partida de futebol 11 × 11.

### 5. Recursos de terceiros e licenças
| Recurso | Origem | Licença |
|---|---|---|
| Texturas de asfalto, grama, bloquete, concreto e chapa | ambientCG | CC0 (domínio público) |
| Veículos low-poly | *Free Low Poly Vehicles Pack*, Rgsdev | CC0 (domínio público) |
| Pessoas escaneadas | Renderpeople (modelos gratuitos) | Licença Renderpeople (uso no projeto; sem redistribuição) |
| Feed da câmera | Servidor MJPEG disponibilizado pelo professor | Uso acadêmico |
| Fotos de referência | Fotos aéreas do campus | Uso acadêmico |

### 6. Ferramentas de desenvolvimento
- **Unity Editor e Unity Hub**
- **Visual Studio Code**
- **Git e GitHub** para versionamento
- **Claude Code (Anthropic)** como assistente de programação, conectado ao Editor pelo **MCP for Unity** (CoplayDev). Usado só no desenvolvimento; não faz parte do aplicativo.

### 7. Como executar
1. Abrir o projeto no Unity 6000.3 e a cena `Assets/Scenes/MR_Maquete.unity`.
2. **No óculos:** conectar o Quest via Link, com *Passthrough over Meta Horizon Link* ativado, e dar Play.
3. Selecionar o pin (losango vermelho sobre a câmera) para abrir o feed.

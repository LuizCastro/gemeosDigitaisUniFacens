---
name: planejar-mudanca
description: Modelo e regras para planejar uma mudança no projeto Gêmeo Digital FACENS (Unity/MR) e obter o aceite do usuário ANTES de executar. Use sempre que o pedido envolver alterar a cena, regenerar elementos da maquete, criar/editar scripts ou shaders, adicionar assets/pacotes, mudar a simulação (pessoas, trânsito, horário), ou qualquer tarefa com mais de um passo — mesmo que o usuário não diga "planeje". Também use quando o usuário pedir para "analisar", "avaliar", "ver se dá" ou "propor".
---

# Planejar mudança (para aceite)

O projeto trabalha no ciclo **Planejar → Aceite → Executar → Verificar → Registrar** (ver `AGENTS.md`).
Esta skill cobre as duas primeiras etapas. Nelas **não se altera nada**: nem arquivos, nem a cena, nem o Git.
O motivo: no Unity, uma mudança mal entendida custa caro. A cena é salva, malhas são regeneradas e commits são publicados. Um plano curto e claro deixa o usuário decidir antes.

## 1. Investigar (somente leitura)
- Leia `TODO.md` e os trechos relevantes de `AGENTS.md` e `README.md`.
- Leia o código envolvido: geradores em `Assets/Editor/`, runtime em `Assets/Scripts/`.
- Se precisar ver a cena, use o MCP **só para consultar**:
  - `manage_scene get_hierarchy`;
  - `execute_code` que apenas lê e retorna valores;
  - `manage_camera screenshot`.
- Não salve a cena nem mude objetos.
- Meça antes de supor. Tamanhos, posições e materiais do modelo enganam: as texturas originais não existem, o modelo é estilizado e a escala é 1 m ≈ 0,0129 unidade.
- Se faltar informação que só o usuário tem (horário real, qual prédio, qual poste, licença de um arquivo), anote como pergunta no plano.

## 2. Montar o plano
Apresente em português, curto e direto, neste formato:

```
## Plano: <título curto>

**Objetivo:** <o que o usuário pediu, em uma frase>

**Abordagem:**
1. <passo>
2. <passo>
...

**Arquivos/objetos afetados:** <scripts, materiais, objetos da cena, pacotes>

**Impacto e riscos:** <desempenho no Quest, licenças, regenerar outros elementos, entrega das 3 pastas>

**Como vou verificar:** <console, screenshot de qual ângulo, teste no Play com qual horário>

**Fora do escopo:** <o que NÃO vou fazer agora>

**Perguntas (se houver):** <decisões que dependem do usuário>

Posso executar?
```

Boas práticas:
- Se houver alternativas reais (por exemplo, reaproveitar a geometria original ou criar uma nova), mostre-as com prós e contras e **recomende uma**.
- Seja honesto sobre limitações: "na escala da maquete isso mede 3 mm", "não há animação de caminhada no pacote gratuito".
- Diga o custo para o Quest quando adicionar geometria, texturas ou luzes.
- Plano pequeno para mudança pequena: não infle.

## 3. Aceite
- **Espere** o "pode", "ok" ou "aprovado". Silêncio ou uma pergunta não são aceite.
- Se o usuário ajustar o plano, atualize-o e peça o aceite de novo.
- Com o aceite, saia do modo planejamento e execute só o escopo aprovado, seguindo a skill `unity-mcp`.
- Se durante a execução algo mudar o escopo, **pare** e volte a esta skill.

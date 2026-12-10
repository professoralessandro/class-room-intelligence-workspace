# Hist&#243;ria de Usu&#225;rio &#8212; Tema escuro (modo noturno)
**Produto:** Class Room Intelligence
**&#201;pico:** Plataforma &#8212; Acessibilidade &amp; Prefer&#234;ncias
**ID:** `CRI-008`
**Sprint sugerido:** 1 sprint
**Prioridade:** M&#233;dia (MoSCoW: Should)
**Estimativa:** 2 pontos (tokens + servi&#231;o + bot&#227;o + ajustes de cor + E2E)
**Depende de:** design system em `styles.css` (tokens no `:root`)

---

## 1. Contexto

O visual inteiro sai de tokens CSS (`--surface`, `--canvas`, `--ink`, `--line`...) definidos no
`:root`. Mudar o tema deveria ser **trocar valores**, n&#227;o reescrever telas. Mas havia duas
armadilhas: (a) v&#225;rios componentes usavam cor **fixa** (`#fcfdff`, `#f8faff`, `#f1f5f9`,
`#e2e8f0`), que no escuro vira um ret&#226;ngulo claro; (b) quem trabalha &#224; noite quer que o sistema
**siga o aparelho** sozinho, sem clicar todo dia.

A hist&#243;ria entrega um **tema escuro** com tr&#234;s escolhas: **Claro**, **Escuro** e **Sistema**
(autom&#225;tico), persistido no navegador, sem &#8220;piscar&#8221; branco no carregamento.

---

## 2. Hist&#243;ria

> **Como** usu&#225;rio, **quero** poder **escurecer o sistema** (e, se preferir, deixar que ele **siga o
> tema do meu aparelho**), **para que** eu use a plataforma &#224; noite sem claro na tela nem
> cansa&#231;o visual.

---

## 3. Fluxo

```
                clique no botao "Claro|Escuro" do topo
                          |
                          v
                 menu:  [Claro] [Escuro] [Sistema (automatico)]
                          |
             escolha -> TemaService.preferencia
                          |
        +-----------------+------------------+
        |                                    |
  effect escreve no DOM               effect grava
  html[data-theme = light|dark]       localStorage 'cri.tema'
        |                                    |
        v                                    v
  styles.css troca os TOKENS        recarregar mantem a escolha
  (--surface, --canvas, --ink...)

  "Sistema": mediaQuery(prefers-color-scheme) change -> acompanha o SO em tempo real
```

**Sem flash:** o `index.html` tem o mesmo c&#225;lculo em script inline, que roda **antes** do Angular
montar e escreve `data-theme` no primeiro frame.

---

## 4. Regras de neg&#243;cio

| Regra | Descri&#231;&#227;o | Onde |
| --- | --- | --- |
| **RN42** | Tr&#234;s prefer&#234;ncias: `claro`, `escuro`, `sistema`. `sistema` **n&#227;o &#233; um tema** &#8212; &#233; a regra &#8220;siga o SO&#8221;, e reage a mudan&#231;a de `prefers-color-scheme` **em tempo real** (sem recarregar). | `TemaService` |
| **RN43** | A escolha persiste em `localStorage['cri.tema']`; ausente/inv&#225;lida = `sistema` (padr&#227;o). | `TemaService.lerPreferencia` |
| **RN44** | O tema **aplicado** &#233; um &#250;nico atributo: `html[data-theme='light'\\|'dark']`. Todo o visual vem dos tokens; **nenhum componente conhece o tema**. | `styles.css`, `TemaService` |
| **RN45** | **Sem flash branco**: `index.html` aplica o tema antes do boot do Angular (mesmo c&#225;lculo do servi&#231;o). | `index.html` |
| **RN46** | No escuro, os &#8220;soft&#8221; (fundo de badge/alerta) viram tons **escuros** e o **texto** do badge/alerta vira tom **claro** &#8212; trocar s&#243; o fundo deixaria texto escuro sobre escuro. | tokens `--*-soft`, `--*-ink`, `--*-line` |
| **RN47** | O violeta da marca **clareia** no escuro (`#818cf8`) para manter contraste; sombras ficam pretas e mais profundas. | `html[data-theme='dark']` |
| **RN48** | `color-scheme` acompanha o tema (controles nativos, scrollbar, `option` do select) e a `theme-color` do navegador muda para `#0e1117` no escuro. | `TemaService`, `styles.css` |
| **RN49** | Acessibilidade: o bot&#227;o tem `aria-expanded`/`aria-haspopup` e o menu usa `role=menu` + `menuitemradio` com `aria-checked`; fecha com **Esc** ou clique fora. | `ShellComponent` |

---

## 5. Arquivos

| Camada | Arquivos |
| --- | --- |
| Design system | `src/styles.css` (tokens sem&#226;nticos novos: `--input-bg`, `--soft-bg`, `--hover-bg`, `--empty-bg`, `--neutral-bg`, `--skeleton-bg*`, `--scroll-thumb*`, `--star-off`, `--danger-line`, `--ok-line`, `--brand-line`, `--*-ink`; bloco `html[data-theme='dark']`) |
| Boot | `src/index.html` (script inline anti-flash) |
| Core | `src/app/core/tema.service.ts` (prefer&#234;ncia, `prefers-color-scheme`, efeitos, persist&#234;ncia) |
| Shell | `src/app/shell/shell.component.ts` (bot&#227;o + menu no topo, estilos, Esc/clique fora) |
| Telas | `aulas`, `alunos`, `calendario`, `inicio`, `projetos` &#8212; cores fixas de **fundo** trocadas pelos tokens |
| E2E | `scripts/frontend/qa-cri008-tema.mjs` |

---

## 6. Crit&#233;rios de aceite

1. **Dado** o usu&#225;rio na tela, **ent&#227;o** o topo mostra um bot&#227;o de tema (&#237;cone + r&#243;tulo Claro/Escuro).
2. **Dado** que ele escolhe **Escuro**, **ent&#227;o** `html[data-theme=dark]`, fundo do corpo `#0e1117`,
   cards/sidebar `#161a25`, texto claro &#8212; **sem** nenhum bloco branco.
3. **Dado** que ele recarrega a p&#225;gina, **ent&#227;o** continua **escuro** (sem flash branco).
4. **Dado** a op&#231;&#227;o **Sistema** e o SO em claro, **ent&#227;o** tema claro; **quando o SO muda para escuro**,
   **ent&#227;o** o tema escuro aparece **sem recarregar**.
5. **Dado** as telas **Aulas** e **Calend&#225;rio**, **ent&#227;o** grade, eventos, listas e badges leg&#237;veis no escuro.
6. **Dado** o bot&#227;o, **ent&#227;o** o menu marca a op&#231;&#227;o ativa e fecha com Esc/clique fora.

---

## 7. Testes e evid&#234;ncia

| Verifica&#231;&#227;o | Resultado |
| --- | --- |
| `tsc --noEmit` | OK |
| `ng serve` (dev build) | compila sem erro de template |
| E2E navegador (Chromium) | **0 erros de console**, **0 requisi&#231;&#245;es falhas** |

Resultados do E2E (`qa-cri008-tema.mjs`):

| Passo | Resultado |
| --- | --- |
| Tema inicial | `light` (`body #f6f7fb`, card `#ffffff`) |
| Escolher **Escuro** | `dark` (`body #0e1117`, card/sidebar `#161a25`, texto `#e7e9f2`), `localStorage = escuro` |
| Blocos brancos no escuro (projetos/aulas/calend&#225;rio) | **`[]`** (nenhum) |
| Recarregar | continua `dark` |
| **Sistema** + SO claro / SO escuro | `light` / `dark` (mudou **sem recarregar**) |
| Voltar para **Claro** | `light` |

Screenshots: `qa-cri008-projetos-escuro.png`, `qa-cri008-aulas-escuro.png`, `qa-cri008-calendario-escuro.png`.

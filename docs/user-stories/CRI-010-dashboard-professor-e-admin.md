# Hist&#243;ria de Usu&#225;rio &#8212; Dashboard de decis&#227;o (professor e ADMIN)
**Produto:** Class Room Intelligence
**&#201;pico:** Intelig&#234;ncia de neg&#243;cio &#8212; Painel de decis&#227;o
**ID:** `CRI-010`
**Sprint sugerido:** 1 sprint
**Prioridade:** Alta (MoSCoW: Should)
**Estimativa:** 5 pontos (agrega&#231;&#245;es em SQL + endpoint + tela + testes + E2E)
**Depende de:** `CRI-003/004` (cursos) &#183; `CRI-005` (aulas/estreia) &#183; `CRI-006` (professores) &#183; `RN11` (progresso) &#183; `RN09` (auditoria)

---

## 1. Contexto

A tela **In&#237;cio** mostrava contagens feitas no **cliente** a partir de listas (`projetos.length`,
`aulas.length`) e nada sobre o que importava: quais alunos sumiram, quais aulas ningu&#233;m consumiu,
que cursos est&#227;o em risco. O ADMIN n&#227;o tinha nenhuma vis&#227;o da escola (professores, alunos,
cursos, atividade).

Esta hist&#243;ria entrega um **dashboard de decis&#227;o** com dois escopos e um princ&#237;pio: **cada n&#250;mero
responde a uma pergunta de decis&#227;o** e &#233; **calculado no servidor** (SQL), nunca contado no cliente.
M&#233;trica que n&#227;o muda uma a&#231;&#227;o n&#227;o entra no painel.

---

## 2. Hist&#243;rias

> **Como** PROFESSOR, **quero** ver em um s&#243; lugar o estado dos **meus cursos e alunos** (progresso,
> alunos sem aula conclu&#237;da, aulas sem consumo, avalia&#231;&#227;o, pr&#243;ximas aulas), **para que** eu saiba
> **o que fazer hoje** sem abrir cada turma.
>
> **Como** ADMIN, **quero** ver tamb&#233;m a **escola inteira** (professores, alunos, cursos, turmas,
> conclus&#227;o, avalia&#231;&#227;o, alunos sem curso/sem telefone, escritas do dia e ranking de aulas por
> professor), **para que** eu tome decis&#245;es sobre contas e conteúdo com n&#250;meros confi&#225;veis.

---

## 3. Fluxo

```
tela /app/dashboard
        |
        v
GET /api/dashboard  (escopo do TOKEN: RN02)
        |
        +-- DashboardService
        |     projetosVisiveis(escopo)  --> os meus cursos (dono ou co-atuante)
        |     COUNT/AVG/SUM no SQL      --> KPIs, taxas, rankings
        |     ehAdmin ? bloco Escola : null
        |
        v
DashboardDto { perfil, professor{...}, escola{...}|null }
        |
        v
TELA: Decisoes (o que fazer) -> Meus cursos (KPIs + cursos/alunos em risco
      + situacao das aulas + proximas) -> [ADMIN] Visao da escola
```

---

## 4. Regras de neg&#243;cio

| Regra | Descri&#231;&#227;o | Onde |
| --- | --- | --- |
| **RN59** | Cada n&#250;mero responde a uma pergunta de decis&#227;o; m&#233;trica sem a&#231;&#227;o n&#227;o entra. Cada decis&#227;o leva &#224; **tela onde a a&#231;&#227;o acontece** (`rota`). | `DashboardService.MontarDecisoes*`, `DashboardComponent` |
| **RN60** | **Escopo do token:** PROFESSOR v&#234; s&#243; os cursos em que &#233; dono ou co-atuante e **s&#243** os alunos dessas turmas; o bloco `escola` **nunca** chega ao professor. | `Escopo.ProjetosVisiveis`, `DashboardService` |
| **RN61** | Tudo agregado **em SQL** (COUNT/AVG/SUM); o "hoje" vem do **servidor** (UTC). Nada de contar listas no cliente. | `DashboardService` |
| **RN62** | **Taxa de conclus&#227;o &#233; por AULA passada** (quantas j&#225; tiveram ao menos uma conclus&#227;o / quantas aconteceram) &#8212; n&#227;o por linha de progresso. Aula **futura** n&#227;o conta como atraso. Sem aula passada, a tela mostra `—` e "Nenhuma aula passada ainda". | `ConclusaoDto`, `DashboardService` |
| **RN63** | **Aula sem consumo** = passada, **nenhuma** conclus&#227;o e **nenhum** coment&#225;rio. | `DashboardService` |
| **RN64** | **Aluno em risco** = tem aula dispon&#237;vel e progresso baixo/nulo. Aluno **sem aula dispon&#237;vel** n&#227;o entra (n&#227;o est&#225; em risco, est&#225; esperando conte&#250;do). O aluno &#233; identificado por **nome + e-mail** (mesmo nome em duas contas n&#227;o &#233; distingu&#237;vel pelo nome s&#243;). | `MontarAlunosEmRiscoAsync`, tela |
| **RN65** | **Aulas por professor** usa a **autoria da aula** (`AulaProfessores`) ou, sem autoria, o **dono do curso** &#8212; contar s&#243; pela propriedade do curso escondia as aulas do ADMIN e dos co-atuantes. Professores sem aula n&#227;o aparecem no ranking. | `MontarEscolaAsync` |
| **RN66** | Decis&#227;o da escola: **aluno sem curso** (ALTA), aula sem consumo (ALTA), aluno sem telefone (M&#201;DIA), concentra&#231;&#227;o de aulas em um professor (M&#201;DIA &#8212; mais que o dobro da m&#233;dia). | `MontarDecisoesEscola` |
| **RN67** | Decis&#227;o do professor: aluno sem progresso (ALTA), aula sem consumo (ALTA), curso com nota &lt; 3,5 e &#8805; 3 avalia&#231;&#245;es (M&#201;DIA), curso ativo sem aula em 7 dias (M&#201;DIA), aula hoje (BAIXA). Sem nada: "Tudo em dia". | `MontarDecisoesProfessor` |
| **RN68** | O bloco "Meus cursos" e o "Vis&#227;o da escola" s&#227;o **separados visualmente** e rotulados: os mesmos nomes de KPI medem conjuntos **diferentes** (ex.: Alunos 6 meus &#215; 8 da escola) &#8212; na mesma tela isso n&#227;o pode parecer diverg&#234;ncia. | `DashboardComponent` |
| **RN69** | Atividade recente (ADMIN): escritas do dia e &#250;ltimas 5 da trilha de auditoria (RN09). | `DashboardService` |

---

## 5. Contrato de API

| M&#233;todo | Rota | Perfil | Retorno |
| --- | --- | --- | --- |
| `GET` | `/api/dashboard` | PROFESSOR/ADMIN | `DashboardDto` |

```jsonc
{
  "perfil": "ADMIN",
  "geradoEm": "2026-12-10T...Z",
  "professor": {
    "quantidadeCursos": 5, "turmas": 5, "alunos": 6, "aulas": 8,
    "aulasHoje": 4, "aulasProximas": 7, "aulasSemEngajamento": 1, "aulasSemConclusao": 1,
    "mediaAvaliacao": 5.0, "quantidadeAvaliacoes": 1,
    "conclusao": { "concluidas": 1, "total": 1, "percentual": 100 },
    "alunosSemProgresso": 4,
    "decisoes": [ { "prioridade": "ALTA", "titulo": "...", "detalhe": "...", "rota": "/app/alunos", "acao": "Ver alunos" } ],
    "cursos": [ { "id": "...", "nome": "...", "quantidadeAlunos": 1, "aulasSemEngajamento": 0, "conclusao": {...} } ],
    "alunosEmRisco": [ { "id": "...", "nome": "...", "email": "...", "aulasDisponiveis": 1, "concluidas": 0, "emAtraso": 1, "percentualConclusao": 0, "semProgresso": true } ],
    "proximasAulas": [ { "id": "...", "titulo": "...", "cursoNome": "...", "classeNome": "...", "dataAula": "..." } ],
    "situacaoDasAulas": [ { "rotulo": "Sem conclusao", "quantidade": 1 } ]
  },
  "escola": {
    "professores": 5, "alunos": 8, "quantidadeCursos": 5, "turmas": 5, "aulas": 8,
    "usuariosAtivos": 14, "usuariosInativos": 0, "alunosSemCurso": 1, "alunosSemTelefone": 1,
    "mediaAvaliacao": 5.0, "conclusao": {...},
    "cursosPorCategoria": [ { "rotulo": "Sem categoria", "quantidade": 3 } ],
    "alunosPorCurso": [ { "rotulo": "Curso Video ...", "quantidade": 1 } ],
    "aulasPorProfessor": [ { "rotulo": "Prof Robotica ...", "quantidade": 3 } ],
    "decisoes": [ ... ],
    "escritasHoje": 94,
    "ultimasEscritas": [ { "metodo": "POST", "recurso": "Aula", "usuarioEmail": "...", "statusCode": 201 } ]
  }
}
```

---

## 6. Crit&#233;rios de aceite

1. **Dado** um professor, **ent&#227;o** ele v&#234; **s&#243** os n&#250;meros dos cursos em que &#233; dono/co-atuante e **n&#227;o** recebe
   o bloco `escola`.
2. **Dado** o ADMIN, **ent&#227;o** v&#234; tamb&#233;m a escola, e **cada KPI bate com o banco**.
3. **Dada** uma aula **passada** sem progresso, **ent&#227;o** aluna(o) aparece em risco com decis&#227;o **ALTA**
   e a taxa conta essa aula no denominador (nunca "0 de 0").
4. **Dada** uma aula **futura**, **ent&#227;o** ela n&#227;o conta como atraso.
5. **Dado** o aluno que concluiu e deu 5 estrelas, **ent&#227;o** a m&#233;dia e a taxa refletem (**100%**, m&#233;dia 5).
6. **Dado** um aluno sem curso, **ent&#227;o** decis&#227;o **ALTA** do ADMIN.
7. **Dada** a tela, **ent&#227;o** t&#237;tulos e subt&#237;tulos n&#227;o se colam, nenhuma se&#231;&#227;o fica em branco e
   "Meus cursos" x "Escola" est&#227;o separados e rotulados.

---

## 7. Arquivos

| Camada | Arquivos |
| --- | --- |
| Application | `Dtos/Dtos.cs` (Dashboard*, ConclusaoDto, CursoPainelDto, AlunoPainelDto, DecisaoDto, AulaPainelDto, ContagemDto), `Interfaces/IServices.cs` (`IDashboardService`) |
| Infrastructure | `Services/DashboardService.cs` (agrega&#231;&#245;es + decisoes) |
| API | `Controllers/DashboardController.cs`, `Program.cs` (DI) |
| Frontend | `core/models.ts` (Dashboard*), `core/api.service.ts` (`obterDashboard`), `pages/dashboard/dashboard.component.ts`, `app.routes.ts`, `shell/shell.component.ts` (menu) |
| Testes | `class-room-Intelligence.Tests/DashboardTests.cs` (9 casos) |
| E2E | `scripts/frontend/qa-cri010-dashboard.mjs`, `semear-dashboard.mjs` (gera atividade real) |

---

## 8. Testes e evid&#234;ncia

| Verifica&#231;&#227;o | Resultado |
| --- | --- |
| `dotnet test` | **122/122** (9 novos de dashboard) |
| `tsc --noEmit` | OK |
| E2E (Chromium) | **0 erros de console**, **0 requisi&#231;&#245;es falhas** |
| KPIs tela &#215; API | Professores `5=5`, Alunos escola `8=8`, Cursos `5=5` |
| Layout (assertiva no DOM) | `colados: []`, `secaoVazia: []` |
| Escopo do professor | `temVisaoEscola: 0`, `temMenuEscola: 0`, vazio orientando |
| Taxa e m&#233;dia | `conclusao 1/1 = 100%`, `media 5` (ap&#243;s semear conclus&#227;o + nota 5) |
| Ranking de professor | `Prof Robotica ... = 3 aulas` |

### Defeitos encontrados e corrigidos no caminho
- **"0 de 0 aulas conclu&#237;das"**: o denominador contava **linhas de progresso**; passou a contar **aulas
  passadas** (RN62). Sem dado, a tela mostra `—` e "Nenhuma aula passada ainda".
- **"Aulas por professor" vazio**: contava s&#243; a propriedade do curso, mas os cursos eram do ADMIN;
  passou a usar **autoria da aula** (RN65) e a esconder quem n&#227;o tem aula.
- **Texto colado** ("Aula com VideosCurso", "Autentica&#231;&#227;oan&#244;nimo"): `strong` e `span` na mesma linha;
  fixado no CSS e **verificado por assertiva** no DOM.
- **Aluno com 0 aulas dispon&#237;veis** aparecia como "abaixo de 50%" (alarme falso); saiu da lista (RN64)
  e o aluno passou a ser identificado tamb&#233;m pelo e-mail.
- **KPI divergente entre blocos** (Alunos 6 x 8): s&#227;o escopos diferentes; os blocos agora t&#234;m divisor,
  r&#243;tulo e explica&#231;&#227;o (RN68).
- **Dev server sem recompilar templates**: rein&#237;cio limpo antes do E2E (j&#225; conhecido desde o CRI-006).

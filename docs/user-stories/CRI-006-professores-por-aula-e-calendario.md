# Hist&#243;ria de Usu&#225;rio &#8212; Professores por aula &amp; calend&#225;rio naveg&#225;vel

**Produto:** Class Room Intelligence
**&#201;pico:** Ensino &#8212; Cat&#225;logo &amp; Acompanhamento
**ID:** `CRI-006`
**Sprint sugerido:** 1 sprint
**Prioridade:** M&#233;dia-alta (MoSCoW: Should)
**Estimativa:** 5 pontos (backend + migra&#231;&#227;o + frontend + testes)
**Depende de:** `CRI-003` (vitrine) &#183; `CRI-004` (equipe/co-atuantes) &#183; `CRI-005` (periodo/estreia)

---

## 1. Contexto

O curso j&#225; tem uma equipe (`CRI-004`): dono + co-atuantes. Mas a equipe era **do curso**, n&#227;o
**da aula**: se o curso tem dois professores e na segunda-feira s&#243; um deles d&#225; a aula, n&#227;o havia
como registrar isso. A tela de Aulas tamb&#233;m n&#227;o mostrava **quem** d&#225; a aula, e o calend&#225;rio
mostrava s&#243; o t&#237;tulo &#8212; sem o curso, sem o professor, sem material, e sem jeito de **abrir**
a aula.

Esta hist&#243;ria resolve: (a) o curso tem **um respons&#225;vel**, e as **aulas podem ter professores
diferentes** da equipe; (b) os professores aparecem nos detalhes; (c) o calend&#225;rio ganha contexto e
navega at&#233; a aula.

---

## 2. Hist&#243;rias

> **Como** ADMIN, **quero** indicar o **professor respons&#225;vel** do curso (normalmente o dono, mas
> podendo ser um co-atuante), **para que** fique claro quem responde pela oferta sem transferir a
> propriedade do curso.
>
> **Como** PROFESSOR/ADMIN, **quero** escolher **quais professores d&#227;o cada aula** (um ou mais,
> sempre da equipe do curso), **para que** a turma de segunda-Feira com a Professora A e a de
> quinta com o Professor B fiquem registradas.
>
> **Como** usu&#225;rio, **quero** que os **professores de cada aula** apare&#231;am nos detalhes do curso e
> na pr&#243;pria aula, **para que** o aluno/professor saibam com quem &#233; a aula.
>
> **Como** usu&#225;rio, **quero** mais informa&#231;&#245;es no **calend&#225;rio** (curso, turma, professor,
> carga, materiais) e **navegar do calend&#225;rio at&#233; a aula**, **para que** o calend&#225;rio deixe de
> ser s&#243; uma grade.

---

## 3. Fluxo

```
ADMIN                                        PROFESSOR                                  ALUNO/PROFESSOR
  | cria/edita curso + co-atuante               | escreve a aula com "Professores desta aula" |
  |--> define RESPONSAVEL (dono | co-atuante)   |--> (vazio = equipe do curso)               |
  |    (fora da equipe -> 400)                  |    (fora da equipe -> 400)                 |
  |                                             |                                            |
  |==== detalhe do curso =======================|==== detalhe da aula =======================|
  |  Dono [Dono]                                |  Aula de robotica                          |
  |  Professora B [Responsavel]                 |  02/mar Unidade 02                         |
  |  Co-atuante C                               |  Prof.: Professora B [Responsavel]         |
  |  -> turma expande: aulas + professores delas|                                            |
  |  -> "Abrir aula ->" leva a /app/aulas       |                                            |
  |                                             |                                            |
  |==== calendario ============================|===========================================|
  |  evento colorido pela cor do curso          |                                            |
  |  lista do dia: curso . turma                 |                                            |
  |               Prof.: B . 1.5h . 2 materiais   |                                            |
  |  clique -> /app/aulas?aulaId&classeId         |--> aula ja ABERTA e rolada ate ela         |
```

---

## 4. Regras de neg&#243;cio

| Regra           | Descri&#231;&#227;o                                                                                                                                                                                                 | Onde                                                                           |
| --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------ |
| **RN26**        | O curso tem **ResponsavelId** (`Projeto.ResponsavelProfessorId`). Nulo = **o dono** responde (retrocompat&#237;vel).                                                                                                | `ProjetoService.ResolverResponsavel`, `Projetar`                               |
| **RN27**        | O respons&#225;vel precisa ser **dono ou co-atuante**; fora da equipe &#8594; **400**. S&#243; o **ADMIN** troca (mesma autoridade de RN19).                                                                        | `ResolverResponsavel`                                                          |
| **RN28**        | A aula pode ter **0..N professores** (`AulaProfessores`). Cada um precisa ser **PROFESSOR ativo** e **da equipe do curso**. Fora da equipe ou aluno &#8594; **400**.                                                | `AulaService.ResolverProfessoresDaAulaAsync`                                   |
| **RN29**        | Aula **sem professores declarados** herda a equipe do curso: **respons&#225;vel primeiro** (marcado), **dono** (Principal), depois os co-atuantes &#8212; **cada um uma vez** (sem duplicar).                       | `AulaService.PreencherProfessoresAsync`, `PreencherProfessoresAsync` (curso)   |
| **RN30**        | `Principal` = **dono** do curso (propriedade); `Responsavel` = quem **responde hoje**. Os dois podem ser pessoas diferentes.                                                                                        | `ProfessorResumoDto`                                                           |
| **RN31**        | O calend&#225;rio traz **contexto** (curso, cor, turma, carga, nº de materiais, professores, turma/individual) e cada evento **navega** para `/app/aulas?aulaId&classeId`, que **abre** a aula e rola at&#233; ela. | `CalendarioAsync`, `AulaDto.Projeto*`, `CalendarioComponent`, `AulasComponent` |
| **RN02 / RN25** | Preservadas: dono vem do token; estreia continua filtrando o aluno (e vale para o calend&#225;rio, que usa `Visiveis`).                                                                                             | `Escopo`, `AulaService.Visiveis`                                               |

**Decis&#227;o de design:** a lista de professores da aula &#233; um **recorte** da equipe, n&#227;o uma
equipe paralela. Isso evita &#8220;professor fantasma&#8221; (dando aula num curso em que n&#227;o entra) e mant&#233;m
uma &#250;nica fonte de verdade: **a equipe do curso**. Para adicionar algu&#233;m a uma aula, o ADMIN o
coloca antes na equipe.

---

## 5. Contrato de API

| M&#233;todo  | Rota                    | Novidade                                                                                                                                 |
| ------------ | ----------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| `GET`        | `/api/projetos`         | `ProjetoDto` traz `responsavelId`; `professores[].responsavel` e `principal`                                                             |
| `POST`/`PUT` | `/api/projetos[/{id}]`  | `responsavelId` (opcional)                                                                                                               |
| `GET`        | `/api/aulas[/{id}]`     | `AulaDto` traz `professores[]` (dono/co-atuante/respons&#225;vel) e `projetoId/projetoNome/projetoCor`                                   |
| `POST`/`PUT` | `/api/aulas[/{id}]`     | `professorIds: Guid[]` (vazio = equipe do curso)                                                                                         |
| `GET`        | `/api/aulas/calendario` | `EventoCalendarioDto` com `classeNome`, `projetoId/Nome/Cor`, `cargaHoraria`, `quantidadeMateriais`, `professores[]`, `paraTurmaInteira` |

**Migration:** `ProfessoresDaAulaEResponsavel` &#8212; coluna `ResponsavelProfessorId` (nullable) em
`Projetos` e tabela `ESCOLA.AulaProfessores` (FK Aula cascade; FK Usuario restrict; índice &#250;nico
`(AulaId, ProfessorId)`).

---

## 6. Crit&#233;rios de aceite

1. **Dado** um curso sem respons&#225;vel apontado, **ent&#227;o** o dono aparece com `responsavel = true`.
2. **Dado** o ADMIN aponta um co-atuante como respons&#225;vel, **ent&#227;o** `responsavelId` = co-atuante,
   o dono continua `principal` e **n&#227;o** &#233; respons&#225;vel; a equipe **n&#227;o duplica** ningu&#233;m.
3. **Dado** um respons&#225;vel fora da equipe, **ent&#227;o** `400`.
4. **Dado** uma aula com `professorIds = [B]` (B co-atuante), **ent&#227;o** a aula tem **um** professor: B.
5. **Dado** uma aula sem `professorIds`, **ent&#227;o** exibe a equipe do curso (respons&#225;vel + dono + co-atuantes,
   cada um uma vez).
6. **Dado** `professorIds` com quem n&#227;o &#233; da equipe ou um ALUNO, **ent&#227;o** `400`.
7. **Dado** o detalhe do curso, **ent&#227;o** mostra os professores da equipe (Dono / Responsavel) e, ao
   expandir a turma, **as aulas com os professores delas** e **&#8220;Abrir aula&#8594;&#8221;**.
8. **Dado** o calend&#225;rio, **ent&#227;o** cada item traz curso, turma, professor, carga e materiais.
9. **Dado** um clique no evento (ou em &#8220;Abrir aula&#8221;), **ent&#227;o** navega para `/app/aulas` com a
   **aula aberta** e os professores vis&#237;veis.
10. **Dado** o aluno, **ent&#227;o** continua sem ver aulas n&#227;o estreadas, tamb&#233;m no calend&#225;rio.

---

## 7. Arquivos tocados

| Camada         | Arquivos                                                                                                                                                                                                                                                                                                                                            |
| -------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Domain         | `Projeto.cs` (`ResponsavelProfessorId`, `AulaProfessor`), `Aula.cs` (`Professores`)                                                                                                                                                                                                                                                                 |
| Application    | `Dtos.cs` (`ProfessorResumoDto.Responsavel`, `ProjetoRequestDto.ResponsavelId`, `ProjetoDto`, `AulaRequestDto.ProfessorIds`, `AulaDto.Professores/Projeto*`, `EventoCalendarioDto`)                                                                                                                                                                 |
| Infrastructure | `ClassRoomDbContext.cs` (DbSet `AulaProfessores`, mapeamento), `Migrations/ProfessoresDaAulaEResponsavel.*`, `ProjetoClasseServices.cs` (`ResolverResponsavel`, `PreencherProfessoresAsync`), `AulaService.cs` (`PreencherProfessoresAsync`, `ResolverProfessoresDaAulaAsync`, `CalendarioAsync` + `PreencherAutoresDoCalendarioAsync`, `Projetar`) |
| Frontend       | `core/models.ts`, `core/api.service.ts`, `pages/projetos/projetos.component.ts` (respons&#225;vel, aulas da turma com professores, link), `pages/aulas/aulas.component.ts` (professores da aula, deep link), `pages/calendario/calendario.component.ts` (contexto + navega&#231;&#227;o)                                                            |
| Testes         | `ProfessoresAulaCalendarioTests.cs` (8 casos)                                                                                                                                                                                                                                                                                                       |
| E2E            | `scripts/frontend/qa-cri006-professores-calendario.mjs`; limpeza `scripts/frontend/limpar-qa.ps1`                                                                                                                                                                                                                                                   |

---

## 8. Testes e evid&#234;ncia

| Verifica&#231;&#227;o           | Resultado                                                                                                                                                                                |
| ------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `dotnet test` (SQL Server real) | **85/85** (8 novos)                                                                                                                                                                      |
| `tsc --noEmit`                  | OK                                                                                                                                                                                       |
| E2E navegador (ADMIN, Docker)   | curso com respons&#225;vel **sem duplicar** (`distintos: 2`), aula com 1 professor, calend&#225;rio com contexto, **navega&#231;&#227;o at&#233; a aula aberta**, **0 erros de console** |

### Defeitos encontrados e corrigidos no caminho

- **Respons&#225;vel duplicado na equipe**: um co-atuante respons&#225;vel aparecia duas vezes (respons&#225;vel
  - co-atuante) e o dono ficava marcado respons&#225;vel. A montagem da equipe foi reescrita (dono &#8594;
    respons&#225;vel &#8594; demais co-atuantes, com `HashSet` de j&#225; inclu&#237;dos) e h&#225; teste de regress&#227;o
    (`Responsavel_co_atuante_aparece_uma_vez_so_na_equipe`).
- **Dev server sem recompilar**: o `ng serve` supervisionado n&#227;o pegava altera&#231;&#245;es de template; o
  E2E passou a rodar ap&#243;s rein&#237;cio limpo do servidor (e o banco de QA &#233; limpo antes por
  `limpar-qa.ps1`), para o teste n&#227;o depender de dados de execu&#231;&#245;es anteriores.

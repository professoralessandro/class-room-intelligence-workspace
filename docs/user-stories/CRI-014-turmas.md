# Historia de Usuario — Turmas na rota de Aulas (N turmas por curso, aluno uma vez por curso)

**Produto:** Class Room Intelligence
**Epico:** Ensino — Turmas e matriculas
**ID:** `CRI-014`
**Sprint sugerido:** 1 sprint
**Prioridade:** Alta (MoSCoW: Must)
**Estimativa:** 5 pontos (API de turmas + regra de matricula + tela de Turmas + testes + validacao no navegador + docs)
**Depende de:** `CRI-001` (projetos/classes/matricula), `CRI-011` (area do gestor em Aulas)

---

## 1. Contexto

O curso (`Projeto`) ja tinha **turmas** (`Classe`) e **matriculas** (`Matricula`), mas o gestor so
conseguia criar turma dentro do detalhe do curso (tela de Projetos) e a matricula nao impedia o
aluno de estar em **duas turmas do mesmo curso**.

Esta historia entrega a gestao de **turmas** dentro da rota `/app/aulas`, acessivel a **ADMIN e
PROFESSOR**:

- um **botao novo "Turmas"** no cabecalho de Aulas abre o painel de turmas;
- **um curso pode ter N turmas** — ex.: Curso de Teclado de 1 semestre com **Turma da Manha** e
  **Turma da Noite**, ou **1o Semestre** e **2o Semestre** — cada uma com nome unico dentro do
  curso e, opcionalmente, **turno**, **ano** e **semestre**;
- o gestor cria, edita e desativa turma e gerencia os alunos dela (matricular / remover);
- **o aluno nao se repete no mesmo curso**: ele pode estar ativo em **uma so turma** de cada
  curso (pode estar em cursos diferentes). A tela mostra os alunos do curso com o aviso de qual
  turma bloqueia e o servidor recusa (409).

---

## 2. Historia

> **Como** ADMIN ou PROFESSOR, **quero** um botao **Turmas** em `/app/aulas` para criar varias
> turmas do mesmo curso (Manha, Noite, 1o/2o semestre) e matricular os alunos de forma que um
> aluno nao fique em duas turmas do mesmo curso, **para que** eu organize minhas turmas sem
> duplicar aluno no curso.

---

## 3. Fluxo

```
/app/aulas -> [Turmas]  (botao no cabecalho, ADMIN/PROFESSOR)
        |
        v
TURMAS  (agrupadas por curso; cards com nome, turno/ano/semestre e qtd de alunos)
        |
        +-- [+ Nova turma] / [+ Turma neste curso] -> drawer "Nova turma"
        |     curso (select), nome*, turno (Manha/Tarde/Noite), ano, semestre
        |     POST /api/classes  -> 200 ClasseDto
        |
        +-- [Editar] -> PUT /api/classes/{id} (o curso nao muda)
        +-- [Desativar] -> DELETE /api/classes/{id} (sem alunos ativos)
        |
        +-- [Alunos] -> drawer:
              Matriculados (remover)
              Alunos do curso (GET /api/classes/{id}/alunos-elegiveis):
                livre                 -> [Matricular]
                nesta turma           -> badge "nesta turma", botao desabilitado
                em outra turma do curso -> badge "ja esta em: <turma>", botao desabilitado (RN100)
```

---

## 4. Regras de negocio

| Regra     | Descricao                                                                                                                                                                                                                                                   | Onde                                           |
| --------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------- |
| **RN100** | **O aluno nao se repete no mesmo curso**: uma matricula ativa por (aluno, curso) — ele nao pode ser matriculado em outra turma do mesmo curso. Tentar -> `409`. Pode estar em cursos **diferentes**.                                                        | `ClasseService.MatricularAsync`                |
| **RN101** | **Um curso pode ter N turmas**: o nome e unico **dentro do curso**; o `Turno` ("Manha", "Tarde", "Noite") e rotulo opcional para distinguir. Duplicar nome no mesmo curso -> `409`; o mesmo nome em outro curso e permitido.                                | `ClasseService.CriarAsync`                     |
| **RN102** | So **ADMIN** ou **PROFESSOR** lista todas as turmas, cria, edita, desativa e matricula. ALUNO -> `403`. O professor so opera nas turmas dos cursos dele (dono/co-atuante/responsavel).                                                                      | `Escopo.GarantirGestor`, `GarantirClasseAsync` |
| **RN103** | **Editar** turma altera nome/ano/semestre/turno; o **curso da turma nao muda** (mover mudaria meses de historico).                                                                                                                                          | `ClasseService.AtualizarAsync`                 |
| **RN104** | **Desativar** turma e logico (`Ativo=false`) e exige que ela **nao tenha alunos ativos** -> `409`.                                                                                                                                                          | `ClasseService.DesativarAsync`                 |
| **RN105** | A matricula continua **logica** (`Ativo=false`, `Situacao=CANCELADA`, RN10); desmatricular libera o aluno para outra turma do mesmo curso.                                                                                                                  | `ClasseService.DesmatricularAsync`             |
| **RN106** | `GET /api/classes/{id}/alunos-elegiveis` lista os alunos vinculados ao **curso** da turma (`AlunoProjetos`) + matriculados em turmas do curso, com `outraTurma` (turma do mesmo curso em que ja esta ativo) e `nestaTurma` — e a fonte do bloqueio na tela. | `ClasseService.AlunosElegiveisAsync`           |
| **RN107** | Toda escrita e auditada (RN09) como qualquer outra (o `AuditoriaMiddleware` deriva o recurso `Classe` da rota).                                                                                                                                             | `AuditoriaMiddleware`                          |
| **RN108** | **Quantidade de alunos da turma (CRI-015)**: `QuantidadeMaximaAlunos` nulo = **ILIMITADA** (aceita qualquer número); preenchido >= 1. Nao pode ser menor que os alunos ja matriculados na edicao (`400`). `ClasseDto` expoe `ilimitada` e `vagasDisponiveis` (nulo = ilimitada). | `ClasseService.ValidarLimite` |
| **RN109** | **Matricula respeita o limite (CRI-015)**: turma com limite atingido recusa nova matricula -> `409` ("Turma lotada"); desmatricular libera vaga. Na tela o botao Matricular fica desabilitado e um alerta "Turma lotada" explica. | `ClasseService.MatricularAsync`, `turmas.component.ts` |

---

## 5. Contrato de API

Base: `/api/classes` — `CommonController` (`[Authorize]`); o servico aplica o escopo e o gestor.

| Verbo  | Rota                                     | Corpo                                          | Respostas                                                                      |
| ------ | ---------------------------------------- | ---------------------------------------------- | ------------------------------------------------------------------------------ |
| GET    | `/api/classes/todas`                     | —                                              | `ClasseDto[]` do gestor (com `projetoNome`) — CRI-014                          |
| GET    | `/api/classes?projetoId=`                | —                                              | `ClasseDto[]` do curso (agora com `projetoNome` e `turno`)                     |
| POST   | `/api/classes`                           | `{ projetoId, nome, ano?, semestre?, turno?, quantidadeMaximaAlunos? }` | `200 ClasseDto` · `400` · `409` nome duplicado no curso · `403` |
| PUT    | `/api/classes/{id}`                      | mesmo corpo (o `projetoId` e ignorado)         | `200 ClasseDto` · `404` · `409` · `400` limite menor que matriculados · `403` |
| DELETE | `/api/classes/{id}`                      | —                                              | `204` · `409` turma com alunos ativos · `403`                                  |
| GET    | `/api/classes/{id}/alunos`               | —                                              | `AlunoResumoDto[]`                                                             |
| GET    | `/api/classes/{id}/alunos-elegiveis`     | —                                              | `AlunoElegivelDto[]` (`outraTurma`, `nestaTurma`) — CRI-014                    |
| POST   | `/api/classes/{id}/matriculas`           | `{ alunoId }`                                  | `204` · `409` ja na turma, em outra turma do mesmo curso (RN100) ou turma lotada (RN109) · `403` |
| DELETE | `/api/classes/{id}/matriculas/{alunoId}` | —                                              | `204` (logico) · `404`                                                         |

Migrations: `ClasseTurno` (coluna `Turno` em `ESCOLA.Classes`, `nvarchar(30)` nullable) e
`ClasseLimiteAlunos` (coluna `QuantidadeMaximaAlunos` `int` nullable; nulo = ilimitada).

**CRI-015 — quantidade de alunos na turma**: o campo `quantidadeMaximaAlunos` aceita um limite (>= 1)
ou nulo = **ilimitada**; o `ClasseDto` devolve `ilimitada` e `vagasDisponiveis`. No painel de Turmas
o card mostra "Vagas ilimitadas" ou "Limite: N · X vaga(s)"; no formulario ha o checkbox **Turma
ilimitada** (padrao marcado em turma nova) e o campo numerico de limite; a turma lotada bloqueia
Matricular com o alerta "Turma lotada".

---

## 6. Frontend

| Item        | Detalhe                                                                                                                                                                                     |
| ----------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Rota        | `/app/aulas` — botao **"Turmas"** no cabecalho (ADMIN/PROFESSOR), ao lado de "+ Nova aula"                                                                                                  |
| Tela        | `pages/aulas/turmas.component.ts` (`app-turmas`), standalone, renderizado dentro da rota de Aulas                                                                                           |
| Lista       | turmas agrupadas por **curso**; card com nome, turno/ano/semestre e badge de alunos                                                                                                         |
| Nova/Editar | drawer com select de curso _(travado na edicao)_, nome, **turno** (datalist Manha/Tarde/Noite), ano, semestre                                                                               |
| Desativar   | desabilitado se a turma tem alunos (com `title` explicando)                                                                                                                                 |
| Alunos      | drawer com matriculados (remover) + **alunos do curso**: livres com botao Matricular; quem ja esta em outra turma do curso aparece com badge **"ja esta em: <turma>"** e botao desabilitado |
| Aulas       | ao fechar/alterar turmas, o filtro de turmas da tela de Aulas recarrega (`atualizado`)                                                                                                      |
| Cabecalho   | o cabecalho de Aulas some enquanto a tela de Turmas esta aberta (sem titulo duplicado)                                                                                                      |

---

## 7. Testes

### 7.1 Backend (`class-room-Intelligence.Tests/AlunoEClasseTests.cs` — 12 casos novos, total 19 na classe)

| Caso                                                                  | Verifica                                                                           |
| --------------------------------------------------------------------- | ---------------------------------------------------------------------------------- |
| curso tem varias turmas de turnos e semestres diferentes              | Manha/1o e Noite/2o no mesmo curso; `turno`, `semestre` e `projetoNome` vem no DTO |
| turma com nome repetido no mesmo curso e conflito                     | `409`                                                                              |
| aluno nao se repete em outra turma do mesmo curso                     | `409` (RN100)                                                                      |
| desmatricular do curso libera matricula em outra turma do mesmo curso | RN105                                                                              |
| aluno pode estar em turmas de cursos diferentes                       | RN100 (so no mesmo curso)                                                          |
| editar turma muda nome/turno/semestre mas nao o curso                 | RN103 (o `projetoId` do corpo e ignorado)                                          |
| desativar turma com aluno ativo e conflito                            | `409`; sem alunos -> desativa (logico)                                             |
| aluno nao lista nem cria/edita/desativa turmas                        | `403` (RN102)                                                                      |
| professor de outro curso nao edita/desativa turma alheia              | `403`                                                                              |
| alunos elegiveis mostram quem esta em outra turma do mesmo curso      | `outraTurma` = "Turma A"; `nestaTurma` na propria                                  |
| listar todas traz as turmas dos cursos do professor                   | inclui a turma dele; nao inclui a do outro professor                               |
| turma sem limite e ilimitada e aceita qualquer quantidade              | `ilimitada=true`, `vagasDisponiveis=null` (RN108)                                  |
| turma com limite recusa matricula quando lotada                        | `409` ao passar do limite; `vagasDisponiveis` chega a 0 (RN109)                    |
| limite nao pode ser menor que os ja matriculados                       | `400`; reduzir para 1 ou tornar ilimitada pode                                    |
| limite invalido zero e recusado na criacao                             | `400`                                                                              |
| desmatricular libera vaga na turma com limite                          | nova matricula aceita depois                                                       |

### 7.2 Validacao no navegador (executada)

Execucao em 2026-12-25 contra o `docker-compose` local (`http://127.0.0.1:4210`, API `:5109`):

- ADMIN: `/app/aulas` -> botao **Turmas** abre o painel;
- criou **Turma Manha QA** (Turno: Manha) e **Turma Noite QA** (Turno: Noite) **no mesmo curso**
  (Curso de Teclado/Canto da base), as duas agrupadas no card do curso;
- abriu a turma da Manha e **matriculou** "Aluno QA";
- abriu a turma da Noite: o **mesmo aluno aparece bloqueado** com badge
  **"ja esta em: Turma Manha QA"** e botao Matricular desabilitado (RN100 na tela);
- **0 erros de console, 0 requests falhos**; screenshot da tela conferido (cabecalho unico);
- ao fim, turmas de teste foram desmatriculadas e desativadas (`DELETE` logico) via API.

**CRI-015 (quantidade de alunos) — execucao em 2026-12-26:**

- turma nova nasce **ilimitada** (checkbox "Turma ilimitada" marcado) -> card **"Vagas ilimitadas"**;
- turma com limite 1 -> card **"Limite: 1 · 1 vaga(s)"**; ao matricular o 1º aluno, alerta
  **"Turma lotada (1 de 1 alunos)"** e **0 botões Matricular habilitados**;
- **0 erros de console, 0 requests falhos**; turmas de teste limpas via API.

---

## 8. Arquivos

| Camada         | Arquivos                                                                                                                                                                                                                                                                                                    |
| -------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Domain         | `Entities/ClassRoom/Classe.cs` (`Turno`, `QuantidadeMaximaAlunos`)                                                                                                                                                                                                                                          |
| Application    | `Dtos/Dtos.cs` (`Turno` em `ClasseRequestDto`/`ClasseDto`, `ProjetoNome` no `ClasseDto`, `AlunoElegivelDto`), `Interfaces/IServices.cs` (`ListarTodasAsync`, `AtualizarAsync`, `DesativarAsync`, `AlunosElegiveisAsync`)                                                                                    |
| Infrastructure | `Services/ProjetoClasseServices.cs` (`ClasseService`: RN100 na matricula, CRUD de turma, elegiveis)                                                                                                                                                                                                         |
| API            | `Controllers/DomainControllers.cs` (`ClassesController`: `GET /todas`, `PUT /{id}`, `DELETE /{id}`, `GET /{id}/alunos-elegiveis`)                                                                                                                                                                           |
| Migration      | `Persistence/Migrations/*ClasseTurno*`, `*ClasseLimiteAlunos*`                                                                                                                                                                                                                                             |
| Testes         | `class-room-Intelligence.Tests/AlunoEClasseTests.cs` (casos novos)                                                                                                                                                                                                                                          |
| Frontend       | `core/models.ts` (`Classe.turno`, `ClassePayload`, `AlunoElegivel`), `core/api.service.ts` (`listarTodasClasses`, `criarClasseCompleta`, `atualizarClasse`, `desativarClasse`, `listarAlunosElegiveis`), `pages/aulas/turmas.component.ts`, `pages/aulas/aulas.component.ts` (botao `Turmas` + `verTurmas`) |
| Docs           | esta historia + `docs/feature/FEATURE-class-room-intelligence.md` (§4.1/§4.7)                                                                                                                                                                                                                               |
| QA             | `scripts/qa-ui-turmas.mjs`                                                                                                                                                                                                                                                                                  |

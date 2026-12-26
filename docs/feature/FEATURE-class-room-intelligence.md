# Feature — Class Room Intelligence (plataforma educacional) — `CRI-001`

**História de origem:** [`docs/user-stories/CRI-001-plataforma-educacional.md`](../user-stories/CRI-001-plataforma-educacional.md)
**Papel desta análise:** Arquiteto de Software / Analista Full Stack — domínio, RBAC, API, frontend e testes.
**Stack:** ASP.NET Core 8 + EF Core/SQL Server (`ESCOLA`) · Angular 22 (standalone, signals) ·
`ILogService` · Storage API existente · Evolution API + RabbitMQ (WhatsApp).

> Esta entrega seguiu o skill padrão do repositório
> [`skills/feature-development`](../../skills/feature-development/SKILL.md) — história → análise →
> backend → frontend → testes → validação no navegador → documentação.
> O domínio específico está em [`skills/class-room-intelligence`](../../skills/class-room-intelligence/SKILL.md).

---

## 1. Objetivo

Dar ao **professor** um ambiente de aula completo dentro de um **projeto**:

1. criar **classes** e matricular **alunos** nelas;
2. publicar **aulas semanais** com material, para a turma inteira ou para um aluno;
3. conversar com o aluno por **comentários** (públicos) ou **WhatsApp** (chat);
4. enxergar a **agenda** de aulas da turma;
5. manter observações **privadas** sobre o aluno (visíveis só a professores).

O **ADMIN** enxerga e opera tudo. O **ALUNO** enxerga apenas o que é dele.

**O que não muda:** a Storage API, a fila de envio do WhatsApp e o padrão de
controller/DDD do `balcao-Intelligence`. Este projeto **consome** esses serviços,
não os reimplementa.

---

## 2. Decisões de arquitetura

| Decisão | Alternativa descartada | Por quê |
| --- | --- | --- |
| **Cópia estrutural do `balcao-Intelligence`** (Domain/Application/Infrastructure/Api + `Services`) | Estrutura nova "mais limpa" | Duas arquiteturas no mesmo time significa dois jeitos de escrever controller, DI e log. O padrão existente já sobreviveu a produção. |
| **Escopo por token (`ProfessorId`/`AlunoId` do JWT)** | `professorId` no corpo | Foi o defeito `ISSUE-006` da Storage API: o dono vinha do JSON e qualquer usuário carimbava dado no nome de outro (IDOR). |
| **`AulaAluno` como destinatários opcionais** | Duplicar a aula por aluno | Duplicar faz o calendário mostrar N entradas iguais e impede editar a aula de uma vez. Ausência de linha = turma inteira. |
| **Comentário `PRIVADO` só para professor** | Permitir privado de aluno | O aluno não tem contraparte privada (não há outro aluno lendo). Privado de aluno é um canal que ninguém vê — vira lixo. |
| **`ArquivoFileId` XOR `UrlExterna`** | Guardar a URL completa | URL completa quebra ao trocar de ambiente e vaza caminho interno no HTML. O padrão de origem guarda o id e monta a URL no cliente. |
| **Reusar a Storage API** | Upload próprio no backend | Já existe, já tem autorização por dono, já tem `nosniff`/CSP na rota pública. Reimplementar duplicaria a superfície de ataque. |
| **Reusar fila `whatsapp.envio` + DLQ** | Chamar Evolution no controller | Sem fila não há retry nem DLQ: uma mensagem perdida vira erro 500 para o professor. |
| **Exclusão lógica (`Ativo=false`)** | `DELETE` físico | Aluno com aula/comentário não pode desaparecer; o histórico é o produto. |

---

## 3. Domínio

```
Projeto (1) ──< Classe (N) ──< Matricula >── Aluno (N)
                   │
                   └──< Aula (N) ──< AulaMaterial (N)
                            │        └── TipoMaterial: Imagem|Pdf|Video|Youtube|Link
                            ├──< AulaComentario (N)  Visibilidade: Publico|Privado
                            └──< AulaAluno (N)       destinatário explícito (opcional)
```

| Entidade | Campos-chave | Regra |
| --- | --- | --- |
| `Projeto` | `Nome`, `Descricao`, `ProfessorId`, `Ativo` | nome único por professor |
| `Classe` | `ProjetoId`, `Nome`, `Ano/Semestre`, `Ativo` | nome único dentro do projeto |
| `Matricula` | `ClasseId`, `AlunoId`, `DataEntrada`, `Situacao` | aluno não duplica na mesma classe |
| `Aula` | `ClasseId`, `Titulo`, `Conteudo`, `DataAula`, `Ativo` | uma aula por data/classe (ou `Titulo` distinto na mesma data) |
| `AulaMaterial` | `AulaId`, `Tipo`, `ArquivoFileId` XOR `UrlExterna`, `Ordem` | exatamente um conteúdo |
| `AulaComentario` | `AulaId`, `AutorId`, `Texto`, `Visibilidade` | aluno ⇒ sempre `Publico` |
| `AulaAluno` | `AulaId`, `AlunoId` | vazio = turma inteira |
| `AlunoComentario` | `AlunoId`, `AutorId`, `Texto`, `Visibilidade` | mesma regra do comentário de aula |

---

## 4. Contrato de API

Base: `/api` — `[Authorize]` no `CommonController`; role por rota.

### 4.1 Projetos e classes

| Verbo | Rota | Role | Descrição |
| --- | --- | --- | --- |
| GET | `/api/projetos` | ADMIN, PROFESSOR | lista os do professor (ADMIN: todos) |
| POST | `/api/projetos` | ADMIN, PROFESSOR | cria |
| PUT | `/api/projetos/{id}` | ADMIN, PROFESSOR (dono) | edita |
| GET | `/api/classes?projetoId=` | ADMIN, PROFESSOR (dono) | lista (com `projetoNome` e `turno`) |
| GET | `/api/classes/todas` | ADMIN, PROFESSOR | todas as turmas do gestor — **CRI-014** |
| POST | `/api/classes` | ADMIN, PROFESSOR | cria `{ projetoId, nome, ano?, semestre?, turno? }` |
| PUT | `/api/classes/{id}` | ADMIN, PROFESSOR (dono) | edita nome/ano/semestre/turno (curso não muda) — **CRI-014** |
| DELETE | `/api/classes/{id}` | ADMIN, PROFESSOR (dono) | desativa (lógico; exige sem alunos ativos) — **CRI-014** |
| GET | `/api/classes/{id}/alunos` | ADMIN, PROFESSOR (dono) | alunos matriculados |
| GET | `/api/classes/{id}/alunos-elegiveis` | ADMIN, PROFESSOR (dono) | alunos do curso com `outraTurma`/`nestaTurma` — **CRI-014** |
| POST | `/api/classes/{id}/matriculas` | ADMIN, PROFESSOR (dono) | matricula `{ alunoId }` — **409 se já em outra turma do mesmo curso (RN100)** |
| DELETE | `/api/classes/{id}/matriculas/{alunoId}` | ADMIN, PROFESSOR (dono) | desmatricula (lógico) |

### 4.7 Turmas (`CRI-014`)

> História completa em [`docs/user-stories/CRI-014-turmas.md`](../user-stories/CRI-014-turmas.md).

Um **curso pode ter N turmas** (ex.: Teclado de 1 semestre com **Turma da Manhã** e **Turma da
Noite**, ou **1º/2º semestre**) e o **aluno não se repete no mesmo curso**. Gestão dentro da rota
`/app/aulas` pelo botão **Turmas** (ADMIN/PROFESSOR).

| Regra | Descrição |
| --- | --- |
| RN100 | Aluno **ativo em uma só turma por curso** (pode estar em cursos diferentes): matricular em outra turma do mesmo curso → `409`. |
| RN101 | Nome de turma **único dentro do curso**; `Turno` (Manhã/Tarde/Noite) é rótulo opcional. |
| RN102 | Só ADMIN/PROFESSOR (escopo por curso); ALUNO → `403`. |
| RN103 | Editar turma não muda o curso; desativar é lógico e exige turma sem alunos ativos. |
| RN104–RN107 | Matrícula lógica; `alunos-elegiveis` alimenta o bloqueio na tela; escritas auditadas (`Classe`). |
| RN108 | **Quantidade de alunos na turma (CRI-015)**: `quantidadeMaximaAlunos` nulo = ilimitada; ≥ 1 quando informado; não pode ficar abaixo dos matriculados. O `ClasseDto` traz `ilimitada` e `vagasDisponiveis`. |
| RN109 | **Limite na matrícula (CRI-015)**: turma lotada recusa nova matrícula (`409`); na tela o botão Matricular fica desabilitado com o alerta "Turma lotada". |

### 4.2 Aulas

| Verbo | Rota | Role | Descrição |
| --- | --- | --- | --- |
| GET | `/api/aulas?classeId=&de=&ate=` | ADMIN, PROFESSOR, ALUNO | lista; ALUNO vê só as dele |
| GET | `/api/aulas/{id}` | idem | detalhe com materiais e comentários visíveis |
| POST | `/api/aulas` | ADMIN, PROFESSOR (dono) | cria + publica |
| PUT | `/api/aulas/{id}` | ADMIN, PROFESSOR (dono) | edita |
| DELETE | `/api/aulas/{id}` | ADMIN, PROFESSOR (dono) | desativa |
| GET | `/api/aulas/calendario?classeId=&mes=` | ADMIN, PROFESSOR, ALUNO | eventos do mês |

Corpo de criação:

```jsonc
{
  "classeId": 12,
  "titulo": "Introducao a algebra",
  "conteudo": "Nesta aula veremos...",
  "dataAula": "2026-12-10",
  "alunosDestinatarios": [],        // vazio = turma inteira
  "materiais": [
    { "tipo": "Youtube", "urlExterna": "https://youtu.be/abc123", "titulo": "Videoaula" },
    { "tipo": "Pdf", "arquivoFileId": "3f2b...-...", "titulo": "Lista 1" }
  ]
}
```

### 4.3 Comentários

| Verbo | Rota | Role | Descrição |
| --- | --- | --- | --- |
| GET | `/api/aulas/{id}/comentarios` | ADMIN, PROFESSOR, ALUNO | filtra `Privado` para não-professor |
| POST | `/api/aulas/{id}/comentarios` | ADMIN, PROFESSOR, ALUNO | aluno: `visibilidade` forçada `Publico` |
| DELETE | `/api/comentarios/{id}` | autor, ADMIN | remove (lógico) |

### 4.4 Aluno (área do professor)

| Verbo | Rota | Role | Descrição |
| --- | --- | --- | --- |
| GET | `/api/alunos?classeId=` | ADMIN, PROFESSOR (dono) | lista alunos do professor |
| GET | `/api/alunos/{id}` | ADMIN, PROFESSOR (dono) | dados + aulas + comentários |
| GET | `/api/alunos/{id}/comentarios` | ADMIN, PROFESSOR | públicos e privados |
| POST | `/api/alunos/{id}/comentarios` | ADMIN, PROFESSOR | público ou privado |
| POST | `/api/alunos/{id}/conversa` | ADMIN, PROFESSOR (dono) | inicia chat no WhatsApp |

### 4.5 Erros

| Caso | HTTP |
| --- | --- |
| aluno tentando enviar comentário privado | `403` |
| professor acessando classe de outro | `403` |
| aluno acessando aula de outra classe | `403` |
| entidade inexistente | `404` |
| material sem conteúdo ou com os dois | `400` |
| `DataAula` duplicada na mesma classe | `409` |
| matrícula duplicada | `409` |
| arquivo acima do limite da Storage (5 MB) | `413` (repassado) |

### 4.6 Dossiê (`CRI-012`) — menu genérico, com **tipos de dossiê**

> História completa em [`docs/user-stories/CRI-012-dossie-vocal.md`](../user-stories/CRI-012-dossie-vocal.md) e
> [`docs/user-stories/CRI-013-tipos-de-dossie.md`](../user-stories/CRI-013-tipos-de-dossie.md).

O menu é **Dossiê** (genérico). O formulário de acompanhamento é de um **tipo de dossiê**
(`DossieTipos`): hoje só o **VOCAL** — Ficha de Evolução Vocal (`docs/educacao-vocal/`) — está
`Disponivel=true`, mas o sistema é feito para ganhar outros (ex.: **TECLADO**) sem mudar a estrutra:
cada tipo tem o seu `CategoriaCurso` (VOCAL → `Canto`), o seu formulário e a sua lista de opções.
**Documento interno**: o ALUNO não o vê (403 em tudo). Conteúdo **dinâmico** — seções, parâmetros e
conjuntos (colunas) são catálogo editável, e a grade é célula a célula, com **autocomplete** em
todo campo que tem sugestões.

| Verbo | Rota | Role | Descrição |
| --- | --- | --- | --- |
| GET | `/api/dossies-vocais/tipos?somenteDisponiveis=` | ADMIN, PROFESSOR | tipos ativos; `true` = só os que têm formulário; inclui `quantidadeSecoes`/`quantidadeItens` |
| POST | `/api/dossies-vocais/tipos/com-formulario` | ADMIN, PROFESSOR | cria o tipo JÁ COM o formulário (seções e itens livres) — CRI-013 |
| PUT | `/api/dossies-vocais/tipos/{id}/formulario` | ADMIN, PROFESSOR | substitui logicamente o formulário do tipo (VOCAL protegido) — CRI-013 |
| POST/PUT/DELETE | `/api/dossies-vocais/tipos[/{id}]` | ADMIN, PROFESSOR | tipo de dossiê (VOCAL protegido) |
| GET | `/api/dossies-vocais/catalogo?dossieTipoId=&categoriaCurso=` | ADMIN, PROFESSOR | seções/itens/conjuntos + listas de apoio do tipo |
| POST/PUT/DELETE | `/api/dossies-vocais/catalogo/secoes[/{id}]` | ADMIN, PROFESSOR | seção dinâmica |
| POST/PUT/DELETE | `/api/dossies-vocais/catalogo/itens[/{id}]` | ADMIN, PROFESSOR | parâmetro dinâmico |
| POST/PUT/DELETE | `/api/dossies-vocais/catalogo/conjuntos[/{id}]` | ADMIN, PROFESSOR | coluna da grade (ex.: Inicial) |
| GET | `/api/dossies-vocais` | ADMIN, PROFESSOR | lista dossiês visíveis (com tipo) |
| GET | `/api/dossies-vocais/aluno/{alunoId}` | ADMIN, PROFESSOR (escopo) | `opcoes` (tipo × curso do aluno) + `dossieId` se já existe |
| GET | `/api/dossies-vocais/{id}` | ADMIN, PROFESSOR (dono do curso) | dossiê completo |
| POST | `/api/dossies-vocais` | ADMIN, PROFESSOR (dono do curso) | cria `{ alunoId, projetoId, dossieTipoId? }` — tipo × categoria do curso |
| PUT | `/api/dossies-vocais/{id}` | ADMIN, PROFESSOR (dono do curso) | cabeçalho + grade (upsert) |
| DELETE | `/api/dossies-vocais/{id}` | ADMIN, PROFESSOR (dono do curso) | exclusão lógica |
| POST/PUT/DELETE | `/api/dossies-vocais/{id}/sessoes[/{sessaoId}]` | ADMIN, PROFESSOR (dono do curso) | acompanhamento por aula (seção 6) |

| Regra | Descrição |
| --- | --- |
| RN80 | Dossiê é documento pedagógico interno: o ALUNO nunca o vê (`403` em qualquer rota). |
| RN81 | O tipo é liberado pelo curso da **categoria** dele (`DossieTipo.CategoriaCurso`; hoje VOCAL → `Canto`); aluno vinculado ao curso (`AlunoProjetos`) ou matriculado em turma dele. Curso de outra categoria → `400`. |
| RN82 | ADMIN em qualquer curso; PROFESSOR dono/co-atuante/responsável pelo curso; outro curso → `403`. |
| RN83 | Conteúdo dinâmico (seções/parâmetros/conjuntos); remoção lógica; parâmetro novo por nome é semeado; célula vazia apaga o valor. |
| RN84 | Exclusão lógica da dossiê (`Ativo=false`); histórico preservado. |
| RN85 | Toda escrita auditada como recurso `DossieVocal`. |
| RN86 | Um dossiê ativo por (aluno, curso, tipo); `POST` repetido devolve o existente. |
| RN87 | Classificação vocal e autoavaliação são listas do catálogo (campo aceita "Outra" livre). |
| RN88 | PDF pela impressão do navegador com layout A4 dedicado (`@media print`), sem dependência externa. |
| RN89 | Tipo de dossiê é catálogo (`Codigo`, `CategoriaCurso`, `Disponivel`, `Ordem`); tipo sem formulário não aparece no "Novo dossiê"; VOCAL não pode ser removido. |
| RN90 | **+ Novo dossiê** lista 1 opção por (tipo disponível × curso do aluno): 1 opção → já selecionada; >1 (ex.: Canto e Teclado, se TECLADO estiver disponível) → gestor escolhe. |
| RN91–RN99 | **CRI-013**: tela **Tipos de dossiê** na rota `/app/dossies` (ADMIN/PROFESSOR) para criar tipos com **seções e itens livres** (nome, exposição ESCALA/MEDIDAS/REGISTROS, sugestões), editar o formulário de um tipo (substituição lógica), código único, seção exige ≥1 item, VOCAL protegido (`409`), e nada disso altera dossiês existentes nem o VOCAL. |

Frontend: rota `/app/dossies` (`professorGuard`, menu lateral **“Dossiê”** para ADMIN/PROFESSOR), botão
**“Tipos de dossiê”** no cabeçalho e botão no drawer de `/app/alunos`. Modal “Novo dossiê”: aluno → opções
(tipo × curso) com rádio; 1 opção vem selecionada. Componentes `pages/dossies/dossies.component.ts`,
`pages/dossies/dossie-tipos.component.ts` e `shared/autocomplete-input.component.ts`.

**Adicionar um novo tipo** (ex.: TECLADO) pela tela: `Tipos de dossiê` → **+ Novo tipo de dossiê** +
seções/itens; o tipo nasce com `Disponivel=true` quando tem formulário (ao menos uma seção com item).
A listagem `GET /tipos` também mostra o tipo sem formulário (`Disponivel=false`), que não aparece na
escolha do “Novo dossiê”.

---

## 5. Regras implementadas

| Regra | Onde |
| --- | --- |
| RN01 ADMIN vê tudo; PROFESSOR vê os seus; ALUNO vê o seu | filtro de escopo por claim em todos os `GET` |
| RN02 escopo vem do token, nunca do corpo | `ProfessorId`/`AlunoId` do JWT; `professorId` do DTO é ignorado |
| RN03 aluno só comenta público | serviço força `Visibilidade = Publico`; `403` se pedir `Privado` |
| RN04 privado só professor lê | projeção filtra `Visibilidade == Publico` quando claim ≠ PROFESSOR/ADMIN |
| RN05 aula para turma ou para alunos | `AulaAluno` vazio = turma |
| RN06 material com exatamente um conteúdo | validação `ArquivoFileId` XOR `UrlExterna` |
| RN07 arquivo sempre na Storage API | nenhum `IFormFile` no backend; só `Guid` |
| RN08 conversa só com aluno do professor | valida matrícula antes de enfileirar |
| RN09 auditoria em toda escrita | `ILogService.Create` + Serilog |
| RN10 exclusão lógica | `Ativo=false`; nenhum `DELETE` físico |
| RN80–RN99 dossiê | interno ao gestor · tipos de dossiê (VOCAL disponível; tipos novos com seções/itens livres) · conteúdo dinâmico · PDF (§4.6) |
| RN100–RN107 turmas | N turmas por curso · aluno uma vez por curso · gestão de turmas em `/app/aulas` (§4.7) |

---

## 6. Frontend

| Item | Detalhe |
| --- | --- |
| Rotas | `/workspace/projetos`, `/workspace/classes/:id`, `/workspace/aulas`, `/workspace/alunos`, `/workspace/conversations`, `/app/dossies` (CRI-012/CRI-013: dossiês + Tipos de dossiê) |
| Estado | `signals` (`aulas`, `aulaDrawerOpen`, `form`, `calendario`) |
| Materiais | upload via `StorageFilesService.uploadImage(...)` (já existe); YouTube/link por campo de URL |
| Exibição | imagem/PDF/vídeo por `publicImageUrl(fileId)`; YouTube por `iframe` com ID extraído |
| Calendário | grade mensal com as aulas da classe; ALUNO vê só as suas |
| Comentários | lista com filtro de visibilidade; campo de envio oculto para aluno em "privado" |
| Conversas | reaproveitar a tela e o serviço do `balcao-Intelligence` |
| Acessibilidade | `role="dialog"`, `aria-labelledby`, erros `role="alert"` |

---

## 7. Testes

### 7.1 Backend

| Caso | Verifica |
| --- | --- |
| professor lista aulas | só das suas classes |
| aluno lista aulas | só as destinadas a ele (turma ou explícita) |
| aluno tenta `POST` comentário privado | `403` |
| aluno lê comentários | nenhum `Privado` na resposta |
| professor lê comentários | inclui `Privado` |
| aula com `AulaAluno` | não aparece para os outros alunos |
| material sem conteúdo | `400` |
| material com `ArquivoFileId` e `UrlExterna` | `400` |
| aula duplicada na mesma data/classe | `409` |
| professor de outra classe acessando | `403` |
| dossiê: aluno lê/escreve | `403` (RN80) |
| dossiê: curso sem tipo disponível | `400` (RN81) |
| dossiê: professor de outro curso | `403` (RN82) |
| dossiê: tipo, disponibilidade e parâmetro/conjunto dinâmico | 28 casos em `DossieVocalTests` |
| tipos de dossiê com seções/itens livres (CRI-013) | 11 casos em `DossieTipoFormularioTests` |
| turmas: N por curso, aluno uma vez por curso, editar/desativar/elegíveis | 12 casos novos em `AlunoEClasseTests` |
| turmas: limite de alunos ou ilimitada (CRI-015) | 5 casos novos em `AlunoEClasseTests` |

### 7.2 Frontend + navegador

- `ng build` sem erros.
- Fluxo real: criar projeto → classe → matricular aluno → publicar aula com
  YouTube e PDF → aluno vê → aluno comenta → professor responde privado →
  aluno **não** vê o privado → calendário mostra a aula só para quem deve.

---

## 8. Definição de pronto

- [x] CRUD de projeto/classe/matrícula com escopo por professor.
- [x] Aula publicada para turma e para aluno individual.
- [x] Material por Storage API (imagem/PDF) e por link (YouTube).
- [x] Comentários com a regra de visibilidade testada nos dois lados.
- [x] Calendário filtrado por perfil.
- [x] Conversa inicia pela fila existente, só com aluno do professor.
- [x] `dotnet build`, `dotnet test` e `ng build` verdes.
- [x] Validação no navegador com evidência registrada em 8.1.
- [x] CI no GitHub Actions (`backend`: build + test com SQL Server de serviço;
  `frontend`: `npm ci` + `ng build`) em `.github/workflows/ci.yml`.

---

## 8.1 O que a validação no navegador revelou

Execução em 2026-12-07 contra o `docker-compose` local
(`http://127.0.0.1:4210`, API em `:5109`, SQL Server em `:14349`).

**Backend**

| Verificação | Resultado |
| --- | --- |
| `dotnet build class-room-Intelligence-api.slnx` | **0 warnings / 0 errors** (NU1902/NU1903 resolvidos — ver §8.1) |
| `dotnet test class-room-Intelligence.Tests` (SQL Server real, 31 casos) | 31 passaram |
| `scripts/test-api.ps1` (fluxo feliz) | 15/15 |
| `scripts/test-permissoes.ps1` (matriz de roles) | 20/20, incluindo RN03 e RN04 |

**Navegador (Chromium headless)**

| Tela | O que se viu |
| --- | --- |
| `/` (login) | formulário renderiza, 0 erros de console, 0 requisições falhas |
| `/app/inicio` | KPI de projetos/aulas e próximas aulas vindos da API real |
| `/app/projetos` · `/app/aulas` · `/app/calendario` · `/app/alunos` · `/app/usuarios` | todas montam, 0 erros de console |
| Aula detalhe (ADMIN) | 2 materiais (YouTube + PDF), comentário `PRIVADO` visível |
| Aula detalhe (**ALUNO**) | só o comentário público; **sem** badge `PRIVADO`, **sem** select `Privado (so professores)` |
| Aula detalhe (**PROFESSOR**) | comentário `PRIVADO` visível e opção de comentar privado disponível |
| Calendário (ALUNO) | aula aparece no dia correto da grade; nav sem Alunos/Usuarios |

O filtro de visibilidade foi provado **nos dois lados**, com o mesmo
registro `SECRETO-PRIVADO`: o aluno não o recebe da API nem o vê na tela; o
professor recebe e vê. Nenhum ajuste de código foi necessário nesta rodada —
permissões e auditoria já estavam corretas.

> Um efeito colateral de tempo: a primeira carga do dev-server levou de 13 a 30 s
> no headless (assets + JIT). A página monta; a espera foi longa, não é defeito.
> O `-wait` no login timing out em 30 s é o sintoma, não a causa.

**Pendências honestas**

- O `SESSION` de login é por `localStorage`; trocar de perfil no navegador exige
  limpar o storage — não há tela de "trocar usuário" (comportamento esperado).
- Os scripts de QA (`qa-ui-*.mjs`, `qa-ui-cenario.ps1`) e as capturas
  `qa-*.png` ficaram no workspace só como evidência; **removidos** antes de
  commitar (nenhum resquício no workspace).
- O `slnx` só listava API + Application; agora inclui Domain, Infrastructure e
  `class-room-Intelligence.Tests`. O antigo scaffold vazio
  `class-room-Intelligence.Test` (sem nenhum teste, referência a projeto
  inexistente) foi **removido** (`git rm`) — resta um único projeto de testes.
- `System.Security.Cryptography.Pkcs` vinha transitivamente (9.0.4) de
  `Microsoft.Data.SqlClient 6.1.1` → `Azure.Identity`, sem uso direto no código.
  Fixado explicitamente em **10.0.15** na Infrastructure: `dotnet build` passou
  a **0 warnings / 0 errors** (sem `NU1902/NU1903`) e os 31 testes continuam verdes.

---

## 9. Riscos

| Risco | Mitigação |
| --- | --- |
| Vídeo de aula acima de 5 MB | usar `Youtube`/`Link` ou elevar `RequestSizeLimit` na Storage API antes de prometer upload |
| Vazamento de comentário privado | filtro no servidor (nunca só no template) + teste de perfil ALUNO |
| Professor acessando aluno de outro | validação de matrícula em toda rota por `alunoId` |
| Mensagem do WhatsApp perdida | fila com retry e DLQ; nunca envio direto no controller |
| Aula editada após publicada | destinatários gravados na publicação; edição não reescreve histórico |
| Arquivo órfão na Storage | exclusão lógica da aula não apaga o arquivo; rotina de limpeza separada |

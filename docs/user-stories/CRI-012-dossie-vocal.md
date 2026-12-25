# Historia de Usuario — Dossie vocal do aluno (formulario dinamico)

**Produto:** Class Room Intelligence
**Epico:** Ensino — Acompanhamento pedagogico
**ID:** `CRI-012`
**Sprint sugerido:** 2 sprints
**Prioridade:** Alta (MoSCoW: Must)
**Estimativa:** 8 pontos (modelo dinamico + servico + API + UI de grade/autocomplete + migration + testes + docs)
**Depende de:** `CRI-001` (projetos/classes/alunos) · `CRI-004` (equipe do curso) · `CRI-011` (padrao de area do gestor)
**Documento de origem:** [`docs/educacao-vocal/Baixar Ficha de Evolução Vocal - Priscilla Brandão (.MD).md`](<../educacao-vocal/Baixar%20Ficha%20de%20Evolu%C3%A7%C3%A3o%20Vocal%20-%20Priscilla%20Brand%C3%A3o%20(.MD).md>)

---

## 1. Contexto

O professor precisa de um **dossie padrao de evolucao** por aluno, baseado na Ficha de Evolucao Vocal
(documento de origem). O menu e **"Dossie"** (generico): hoje so existe o tipo **VOCAL**, mas o sistema
e feito para ganhar outros tipos (ex.: **TECLADO**) sem mudar a estrutura. O dossie e um instrumento
**pedagogico interno**:

- so faz sentido para aluno em **curso da categoria correspondente** (hoje `Canto` -> tipo `VOCAL`);
- e criado e mantido por **ADMIN**, **professor** ou **responsavel pelo curso** do aluno;
- **nunca e exibido ao aluno** (documento de avaliacao do professor, nao uma ficha do aluno);
- pode ser **baixado como PDF** pelo gestor.

O **tipo de dossie** determina o **formulario** (secoes/parametros) e **quais cursos o liberam**
(`CategoriaCurso`). No **"+ Novo dossie"**, depois de escolher o aluno, o modal lista **uma opcao
por (tipo de dossie disponivel x curso do aluno)**:

- aluno em **um** curso compativel -> **unica opcao, ja selecionada**;
- aluno em **mais de um** curso/tipo disponivel (ex.: Canto **e** Teclado) -> **escolha entre as opcoes**;
- curso sem tipo disponivel (ex.: Teclado enquanto o dossie de teclado nao existe) -> **nao gera opcao**;
- aluno sem nenhum curso compativel -> mensagem, sem botao de criar.

O **modelo padrao** da Ficha e carregado automaticamente (semeadura idempotente) e serve de ponto
de partida — mas o gestor pode:

- **adicionar/remover parametros** em qualquer secao (ex.: "Vibrato controlado");
- **adicionar/remover colunas** da grade (ex.: "120 dias");
- **adicionar/remover secoes** inteiras;
- **definir sugestoes** de autocomplete por parametro.

---

## 2. Historia

> **Como** professor (ou ADMIN/responsavel pelo curso de canto), **quero** abrir o **menu "Dossie"**
> (generico, com tipos), clicar em **"+ Novo dossie"**, escolher o aluno e ver as **opcoes de tipo de
> dossie** que os cursos dele liberam (hoje so o **Vocal**), alternar entre um unico tipo ja selecionado
> ou escolher entre varios (ex.: aluno em Canto e Teclado), preencher uma grade flexivel
> (parametros x reavaliacoes), com autocomplete em cada campo, e baixar em PDF, **para que** eu
> acompanhe a evolucao do aluno sem depender de um formulario engessado e sem expor o documento ao aluno.

---

## 3. Fluxo

```
MENU "Dossie" -> [+ Novo dossie]   (modal: aluno -> tipo de dossie conforme os cursos do aluno)
        |
        v
/api/dossies-vocais/aluno/{alunoId}   (disponibilidade: opcoes tipo x curso + se ja existe)
        |
        |  aluno sem curso compativel -> mensagem, sem botao
        |  aluno em curso de canto    -> 1 opcao (VOCAL), ja selecionada
        |  aluno em canto + teclado   -> 2 opcoes (se o tipo TECLADO estiver disponivel); gestor escolhe
        v
POST /api/dossies-vocais { alunoId, projetoId, dossieTipoId }   (cria no curso/tipo)
        |
        v
DOSSIES (/app/dossies) -> documento (Ficha)
   cabecalho + secoes DINAMICAS (grade parametro x conjunto) + autoavaliacao + sessoes
        |
        +-- [Editar formulario]: adicionar/remover coluna, parametro e secao
        +-- [Baixar PDF]: impressao do layout A4 (documento sem barras de tela)
        +-- [Salvar dossie]: PUT /api/dossies-vocais/{id} (cabecalho + celulas)
```

---

## 4. Regras de negocio

| Regra    | Descricao                                                                                                                                                                                                                                                                                                                                                                                     | Onde                                                                             |
| -------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------- |
| **RN80** | O dossie e **documento pedagogico interno**: o **ALUNO nunca o ve**. Todo metodo do servico chama `GarantirGestor` (ALUNO -> 403) e o controller tem `[Authorize(Roles = "ADMIN,PROFESSOR")]`. No frontend, a rota usa `professorGuard` e a area de gestao nao oferece o dossie ao aluno.                                                                                                     | `DossieVocalService`, `DossiesVocaisController`, `app.routes.ts`                 |
| **RN81** | O tipo de dossie e **liberado** pelo curso da **categoria** dele (`DossieTipo.CategoriaCurso`): hoje `VOCAL` -> `Canto`. O aluno precisa estar vinculado ao curso (`AlunoProjetos` ativo) **ou** matriculado em turma do curso (`Matriculas` ativa). Curso de outra categoria -> 400 no `Criar`. | `DossieVocalService.CriarAsync`, `DisponibilidadeDoAlunoAsync` |
| **RN89** | O **tipo de dossie** e catalogo (`DossieTipos`: `Codigo`, `CategoriaCurso`, `Disponivel`, `Ordem`). Hoje so o **VOCAL** esta `Disponivel=true`; tipos novos podem ser cadastrados (`Disponivel=false` = sem formulario, nao aparece no Novo dossie) e promovidos depois. O `Codigo` VOCAL nao pode ser removido. | `DossieTipo`, `DossieVocalSeeder.SemearTiposAsync`, `/api/dossies-vocais/tipos` |
| **RN90** | O **"+ Novo dossie"** lista uma opcao por **(tipo disponivel x curso do aluno)**: uma so opcao -> ja selecionada; mais de uma (ex.: Canto e Teclado) -> o gestor escolhe. Criar valida tipo disponivel e categoria do curso = categoria do tipo. | `DisponibilidadeDoAlunoAsync`, `DossiesComponent` |
| **RN82** | Quem opera: **ADMIN** em qualquer curso; **PROFESSOR** dono, co-atuante ou responsavel pelo curso da dossie. Professor de outro curso -> 403.                                                                                                                                                                                                                                                 | `GarantirAcessoAoCursoAsync`, `Escopo.ProjetosVisiveis`                          |
| **RN83** | **Conteudo dinamico**: secoes, parametros (itens) e conjuntos (colunas) sao catálogo editavel; remocao e **logica** (`Ativo=false`). O valor da grade e upsert por `(aluno, conjunto, item)`; parametro novo enviado por **nome** e semeado na secao quando nao existe; celula com valor vazio apaga a linha; conjunto com valores nao pode ser removido; a grade exige ao menos um conjunto. | `DossieVocalService` (catalogo e `SalvarRespostasAsync`), `DossieVocalSeeder`    |
| **RN84** | Exclusao da dossie e **logica** (`Ativo=false`, RN10); o historico das respostas e sessoes fica.                                                                                                                                                                                                                                                                                              | `DossieVocalService.RemoverAsync`                                                |
| **RN85** | Toda escrita e **auditada** (RN09) como `Recurso = DossieVocal` no `AuditoriaMiddleware`.                                                                                                                                                                                                                                                                                                     | `AuditoriaMiddleware.DescreverRota`                                              |
| **RN86** | Um dossie **ativo por (aluno, curso, tipo)**; `POST` repetido devolve o existente em vez de duplicar. | `DossieVocalService.CriarAsync` |
| **RN87** | A **autoavaliacao** (5 perguntas do documento) e a **classificacao vocal** sao listas de opcoes do catalogo (retornadas em `classificacoesVocais` e `perguntasAutoavaliacao`); o campo aceita "Outra" texto livre.                                                                                                                                                                            | `DossieCatalogoDto`                                                              |
| **RN88** | **PDF**: o documento tem layout de impressao dedidado (`@media print`) — botoes e editor saem, a folha fica limpa em A4. Sem dependencia externa: usa a impressao do navegador (Salvar como PDF).                                                                                                                                                                                             | `dossies.component.ts` (`imprimir()`)                                            |

---

## 5. Contrato de API

Base: `/api/dossies-vocais` — `[Authorize(Roles = "ADMIN,PROFESSOR")]`. Escopo do token (RN02);
nenhum `alunoId`/`professorId` vem do corpo.

### 5.1 Tipos de dossie (menu genérico "Dossie")

| Metodo | Rota | Descricao |
| ------ | ---- | --------- |
| GET    | `/tipos?somenteDisponiveis=` | tipos ativos; `true` = so os que tem formulario |
| POST   | `/tipos` | cadastra `{ codigo, nome, tituloDocumento?, descricao?, categoriaCurso, disponivel, ordem? }` |
| PUT    | `/tipos/{id}` | edita (inclusive `disponivel`) |
| DELETE | `/tipos/{id}` | desativa (VOCAL protegido; com dossies ativos -> 409) |

### 5.2 Catalogo dinamico

| Metodo | Rota | Descricao |
| ------ | ---- | --------- |
| GET    | `/catalogo?dossieTipoId=&categoriaCurso=` | secoes (com itens e sugestoes), conjuntos e listas de apoio do tipo |
| POST   | `/catalogo/secoes`         | adiciona secao `{ nome, descricao?, tipo?, ordem? }`                   |
| PUT    | `/catalogo/secoes/{id}`    | edita secao                                                            |
| DELETE | `/catalogo/secoes/{id}`    | remove secao (logico)                                                  |
| POST   | `/catalogo/itens`          | adiciona parametro `{ secaoId, nome, descricao?, sugestoes?, ordem? }` |
| PUT    | `/catalogo/itens/{id}`     | edita parametro                                                        |
| DELETE | `/catalogo/itens/{id}`     | remove parametro (logico)                                              |
| POST   | `/catalogo/conjuntos`      | adiciona coluna `{ nome, ordem? }`                                     |
| PUT    | `/catalogo/conjuntos/{id}` | edita coluna                                                           |
| DELETE | `/catalogo/conjuntos/{id}` | remove coluna (sem valores)                                            |

`tipo` de secao: `ESCALA` (1..5/N/A) · `MEDIDAS` (valor livre) · `REGISTROS` (grave/aguda).

### 5.3 Dossies

| Metodo | Rota | Descricao |
| ------ | ---- | --------- |
| GET    | `/` | lista dossies visiveis (`?projetoId=&alunoId=`), com `tipoCodigo`/`tipoNome` |
| GET    | `/aluno/{alunoId}` | disponibilidade: `opcoes` (tipo x curso, com `dossieId` se ja existe) + `cursosCanto` |
| GET    | `/{id}` | dossie completo (cabecalho, tipo, grade, sessoes) |
| POST   | `/` | cria `{ alunoId, projetoId, dossieTipoId? }` (RN81/RN86/RN90) |
| PUT    | `/{id}`                    | salva cabecalho + respostas da grade (upsert)                |
| DELETE | `/{id}`                    | exclui logicamente (RN84)                                    |
| POST   | `/{id}/sessoes`            | adiciona linha de acompanhamento (secao 6)                   |
| PUT    | `/{id}/sessoes/{sessaoId}` | edita sessao                                                 |
| DELETE | `/{id}/sessoes/{sessaoId}` | remove sessao                                                |

Corpo do `PUT` (`DossieVocalRequestDto`):

```jsonc
{
  "nome": "Priscilla Brandao",
  "idade": "24",
  "dataAvaliacao": "2026-12-01",
  "experienciaMusical": "Coral por 1-2 anos",
  "estiloMusical": "MPB",
  "dificuldadeRelatada": "...",
  "objetivosVocais": "...",
  "classificacaoVocal": "Mezzo-soprano",
  "classificacaoVocalOutra": null,
  "timbrePassagem": "...",
  "reavaliacao30": "2027-01-01",
  "autoSenteFacilidade": "Sim",
  "principaisAvancos": "...",
  "respostas": [
    {
      "secaoId": "…",
      "itemId": "…",
      "itemNome": "Afinacao",
      "conjuntoId": "…",
      "valor": "3",
    },
    {
      "secaoId": "…",
      "itemNome": "Vibrato controlado",
      "conjuntoId": "…",
      "valor": "2",
    },
  ],
}
```

### 5.4 Erros

| Caso                                         | HTTP          |
| -------------------------------------------- | ------------- |
| ALUNO em qualquer rota (inclusive GET)       | `403`         |
| professor de outro curso                     | `403`         |
| aluno fora do curso                          | `403` (criar) |
| curso sem tipo de dossie disponivel (categoria sem tipo) | `400` |
| tipo escolhido nao disponivel / categoria do curso diferente do tipo | `400`/`409` |
| parametro/secao/conjunto duplicado na dossie | `409`         |
| conjunto com valores (nao pode remover)      | `409`         |
| dossie inexistente/inativa                   | `404`         |

---

## 6. Frontend

| Item                 | Detalhe                                                                                                                                                                 |
| -------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Rotas                | `/app/dossies` (`professorGuard`, **menu "Dossie"** generico) + botao no drawer de `/app/alunos` |
| Acesso pelo aluno    | drawer de `/app/alunos` mostra o bloco "Dossie" com o estado e o botao Criar/Abrir |
| Modal Novo dossie    | selects/radios: aluno -> opcoes (tipo x curso) do aluno; 1 opcao vem selecionada, >1 o gestor escolhe |
| Componentes          | `pages/dossies/dossies.component.ts`, `shared/autocomplete-input.component.ts`                                                                                          |
| Autocomplete         | combobox ARIA (`role=combobox`, `aria-expanded`, `aria-activedescendant`, `listbox`/`option`), filtro sem caixa/acento, setas ↑↓, Enter, Esc; **texto livre** permitido |
| Grade                | linhas = parametros da secao; colunas = conjuntos do catalogo; celula = `app-autocomplete-input`                                                                        |
| Editor do formulario | adiciona/remove coluna, parametro (com sugestoes CSV) e secao; alteracoes valem para todos os dossies                                                                   |
| PDF                  | `window.print()` sobre o documento com `@media print` (cabecalho do app e controles ocultos)                                                                            |
| Estado               | `signals` (`dossies`, `dossie`, `catalogo`, `cab`, `celulas`, `sessoes`, `disponibilidade`)                                                                             |

### 6.1 Autocomplete e "selects autoincrementais"

O pedido do usuario foi atendido em duas frentes:

1. **Nada e fixo no formulario.** Toda a grade vem do catalogo (secoes/itens/conjuntos) e e
   editavel na tela — os parametros do documento de origem e as medidas como
   "Tempo maximo de fonacao (s)" sao **linhas do catalogo**, nao texto cravado no template.
2. **Todo campo com opcoes tem autocomplete** (`input` + lista filtrada): a escala 1..5/N/A,
   os valores de esforco/fadiga 0..10, os registros (grave/aguda), a classificacao vocal, a
   autoavaliacao, os campos de sessao (objetivo, exercicios, resposta vocal, orientacoes) e
   os proprios parametros ao adicionar um item novo.
3. **Adicionar linha/coluna/celula = "auto-incremental"**: um parametro novo vira linha e
   recebe valor na grade viva; um conjunto novo vira coluna sem perder o que ja foi preenchido;
   a celula e gravada por upsert (linha/unidade de dado, nao formulario).

---

## 7. Testes

### 7.1 Backend (`class-room-Intelligence.Tests/DossieVocalTests.cs` — 28 casos)

| Caso                                                | Verifica                                                                                     |
| --------------------------------------------------- | -------------------------------------------------------------------------------------------- |
| catalogo traz o modelo da ficha                     | 4 conjuntos, secoes `ESCALA`/`MEDIDAS`/`REGISTROS`, 15 parametros, sugestoes de autocomplete |
| semear duas vezes nao duplica                       | idempotencia do modelo                                                                       |
| gestor adiciona parametro novo                      | item novo vira linha no catalogo, com sugestoes                                              |
| parametro duplicado e conflito                      | 409                                                                                          |
| gestor adiciona conjunto                            | coluna nova sem perder a grade                                                               |
| conjunto com valores nao pode ser removido          | 409                                                                                          |
| gestor adiciona secao                               | secao nova no catalogo                                                                       |
| curso que nao e de canto nao libera                 | 400 + `dossieLiberado = false`                                                               |
| aluno em curso de canto tem dossie liberado         | disponibilidade                                                                              |
| aluno criado no curso de canto gera dossie          | cabecalho com nome/categoria                                                                 |
| criar duas vezes devolve o mesmo                    | RN86                                                                                         |
| aluno vinculado ao curso sem turma ainda tem dossie | `AlunoProjetos` basta                                                                        |
| aluno fora do curso nao tem dossie                  | 403                                                                                          |
| aluno nao le o proprio dossie                       | 403 em Obter/Listar/Catalogo/Disponibilidade/Atualizar/CriarSecao (RN80)                     |
| professor de outro curso nao abre                   | 403 (RN82)                                                                                   |
| admin opera qualquer curso de canto                 | 200                                                                                          |
| grade grava upsert e le de volta                    | celula por (secao, item, conjunto)                                                           |
| celula com parametro nomeado novo semeia o item     | RN83                                                                                         |
| celula com valor vazio limpa a celula               | remocao do valor                                                                             |
| sessao entra, edita e sai                           | secao 6                                                                                      |
| exclusao e logica e mantem historico                | RN84/RN10                                                                                    |
| tipos: VOCAL disponivel, filtro so disponiveis | RN89 (tipo sem formulario nao aparece na escolha) |
| aluno com 1 curso de canto -> 1 opcao | disponibilidade |
| aluno em canto + teclado sem tipo de teclado disponivel -> so 1 opcao | RN90 |
| tipo de teclado disponivel inicializa opcao e vale no criar | RN90 |
| tipo escolhido que nao combina com o curso -> 400 | RN90 |
| tipo sem formulario nao tem catalogo | 409 |
| VOCAL nao pode ser removido | RN89 |

### 7.2 Validacao manual / navegador

- `dotnet build` 0 warnings / 0 errors.
- `dotnet test`: 167/167 (21 + 7 novos de tipos).
- `ng build`: OK.
- API real (`scripts/qa-dossie-tipos.ps1`): aluno em Canto+Teclado, disponibilidade com 1 opcao (VOCAL),
  criacao 201, Teclado 400, ALUNO 403.
- Navegador (Chromium headless): menu "Dossie", modal "Novo dossie" com 1 opcao (ja marcada) e
  com 2 opcoes (tipo VOCAL + tipo TECLADO disponivel) -> escolha do gestor.
- Ver a §8 para o resultado da verificacao no navegador desta entrega.

---

## 8. Evidencia desta entrega

| Verificacao                                     | Resultado                                                                                                                                                |
| ----------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `dotnet build class-room-Intelligence-api.slnx` | **0 warnings / 0 errors**                                                                                                                                |
| `dotnet test` (SQL Server real)                 | **167/167** (28 em `DossieVocalTests`)                                                                                                                   |
| `ng build --configuration development`          | **OK**                                                                                                                                                   |
| Migrations                                      | `DossieVocal` + `DossieTipos` (tabela `DossieTipos`; `DossieTipoId` em `DossieVocais`/`DossieVocalSecoes`)                                              |
| API real (`scripts/qa-dossie-tipos.ps1`)        | 1 opcao (VOCAL/Canto); teclado sem opcao; criar 201 com `tipoCodigo=VOCAL`; teclado 400; aluno 403                                                  |
| Navegador (Chromium headless)                   | menu **Dossie**; modal **Novo dossie**: 1 opcao ja selecionada; com tipo TECLADO disponivel, 2 opcoes para o aluno em Canto+Teclado |

### 8.1 Validacao no navegador (executada)

Execucao em 2026-12-22 contra o `docker-compose` local (`http://127.0.0.1:4210`, API `:5109`):

- login ADMIN -> menu lateral mostra **"Dossie"** (sem "vocal");
- `+ Novo dossie` -> aluno em curso de canto -> **1 opcao** (Dossie vocal / Canto), **ja marcada**;
- aluno em Canto + Teclado, com o tipo `TECLADO_QA` disponivel -> **2 opcoes** (Vocal com badge "ja existe" e
  Dossie de teclado) e o gestor escolhe (nenhuma previa selecionada);
- screenshot do modal conferido visualmente.

Scripts de QA usados: `scripts/qa-dossie-tipos.ps1` (API) e `scripts/qa-ui-dossie-tipos.mjs` (browser).

> Nota: o tipo temporario `TECLADO_QA` foi removido ao fim do teste (DELETE logico).

---

## 9. Arquivos

| Camada         | Arquivos                                                                                                                                                                                                               |
| -------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Domain         | `Entities/ClassRoom/DossieVocal.cs` (entidades + `DossieVocalModelo`), `Entities/ClassRoom/Projeto.cs` (`Canto` em `CategoriasConhecidas`)                                                                             |
| Application    | `Dtos/Dtos.cs` (bloco `DOSSIE VOCAL`), `Interfaces/IServices.cs` (`IDossieVocalService`)                                                                                                                               |
| Infrastructure | `Services/DossieVocalService.cs`, `Services/DossieVocalSeeder.cs`, `Persistence/ClassRoomDbContext.cs` (6 `DbSet` + config), `Persistence/Migrations/*DossieVocal*`, `Services/AuditoriaMiddleware.cs` (`DossieVocal`) |
| API            | `Controllers/DossieVocaisController.cs`, `Program.cs` (DI)                                                                                                                                                             |
| Testes         | `class-room-Intelligence.Tests/DossieVocalTests.cs` (21 casos), `Cenario.cs` (limpeza do banco de teste)                                                                                                               |
| Frontend       | `core/models.ts`, `core/api.service.ts`, `shared/autocomplete-input.component.ts`, `pages/dossies/dossies.component.ts`, `app.routes.ts`, `shell/shell.component.ts`, `pages/alunos/alunos.component.ts`               |
| Docs           | este arquivo + `docs/feature/FEATURE-class-room-intelligence.md` (secao 4.6/10)                                                                                                                                        |

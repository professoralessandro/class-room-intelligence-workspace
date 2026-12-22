# Historia de Usuario — Dossie vocal do aluno (formulario dinamico)

**Produto:** Class Room Intelligence
**Epico:** Ensino — Acompanhamento pedagogico
**ID:** `CRI-012`
**Sprint sugerido:** 2 sprints
**Prioridade:** Alta (MoSCoW: Must)
**Estimativa:** 8 pontos (modelo dinamico + servico + API + UI de grade/autocomplete + migration + testes + docs)
**Depende de:** `CRI-001` (projetos/classes/alunos) · `CRI-004` (equipe do curso) · `CRI-011` (padrao de area do gestor)
**Documento de origem:** [`docs/educacao-vocal/Baixar Ficha de Evolução Vocal - Priscilla Brandão (.MD).md`](../educacao-vocal/Baixar%20Ficha%20de%20Evolu%C3%A7%C3%A3o%20Vocal%20-%20Priscilla%20Brand%C3%A3o%20(.MD).md)

---

## 1. Contexto

O professor de canto precisa de um **dossie padrao de evolucao vocal** por aluno, baseado na Ficha de
Evolucao Vocal (documento de origem). O dossie e um instrumento **pedagogico interno**:

- so faz sentido para aluno em **curso de canto** (modalidade `Canto`);
- e criado e mantido por **ADMIN**, **professor** ou **responsavel pelo curso** do aluno;
- **nunca e exibido ao aluno** (documento de avaliacao do professor, nao uma ficha do aluno);
- pode ser **baixado como PDF** pelo gestor.

O documento de origem traz listas fixas (parametros, medidas, registros, classificacao vocal,
autoavaliacao) em formato de formulario estatico. A regra de produto desta historia e que
**nada disso seja estatico**: o conteudo do formulario e **catalogo editavel** e a resposta da
grade e **celula a celula**, com **autocomplete** em todo campo que tem sugestoes.

O **modelo padrao** da Ficha e carregado automaticamente (semeadura idempotente) e serve de ponto
de partida — mas o gestor pode:

- **adicionar/remover parametros** em qualquer secao (ex.: "Vibrato controlado");
- **adicionar/remover colunas** da grade (ex.: "120 dias");
- **adicionar/remover secoes** inteiras;
- **definir sugestoes** de autocomplete por parametro.

---

## 2. Historia

> **Como** professor (ou ADMIN/responsavel pelo curso de canto), **quero** abrir o dossie vocal de
> um aluno matriculado em um curso de canto e preencher a evolucao vocal com uma grade flexivel
> (parametros x reavaliacoes), com autocomplete em cada campo e baixar em PDF, **para que** eu
> acompanhe a evolucao do aluno sem depender de um formulario engessado e sem expor o documento
> ao aluno.

---

## 3. Fluxo

```
ALUNOS -> card do aluno -> drawer -> [Criar dossie vocal] / [Abrir dossie vocal]
        |
        v
/api/dossies-vocais/aluno/{alunoId}   (disponibilidade: cursos de CANTO + se ja existe)
        |
        |  aluno sem curso de canto -> badge "Somente cursos de canto", SEM botao
        |  aluno em curso de canto   -> botao + modal "Novo dossie"
        v
POST /api/dossies-vocais { alunoId, projetoId }   (da o dossie no curso de canto)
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

| Regra | Descricao | Onde |
| --- | --- | --- |
| **RN80** | O dossie e **documento pedagogico interno**: o **ALUNO nunca o ve**. Todo metodo do servico chama `GarantirGestor` (ALUNO -> 403) e o controller tem `[Authorize(Roles = "ADMIN,PROFESSOR")]`. No frontend, a rota usa `professorGuard` e a area de gestao nao oferece o dossie ao aluno. | `DossieVocalService`, `DossiesVocaisController`, `app.routes.ts` |
| **RN81** | O dossie so e **liberado para curso de CANTO**: `Projeto.Categoria = "Canto"` (sem caixa). O aluno precisa estar **vinculado ao curso** (`AlunoProjetos` ativo) **ou matriculado em alguma turma do curso** (`Matriculas` ativa). Curso de outra modalidade -> 400 no `Criar`; a disponibilidade retorna `dossieLiberado = false`. | `DossieVocalService.CriarAsync`, `DisponibilidadeDoAlunoAsync`, `EhCursoDeCanto` |
| **RN82** | Quem opera: **ADMIN** em qualquer curso; **PROFESSOR** dono, co-atuante ou responsavel pelo curso da dossie. Professor de outro curso -> 403. | `GarantirAcessoAoCursoAsync`, `Escopo.ProjetosVisiveis` |
| **RN83** | **Conteudo dinamico**: secoes, parametros (itens) e conjuntos (colunas) sao catálogo editavel; remocao e **logica** (`Ativo=false`). O valor da grade e upsert por `(aluno, conjunto, item)`; parametro novo enviado por **nome** e semeado na secao quando nao existe; celula com valor vazio apaga a linha; conjunto com valores nao pode ser removido; a grade exige ao menos um conjunto. | `DossieVocalService` (catalogo e `SalvarRespostasAsync`), `DossieVocalSeeder` |
| **RN84** | Exclusao da dossie e **logica** (`Ativo=false`, RN10); o historico das respostas e sessoes fica. | `DossieVocalService.RemoverAsync` |
| **RN85** | Toda escrita e **auditada** (RN09) como `Recurso = DossieVocal` no `AuditoriaMiddleware`. | `AuditoriaMiddleware.DescreverRota` |
| **RN86** | Um dossie **ativo por (aluno, curso)**; `POST` repetido devolve o existente em vez de duplicar. | `DossieVocalService.CriarAsync` |
| **RN87** | A **autoavaliacao** (5 perguntas do documento) e a **classificacao vocal** sao listas de opcoes do catalogo (retornadas em `classificacoesVocais` e `perguntasAutoavaliacao`); o campo aceita "Outra" texto livre. | `DossieCatalogoDto` |
| **RN88** | **PDF**: o documento tem layout de impressao dedidado (`@media print`) — botoes e editor saem, a folha fica limpa em A4. Sem dependencia externa: usa a impressao do navegador (Salvar como PDF). | `dossies.component.ts` (`imprimir()`) |

---

## 5. Contrato de API

Base: `/api/dossies-vocais` — `[Authorize(Roles = "ADMIN,PROFESSOR")]`. Escopo do token (RN02);
nenhum `alunoId`/`professorId` vem do corpo.

### 5.1 Catalogo dinamico

| Metodo | Rota | Descricao |
| --- | --- | --- |
| GET | `/catalogo` | secoes (com itens e sugestoes), conjuntos e listas de apoio |
| POST | `/catalogo/secoes` | adiciona secao `{ nome, descricao?, tipo?, ordem? }` |
| PUT | `/catalogo/secoes/{id}` | edita secao |
| DELETE | `/catalogo/secoes/{id}` | remove secao (logico) |
| POST | `/catalogo/itens` | adiciona parametro `{ secaoId, nome, descricao?, sugestoes?, ordem? }` |
| PUT | `/catalogo/itens/{id}` | edita parametro |
| DELETE | `/catalogo/itens/{id}` | remove parametro (logico) |
| POST | `/catalogo/conjuntos` | adiciona coluna `{ nome, ordem? }` |
| PUT | `/catalogo/conjuntos/{id}` | edita coluna |
| DELETE | `/catalogo/conjuntos/{id}` | remove coluna (sem valores) |

`tipo` de secao: `ESCALA` (1..5/N/A) · `MEDIDAS` (valor livre) · `REGISTROS` (grave/aguda).

### 5.2 Dossies

| Metodo | Rota | Descricao |
| --- | --- | --- |
| GET | `/` | lista dossies visiveis (`?projetoId=&alunoId=`) |
| GET | `/aluno/{alunoId}` | disponibilidade do aluno: cursos de canto + dossie existente |
| GET | `/{id}` | dossie completo (cabecalho, grade, sessoes) |
| POST | `/` | cria `{ alunoId, projetoId }` (RN81/RN86) |
| PUT | `/{id}` | salva cabecalho + respostas da grade (upsert) |
| DELETE | `/{id}` | exclui logicamente (RN84) |
| POST | `/{id}/sessoes` | adiciona linha de acompanhamento (secao 6) |
| PUT | `/{id}/sessoes/{sessaoId}` | edita sessao |
| DELETE | `/{id}/sessoes/{sessaoId}` | remove sessao |

Corpo do `PUT` (`DossieVocalRequestDto`):

```jsonc
{
  "nome": "Priscilla Brandao", "idade": "24", "dataAvaliacao": "2026-12-01",
  "experienciaMusical": "Coral por 1-2 anos", "estiloMusical": "MPB",
  "dificuldadeRelatada": "...", "objetivosVocais": "...",
  "classificacaoVocal": "Mezzo-soprano", "classificacaoVocalOutra": null,
  "timbrePassagem": "...", "reavaliacao30": "2027-01-01",
  "autoSenteFacilidade": "Sim", "principaisAvancos": "...",
  "respostas": [
    { "secaoId": "…", "itemId": "…", "itemNome": "Afinacao", "conjuntoId": "…", "valor": "3" },
    { "secaoId": "…", "itemNome": "Vibrato controlado", "conjuntoId": "…", "valor": "2" }
  ]
}
```

### 5.3 Erros

| Caso | HTTP |
| --- | --- |
| ALUNO em qualquer rota (inclusive GET) | `403` |
| professor de outro curso | `403` |
| aluno fora do curso de canto | `403` (criar) |
| curso que nao e de canto | `400` |
| parametro/secao/conjunto duplicado na dossie | `409` |
| conjunto com valores (nao pode remover) | `409` |
| dossie inexistente/inativa | `404` |

---

## 6. Frontend

| Item | Detalhe |
| --- | --- |
| Rotas | `/app/dossies` (`professorGuard`) + entrada no menu lateral para ADMIN/PROFESSOR |
| Acesso pelo aluno | drawer de `/app/alunos` mostra o bloco "Dossie vocal" com o estado (liberado / somente canto) e o botao Criar/Abrir |
| Componentes | `pages/dossies/dossies.component.ts`, `shared/autocomplete-input.component.ts` |
| Autocomplete | combobox ARIA (`role=combobox`, `aria-expanded`, `aria-activedescendant`, `listbox`/`option`), filtro sem caixa/acento, setas ↑↓, Enter, Esc; **texto livre** permitido |
| Grade | linhas = parametros da secao; colunas = conjuntos do catalogo; celula = `app-autocomplete-input` |
| Editor do formulario | adiciona/remove coluna, parametro (com sugestoes CSV) e secao; alteracoes valem para todos os dossies |
| PDF | `window.print()` sobre o documento com `@media print` (cabecalho do app e controles ocultos) |
| Estado | `signals` (`dossies`, `dossie`, `catalogo`, `cab`, `celulas`, `sessoes`, `disponibilidade`) |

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

### 7.1 Backend (`class-room-Intelligence.Tests/DossieVocalTests.cs` — 21 casos)

| Caso | Verifica |
| --- | --- |
| catalogo traz o modelo da ficha | 4 conjuntos, secoes `ESCALA`/`MEDIDAS`/`REGISTROS`, 15 parametros, sugestoes de autocomplete |
| semear duas vezes nao duplica | idempotencia do modelo |
| gestor adiciona parametro novo | item novo vira linha no catalogo, com sugestoes |
| parametro duplicado e conflito | 409 |
| gestor adiciona conjunto | coluna nova sem perder a grade |
| conjunto com valores nao pode ser removido | 409 |
| gestor adiciona secao | secao nova no catalogo |
| curso que nao e de canto nao libera | 400 + `dossieLiberado = false` |
| aluno em curso de canto tem dossie liberado | disponibilidade |
| aluno criado no curso de canto gera dossie | cabecalho com nome/categoria |
| criar duas vezes devolve o mesmo | RN86 |
| aluno vinculado ao curso sem turma ainda tem dossie | `AlunoProjetos` basta |
| aluno fora do curso nao tem dossie | 403 |
| aluno nao le o proprio dossie | 403 em Obter/Listar/Catalogo/Disponibilidade/Atualizar/CriarSecao (RN80) |
| professor de outro curso nao abre | 403 (RN82) |
| admin opera qualquer curso de canto | 200 |
| grade grava upsert e le de volta | celula por (secao, item, conjunto) |
| celula com parametro nomeado novo semeia o item | RN83 |
| celula com valor vazio limpa a celula | remocao do valor |
| sessao entra, edita e sai | secao 6 |
| exclusao e logica e mantem historico | RN84/RN10 |

### 7.2 Validacao manual / navegador

- `dotnet build` 0 warnings / 0 errors.
- `dotnet test`: 160/160 (139 existentes + 21 novos).
- `ng build`: OK.
- Ver a §8 para o resultado da verificacao no navegador desta entrega.

---

## 8. Evidencia desta entrega

| Verificacao | Resultado |
| --- | --- |
| `dotnet build class-room-Intelligence-api.slnx` | **0 warnings / 0 errors** |
| `dotnet test` (SQL Server real) | **160/160** (21 novos em `DossieVocalTests`) |
| `ng build --configuration development` | **OK** |
| Migration | `DossieVocal` (6 tabelas: `DossieVocais`, `DossieVocalSecoes`, `DossieVocalItens`, `DossieVocalConjuntos`, `DossieVocalRespostas`, `DossieVocalSessoes`) |
| Navegador (Chromium headless) | ver item "Pendencia" abaixo |

### 8.1 Pendencia honesta — validacao no navegador

O `docker compose` (que serve a API em `:5109`, o frontend em `:4210` e o SQL Server em `:14349`)
**nao estava ativo** quando a entrega foi fechada: o Docker Desktop do host nao respondeu
(`docker ps` -> cannot connect; o `docker compose up -d --build` nao subiu). A suite de testes
de integracao rodou **antes** de o daemon cair (contra o SQL Server real em `127.0.0.1:14349`),
mas a validacao visual do fluxo no navegador **nao foi executada** nesta rodada.

Para repetir a validacao quando o compose estiver no ar:

```powershell
docker compose up -d --build          # API aplica a migration no start (MigrateAsync)
node <skill-dir>/browser.mjs http://127.0.0.1:4210 --screenshot qa-dossie.png
# login ADMIN -> Alunos -> aluno de curso Canto -> Criar dossie vocal
# conferir: grade dinamica, autocomplete, adicionar parametro/coluna, Baixar PDF
```

---

## 9. Arquivos

| Camada | Arquivos |
| --- | --- |
| Domain | `Entities/ClassRoom/DossieVocal.cs` (entidades + `DossieVocalModelo`), `Entities/ClassRoom/Projeto.cs` (`Canto` em `CategoriasConhecidas`) |
| Application | `Dtos/Dtos.cs` (bloco `DOSSIE VOCAL`), `Interfaces/IServices.cs` (`IDossieVocalService`) |
| Infrastructure | `Services/DossieVocalService.cs`, `Services/DossieVocalSeeder.cs`, `Persistence/ClassRoomDbContext.cs` (6 `DbSet` + config), `Persistence/Migrations/*DossieVocal*`, `Services/AuditoriaMiddleware.cs` (`DossieVocal`) |
| API | `Controllers/DossieVocaisController.cs`, `Program.cs` (DI) |
| Testes | `class-room-Intelligence.Tests/DossieVocalTests.cs` (21 casos), `Cenario.cs` (limpeza do banco de teste) |
| Frontend | `core/models.ts`, `core/api.service.ts`, `shared/autocomplete-input.component.ts`, `pages/dossies/dossies.component.ts`, `app.routes.ts`, `shell/shell.component.ts`, `pages/alunos/alunos.component.ts` |
| Docs | este arquivo + `docs/feature/FEATURE-class-room-intelligence.md` (secao 4.6/10) |

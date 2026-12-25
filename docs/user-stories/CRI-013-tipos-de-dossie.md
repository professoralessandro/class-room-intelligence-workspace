# Historia de Usuario — Criacao de Tipos de Dossie (sessoes e itens livres)

**Produto:** Class Room Intelligence
**Epico:** Ensino — Acompanhamento pedagogico
**ID:** `CRI-013`
**Sprint sugerido:** 1 sprint
**Prioridade:** Alta (MoSCoW: Must)
**Estimativa:** 5 pontos (API de formulario do tipo + tela de Tipos + testes + validacao no navegador + docs)
**Depende de:** `CRI-012` (dossie, secoes/itens e tipos de dossie)

---

## 1. Contexto

A `CRI-012` entregou o **menu "Dossie"** generico com **tipos de dossie** (`DossieTipos`): hoje so o
**VOCAL** (Ficha de Evolucao Vocal) esta disponivel, e um tipo diz qual **categoria de curso** o libera
(VOCAL -> `Canto`). Faltava ao gestor **criar novos tipos pela tela**, com o **seu** formulario.

Esta historia entrega a tela **"Tipos de dossie"** dentro da rota `/app/dossies`:

- um **botao novo** no cabecalho da tela de Dossies, acessivel a **ADMIN e PROFESSOR** (o servidor
  responde `403` para ALUNO — RN80 continua);
- o gestor cria um tipo com **nome, codigo, categoria de curso, titulo do documento e descricao**;
- e monta o **formulario do tipo** com **total liberdade**: nomeia as **sessoes** (secoes), escolhe
  **o que cada sessao expoe** (`ESCALA` 1..5/N/A, `MEDIDAS` texto livre, `REGISTROS` grave/aguda) e
  os **itens** de cada sessao (nome, instrucao e sugestoes de autocomplete), na ordem que quiser;
- pode **editar o formulario** de um tipo existente (substituicao logica — nada e apagado);
- **nao altera dossies existentes** e **nao altera o VOCAL**: o formulario do VOCAL e editado na
  propria dossie (RN83), nao por esta tela.

---

## 2. Historia

> **Como** ADMIN ou PROFESSOR, **quero** uma tela de **Tipos de dossie** na rota `/app/dossies` para
> criar um tipo novo (ex.: "Dossie de teclado") com as **minhas** sessoes e os **meus** itens, com
> nomes livres e o tipo de exposicao que eu escolher, **para que** eu tenha dossies para outras
> modalidades sem mexer nos dossies existentes.

---

## 3. Fluxo

```
/app/dossies -> [Tipos de dossie]  (botao no cabecalho, ADMIN/PROFESSOR)
        |
        v
TIPOS DE DOSSIE  (lista: VOCAL = Tipo base; demais tipos com Editar formulario)
        |
        +-- [+ Novo tipo de dossie] -> drawer "Novo tipo de dossie"
        |     dados do tipo: nome, codigo, categoria do curso (select/combo livre),
        |                    titulo do documento, descricao, disponibilizar no "+ Novo dossie"
        |     sessoes: [nome, o que expoe (ESCALA|MEDIDAS|REGISTROS), instrucao]
        |              + itens: [nome, sugestoes (autocomplete), instrucao]  (+/- e mover ↑ ↓)
        |     POST /api/dossies-vocais/tipos/com-formulario  -> 200 DossieTipoDto
        |
        +-- [Editar formulario] -> PUT /api/dossies-vocais/tipos/{id}/formulario
                                     (substitui logicamente; dossies ja preenchidos ficam)
        |
        v
"+ Novo dossie" (tela de Dossies) passa a oferecer o tipo novo para alunos de
curso da categoria escolhida (ex.: Teclado)
```

---

## 4. Regras de negocio

| Regra | Descricao | Onde |
| --- | --- | --- |
| **RN91** | So **ADMIN ou PROFESSOR** cria/edita tipo e formulario. ALUNO -> `403` (RN80). A rota `/app/dossies` ja e `professorGuard`. | `Escopo.GarantirGestor`, `DossiesVocaisController` |
| **RN92** | O tipo novo tem **codigo unico** (normalizado MAIUSCULO com `_`); duplicado -> `409`. | `CriarTipoComFormularioAsync` |
| **RN93** | Cada **sessao** precisa de **nome** e de **ao menos um item**; item sem nome ou item repetido na mesma sessao -> `400`; validado **antes** de gravar qualquer coisa (nao cria tipo pela metade). | `ValidarFormulario` |
| **RN94** | O formulario e **do tipo**: as sessoes nascem com `DossieTipoId` do tipo novo e sao visiveis SO no catalogo dele. O VOCAL e os dossies existentes nao sao tocados. | `GravarSecoes`, `MontarCatalogoAsync` |
| **RN95** | **Editar o formulario** de um tipo existente substitui o conjunto **logicamente**: as sessoes/itens antigos viram `Ativo=false` (historico fica) e as respostas ja gravadas continuam existindo (celulas por `(aluno, secao, item, conjunto)`). | `SalvarFormularioTipoAsync` |
| **RN96** | O **VOCAL** e o tipo base: o formulario dele e editado na propria dossie (RN83) e **nao** por esta tela -> `409`; tambem nao pode ser removido (RN89). | `SalvarFormularioTipoAsync`, `RemoverTipoAsync` |
| **RN97** | Tipo novo so fica `Disponivel` (aparece no "+ Novo dossie") se tiver **formulario** (ao menos uma sessao com item). Sem formulario, o tipo e cadastrado mas nao e escolhido. | `CriarTipoComFormularioAsync`, `SalvarFormularioTipoAsync` |
| **RN98** | A lista de tipos traz `QuantidadeSecoes` e `QuantidadeItens` do formulario (para a tela de Tipos). | `TiposAsync` |
| **RN99** | Excluir tipo: logico (`Ativo=false`), bloqueado se houver dossies ativos do tipo (`409`) e protegido para o VOCAL (`409`). | `RemoverTipoAsync` |

---

## 5. Contrato de API

Base: `/api/dossies-vocais` — `[Authorize(Roles = "ADMIN,PROFESSOR")]`.

| Verbo | Rota | Corpo | Respostas |
| --- | --- | --- | --- |
| GET | `/tipos?somenteDisponiveis=` | — | `DossieTipoDto[]` (agora com `quantidadeSecoes`/`quantidadeItens`) |
| POST | `/tipos/com-formulario` | `DossieTipoComFormularioRequestDto` | `200 DossieTipoDto` · `400` validacao · `409` codigo duplicado |
| PUT | `/tipos/{id}/formulario` | `DossieFormularioRequestDto` | `200 DossieCatalogoDto` · `400` · `404` · `409` (VOCAL) |

Corpo do `POST /tipos/com-formulario`:

```jsonc
{
  "codigo": "TECLADO",
  "nome": "Dossie de teclado",
  "tituloDocumento": "Ficha de acompanhamento de teclado",
  "descricao": "Acompanhamento do aluno de teclado",
  "categoriaCurso": "Teclado",
  "disponivel": true,
  "secoes": [
    {
      "nome": "1. Quem toca",
      "descricao": "Dados do aluno",
      "tipo": "MEDIDAS",
      "itens": [
        { "nome": "Nome artistico" },
        { "nome": "Tempo de estudo (meses)", "sugestoes": "1,3,6,12,24" }
      ]
    },
    {
      "nome": "2. Evolucao tecnica",
      "tipo": "ESCALA",
      "itens": [
        { "nome": "Independencia das maos" },
        { "nome": "Ritmo e pulsacao" }
      ]
    }
  ]
}
```

`tipo` da sessao: `ESCALA` (grade 1..5 / N/A) · `MEDIDAS` (grade de texto livre) · `REGISTROS`
(grave/aguda). Vazio = `MEDIDAS`.

Corpo do `PUT /tipos/{id}/formulario`: `{ "secoes": [ ... mesma forma ... ] }`.

### 5.1 Erros

| Caso | HTTP |
| --- | --- |
| ALUNO tentando criar tipo/formulario | `403` |
| tipo com codigo duplicado | `409` |
| sessao sem nome / sem item / item sem nome / item duplicado | `400` |
| tipo inexistente | `404` |
| editar o formulario do VOCAL | `409` |
| remover VOCAL ou tipo com dossies ativos | `409` |

---

## 6. Frontend

| Item | Detalhe |
| --- | --- |
| Rota | `/app/dossies` (mesma rota da CRI-012) — botao **"Tipos de dossie"** no cabecalho |
| Tela | `pages/dossies/dossie-tipos.component.ts` (`app-dossie-tipos`), standalone |
| Lista de tipos | cards com nome, codigo, categoria do curso, badge (Tipo base / Disponivel / Sem formulario), contagem de sessoes e itens |
| Construtor | drawer "Novo tipo de dossie" / "Editar formulario do tipo": dados do tipo + **sessoes** dinamicas |
| Sessao | nome, "o que a sessao expoe" (ESCALA / MEDIDAS / REGISTROS), instrucao, itens com **+ Adicionar item**, remover e mover ↑ ↓ |
| Item | nome, sugestoes do autocomplete (CSV), instrucao — todos livres |
| Categoria do curso | select com `categorias-conhecidas` + "Outra (digitar)..." (texto livre) |
| Autocompletar | no tipo NOVO o codigo acompanha o nome (editavel) |
| VOCAL | sem "Editar formulario" — explica que o formulario dele e editado na propria dossie |
| Eventos | `fechar` volta a lista de Dossies; `atualizado` recarrega a lista de dossies (o tipo novo ja aparece no "+ Novo dossie") |

---

## 7. Testes

### 7.1 Backend (`class-room-Intelligence.Tests/DossieTipoFormularioTests.cs` — 11 casos)

| Caso | Verifica |
| --- | --- |
| gestor cria tipo com sessoes e itens escolhidos por ele | nomes, tipos, ordem, sugestoes e contagens (2 sessoes / 5 itens) |
| tipo com formulario aparece no novo dossie do aluno da categoria | disponibilidade + criacao do dossie com `tipoCodigo`/`tituloDocumento` |
| tipo novo nao altera o catalogo nem o dossie do VOCAL | snapshot de catalogo/dossie/valor antes e depois |
| tipo sem formulario nao fica disponivel | `Disponivel=false` e fora do `somenteDisponiveis` |
| codigo duplicado e conflito | `409` |
| sessao sem nome ou sem item e recusada | `400` e nada gravado |
| item duplicado na mesma sessao e recusado | `400` (sem caixa) |
| salvar formulario substitui logicamente | sessoes novas ativas, antigas `Ativo=false` |
| erro no formulario nao desativa as sessoes atuais | catalogo intacto |
| formulario do VOCAL nao e editado por esta tela | `409` |
| aluno nao cria tipo nem formulario | `403` (RN80/RN91) |

### 7.2 Validacao no navegador (executada)

Execucao em 2026-12-22 contra o `docker-compose` local (`http://127.0.0.1:4210`, API `:5109`):

- ADMIN: `/app/dossies` -> botao **Tipos de dossie** abre a tela; VOCAL aparece como **Tipo base**
  com **3 sessoes / 28 itens**, sem botao de editar (formulario protegido);
- **Novo tipo de dossie** -> `Dossie de teclado QA <sufixo>`, categoria `Teclado` (via
  "Outra (digitar)"), 1 sessao de texto livre com item + 1 sessao `ESCALA` com 2 itens ->
  **criado**, listado com `2 sessao(oes) 3 item(ns)`, `Disponivel`, e **0 erros de console / 0 requests falhos**;
- pela API, o VOCAL continua com 3 sessoes / 28 itens (intacto) e o tipo novo aparece em
  `/tipos`; o tipo de teste foi removido (`DELETE` logico) ao fim.

---

## 8. Arquivos

| Camada | Arquivos |
| --- | --- |
| Application | `Dtos/Dtos.cs` (`DossieFormulario*`, `DossieTipoComFormularioRequestDto`, contagens no `DossieTipoDto`), `Interfaces/IServices.cs` (`CriarTipoComFormularioAsync`, `SalvarFormularioTipoAsync`) |
| Infrastructure | `Services/DossieVocalService.cs` (validacao/normalizacao, gravacao logica das secoes, contagens em `TiposAsync`) |
| API | `Controllers/DossieVocaisController.cs` (`POST /tipos/com-formulario`, `PUT /tipos/{id}/formulario`) |
| Testes | `class-room-Intelligence.Tests/DossieTipoFormularioTests.cs` (11 casos) |
| Frontend | `core/models.ts` (`DossieFormulario*`, `DossieTipoComFormularioPayload`, contagens), `core/api.service.ts` (`criarTipoDossieComFormulario`, `salvarFormularioDossieTipo`), `pages/dossies/dossie-tipos.component.ts`, `pages/dossies/dossies.component.ts` (botao + `verTipos`) |
| Docs | esta historia + `docs/feature/FEATURE-class-room-intelligence.md` (§4.6) |
| QA | `scripts/qa-ui-dossie-tipos-form.mjs`, `scripts/qa-ui-dossie-tipos-shot.mjs` |

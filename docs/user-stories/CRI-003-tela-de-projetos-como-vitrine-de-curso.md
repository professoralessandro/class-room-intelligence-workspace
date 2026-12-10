# História de Usuário — Tela de Projetos como vitrine de curso

**Produto:** Class Room Intelligence
**Épico:** Ensino — Catálogo/OFERTA de curso
**ID sugerido:** `CRI-003`
**Sprint sugerido:** 1 sprint
**Prioridade:** Média-alta (MoSCoW: Should)
**Estimativa:** 5 pontos (backend + migração + frontend + testes)
**Depende de:** `CRI-001` (projetos/turmas) · `CRI-002` (notas das aulas → RN15) · `StorageFilesService` (RN07)

---

## 1. Contexto

`Projeto` é, no domínio, a **camada de conteúdo** (a ordem é Projeto → Classe → Aula).
Na tela, porém, ele aparecia só como um nome numa lista — sem nada que fizesse o
aluno ou o visitante enxergar ali um **curso**. Faltavam a oferta visual (capa,
preço, descrição, cor) e a **prova social** (nota), que só existia isolada dentro
de cada aula.

Esta história transforma a listagem de Projetos numa **vitrine de curso**: o
professor configura a oferta, e a avaliação do curso **não é digitada** — é
**calculada** a partir das notas que os alunos dão nas aulas (RN15). Assim a
nota do curso nunca "mente": ela é a média real das avaliações das aulas.

---

## 2. Histórias

> **Como** **PROFESSOR**, **quero** configurar **descrição, preço, imagem de capa
> e cor** do curso, **para que** ele apareça como uma oferta completa, e não só
> como um nome.

> **Como** **ALUNO/visitante**, **quero** ver a **avaliação do curso** (média e
> quantidade de avaliações), **para que** eu decida com base no que a turma já
> achou das aulas.

> **Como** **PROFESSOR**, **quero** que a nota do curso seja **calculada** a
> partir das notas das aulas, **para que** eu não tenha que "manter" um rating
> à mão (e ele não possa ser inflado).

> **Como** **ADMIN**, **quero** que a regra de dono continue valendo
> (**RN02**), **para que** um professor não edite a vitrine de um curso que não
> é dele.

---

## 3. Fluxo completo (workflow)

```
┌────────────────────────────┐   ┌──────────────────────────────┐   ┌──────────────────────────────┐
│ 1. PROFESSOR abre          │──►│ 2. Envia a CAPA para a        │──►│ 3. Define PREÇO, COR         │
│    "+ Novo curso"          │   │    Storage API (guarda fileId)│   │    e DESCRIÇÃO no drawer     │
└────────────────────────────┘   └──────────────────────────────┘   └──────────────┬───────────────┘
                                                                                   ▼
┌────────────────────────────┐   ┌──────────────────────────────┐   ┌──────────────────────────────┐
│ 6. ALUNO vê ★4.3 (18)      │◄──│ 5. API agrega as NOTAS das    │◄──│ 4. Curso listado como CARD   │
│    e o PREÇO na vitrine    │   │    aulas do curso (RN15)      │   │    (capa, cor, preço)         │
└────────────────────────────┘   └──────────────────────────────┘   └──────────────────────────────┘
```

**Cálculo da avaliação:** média de `AulaProgresso.Nota` de todas as aulas
**ativas** das turmas **ativas** do projeto. Sem nenhuma nota → `0` e
`0 avaliações` ("Novo · sem avaliações" na tela). A agregação sai numa **única
consulta** (sub-select por projeto), sem N+1 na listagem.

---

## 4. Regras de negócio (RN)

| Regra     | Descrição                                                                                                             | Onde                            |
| --------- | --------------------------------------------------------------------------------------------------------------------- | ------------------------------- |
| **RN15'** | A avaliação do curso é a **média das notas das aulas** (crédito para o curso), + quantidade                           | `ProjetoService.Projetar`       |
| **RN02**  | O dono do curso vem do **token**, nunca do corpo; outro professor recebe `404` ao editar                              | `ProjetoService.AtualizarAsync` |
| **RN07**  | A capa **não passa** pelo backend: o binário vai para a Storage API e o domínio guarda só o `fileId`                  | `ImagemCapaFileId`              |
| **RN16**  | A cor só aceita `#RRGGBB` (ou `#RRGGBBAA`), normalizada em maiúsculas — string livre viraria **CSS injetado** no card | `ProjetoService.NormalizarCor`  |
| **RN17**  | `Preco` é `decimal(10,2)` em **reais**; `null`/`0` = **gratuito** (dinheiro não vira `double`)                        | `Projeto.Preco`                 |

---

## 5. Contrato de API

| Método | Rota                 | Perfil          | Resposta                                                                                                |
| ------ | -------------------- | --------------- | ------------------------------------------------------------------------------------------------------- |
| `GET`  | `/api/projetos`      | quem vê o curso | `ProjetoDto[]` (agora com `preco`, `imagemCapaFileId`, `cor`, `mediaAvaliacao`, `quantidadeAvaliacoes`) |
| `POST` | `/api/projetos`      | PROFESSOR/ADMIN | `ProjetoDto` (201)                                                                                      |
| `PUT`  | `/api/projetos/{id}` | dono/ADMIN      | `ProjetoDto` (200)                                                                                      |

`ProjetoRequestDto` ganhou `Preco` (`Range(0, 999999.99)`), `ImagemCapaFileId`
(máx. 100) e `Cor` (máx. 9). **Continua sem `ProfessorId`** de propósito (RN02).
Erros: `400` (cor fora do formato, preço negativo), `404` (curso de outro
professor — não revela que existe).

---

## 6. Critérios de aceite

1. **Dado** que crio um curso com preço `199,90`, capa e cor `#4f46e5`, **então**
   a listagem devolve `preco`, `imagemCapaFileId` e `cor` normalizada (`#4F46E5`).
2. **Dado** duas aulas do curso com notas `4` e `2`, **então** a vitrine mostra
   `3.0` e `2` avaliações.
3. **Dado** um curso sem nenhuma nota, **então** `0.0` e `0` avaliações
   ("Novo · sem avaliações"), sem erro.
4. **Dado** `cor = "red; background-image: url(javascript:...)"`, **então** `400`
   (nada de CSS arbitrário no `style` do card).
5. **Dado** que editei preço e cor, **então** uma **outra requisição** (`GET`)
   enxerga os valores gravados — a edição não "some".
6. **Dado** professor de **outro** curso, **quando** tenta `PUT`, **então** `404`.
7. **Dado** edição para gratuita (`preco = null`), **então** a vitrine mostra
   "Gratuito".
8. **Dado** um card sem imagem (ou capa quebrada), **então** aparece o gradiente
   da cor com as iniciais do curso — nunca uma área "quebrada".
9. **Dado** média `4.0`, **então** as estrelas ficam preenchidas em **80%**
   (preenchimento parcial, não arredonda para 4 ou 5 cheias).

---

## 7. Arquivos (o que a entrega tocou)

| Camada         | Arquivos                                                                                                                                                               |
| -------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Domain         | `Entities/ClassRoom/Projeto.cs` (`Preco`, `ImagemCapaFileId`, `Cor`)                                                                                                   |
| Application    | `Dtos/Dtos.cs` (`ProjetoDto`/`ProjetoRequestDto` + avaliação)                                                                                                          |
| Infrastructure | `Persistence/ClassRoomDbContext.cs`, `Persistence/Migrations/*_ProjetoCursoVitrine.cs`, `Services/ProjetoClasseServices.cs` (`Projetar`, `NormalizarCor`, `MontarDto`) |
| Frontend       | `pages/projetos/projetos.component.ts` (cards de vitrine, drawer com capa/preço/cor, estrelas parciais), `core/models.ts`, `core/api.service.ts` (`atualizarProjeto`)  |
| Testes         | `class-room-Intelligence.Tests/ProjetoCursoTests.cs` (7 casos)                                                                                                         |

---

## 8. Testes e evidência de validação

| Verificação                                    | Resultado                                                                                                                                                         |
| ---------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `dotnet test` (SQL Server real, migrations)    | **60/60** (7 novos de vitrine)                                                                                                                                    |
| `ng build`                                     | OK (apenas os dois avisos de CSS pré-existentes)                                                                                                                  |
| E2E API (`PUT` + `GET` em requisição separada) | ✅ persistiu e restaurou                                                                                                                                          |
| Navegador (Chromium headless, ADMIN, Docker)   | 0 erros de console, 0 requisições falhas; capas carregando pela Storage API; **4.0 → 80%** e **5.0 → 100%** das estrelas; drawer com preço/cor/paleta preenchidos |

### Fixes encontrados pela revisão visual

- Selo **"Curso"** herdava a cor do curso e **sumia** sobre capa de tom parecido
  (azul sobre coral) → passou a usar tinta neutra.
- Placeholder do preço era cortado ("(deixe vazio para gr…") → `0,00 ou vazio = gratuito`.

---

## 9. Definição de pronto

- [x] Curso configurável: descrição, preço, capa (Storage) e cor (paleta + picker).
- [x] Avaliação do curso **calculada** pelas notas das aulas, em consulta única.
- [x] Cor validada no servidor (sem injeção de CSS).
- [x] Preço em `decimal(10,2)`, `null` = gratuito.
- [x] RN02 preservada (dono vem do token).
- [x] Migration versionada (`ProjetoCursoVitrine`).
- [x] 7 testes de unidade + E2E + validação no navegador com screenshot.
- [x] Tela responsiva falha de forma graciosa (capa ausente/quebrada).

---

## 10. Fora de escopo (próximas histórias)

- Página pública de curso (`/cursos/{id}`) aberta a **visitante não logado**.
- Múltiplas imagens/galeria por curso e vídeo de apresentação.
- Desconto/cupom, parcelamento e integração de pagamento (a vitrine só **exibe**
  o preço; a compra é outra história).
- Destaque/ordenação ("mais bem avaliados", filtros por preço).

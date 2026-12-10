# Hist&#243;ria de Usu&#225;rio &#8212; Melhorias na adi&#231;&#227;o do curso

**Produto:** Class Room Intelligence
**&#201;pico:** Ensino &#8212; Cat&#225;logo/OFERTA de curso
**ID:** `CRI-005`
**Sprint sugerido:** 1 sprint
**Prioridade:** M&#233;dia-alta (MoSCoW: Should)
**Estimativa:** 5 pontos (backend + migra&#231;&#227;o + frontend + testes)
**Depende de:** `CRI-003` (vitrine do curso) &#183; `CRI-004` (detalhes/categoria/carga) &#183; `CRI-002` (experi&#234;ncia do aluno na aula)

---

## 1. Contexto

Depois da vitrine (`CRI-003`) e dos detalhes do curso (`CRI-004`), o cadastro do curso ainda
tinha tr&#234;s lacunas que o professor sentia na hora de publicar:

1. **N&#227;o dava para dizer quando o curso acontece.** O card mostrava pre&#231;o, carga e
   avalia&#231;&#227;o, mas n&#227;o &#8220;de mar&#231;o a dezembro&#8221;. O aluno entrava sem saber a janela da oferta.
2. **Categoria era texto livre** (s&#243; com sugest&#227;o via `datalist`). Cada professor digitava
   &#8220;matem&#225;tica&#8221;, &#8220;Matematica&#8221;, &#8220;MATEM&#193;TICA&#8221; e o filtro da vitrine se fragmentava. Faltava
   uma **lista de tipos de curso conhecidos** no `select`.
3. **Aula n&#227;o tinha estreia.** Uma aula era publicada e imediatamente vis&#237;vel; n&#227;o havia como
   preparar uma aula com anteced&#234;ncia e faz&#234;-la aparecer s&#243; na data certa.

Esta hist&#243;ria fecha as tr&#234;s.

---

## 2. Hist&#243;rias

> **Como** PROFESSOR/ADMIN, **quero** informar a **data de in&#237;cio** e a **data de fim** do curso
> no cadastro, **para que** a vitrine mostre o per&#237;odo da oferta e eu organize o calend&#225;rio.
>
> **Como** PROFESSOR, **quero** escolher a **categoria** num select com os **tipos de curso
> conhecidos** (podendo ainda digitar uma categoria nova), **para que** o cat&#225;logo fique
> consistente e o filtro funcione.
>
> **Como** PROFESSOR, **quero** decidir se a aula **estreia na hora** ou **numa data**,
> **para que** o aluno s&#243; veja a aula quando ela deve aparecer &#8212; preparo antes com
> anteced&#234;ncia sem entregar o conte&#250;do.

---

## 3. Fluxo completo (workflow)

```
&#9484;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9488;   &#9484;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9488;   &#9484;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9488;
&#9474; 1. PROFESSOR abre "+ Novo curso" &#9474;&#9472;&#9472;&#9654;&#9474; 2. Preenche IN&#205;CIO e FIM (datas)   &#9474;&#9472;&#9472;&#9654;&#9474; 3. Escolhe a CATEGORIA no SELECT &#9474;
&#9474;    no drawer                       &#9474;   &#9474;    e a carga hor&aacute;ria             &#9474;   &#9474;    (tipos conhecidos / Outra)     &#9474;
&#9492;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9496;   &#9492;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9496;   &#9492;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9496;
                                                                               &#9660;
&#9484;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9488;   &#9484;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9488;   &#9484;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9488;
&#9474; 6. ALUNO v&#234; "02/03/2026 a 18/12/2026" &#9474;&#9668;&#9472;&#9472;&#9474; 5. Vitrine mostra PER&#205;ODO e CATEGORIA  &#9474;&#9668;&#9472;&#9472;&#9474; 4. Curso salvo (201) e listado   &#9474;
&#9474;     no card e no detalhe            &#9474;   &#9474;    da oferta (badge + filtro)     &#9474;   &#9474;    como card                  &#9474;
&#9492;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9496;   &#9492;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9496;   &#9492;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9496;
```

**Estreia da aula (aula com data futura):**

```
PROFESSOR                 API (AulaService)                          ALUNO
   &#9474;  publica aula (estreia = 15/03)   &#9474;                          &#9474;
   &#9474;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9654;  grava EstreiaImediata=false,    &#9474;
   &#9474;                                     &#9474;  DataEstreia=15/03              &#9474;
   &#9474;  ve a aula (professor/admin)         &#9474;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9472;&#9654; HOJE: lista/detalhe/progresso 404
   &#9474;                                     &#9474;                          &#9474; 15/03: aparece e pode concluir
```

---

## 4. Regras de neg&#243;cio (RN)

| Regra           | Descri&#231;&#227;o                                                                                                                                                                                                                                | Onde                                                                                  |
| --------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------- |
| **RN20**        | `DataInicio` e `DataFim` s&#227;o **datas** (sem hora). Nulas = per&#237;odo n&#227;o informado; fim nulo = curso cont&#237;nuo.                                                                                                                   | `ProjetoService.ValidarData`                                                          |
| **RN21**        | `DataFim` **antes** de `DataInicio` &#233; **400**. As datas n&#227;o bloqueiam turmas/aulas fora da janela (&#233; r&#243;tulo da oferta, n&#227;o trava de calend&#225;rio).                                                                     | `ProjetoService.ValidarPeriodo`                                                       |
| **RN22**        | O select de categoria usa os **tipos de curso conhecidos** (fixos no dom&#237;nio, `CategoriasConhecidas`) + as categorias **j&#225; usadas**, sem repetir (compara&#231;&#227;o sem caixa). Texto livre continua permitido (&#8220;Outra&#8221;). | `GET /api/projetos/categorias-conhecidas`, `ProjetoService.CategoriasConhecidasAsync` |
| **RN23**        | Estreia da aula: **exatamente uma** das op&#231;&#245;es &#8212; `EstreiaImediata = true` (sem data) **ou** `EstreiaImediata = false` com `DataEstreia`. As duas = 400; nenhuma = 400.                                                             | `AulaService.ResolverEstreia`                                                         |
| **RN24**        | `DataEstreia` no **passado/hoje** normaliza para estreia **imediata** (n&#227;o grava uma regra in&#250;til de &#8220;estrear ontem&#8221;).                                                                                                       | `AulaService.ResolverEstreia`                                                         |
| **RN25**        | A **estreia filtra o ALUNO somente**: lista, detalhe, calend&#225;rio e progresso (concluir/avaliar). Professor/ADMIN v&#234;em a aula agendada. A regra est&#225; em `Visiveis()`, ent&#227;o vale em todos os endpoints.                         | `AulaService.Visiveis`, `AulaProgressoService.GarantirAulaDoAlunoAsync`               |
| **RN02 / RN19** | Preservadas: dono vem do token; s&#243; ADMIN troca professores.                                                                                                                                                                                   | `ProjetoService`                                                                      |

---

## 5. Contrato de API

| M&#233;todo    | Rota                                  | Perfil               | Novidade                                                                                  |
| -------------- | ------------------------------------- | -------------------- | ----------------------------------------------------------------------------------------- |
| `GET`          | `/api/projetos`                       | quem v&#234; o curso | `ProjetoDto` agora traz `dataInicio`, `dataFim` (`YYYY-MM-DD` ou `null`)                  |
| `GET`          | `/api/projetos/categorias-conhecidas` | quem v&#234; o curso | **novo**: `string[]` = elenco fixo + categorias usadas (sem repetir)                      |
| `POST`         | `/api/projetos`                       | PROFESSOR/ADMIN      | `dataInicio`, `dataFim` no corpo                                                          |
| `PUT`          | `/api/projetos/{id}`                  | dono/ADMIN           | idem; valida o per&#237;odo                                                               |
| `GET`          | `/api/aulas`                          | quem v&#234; a aula  | `AulaDto` traz `estreiaImediata`, `dataEstreia`; **aluno s&#243; recebe aulas estreadas** |
| `GET`          | `/api/aulas/{id}`                     | quem v&#234; a aula  | idem (404 para aula n&#227;o estreada, aluno)                                             |
| `POST` / `PUT` | `/api/aulas` / `/api/aulas/{id}`      | PROFESSOR/ADMIN      | `estreiaImediata` (default `true`) e `dataEstreia`                                        |
| `POST`         | `/api/aulas/{id}/concluir`            | ALUNO                | **401** se a aula ainda n&#227;o estreou                                                  |

`ProjetoRequestDto` ganhou `DataInicio`/`DataFim`; `AulaRequestDto` ganhou
`EstreiaImediata` (bool, default `true`) e `DataEstreia` (`DateTime?`).

**Migration:** `20261210024358_MelhoriasAdicaoCurso` &#8212; colunas `date` em `Projetos` e
`Aulas`; `EstreiaImediata bit NOT NULL` com **default `true`** (aulas j&#225; publicadas continuam
vis&#237;veis &#8212; ver fix abaixo).

---

## 6. Crit&#233;rios de aceite

1. **Dado** um curso com in&#237;cio `2026-03-02 15:30` e fim `2026-12-18`, **ent&#227;o** a listagem devolve
   `2026-03-02` e `2026-12-18` (hora descartada).
2. **Dado** fim anterior ao in&#237;cio, **ent&#227;o** `400` (e a tela bloqueia antes de enviar).
3. **Dado** curso sem datas, **ent&#227;o** salva normalmente (`null`/`null`); o card n&#227;o mostra
   per&#237;odo.
4. **Dado** o formul&#225;rio de curso, **ent&#227;o** a categoria &#233; um `select` com,
   no m&#237;nimo, Matematica, Portugues, Ingles, Informatica, Robotica, Programacao, Redacao,
   Fisica, Quimica, Biologia, Historia, Geografia, Artes, Musica, Educacao Financeira,
   Preparacao para Provas; cursos de categorias novas aparecem tamb&#233;m; &#8220;Outra&#8221; libera texto livre.
5. **Dado** um curso salvo com categoria do select, **ent&#227;o** o chip do filtro da vitrine o encontra.
6. **Dado** aula com estreia imediata, **ent&#227;o** o aluno enxerga e conclui na hora.
7. **Dado** aula com estreia futura, **ent&#227;o** o aluno **n&#227;o** a enxerga (lista sem ela, detalhe
   404, concluir 401), e o professor enxerga.
8. **Dado** aula com estreia imediata **e** data, **ent&#227;o** `400`; **dado** nenhuma das duas,
   **ent&#227;o** `400`.
9. **Dado** aula com `DataEstreia` no passado, **ent&#227;o** ela vira estreia imediata e aparece.

---

## 7. Arquivos (o que a entrega tocou)

| Camada         | Arquivos                                                                                                                                                                                                                                                                                                                                                          |
| -------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Domain         | `Entities/ClassRoom/Projeto.cs` (`DataInicio`, `DataFim`, `CategoriasConhecidas`), `Entities/ClassRoom/Aula.cs` (`DataEstreia`, `EstreiaImediata`)                                                                                                                                                                                                                |
| Application    | `Dtos/Dtos.cs` (`ProjetoRequestDto`/`ProjetoDto`, `AulaRequestDto`/`AulaDto`), `Interfaces/IServices.cs` (`CategoriasConhecidasAsync`)                                                                                                                                                                                                                            |
| Infrastructure | `Persistence/ClassRoomDbContext.cs` (colunas `date` + default), `Persistence/Migrations/20261210024358_MelhoriasAdicaoCurso.*`, `Services/ProjetoClasseServices.cs` (`ValidarData`, `ValidarPeriodo`, `CategoriasConhecidasAsync`), `Services/AulaService.cs` (`ResolverEstreia`, filtro em `Visiveis`), `Services/AulaProgressoService.cs` (estreia na checagem) |
| API            | `Controllers/DomainControllers.cs` (`GET /api/projetos/categorias-conhecidas`)                                                                                                                                                                                                                                                                                    |
| Frontend       | `core/models.ts`, `core/api.service.ts`, `pages/projetos/projetos.component.ts` (select de categoria, datas, per&#237;odo no card/detalhe), `pages/aulas/aulas.component.ts` (estreia + badge no card)                                                                                                                                                            |
| Testes         | `class-room-Intelligence.Tests/MelhoriasAdicaoCursoTests.cs` (8 casos)                                                                                                                                                                                                                                                                                            |
| E2E            | `scripts/frontend/qa-curso-estreia.mjs` (fluxo completo no navegador)                                                                                                                                                                                                                                                                                             |

---

## 8. Testes e evid&#234;ncia de valida&#231;&#227;o

| Verifica&#231;&#227;o                                 | Resultado                         |
| ----------------------------------------------------- | --------------------------------- |
| `dotnet test` (SQL Server real, migrations aplicadas) | **77/77** (8 novos desta feature) |
| `ng build` / `tsc --noEmit`                           | OK                                |
| E2E navegador (Chromium headless, ADMIN, Docker)      | ver se&#231;&#227;o abaixo        |

### Fixes encontrados no caminho

- **`ef migrations remove` com snapshot dessincronizado** revertia o snapshot para o HEAD e
  perderia os campos do CRI-004. O snapshot foi reconstru&#237;do a partir do Designer da migration
  versionada e a nova migration passou a conter **s&#243** as colunas desta feature.
- **`EstreiaImediata` com `default false`** esconderia todas as aulas j&#225; publicadas dos alunos.
  Trocado para `default true` (na migration **e** no `DbContext`) &#8212; aulas antigas continuam
  &#8220;estreando na hora&#8221;.

# História de Usuário — Plataforma Educacional (Professor · Turma · Aula)

**Produto:** Class Room Intelligence
**Épico:** Ensino — Ambiente de aula do professor
**ID sugerido:** `CRI-001`
**Sprint sugerido:** 1 sprint (MVP entregue)
**Prioridade:** Alta (MoSCoW: Must)
**Estimativa:** 13 pontos (backend + frontend + testes + validação)
**Depende de:** `Storage API` (upload de arquivo) · fila `whatsapp.envio` + DLQ (Evolution API/RabbitMQ) · `ILogService` (auditoria) — todos **consumidos**, não reimplementados.

---

## 1. Contexto

**O professor não tinha ambiente de aula.** Antes de qualquer código, a checagem foi feita no
que já existia — no `balcao-Intelligence` (projeto irmão) e na Storage API:

| Onde                  | O que existia                                                                                                                                     | O que faltava                                                                                   |
| --------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- |
| `balcao-Intelligence` | Padrão DDD (Domain/Application/Infrastructure/Api + `Services`), login JWT por perfil, `ILogService`, fila de WhatsApp (`whatsapp.envio`) com DLQ | **Nenhum domínio de ensino**: não havia projeto, turma, matrícula, aula, material ou comentário |
| Storage API           | Upload por dono, autorização, `nosniff`/CSP na rota pública                                                                                       | — (é reaproveitada; não mudou)                                                                  |
| Usuários              | `ADMIN`, `PROFESSOR`, `ALUNO` com `Perfil`                                                                                                        | Nenhum vínculo professor↔aluno que escopasse dado                                               |

Sem esse domínio, a plataforma era só um login: nada para um professor publicar, nada para um
aluno consultar, e nenhum lugar onde a conversa com o aluno tivesse histórico. Esta história
cria esse ambiente dentro do projeto.

> **Estado verificado (2026-12-07), base do `docker-compose` local:**
>
> - Entidades criadas em `class-room-Intelligence.Domain/Entities/{ClassRoom,Usuarios}` —
>   `Projeto`, `Classe`, `Matricula`, `Aula`, `AulaMaterial`, `AulaComentario`, `AulaAluno`,
>   `AlunoComentario`, `LogAuditoria`, `MensagemWhatsApp` — todas no schema `ESCOLA`/`USUARIO`.
> - O JWT carrega `Role` (perfil) **e** `professorId`/`alunoId` (vínculo) — é a origem do escopo.
> - A suíte `class-room-Intelligence.Tests` (SQL Server real) e os scripts
>   `scripts/test-api.ps1` (fluxo feliz, 15/15) e `scripts/test-permissoes.ps1`
>   (matriz de roles, 20/20) são a prova de acessibilidade desta regra.

---

## 2. História

> **Como** **Professor** (ou **ADMIN**), **quero** um projeto com turmas e alunos, onde eu
> publico as aulas da semana com material e converso com cada aluno, **para que** o aluno
> receba a aula, o material e o diálogo num só lugar, e eu enxergue a agenda e o histórico de
> cada um — sem que aluno algum veja dado de outro.

### 2.1 Personas e escopo de acesso

| Persona       | Escopo                                              | O que pode fazer                                                                                                                         |
| ------------- | --------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| **ADMIN**     | Todo o sistema                                      | Tudo que o professor faz, em qualquer projeto; cria usuários; lê auditoria; enxerga comentário `Privado`                                 |
| **PROFESSOR** | Somente os **seus** projetos (dono do token)        | Cria projeto/classe/matrícula; publica/edita/desativa aula; comenta público ou privado; abre ficha do aluno; inicia conversa no WhatsApp |
| **ALUNO**     | Somente as suas classes e as aulas destinadas a ele | Lista/abre aulas e o calendário; comenta **só público**; **nunca** vê `Privado`, nem ficha de aluno, nem turma alheia                    |

> **Persona negativa — quem NÃO pode:** ALUNO não cria projeto/classe/aula, não matricula,
> não comenta privado (`403`), não abre `/usuarios` nem a área de Alunos (`403`/guard).
> PROFESSOR de outro projeto não toca classe/aula/aluno que não é dele (`403`, mesmo com ID
> válido).

---

## 3. Fluxo completo (workflow)

```
┌───────────────────────────┐   ┌───────────────────────────┐   ┌────────────────────────────┐
│ 1. PROFESSOR cria PROJETO │──►│ 2. cria CLASSE e MATRICULA│──►│ 3. PUBLICA AULA com         │
│ /app/projetos             │   │ aluno na turma            │   │ material (YouTube/PDF/imagem)│
└───────────────────────────┘   └───────────────────────────┘   └──────────────┬──────────────┘
                                                                              ▼
┌───────────────────────────┐   ┌───────────────────────────┐   ┌────────────────────────────┐
│ 6. PROFESSOR responde      │◄──│ 5. ALUNO vê e comenta     │◄──│ 4. AULA no CALENDÁRIO      │
│ privado (aluno NÃO vê)     │   │ (só público; só o dele)   │   │ (só para quem deve)        │
└──────────────┬────────────┘   └───────────────────────────┘   └────────────────────────────┘
               ▼
┌────────────────────────────────────────────┐
│ 7. PROFESSOR inicia CHAT no WhatsApp       │
│ (só com aluno matriculado; via fila)       │
└────────────────────────────────────────────┘
```

**Decisão de visibilidade do comentário**

| Situação                  | Efeito                                                                              |
| ------------------------- | ----------------------------------------------------------------------------------- |
| ALUNO envia comentário    | Serviço **força** `Publico` (não confia no DTO); pedir `Privado` ⇒ `403`            |
| ALUNO lista comentários   | Projeção do servidor já remove `Privado` — o texto **não** vem no corpo da resposta |
| PROFESSOR/ADMIN lista     | Recebe `Publico` **e** `Privado`                                                    |
| PROFESSOR inicia conversa | Valida matrícula antes de enfileirar; só então entra na fila                        |

---

## 4. Regras de negócio (RN)

| Regra    | Descrição                                                                   | Onde                                           |
| -------- | --------------------------------------------------------------------------- | ---------------------------------------------- |
| **RN01** | ADMIN vê tudo; PROFESSOR vê os seus; ALUNO vê o seu                         | filtro de escopo por claim em todo `GET`       |
| **RN02** | Escopo vem do **token**, nunca do corpo (`professorId` do DTO é ignorado)   | remedição do `ISSUE-006` da Storage API (IDOR) |
| **RN03** | ALUNO só comenta `Publico`; serviço força; `403` se pedir `Privado`         | `AulaService`/`ComentarioService`              |
| **RN04** | `Privado` só professor/ADMIN lê — **filtrado no servidor**, não no template | projeção de comentários                        |
| **RN05** | Aula sem `AulaAluno` = turma inteira; com linhas = só os alunos escolhidos  | `Aula.Destinatarios`                           |
| **RN06** | Material tem **exatamente um** conteúdo: `ArquivoFileId` XOR `UrlExterna`   | validação no serviço (`400`)                   |
| **RN07** | Arquivo sempre na Storage API; backend guarda só `Guid` (sem `IFormFile`)   | `AulaMaterial.ArquivoFileId`                   |
| **RN08** | Conversa só com aluno **matriculado** em classe do professor                | `ConversaService`/`WhatsAppDispatcher`         |
| **RN09** | Auditória em toda escrita (`ILogService.Create` + Serilog)                  | `AuditoriaMiddleware`/`AuditoriaService`       |
| **RN10** | Exclusão **lógica** (`Ativo=false`); nenhum `DELETE` físico                 | `Aula`, `Matricula`, `Comentario`              |

---

## 5. Contrato de API (resumo)

Base `/api`; `[Authorize]` no `CommonController`; role/escopo por rota. Detalhe completo e
erros (`400`/`403`/`404`/`409`/`413`) em
[`docs/feature/FEATURE-class-room-intelligence.md`](../feature/FEATURE-class-room-intelligence.md#4-contrato-de-api).

| Grupo             | Rotas                                                                                                                                                               |
| ----------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Projetos/classes  | `GET/POST /api/projetos`, `PUT /api/projetos/{id}`, `GET/POST /api/classes`, `GET /api/classes/{id}/alunos`, `POST/DELETE /api/classes/{id}/matriculas[/{alunoId}]` |
| Aulas             | `GET/POST /api/aulas`, `GET/PUT/DELETE /api/aulas/{id}`, `GET /api/aulas/calendario`                                                                                |
| Comentários       | `GET/POST /api/aulas/{id}/comentarios`, `DELETE /api/comentarios/{id}`                                                                                              |
| Aluno (professor) | `GET /api/alunos`, `GET /api/alunos/{id}`, `GET/POST /api/alunos/{id}/comentarios`, `POST /api/alunos/{id}/conversa`                                                |
| Admin             | `GET/POST /api/usuarios`, `GET /api/auditoria` (ADMIN)                                                                                                              |

---

## 6. Critérios de aceite

1. **Dado** um professor sem projetos, **quando** ele cria um projeto, **então** o
   `ProfessorId` gravado é o **do token** (não o do corpo), e o projeto aparece só na lista dele.
2. **Dado** um professor e uma turma, **quando** ele matricula um aluno, **então** o aluno
   passa a ver a turma; matrícula duplicada devolve `409`.
3. **Dado** um professor e uma turma, **quando** ele publica uma aula (YouTube + PDF), **então**
   ela aparece na agenda de **toda** a turma; com destinatários explícitos, **só** para eles.
4. **Dado** um aluno, **quando** ele lê os comentários de uma aula, **então** nenhum comentário
   `Privado` vem no corpo da resposta — e não há filtro "privado" na tela dele.
5. **Dado** um aluno, **quando** ele tenta enviar comentário `Privado`, **então** a API responde
   `403`; um comentário sem `visibilidade` sai como `Publico`.
6. **Dado** um professor de outro projeto, **quando** ele acessa classe/aula/aluno alheio por
   ID válido, **então** recebe `403` (não `404` que mascare a existência).
7. **Dado** um material sem conteúdo **ou** com `ArquivoFileId` e `UrlExterna`, **então** `400`.
8. **Dado** uma aula, **quando** o professor inicia conversa, **então** a mensagem entra na
   fila `whatsapp.envio` **apenas** se o aluno estiver matriculado; senão `403`.
9. **Dado** qualquer escrita, **então** existe um registro de auditoria com autor, ação e alvo.
10. **Dado** o calendário do mês, **quando** aberto pelo aluno, **então** só aparecem as aulas
    destinadas a ele, no dia correto.

---

## 7. Arquivos (o que a entrega tocou)

| Camada         | Arquivos                                                                                                                                                                                      |
| -------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Domain         | `Entities/ClassRoom/{Projeto,Classe,Aula,MensagemWhatsApp}.cs`, `Entities/Usuarios/{Usuario,LogAuditoria}.cs`                                                                                 |
| Application    | `Dtos/Dtos.cs`, `Interfaces/IServices.cs`                                                                                                                                                     |
| Infrastructure | `Persistence/ClassRoomDbContext.cs`, `Services/{AulaService,ProjetoClasseServices,ComentarioAlunoServices,ConversaService,AuditoriaService,AuditoriaMiddleware,WhatsAppDispatcher}.cs` — `ProjetoService`/`ClasseService` em `ProjetoClasseServices.cs`; `ComentarioService`/`AlunoService` em `ComentarioAlunoServices.cs` | 
| API            | `Controllers/{DomainControllers,AuditoriaController,AuthController,UsuariosController}.cs`, `Program.cs`                                                                                      |
| Frontend       | `src/app/pages/{inicio,projetos,aulas,calendario,alunos,usuarios,login}`, `app.routes.ts` (guards `authGuard`/`professorGuard`/`adminGuard`)                                                  |
| Testes         | `class-room-Intelligence.Tests/*` (31 casos), `scripts/test-api.ps1`, `scripts/test-permissoes.ps1`                                                                                           |

---

## 8. Testes e evidência de validação

| Verificação                                                   | Resultado                                                                                       |
| ------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- |
| `dotnet build class-room-Intelligence-api.slnx`               | 0 erros                                                                                         |
| `dotnet test class-room-Intelligence.Tests` (SQL Server real) | **31/31**                                                                                       |
| `scripts/test-api.ps1` (fluxo feliz)                          | **15/15**                                                                                       |
| `scripts/test-permissoes.ps1` (matriz de roles, RN03/RN04)    | **20/20**                                                                                       |
| Navegador (Chromium headless) ADMIN/ALUNO/PROFESSOR           | 0 erros de console; `Privado` provado nos **dois lados** com o mesmo registro `SECRETO-PRIVADO` |

> Detalhe completo da validação no navegador e das pendências honestas em
> [`FEATURE … §8.1`](../feature/FEATURE-class-room-intelligence.md#81-o-que-a-validação-no-navegador-revelou).

---

## 9. Definição de pronto

- [x] CRUD de projeto/classe/matrícula com escopo por professor.
- [x] Aula publicada para turma e para aluno individual.
- [x] Material por Storage API (imagem/PDF) e por link (YouTube).
- [x] Comentários com a regra de visibilidade testada nos dois lados.
- [x] Calendário filtrado por perfil.
- [x] Conversa inicia pela fila existente, só com aluno do professor.
- [x] Auditoria em toda escrita.
- [x] `dotnet build`, `dotnet test` e `ng build` verdes.
- [x] Validação no navegador com evidência registrada.

---

## 10. Fora de escopo (próximas histórias)

- **[`CRI-002`](CRI-002-experiencia-do-aluno-na-aula.md)** — experiência do aluno na aula:
  previews (YouTube/imagem/PDF), download de material, conclusão da aula + avaliação
  em 5 estrelas e comentário do aluno sempre público.
- Tela de "trocar usuário" no frontend (login é por `localStorage` — comportamento atual).
- Rotina de limpeza de arquivo órfão na Storage (§9 da feature).
- Upload de vídeo acima de 5 MB na Storage (`RequestSizeLimit`).
- Recuperação de senha / MFA / auto-cadastro de aluno (usuário é criado pelo ADMIN).

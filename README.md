# Class Room Intelligence

Plataforma educacional onde o **professor** cria projetos e turmas, matricula alunos,
publica as **aulas da semana** com material e conversa com cada aluno por comentários ou
WhatsApp. O **ALUNO** vê só o que é dele; o **ADMIN** opera tudo.

> Domínio completo em [`docs/feature/FEATURE-class-room-intelligence.md`](docs/feature/FEATURE-class-room-intelligence.md)
> e a história de origem em [`docs/user-stories/CRI-001-plataforma-educacional.md`](docs/user-stories/CRI-001-plataforma-educacional.md).

## Stack

| Camada | Tecnologia |
| --- | --- |
| API | ASP.NET Core (.NET 10) + EF Core 10 / SQL Server, JWT, Serilog, Swagger |
| Frontend | Angular (standalone, signals), servido por nginx |
| Infra | Docker Compose (SQL Server + API + frontend) |
| Serviços **consumidos** (não sobem aqui) | Storage API (upload de arquivo) · Evolution API + RabbitMQ (fila `whatsapp.envio`) |

## Arquitetura em um parágrafo

Backend em camadas DDD, mesmo padrão do projeto irmão `balcao-Intelligence`:
`Domain` (entidades), `Application` (DTOs + interfaces), `Infrastructure` (EF Core, serviços,
auditoria, dispatcher do WhatsApp) e `Api` (controllers). O escopo de **toda** leitura/escrita
sai do **token** (`professorId`/`alunoId` como claim), nunca do corpo — remedição do defeito
`ISSUE-006` da Storage API (IDOR). A exibição de comentário `Privado` é filtrada **no servidor**;
nunca só no template. Exclusão é lógica (`Ativo=false`).

## Rodar local (Docker)

Pré-requisitos: Docker Desktop e (para os testes) o SDK .NET 10.

```powershell
Copy-Item .env.example .env     # preencha MSSQL_SA_PASSWORD, JWT_KEY, BOOTSTRAP_ADMIN_PASSWORD
docker compose up -d --build
docker compose ps               # os três serviços devem estar "healthy"
```

| Endereço | O que é |
| --- | --- |
| http://localhost:4210 | **Frontend** (use este) |
| http://localhost:4210/swagger | Swagger pelo proxy do nginx |
| http://localhost:5109/swagger | Swagger direto na API |
| localhost:14349 | SQL Server (`sa`) |

O primeiro `admin` (ADMIN) é criado no boot a partir de `BOOTSTRAP_ADMIN_*` do `.env`.
Detalhes de rede, proxy e portas em [`README-DOCKER.md`](README-DOCKER.md).

### Frontend em modo dev (hot reload)

Com o `docker compose` no ar (API em `:5109`), rode o Angular localmente; o
`proxy.conf.json` repassa `/api` → `:5109` e `/storage-api` → `:5041`, sem CORS:

```powershell
cd class-room-Intelligence-frontend
npm install
npm start          # ng serve; o proxy já está configurado
```

## Build e testes

```powershell
cd class-room-Intelligence-api

dotnet build class-room-Intelligence-api.slnx     # 0 warnings / 0 errors

# testes de integração: precisam do SQL Server do compose em 127.0.0.1:14349
dotnet test class-room-Intelligence.Tests/class-room-Intelligence.Tests.csproj
```

- **Banco de teste separado.** A suíte usa `ClassRoomIntelligence_Tests` (criado no start do
  fixture) — **não** toca o banco de desenvolvimento. Para apontar para outro servidor, defina
  `CLASSROOM_TEST_DB` com a connection string completa antes do `dotnet test`.
- As classes de teste compartilham o banco e são serializadas pelo `BancoCollection`
  (`DisableParallelization`) — um teste por vez toca o banco.
- Use sempre `127.0.0.1`, não `localhost`, ao conectar no SQL Server: no Windows `localhost`
  resolve primeiro para IPv6 e o compose publica a porta só em IPv4.

### Scripts de QA (contra o compose no ar)

```powershell
powershell -File ..\scripts\test-api.ps1          # fluxo feliz
powershell -File ..\scripts\test-permissoes.ps1   # matriz de roles (RN03/RN04)
```

## Estrutura

```
class-room-intelligence-workspace/
├─ class-room-Intelligence-api/       # backend (.NET 10)
│  ├─ class-room-Intelligence.Domain/         # entidades (schema ESCOLA/USUARIO)
│  ├─ class-room-Intelligence.Application/    # DTOs, interfaces de serviço
│  ├─ class-room-Intelligence.Infrastructure/ # EF Core, serviços, auditoria, WhatsApp
│  ├─ class-room-Intelligence-api/            # controllers, Program.cs
│  └─ class-room-Intelligence.Tests/          # xUnit (SQL Server real)
├─ class-room-Intelligence-frontend/  # Angular
├─ scripts/                           # test-api.ps1, test-permissoes.ps1
├─ docker-compose.yml · Dockerfile.frontend · docker/nginx.conf
└─ docs/                              # feature + user stories
```

## Convenções

- **Segredo nunca no código.** Connection string, `JWT_KEY` e senhas vêm do `.env`/ambiente;
  o `.env` é ignorado pelo git e pelo `.dockerignore`.
- **Exclusão lógica.** Entidades têm `Ativo`; nada de `DELETE` físico que perca histórico.
- **Auditoria em toda escrita.** `AuditoriaMiddleware` + `ILogService`.
- **Material de aula** guarda só o `FileId` da Storage API — o backend não recebe `IFormFile`.

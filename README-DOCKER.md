# Docker — Class Room Intelligence

Stack completa em três serviços: **SQL Server**, **API (.NET 10)** e **frontend
(Angular compilado, servido por nginx)**.

```
navegador ──► :4210 (nginx) ──┬── /            → arquivos do Angular
                              ├── /api/        → api:8090  (backend)
                              ├── /swagger     → api:8090  (Swagger UI)
                              └── /storage-api → host.docker.internal:5041
                                                (Storage API existente, fora do compose)

:5109 ─────────────────────────────────────► api:8090   (acesso direto, opcional)
:14349 ────────────────────────────────────► sqlserver:1433
```

## Subir

```powershell
Copy-Item .env.example .env     # preencha MSSQL_SA_PASSWORD, JWT_KEY, BOOTSTRAP_ADMIN_PASSWORD
docker compose up -d --build
```

| Endereço                      | O que é                     |
| ----------------------------- | --------------------------- |
| http://localhost:4210         | **Frontend** (use este)     |
| http://localhost:4210/swagger | Swagger pelo proxy do nginx |
| http://localhost:5109/swagger | Swagger direto na API       |
| localhost:14349               | SQL Server (`sa`)           |

Estado dos serviços:

```powershell
docker compose ps
```

Os três devem aparecer como `healthy`.

## Reconstruir só o que mudou

```powershell
docker compose up -d --build frontend   # só o Angular
docker compose up -d --build api        # só o backend
docker compose logs -f frontend         # acompanhar o nginx
```

## Por que o frontend é compilado e servido por nginx

A app usa URLs **relativas** (`environment.ts`: `apiUrl: '/api'`,
`storageApiUrl: '/storage-api'`). Servir o build e as APIs na mesma origem pelo
nginx é o que elimina o CORS do navegador — e mantém o mesmo comportamento do
`ng serve` com `proxy.conf.json`.

| Arquivo                | Papel                                                                 |
| ---------------------- | --------------------------------------------------------------------- |
| `Dockerfile.frontend`  | stage `build` (Node 24 → `ng build`) e `runtime` (nginx 1.27-alpine)  |
| `docker/nginx.conf`    | SPA fallback (`try_files`) + proxy `/api`, `/swagger`, `/storage-api` |
| `.dockerignore` (raiz) | mantém `node_modules`, `dist`, `bin/obj` e **`.env`** fora da imagem  |

O contexto de build é a **raiz** do workspace (o Dockerfile mora lá); por isso o
`.dockerignore` da raiz é o que importa.

## Storage API

A Storage API **não** sobe neste compose: é um serviço já existente na máquina.
O nginx a alcança por `host.docker.internal:5041` e remove o prefixo
`/storage-api` antes de repassar (`proxy_pass http://host.docker.internal:5041/`
— a barra final é o `pathRewrite`).

Se a Storage não estiver rodando, o restante do sistema funciona: só o upload e
a abertura de arquivos falham, com mensagem na tela.

### JWT: um token serve para as duas APIs

A Storage API valida `issuer` **e** `audience` do token. Por isso o compose deste
projeto emite (`docker-compose.yml`) e valida os mesmos valores da Storage:

| Campo | Valor |
| ----- | ----- |
| `Jwt__Issuer`   | `ChatbotConversacional.Api`      |
| `Jwt__Audience` | `ChatbotConversacional.Frontend` |

Se voltar a `ClassRoomIntelligence.*`, a API do domínio continua funcionando mas
o upload para a Storage responde **401** (`IDX10214: Audience validation failed`)
mesmo com a mesma `JWT_KEY`.

### Postgres da Storage (`docker-compose.storage-db.yml`)

A Storage API precisa de um Postgres para o catálogo de arquivos. Como o compose
original dela não está mais em disco, a **fonte única** é o
`docker-compose.storage-db.yml` deste workspace:

```powershell
docker compose -f docker-compose.storage-db.yml up -d
```

Ele sobe um `postgres:16-alpine` persistente (volume nomeado
`chatbot-conversacional-docker_chatbot-postgres-data`), na rede
`chatbot-conversacional-docker_default` com o alias `postgres` e como
usuário/banco/senha que a Storage já espera — nenhuma config da Storage muda.

## Migrations do banco de dados

O schema vem de **migrations do EF Core** (pasta
`class-room-Intelligence.Infrastructure/Persistence/Migrations`), aplicadas
sozinhas no start da API (`db.Database.MigrateAsync()`). Não usamos mais
`EnsureCreated`, porque ele cria o schema direto do modelo e **não** consegue
atualizar um banco existente (mudar o tipo de uma chave exigia recriar o banco).

Mudou o modelo (entidade, FK, índice)? Gere uma migration nova:

```powershell
# Uma vez por máquina:
dotnet tool install --global dotnet-ef --version 10.0.0

cd class-room-Intelligence-api
dotnet ef migrations add NomeDaMudanca `
    -p class-room-Intelligence.Infrastructure `
    -s class-room-Intelligence-api `
    --output-dir Persistence\Migrations
```

- A migration **inicial** (`Initial`) foi gerada com todas as chaves em `Guid`
  (`uniqueidentifier`) e já está versionada. No start, a API aplica o que falta.
- `DesignTimeDbContextFactory` existe para o `dotnet ef` ler o modelo **sem**
  subir a API; a connection string de design time é só placeholder.
- Os testes (`BancoFixture`) também usam `MigrateAsync`, então o schema testado é
  exatamente o schema de produção.

## Notas de manutenção

- **Healthcheck do frontend usa `127.0.0.1`, não `localhost`.** No alpine o
  `localhost` resolve primeiro para IPv6 (`::1`) e o nginx escuta só em IPv4 —
  o container ficava `unhealthy` com o site no ar.
- **CORS:** a API recebe `Cors__AllowedOrigins__0 = http://localhost:4210` (via
  `FRONTEND_PORT`). Não é necessário para o uso normal (mesma origem pelo
  nginx), mas libera fetch direto e o "Try it out" do Swagger.
- **Portas.** `4200` e `8080` já estão ocupadas por outros apps nesta máquina,
  por isso o projeto usa `4210` (frontend), `8090` (API dentro da rede Docker)
  e `5109` (API publicada). O banco fica em `14349`. As portas do
  balcao-Intelligence (4201/5165/14333) também são distintas de propósito: os
  projetos rodam na mesma máquina e um não pode derrubar o outro.
- **Nunca** versione o `.env`. O `.dockerignore` o exclui do contexto de build,
  para que a senha do banco não vá parar numa camada de imagem.

## Limpar

```powershell
docker compose down            # para os containers, mantém o banco
docker compose down -v         # APAGA o volume do SQL Server
```

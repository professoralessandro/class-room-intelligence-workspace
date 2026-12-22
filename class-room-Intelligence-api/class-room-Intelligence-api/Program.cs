#region REFERENCES
using ClassRoomIntelligence.Api.Middleware;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Infrastructure.Persistence;
using ClassRoomIntelligence.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Hangfire;
using Hangfire.SqlServer;
using Hangfire.Dashboard;
using System.Security.Cryptography;
using System.Text;
#endregion REFERENCES

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ============================================================================
// BANCO (SQL Server, schema USUARIO/ESCOLA)
// ============================================================================
var connectionString = config.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection nao configurada. " +
        "Defina ConnectionStrings__DefaultConnection no ambiente ou no appsettings.");

builder.Services.AddDbContext<ClassRoomDbContext>(o => o.UseSqlServer(connectionString));

// ============================================================================
// SERVICOS (camada Infrastructure)
// ============================================================================
builder.Services.AddScoped<IProjetoService, ProjetoService>();
builder.Services.AddScoped<IClasseService, ClasseService>();
builder.Services.AddScoped<IAulaService, AulaService>();
builder.Services.AddScoped<IAulaProgressoService, AulaProgressoService>();
builder.Services.AddScoped<IFormularioAulaService, FormularioAulaService>();
builder.Services.AddScoped<IComentarioService, ComentarioService>();
builder.Services.AddScoped<IAlunoService, AlunoService>();
builder.Services.AddScoped<IConversaService, ConversaService>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddScoped<IPerfilService, PerfilService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IDossieVocalService, DossieVocalService>();

// ============================================================================
// WHATSAPP (RN08) - outbox + dispatcher em background
// ============================================================================
// Enabled=false por padrao: sem a Evolution configurada o loop nao roda e as
// mensagens ficam PENDENTES na tabela (nao se perdem, nao derrubam a API).
var whatsapp = config.GetSection("WhatsApp").Get<WhatsAppOptions>() ?? new WhatsAppOptions();
builder.Services.AddSingleton(whatsapp);
builder.Services.AddHostedService<WhatsAppDispatcher>();

// ============================================================================
// EMAIL (CRI-007) - lembrete "sua aula e amanha"
// ============================================================================
// Ativo=false por padrao: em dev o LogEmailSender registra no log e NADA sai.
// Pedir envio real sem credencial falha no START (mesma decisao do projeto de
// referencia): descobrir no primeiro dia de aula que o SMTP estava vazio e pior
// do que perceber agora.
//
builder.Services.Configure<EmailOptions>(config.GetSection(EmailOptions.Secao));
var emailOptions = config.GetSection(EmailOptions.Secao).Get<EmailOptions>() ?? new EmailOptions();
if (emailOptions.Ativo)
{
    if (string.IsNullOrWhiteSpace(emailOptions.Host) ||
        string.IsNullOrWhiteSpace(emailOptions.Usuario) ||
        string.IsNullOrWhiteSpace(emailOptions.Senha))
    {
        throw new InvalidOperationException(
            "Email:Ativo = true, mas Host/Usuario/Senha nao estao configurados. " +
            "Defina EMAIL_HOST, EMAIL_USUARIO e EMAIL_SENHA no .env (e confirme que o compose repassa Email__*).");
    }

    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
}
else
{
    builder.Services.AddScoped<IEmailSender, LogEmailSender>();
}

builder.Services.AddScoped<AulaEmailService>();
builder.Services.AddScoped<LembreteAulaJob>();

// Hangfire: o lembrete percorre alunos e envia e-mail (I/O externo, pode falhar)
// -- precisa de retry e historico, e nao pode viver dentro da requisicao. O
// storage e o mesmo SQL Server da aplicacao (o Hangfire cria o proprio schema
// HangFire no primeiro start).
builder.Services.AddHangfire(hf => hf
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connectionString));
builder.Services.AddHangfireServer();

// ============================================================================
// JWT
// ============================================================================
var jwtKey = config["Jwt:Key"] ?? Environment.GetEnvironmentVariable("Jwt__Key");
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    if (builder.Environment.IsDevelopment())
        jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));   // dev: efemero
    else
        throw new InvalidOperationException("Jwt:Key deve ter ao menos 32 bytes.");
}

// Issuer/Audience da Storage API (chatbot-conversacional-storage), nao do nome
// deste projeto: ela valida os dois e recusava o token daqui com 401 mesmo com
// a mesma JWT_KEY. Mesmo token serve para a API do dominio e para o upload.
var jwtIssuer = config["Jwt:Issuer"] ?? "ChatbotConversacional.Api";
var jwtAudience = config["Jwt:Audience"] ?? "ChatbotConversacional.Frontend";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();

// ============================================================================
// CORS (o frontend em dev roda em :4210)
// ============================================================================
var origens = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
if (builder.Environment.IsDevelopment())
    origens = origens.Concat(new[] { "http://localhost:4210", "http://localhost:4310" })
                     .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

if (origens.Length > 0)
{
    builder.Services.AddCors(o => o.AddPolicy("Frontend", p =>
        p.WithOrigins(origens).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
}

// ============================================================================
// CONTROLLERS + SWAGGER
// ============================================================================
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        // Enums como STRING ("Youtube", "Privado") e nao numero (4, 2).
        //
        // O padrao do System.Text.Json e serializar enum como inteiro: o
        // cliente enviava "tipo": "Youtube" e recebia
        //   The JSON value could not be converted to TipoMaterial
        // porque 1/2/3/4 nao sao "Youtube". Com o converter, o contrato da
        // API fica legivel e o DTO nao depende da ordem do enum no codigo.
        o.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "Class Room Intelligence API", Version = "v1" });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Informe apenas o token."
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
        }] = Array.Empty<string>()
    });
});

var app = builder.Build();

// ============================================================================
// PIPELINE
// ============================================================================
// Traduz excecao de dominio em status HTTP: KeyNotFound->404,
// UnauthorizedAccess->403, InvalidOperation->409, Argument->400.
app.UseMiddleware<ExceptionMappingMiddleware>();

// RN09: audita toda ESCRITA (POST/PUT/PATCH/DELETE) depois da resposta, com o
// status REAL.
//
// A ordem importa: UseAuthentication() vem ANTES para que ctx.User ja tenha as
// claims (quem escreveu) quando o middleware gravar. UseCors/UseAuthorization
// vem DEPOIS, entao uma escrita barrada por perfil (403) tambem entra na trilha
// -- tentativa negada e justamente o que se quer enxergar.

// Painel do Hangfire: ANTES de UseAuthentication. O dashboard NAO usa o JWT do
// dominio -- ele tem autenticacao propria (Hangfire.Dashboard.Authorization), e
// se ficasse depois do UseAuthentication o esquema padrao respondia 401 antes de
// o painel ser alcancado. Fica SO em Development: em producao o historico de
// e-mails e dado interno.
//
// `LocalRequestsOnly` seria o padrao do Hangfire e liberaria o painel sem login
// para quem esta em loopback; aqui ele exige a senha (Hangfire:Dashboard:*).
if (app.Environment.IsDevelopment())
{
    var hangfireDash = config.GetSection("Hangfire:Dashboard").Get<HangfireDashboardOptions>() ?? new HangfireDashboardOptions();
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = new[] { new HangfireDashboardAuthFilter(hangfireDash) }
    });
}

app.UseAuthentication();
app.UseMiddleware<AuditoriaMiddleware>();

app.UseSwagger();
app.UseSwaggerUI();

if (origens.Length > 0) app.UseCors("Frontend");
app.UseAuthorization();
app.MapControllers();

// ============================================================================
// BANCO: cria o database, os schemas e o seed no start (dev/docker)
// ============================================================================
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ClassRoomDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Bootstrap");

    // PASSO 1 -- o DATABASE em si. `EnsureCreated` NAO cria o banco: ele
    // assume que existe e falha com
    //   Error 4060: Cannot open database "ClassRoomIntelligence"
    // porque a connection string aponta para um banco que ainda nao existe.
    // Conectamos ao `master` e criamos se faltar.
    var csb = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
    var nomeBanco = csb.InitialCatalog;
    if (!string.IsNullOrWhiteSpace(nomeBanco))
    {
        var masterCs = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        }.ConnectionString;

        await using var master = new Microsoft.Data.SqlClient.SqlConnection(masterCs);
        await master.OpenAsync();
        await using (var cmd = master.CreateCommand())
        {
            // Nome vem da config (nao do usuario), mas escapar " e barato e
            // evita que um nome com aspas quebre o comando.
            cmd.CommandText = $"IF DB_ID(N'{nomeBanco.Replace("'", "''")}') IS NULL CREATE DATABASE [{nomeBanco.Replace("]", "]]")}]";
            await cmd.ExecuteNonQueryAsync();
        }
        logger.LogInformation("Database '{Nome}' verificado.", nomeBanco);
    }

    // PASSO 2 -- schemas. O EF cria as TABELAS no schema declarado, mas nao
    // cria o SCHEMA no SQL Server: sem isto o CREATE TABLE da migration falha.
    await db.Database.ExecuteSqlRawAsync("""
        IF SCHEMA_ID('USUARIO') IS NULL EXEC('CREATE SCHEMA USUARIO');
        IF SCHEMA_ID('ESCOLA')  IS NULL EXEC('CREATE SCHEMA ESCOLA');
        """);

    // PASSO 3 -- tabelas via MIGRATIONS (nao EnsureCreated).
    //
    // EnsureCreated criava o schema a partir do modelo e NAO tinha como aplicar
    // mudanca em banco existente (mudar int -> Guid exigia DROP DATABASE). Com
    // MigrateAsync, o schema vem de migrations versionadas e um banco ja
    // existente e atualizado (com dados) sem ser recriado. Por isso o
    // EnsureCreated de antes foi trocado aqui -- os dois NAO coexistem.
    await db.Database.MigrateAsync();
    logger.LogInformation("Banco migrado (schemas USUARIO/ESCOLA).");

    // Admin de bootstrap: cria se nao existir e troca a senha pendente.
    var emailAdmin = config["BootstrapAdmin:Email"] ?? "admin@classroom.local";
    var senhaAdmin = config["BootstrapAdmin:Password"] ?? "Admin@123456";

    var admin = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == emailAdmin);
    if (admin is null)
    {
        var hasher = new PasswordHasher<object>();
        admin = new ClassRoomIntelligence.Domain.Entities.Usuarios.Usuario
        {
            Nome = "Administrador",
            Email = emailAdmin,
            Perfil = "ADMIN",
            Ativo = true,
            SenhaHash = string.Empty
        };
        admin.SenhaHash = hasher.HashPassword(new object(), senhaAdmin);
        db.Usuarios.Add(admin);
        await db.SaveChangesAsync();
        logger.LogInformation("ADMIN criado: {Email}", emailAdmin);
    }
    else if (admin.SenhaHash == "PENDENTE_HASH_BOOTSTRAP" || string.IsNullOrEmpty(admin.SenhaHash))
    {
        var hasher = new PasswordHasher<object>();
        admin.SenhaHash = hasher.HashPassword(new object(), senhaAdmin);
        await db.SaveChangesAsync();
        logger.LogInformation("Senha pendente preenchida para {Email}", emailAdmin);
    }
}

// CRI-007: lembrete de aula por e-mail, todo dia as 09:00 (America/Sao_Paulo).
// 09h nao e madrugada: e-mail as 3h da manha e lido como spam.
if (!string.IsNullOrWhiteSpace(connectionString))
{
    var gerenciador = app.Services.GetRequiredService<IRecurringJobManager>();
    gerenciador.AddOrUpdate<LembreteAulaJob>(
        "lembrete-aulas-amanha",
        job => job.ExecutarAsync(null),
        "0 9 * * *",
        new RecurringJobOptions { TimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo") });

    app.Logger.LogInformation(
        "Job registrado: lembrete-aulas-amanha (09:00, America/Sao_Paulo). Email ativo={Ativo}.",
        emailOptions.Ativo);
}

app.Run();

/// <summary>Exposto para os testes de integracao (WebApplicationFactory).</summary>
public partial class Program { }

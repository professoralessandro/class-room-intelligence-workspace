#region REFERENCES
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Domain.Entities.Usuarios;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Cenario de teste: banco real (SQL Server do compose), criado e APAGADO a
    /// cada execucao.
    ///
    /// Por que SQL Server e nao InMemory: as regras desta feature dependem de
    /// comportamento do banco -- indices unicos (DataAula duplicada, matricula
    /// duplicada), <c>Contains</c> sobre subquery e Join. O InMemory aceita
    /// quase tudo e o teste passa onde a producao falha; o objetivo aqui e
    /// provar o que roda de verdade.
    ///
    /// O banco e <c>ClassRoomIntelligence_Tests</c>, separado do de
    /// desenvolvimento, e cada classe de teste cria seus proprios dados (ids
    /// nao colidem porque cada teste usa o seu professor/aluno).
    /// </summary>
    public sealed class BancoFixture : IAsyncLifetime
    {
        private const string NomeBancoTeste = "ClassRoomIntelligence_Tests";

        public string ConnectionString { get; }

        public BancoFixture()
        {
            var doAmbiente = Environment.GetEnvironmentVariable("CLASSROOM_TEST_DB");
            // 127.0.0.1 e nao "localhost": no Windows o "localhost" resolve
            // primeiro para IPv6 (::1) e o compose publica a porta SO em IPv4
            // (127.0.0.1:14349). O sintoma era "wait operation timed out" com o
            // banco saudavel -- o mesmo tropeco do healthcheck do nginx.
            ConnectionString = string.IsNullOrWhiteSpace(doAmbiente)
                ? "Server=127.0.0.1,14349;Database=" + NomeBancoTeste + ";User Id=sa;" +
                  "Password=ClassRoom-Local-Sql-2026!;Encrypt=True;TrustServerCertificate=True;" +
                  "Connect Timeout=30;"
                : doAmbiente;
        }

        public ClassRoomDbContext NovoContexto()
        {
            var options = new DbContextOptionsBuilder<ClassRoomDbContext>()
                .UseSqlServer(ConnectionString)
                .Options;
            return new ClassRoomDbContext(options);
        }

        public async Task InitializeAsync()
        {
            // Garante o database antes de migrar (o Migrate nao cria o banco).
            var master = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = "master" };
            await using (var conn = new Microsoft.Data.SqlClient.SqlConnection(master.ConnectionString))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $"IF DB_ID(N'{NomeBancoTeste}') IS NULL CREATE DATABASE [{NomeBancoTeste}]";
                await cmd.ExecuteNonQueryAsync();
            }

            await using var db = NovoContexto();
            await db.Database.ExecuteSqlRawAsync("""
                IF SCHEMA_ID('USUARIO') IS NULL EXEC('CREATE SCHEMA USUARIO');
                IF SCHEMA_ID('ESCOLA')  IS NULL EXEC('CREATE SCHEMA ESCOLA');
                """);
            // Schema via MIGRATIONS (mesmo caminho da API). O EnsureCreated nao
            // convive com migrations e criava um schema divergente do real.
            await db.Database.MigrateAsync();

            // Banco limpo a cada rodada: os testes nao dependem de ordem.
            await db.Database.ExecuteSqlRawAsync("""
                DELETE FROM ESCOLA.WhatsAppMensagens;
                DELETE FROM ESCOLA.DossieVocalRespostas;
                DELETE FROM ESCOLA.DossieVocalSessoes;
                DELETE FROM ESCOLA.DossieVocais;
                DELETE FROM ESCOLA.DossieVocalItens;
                DELETE FROM ESCOLA.DossieVocalSecoes;
                DELETE FROM ESCOLA.DossieVocalConjuntos;
                DELETE FROM ESCOLA.DossieTipos;
                DELETE FROM ESCOLA.AlunoComentarios;
                DELETE FROM ESCOLA.AulaFormularioRespostasItens;
                DELETE FROM ESCOLA.AulaFormularioRespostas;
                DELETE FROM ESCOLA.AulaFormularioOpcoes;
                DELETE FROM ESCOLA.AulaFormularioPerguntas;
                DELETE FROM ESCOLA.AulaFormularios;
                DELETE FROM ESCOLA.AulaAlunos;
                DELETE FROM ESCOLA.AulaProfessores;
                DELETE FROM ESCOLA.LembretesAulaEnviados;
                DELETE FROM ESCOLA.AulaComentarios;
                DELETE FROM ESCOLA.AulaMateriais;
                DELETE FROM ESCOLA.Aulas;
                DELETE FROM ESCOLA.Matriculas;
                DELETE FROM ESCOLA.AlunoProjetos;
                DELETE FROM ESCOLA.Classes;
                DELETE FROM ESCOLA.ProjetoProfessores;
                DELETE FROM ESCOLA.Projetos;
                DELETE FROM USUARIO.LogAuditoria;
                DELETE FROM USUARIO.Usuarios;
                """);
        }

        public Task DisposeAsync() => Task.CompletedTask;
    }

    /// <summary>
    /// Monta o grafo minimo Projeto -> Classe -> Aluno matriculado -> Aula, com
    /// um segundo professor/aluno fora do escopo (o "outro") para provar que o
    /// isolamento funciona.
    /// </summary>
    public sealed class Cenario
    {
        public required Guid ProfessorId { get; init; }
        public required Guid OutroProfessorId { get; init; }
        public required Guid AlunoId { get; init; }
        public required Guid OutroAlunoId { get; init; }
        public required Guid ProjetoId { get; init; }
        public required Guid OutroProjetoId { get; init; }
        public required Guid ClasseId { get; init; }
        public required Guid OutraClasseId { get; init; }
        public required Guid AulaId { get; init; }
        public required Guid AulaDeOutroAlunoId { get; init; }

        public EscopoUsuario EscopoProfessor => new(ProfessorId, "PROFESSOR", ProfessorId, null);
        public EscopoUsuario EscopoOutroProfessor => new(OutroProfessorId, "PROFESSOR", OutroProfessorId, null);
        public EscopoUsuario EscopoAluno => new(AlunoId, "ALUNO", null, AlunoId);
        public EscopoUsuario EscopoAdmin => new(Guid.NewGuid(), "ADMIN", null, null);

        /// <summary>ADMIN que tambem e o professor dono (RN02: o dono vem do token).</summary>
        public EscopoUsuario EscopoAdminComDono => new(Guid.NewGuid(), "ADMIN", ProfessorId, null);

        public static async Task<Cenario> CriarAsync(ClassRoomDbContext db)
        {
            var prof = new Usuario { Nome = "Professor Teste", Email = $"prof{Guid.NewGuid():N}@teste.local", Perfil = "PROFESSOR", SenhaHash = "x", Ativo = true };
            var outroProf = new Usuario { Nome = "Outro Professor", Email = $"outro{Guid.NewGuid():N}@teste.local", Perfil = "PROFESSOR", SenhaHash = "x", Ativo = true };
            var aluno = new Usuario { Nome = "Aluno Teste", Email = $"aluno{Guid.NewGuid():N}@teste.local", Perfil = "ALUNO", SenhaHash = "x", Ativo = true, Telefone = "5511999998888" };
            var outroAluno = new Usuario { Nome = "Outro Aluno", Email = $"outroaluno{Guid.NewGuid():N}@teste.local", Perfil = "ALUNO", SenhaHash = "x", Ativo = true, Telefone = "5511988887777" };
            db.Usuarios.AddRange(prof, outroProf, aluno, outroAluno);
            await db.SaveChangesAsync();

            var projeto = new Projeto { Nome = $"Projeto {Guid.NewGuid():N}", ProfessorId = prof.Id, Ativo = true };
            var outroProjeto = new Projeto { Nome = $"Projeto Outro {Guid.NewGuid():N}", ProfessorId = outroProf.Id, Ativo = true };
            db.Projetos.AddRange(projeto, outroProjeto);
            await db.SaveChangesAsync();

            var classe = new Classe { ProjetoId = projeto.Id, Nome = "Turma A", Ano = "2026", Semestre = "1", Ativo = true };
            var outraClasse = new Classe { ProjetoId = outroProjeto.Id, Nome = "Turma B", Ano = "2026", Semestre = "1", Ativo = true };
            db.Classes.AddRange(classe, outraClasse);
            await db.SaveChangesAsync();

            // Aluno matriculado APENAS na classe do professor dono.
            db.Matriculas.Add(new Matricula { ClasseId = classe.Id, AlunoId = aluno.Id, Situacao = "ATIVA", Ativo = true });
            await db.SaveChangesAsync();

            var aula = new Aula
            {
                ClasseId = classe.Id, Titulo = "Aula da turma", Conteudo = "Conteudo",
                DataAula = DateTime.UtcNow.Date.AddDays(1), Ativo = true
            };
            // Aula destinada SO ao outro aluno: o aluno do cenario nao pode ve-la.
            var aulaDeOutro = new Aula
            {
                ClasseId = classe.Id, Titulo = "Aula individual de outro", Conteudo = "Conteudo",
                DataAula = DateTime.UtcNow.Date.AddDays(2), Ativo = true
            };
            db.Aulas.AddRange(aula, aulaDeOutro);
            await db.SaveChangesAsync();

            db.AulaAlunos.Add(new AulaAluno { AulaId = aulaDeOutro.Id, AlunoId = outroAluno.Id });

            // Um comentario publico e um privado na aula principal.
            db.AulaComentarios.AddRange(
                new AulaComentario { AulaId = aula.Id, AutorId = prof.Id, Texto = "publico do professor", Visibilidade = VisibilidadeComentario.Publico, Ativo = true },
                new AulaComentario { AulaId = aula.Id, AutorId = prof.Id, Texto = "privado do professor", Visibilidade = VisibilidadeComentario.Privado, Ativo = true });
            await db.SaveChangesAsync();

            return new Cenario
            {
                ProfessorId = prof.Id,
                OutroProfessorId = outroProf.Id,
                AlunoId = aluno.Id,
                OutroAlunoId = outroAluno.Id,
                ProjetoId = projeto.Id,
                OutroProjetoId = outroProjeto.Id,
                ClasseId = classe.Id,
                OutraClasseId = outraClasse.Id,
                AulaId = aula.Id,
                AulaDeOutroAlunoId = aulaDeOutro.Id
            };
        }
    }
}

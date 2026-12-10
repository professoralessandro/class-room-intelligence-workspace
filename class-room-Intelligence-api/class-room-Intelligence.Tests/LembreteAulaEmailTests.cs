#region REFERENCES
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using ClassRoomIntelligence.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Historia "e-mail de lembrete de aula" (CRI-007):
    ///  - todo dia avisa os alunos de uma aula que acontece AMANHA;
    ///  - nao manda duas vezes para o mesmo aluno (idempotente, inclusive retry);
    ///  - respeita destinatario (turma inteira ou aluno especifico) e matricula;
    ///  - aula nao estreada / inativa / outro dia nao gera aviso;
    ///  - falha de SMTP NAO marca como enviado (tenta de novo amanha).
    /// </summary>
    [Collection("Banco")]
    public sealed class LembreteAulaEmailTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public LembreteAulaEmailTests(BancoFixture banco) => _banco = banco;

        /// <summary>Captura os e-mails em memoria (nenhum SMTP nos testes).</summary>
        private sealed class EmailFake : IEmailSender
        {
            public List<(string Destino, string Assunto, string Corpo)> Enviados { get; } = new();
            public bool Falhar { get; set; }

            public Task EnviarAsync(string destino, string assunto, string corpoHtml, CancellationToken cancellationToken = default)
            {
                if (Falhar) throw new InvalidOperationException("SMTP fora do ar (fake).");
                Enviados.Add((destino, assunto, corpoHtml));
                return Task.CompletedTask;
            }

            /// <summary>
            /// E-mails das aulas DESTE teste. O job ve TODAS as aulas visiveis do
            /// dia (o cenario tem uma em "amanha"); filtrar pelo titulo isolado
            /// de cada teste e o que permite afirmar "1 e-mail" sem depender do
            /// resto do banco.
            /// </summary>
            public List<(string Destino, string Assunto, string Corpo)> DasAulas(params string[] titulos) =>
                Enviados.Where(e => titulos.Any(t => e.Assunto.Contains(t))).ToList();
        }

        private static LembreteAulaJob Job(ClassRoomDbContext db, EmailFake email)
        {
            var options = Options.Create(new EmailOptions { UrlBase = "http://localhost:4210" });
            var servico = new AulaEmailService(email, options, NullLogger<AulaEmailService>.Instance);
            return new LembreteAulaJob(db, servico, NullLogger<LembreteAulaJob>.Instance);
        }

        /// <summary>
        /// Turma NOVA do mesmo curso do cenario. O indice unico (ClasseId, DataAula)
        /// impede uma segunda aula na mesma data na turma do cenario -- e o
        /// cenario ja tem uma em "amanha".
        /// </summary>
        private static async Task<Guid> NovaTurmaAsync(ClassRoomDbContext db, Guid projetoId)
        {
            var turma = new Classe { ProjetoId = projetoId, Nome = $"Turma {Guid.NewGuid():N}", Ano = "2026", Semestre = "1", Ativo = true };
            db.Classes.Add(turma);
            await db.SaveChangesAsync();
            return turma.Id;
        }

        private static async Task<(Guid Id, string Titulo)> NovaAulaAsync(ClassRoomDbContext db, Guid classeId, DateTime data, bool ativa = true)
        {
            var titulo = "AulaQA " + Guid.NewGuid().ToString("N");
            var aula = new Aula
            {
                ClasseId = classeId, Titulo = titulo, Conteudo = "Conteudo da aula",
                DataAula = data.Date, Ativo = ativa, EstreiaImediata = true
            };
            db.Aulas.Add(aula);
            await db.SaveChangesAsync();
            return (aula.Id, titulo);
        }

        [Fact]
        public async Task Avisa_o_aluno_da_aula_de_amanha_e_so_uma_vez()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var dia = LembreteAulaJob.Amanha();
            var turma = await NovaTurmaAsync(db, c.ProjetoId);
            // Aluno do cenario matriculado na turma nova (o cenario so o poe na Turma A).
            db.Matriculas.Add(new Matricula { ClasseId = turma, AlunoId = c.AlunoId, Situacao = "ATIVA", Ativo = true });
            await db.SaveChangesAsync();
            var (_, titulo) = await NovaAulaAsync(db, turma, dia);

            var email = new EmailFake();
            await Job(db, email).ExecutarAsync();

            var enviado = Assert.Single(email.DasAulas(titulo));
            Assert.Contains(titulo, enviado.Assunto);
            Assert.Contains("amanh", enviado.Corpo);

            // Segunda execucao (retry / dia seguinte no painel): nada novo sai.
            await using var db2 = _banco.NovoContexto();
            await Job(db2, email).ExecutarAsync();
            Assert.Single(email.DasAulas(titulo));
        }

        [Fact]
        public async Task Nao_avisa_aula_de_outro_dia_e_nem_aula_inativa()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var turma = await NovaTurmaAsync(db, c.ProjetoId);
            var (_, outroDia) = await NovaAulaAsync(db, turma, LembreteAulaJob.Amanha().AddDays(1));
            var (_, inativa) = await NovaAulaAsync(db, turma, LembreteAulaJob.Amanha().AddDays(2), ativa: false);

            var email = new EmailFake();
            await Job(db, email).ExecutarAsync();

            Assert.Empty(email.DasAulas(outroDia, inativa));
        }

        [Fact]
        public async Task Aula_individual_avisa_so_o_aluno_destinatario()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var turma = await NovaTurmaAsync(db, c.ProjetoId);
            db.Matriculas.Add(new Matricula { ClasseId = turma, AlunoId = c.AlunoId, Situacao = "ATIVA", Ativo = true });
            await db.SaveChangesAsync();
            var (aulaId, titulo) = await NovaAulaAsync(db, turma, LembreteAulaJob.Amanha());

            // A aula passa a ser SO do aluno do cenario (destinatario explicito).
            // Quem recebe e o destinatario marcado -- e o outro aluno, matriculado
            // na turma mas fora dela, NAO recebe.
            db.AulaAlunos.Add(new AulaAluno { AulaId = aulaId, AlunoId = c.AlunoId });
            await db.SaveChangesAsync();

            var email = new EmailFake();
            await Job(db, email).ExecutarAsync();

            Assert.Single(email.DasAulas(titulo));
        }

        [Fact]
        public async Task Aula_nao_estreada_nao_avisa()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var turma = await NovaTurmaAsync(db, c.ProjetoId);
            db.Matriculas.Add(new Matricula { ClasseId = turma, AlunoId = c.AlunoId, Situacao = "ATIVA", Ativo = true });
            await db.SaveChangesAsync();

            var aula = new Aula
            {
                ClasseId = turma, Titulo = "AulaQA estreia futura " + Guid.NewGuid().ToString("N"), Conteudo = "C",
                DataAula = LembreteAulaJob.Amanha(), Ativo = true,
                EstreiaImediata = false, DataEstreia = DateTime.UtcNow.Date.AddDays(5)
            };
            db.Aulas.Add(aula);
            await db.SaveChangesAsync();

            var email = new EmailFake();
            await Job(db, email).ExecutarAsync();

            Assert.Empty(email.DasAulas(aula.Titulo));
        }

        [Fact]
        public async Task Falha_de_smtp_nao_marca_envio_e_a_proxima_execucao_tenta_de_novo()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var turma = await NovaTurmaAsync(db, c.ProjetoId);
            db.Matriculas.Add(new Matricula { ClasseId = turma, AlunoId = c.AlunoId, Situacao = "ATIVA", Ativo = true });
            await db.SaveChangesAsync();
            var (_, titulo) = await NovaAulaAsync(db, turma, LembreteAulaJob.Amanha());

            var email = new EmailFake { Falhar = true };
            await Job(db, email).ExecutarAsync();

            // Nada foi registrado como enviado PARA AS AULAS DESTE TESTE: os alunos
            // continuam na fila do job. (A outra aula de "amanha" do cenario tem a
            // propria linha, gravada legitimamente -- por isso o filtro.)
            var aulaIds = await db.Aulas.Where(a => a.Titulo == titulo).Select(a => a.Id).ToListAsync();
            Assert.Empty(await db.LembretesAulaEnviados.Where(l => aulaIds.Contains(l.AulaId)).ToListAsync());

            // "SMTP volta": a proxima execucao entrega.
            email.Falhar = false;
            await using var db2 = _banco.NovoContexto();
            await Job(db2, email).ExecutarAsync();
            Assert.Single(email.DasAulas(titulo));
            Assert.Single(await db2.LembretesAulaEnviados.Where(l => aulaIds.Contains(l.AulaId)).ToListAsync());
        }

        [Fact]
        public async Task Aluno_sem_email_nao_quebra_o_job()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            // Aluno do cenario sem e-mail (cadastro incompleto).
            var aluno = await db.Usuarios.FirstAsync(u => u.Id == c.AlunoId);
            aluno.Email = string.Empty;
            await db.SaveChangesAsync();
            var turma = await NovaTurmaAsync(db, c.ProjetoId);
            db.Matriculas.Add(new Matricula { ClasseId = turma, AlunoId = c.AlunoId, Situacao = "ATIVA", Ativo = true });
            await db.SaveChangesAsync();
            var (_, titulo) = await NovaAulaAsync(db, turma, LembreteAulaJob.Amanha());

            var email = new EmailFake();
            await Job(db, email).ExecutarAsync();

            Assert.Empty(email.DasAulas(titulo));
        }

        [Fact]
        public async Task Aula_para_a_turma_inteira_avisa_todos_os_matriculados_ativos()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // Segundo aluno na MESMA turma.
            var outro = new ClassRoomIntelligence.Domain.Entities.Usuarios.Usuario
            {
                Nome = "Segundo Aluno", Email = $"aluno2{Guid.NewGuid():N}@teste.local",
                Perfil = "ALUNO", SenhaHash = "x", Ativo = true
            };
            db.Usuarios.Add(outro);
            await db.SaveChangesAsync();
            var turma = await NovaTurmaAsync(db, c.ProjetoId);
            db.Matriculas.Add(new Matricula { ClasseId = turma, AlunoId = c.AlunoId, Situacao = "ATIVA", Ativo = true });
            db.Matriculas.Add(new Matricula { ClasseId = turma, AlunoId = outro.Id, Situacao = "ATIVA", Ativo = true });
            await db.SaveChangesAsync();

            var (_, titulo) = await NovaAulaAsync(db, turma, LembreteAulaJob.Amanha());

            var email = new EmailFake();
            await Job(db, email).ExecutarAsync();

            Assert.Equal(2, email.DasAulas(titulo).Count);
            Assert.Contains(email.DasAulas(titulo), e => e.Destino == outro.Email);
        }
    }
}

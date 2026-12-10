#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using ClassRoomIntelligence.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Historia "dashboard do professor e do ADMIN" (CRI-010).
    ///
    /// O painel so vale se os NUMEROS forem verdadeiros e ESCOPADOS: o professor
    /// nao pode ver metrica de curso que nao e dele, e o ADMIN tem de ver a
    /// escola inteira. Estes testes cobrem os dois lados e as decisoes que o
    /// painel levanta (aluno sem progresso, aula sem consumo, aluno sem curso).
    ///
    /// <b>Dados exclusivos:</b> a base e limpa uma vez por rodada (BancoFixture)
    /// e TODOS os testes desta classe compartilham o banco. Por isso cada teste
    /// cria o seu professor, curso, turma e aluno e compara DENTRO do que criou
    /// (nunca o total da escola). Total da escola so e comparado com o banco.
    /// </summary>
    [Collection("Banco")]
    public sealed class DashboardTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public DashboardTests(BancoFixture banco) => _banco = banco;

        // ---------------------------------------------------------------- apoio

        private sealed class Ator
        {
            public required Guid ProfessorId { get; init; }
            public required Guid ProjetoId { get; init; }
            public required Guid ClasseId { get; init; }
            public required Guid AlunoId { get; init; }

            public EscopoUsuario Escopo => new(ProfessorId, "PROFESSOR", ProfessorId, null);
            public EscopoUsuario EscopoAluno => new(AlunoId, "ALUNO", null, AlunoId);
        }

        private static async Task<Ator> NovoAtorAsync(ClassRoomDbContext db, string sufixo, int aulas = 0)
        {
            var prof = new ClassRoomIntelligence.Domain.Entities.Usuarios.Usuario
            {
                Nome = $"Prof {sufixo}", Email = $"prof{sufixo}-{Guid.NewGuid():N}@teste.local",
                Perfil = "PROFESSOR", SenhaHash = "x", Ativo = true
            };
            db.Usuarios.Add(prof);
            await db.SaveChangesAsync();

            var projeto = new Projeto { Nome = $"Curso {sufixo}", ProfessorId = prof.Id, Ativo = true };
            db.Projetos.Add(projeto);
            await db.SaveChangesAsync();

            var classe = new Classe { ProjetoId = projeto.Id, Nome = $"Turma {sufixo}", Ano = "2026", Semestre = "1", Ativo = true };
            db.Classes.Add(classe);
            await db.SaveChangesAsync();

            var aluno = new ClassRoomIntelligence.Domain.Entities.Usuarios.Usuario
            {
                Nome = $"Aluno {sufixo}", Email = $"aluno{sufixo}-{Guid.NewGuid():N}@teste.local",
                Perfil = "ALUNO", SenhaHash = "x", Ativo = true, Telefone = "5511999990000"
            };
            db.Usuarios.Add(aluno);
            await db.SaveChangesAsync();

            db.Matriculas.Add(new Matricula { ClasseId = classe.Id, AlunoId = aluno.Id, Situacao = "ATIVA", Ativo = true });

            for (var i = 0; i < aulas; i++)
            {
                db.Aulas.Add(new Aula
                {
                    ClasseId = classe.Id, Titulo = $"Aula {sufixo} {i}", Conteudo = "C",
                    DataAula = DateTime.UtcNow.Date.AddDays(40 + i), Ativo = true, EstreiaImediata = true
                });
            }
            await db.SaveChangesAsync();

            return new Ator { ProfessorId = prof.Id, ProjetoId = projeto.Id, ClasseId = classe.Id, AlunoId = aluno.Id };
        }

        private static async Task<Guid> NovaAulaAsync(ClassRoomDbContext db, Guid classeId, string titulo, DateTime data)
        {
            var aula = new Aula
            {
                ClasseId = classeId, Titulo = titulo, Conteudo = "C",
                DataAula = data.Date, Ativo = true, EstreiaImediata = true
            };
            db.Aulas.Add(aula);
            await db.SaveChangesAsync();
            return aula.Id;
        }

        // ---------------------------------------------------------------- testes

        [Fact]
        public async Task Professor_ve_somente_os_proprios_cursos_e_alunos()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P1", aulas: 1);

            // Um segundo professor com curso e aluno: o painel do primeiro NAO pode
            // somar os dados dele.
            await NovoAtorAsync(db, "P2", aulas: 2);

            var painel = await new DashboardService(db).ObterAsync(a.Escopo);

            Assert.NotNull(painel.Professor);
            Assert.Null(painel.Escola);                                  // ADMIN so
            Assert.Equal(1, painel.Professor!.QuantidadeCursos);
            Assert.Equal(1, painel.Professor.Turmas);
            Assert.Equal(1, painel.Professor.Alunos);
            Assert.Equal(1, painel.Professor.Aulas);
            Assert.Single(painel.Professor.Cursos);
            Assert.Equal(a.ProjetoId, painel.Professor.Cursos[0].Id);
        }

        [Fact]
        public async Task Professor_sem_aula_publicada_nao_pode_ter_metrica_de_outro()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P3", aulas: 0);

            var painel = await new DashboardService(db).ObterAsync(a.Escopo);

            Assert.NotNull(painel.Professor);
            Assert.Equal(1, painel.Professor!.QuantidadeCursos);
            Assert.Equal(1, painel.Professor.Alunos);
            Assert.Equal(0, painel.Professor.Aulas);
            Assert.Equal(0, painel.Professor.AulasProximas);
        }

        [Fact]
        public async Task Admin_ve_a_escola_inteira_e_contagens_batem_com_o_banco()
        {
            await using var db = _banco.NovoContexto();
            var antes = await new DashboardService(db).ObterAsync(new EscopoUsuario(Guid.NewGuid(), "ADMIN", null, null));

            await NovoAtorAsync(db, "A1", aulas: 1);
            await NovoAtorAsync(db, "A2", aulas: 2);

            var escopoAdmin = new EscopoUsuario(Guid.NewGuid(), "ADMIN", null, null);
            var painel = await new DashboardService(db).ObterAsync(escopoAdmin);
            var e = painel.Escola!;

            Assert.NotNull(painel.Escola);
            // Numeros absolutos SO contra o banco (a base e compartilhada).
            Assert.Equal(await db.Usuarios.CountAsync(u => u.Ativo && u.Perfil == "PROFESSOR"), e.Professores);
            Assert.Equal(await db.Usuarios.CountAsync(u => u.Ativo && u.Perfil == "ALUNO"), e.Alunos);
            Assert.Equal(await db.Projetos.CountAsync(p => p.Ativo), e.QuantidadeCursos);
            Assert.Equal(await db.Classes.CountAsync(x => x.Ativo), e.Turmas);
            Assert.Equal(await db.Aulas.CountAsync(a => a.Ativo), e.Aulas);
            Assert.Equal(await db.Usuarios.CountAsync(), e.UsuariosAtivos + e.UsuariosInativos);

            // O delta e do que ESTE teste criou: 2 cursos e 3 aulas.
            Assert.Equal(2, e.QuantidadeCursos - antes.Escola!.QuantidadeCursos);
            Assert.Equal(3, e.Aulas - antes.Escola!.Aulas);
            Assert.NotEmpty(e.Decisoes);
            Assert.NotEmpty(e.AlunosPorCurso);
        }

        [Fact]
        public async Task Aluno_sem_conclusao_gera_decisao_de_alta_prioridade_e_aula_sem_consumo()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P4");
            // Aula PASSADA e estreada: o aluno ja podia concluir.
            await NovaAulaAsync(db, a.ClasseId, "Aula P4 passada", DateTime.UtcNow.Date.AddDays(-3));

            var painel = await new DashboardService(db).ObterAsync(a.Escopo);

            Assert.Equal(1, painel.Professor!.AlunosSemProgresso);
            Assert.Equal(1, painel.Professor.AulasSemConclusao);
            Assert.Equal(1, painel.Professor.AulasSemEngajamento);       // sem conclusao E sem comentario
            Assert.Contains(painel.Professor.Decisoes,
                d => d.Prioridade == "ALTA" && d.Titulo.Contains("sem nenhuma aula concluida"));
        }

        [Fact]
        public async Task Aula_futura_nao_conta_como_atraso()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P5");
            // So aula FUTURA: ninguem deveria ter concluido ainda.
            await NovaAulaAsync(db, a.ClasseId, "Aula P5 futura", DateTime.UtcNow.Date.AddDays(3));

            var painel = await new DashboardService(db).ObterAsync(a.Escopo);

            Assert.Equal(0, painel.Professor!.AulasSemConclusao);
            Assert.Equal(0, painel.Professor.AulasSemEngajamento);
            Assert.Equal(0, painel.Professor.AlunosSemProgresso);
            Assert.Equal(1, painel.Professor.AulasProximas);
        }

        [Fact]
        public async Task Aluno_sem_curso_vira_decisao_do_admin()
        {
            await using var db = _banco.NovoContexto();
            await NovoAtorAsync(db, "A3");
            var antes = (await new DashboardService(db).ObterAsync(new EscopoUsuario(Guid.NewGuid(), "ADMIN", null, null)))
                .Escola!.AlunosSemCurso;

            db.Usuarios.Add(new ClassRoomIntelligence.Domain.Entities.Usuarios.Usuario
            {
                Nome = "Aluno Solto", Email = $"solto{Guid.NewGuid():N}@teste.local",
                Perfil = "ALUNO", SenhaHash = "x", Ativo = true
            });
            await db.SaveChangesAsync();

            var painel = await new DashboardService(db).ObterAsync(new EscopoUsuario(Guid.NewGuid(), "ADMIN", null, null));

            Assert.Equal(antes + 1, painel.Escola!.AlunosSemCurso);
            Assert.Contains(painel.Escola.Decisoes,
                d => d.Prioridade == "ALTA" && d.Titulo.Contains("sem nenhum curso"));
        }

        [Fact]
        public async Task Conclusao_e_media_saem_do_progresso_real()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P6");
            var aulaId = await NovaAulaAsync(db, a.ClasseId, "Aula P6 avaliada", DateTime.UtcNow.Date.AddDays(-5));

            var progresso = new AulaProgressoService(db);
            await progresso.ConcluirAsync(aulaId, a.EscopoAluno);
            await progresso.AvaliarAsync(aulaId, new AvaliarAulaRequestDto { Nota = 4 }, a.EscopoAluno);

            var painel = await new DashboardService(db).ObterAsync(a.Escopo);
            var p = painel.Professor!;

            Assert.Equal(1, p.QuantidadeAvaliacoes);
            Assert.Equal(4, p.MediaAvaliacao);

            // A taxa e por AULA PASSADA: 1 aula, com conclusao -> 100%.
            Assert.Equal(1, p.Conclusao.Total);
            Assert.Equal(1, p.Conclusao.Concluidas);
            Assert.Equal(100, p.Conclusao.Percentual);

            var curso = p.Cursos.Single(x => x.Id == a.ProjetoId);
            Assert.Equal(4, curso.MediaAvaliacao);
            Assert.Equal(1, curso.Conclusao.Concluidas);
            Assert.Equal(1, curso.Conclusao.Total);
            Assert.Equal(100, curso.Conclusao.Percentual);
        }

        [Fact]
        public async Task Taxa_de_conclusao_usa_a_aula_e_nao_o_registro_de_progresso()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P9");
            // Duas aulas passadas, NENHUM progresso: a taxa tem de ser 0 de 2
            // (antes contava linhas de progresso e exibia "0 de 0", que nao diz
            // nada -- defeito visto na tela).
            await NovaAulaAsync(db, a.ClasseId, "Aula P9-a", DateTime.UtcNow.Date.AddDays(-7));
            await NovaAulaAsync(db, a.ClasseId, "Aula P9-b", DateTime.UtcNow.Date.AddDays(-6));

            var painel = await new DashboardService(db).ObterAsync(a.Escopo);

            Assert.Equal(0, painel.Professor!.Conclusao.Concluidas);
            Assert.Equal(2, painel.Professor.Conclusao.Total);
            Assert.Equal(0, painel.Professor.Conclusao.Percentual);
        }

        [Fact]
        public async Task Aulas_por_professor_usa_autoria_da_aula()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P10");
            await NovaAulaAsync(db, a.ClasseId, "Aula P10", DateTime.UtcNow.Date.AddDays(2));

            var painel = await new DashboardService(db).ObterAsync(new EscopoUsuario(Guid.NewGuid(), "ADMIN", null, null));

            // O ranking mostra o professor DE FATO responsavel pela aula (dono),
            // mesmo que o curso tenha sido criado por um ADMIN.
            var meu = Assert.Single(painel.Escola!.AulasPorProfessor, x => x.Rotulo == "Prof P10");
            Assert.Equal(1, meu.Quantidade);
        }

        [Fact]
        public async Task Aluno_do_professor_e_o_unico_nas_metricas_de_alunos()
        {
            await using var db = _banco.NovoContexto();
            var a = await NovoAtorAsync(db, "P7");
            var alheio = await NovoAtorAsync(db, "P8");
            await NovaAulaAsync(db, a.ClasseId, "Aula P7 passada", DateTime.UtcNow.Date.AddDays(-6));

            var painel = await new DashboardService(db).ObterAsync(a.Escopo);

            // A lista de alunos em risco e SO do professor: o aluno do curso alheio
            // nao aparece.
            Assert.DoesNotContain(painel.Professor!.AlunosEmRisco, x => x.Id == alheio.AlunoId);
            Assert.Contains(painel.Professor.AlunosEmRisco, x => x.Id == a.AlunoId);
        }
    }
}

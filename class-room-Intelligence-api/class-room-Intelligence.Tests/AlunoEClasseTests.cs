#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Seccao 4.4 / 7.1: a area de alunos e do professor, e a listagem de uma
    /// turma nao expoe os colegas para o aluno.
    /// </summary>
    [Collection("Banco")]
    public sealed class AlunoEClasseTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public AlunoEClasseTests(BancoFixture banco) => _banco = banco;

        [Fact]
        public async Task Professor_ve_a_ficha_do_aluno_da_sua_classe()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AlunoService(db);

            var detalhe = await service.ObterAsync(c.AlunoId, c.EscopoProfessor);

            Assert.Equal(c.AlunoId, detalhe.Id);
            Assert.Contains(detalhe.Classes, x => x.Id == c.ClasseId);
        }

        [Fact]
        public async Task Professor_de_outra_classe_nao_abre_a_ficha_do_aluno()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AlunoService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.ObterAsync(c.AlunoId, c.EscopoOutroProfessor));
        }

        [Fact]
        public async Task Aluno_nao_abre_a_area_de_alunos()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AlunoService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.ObterAsync(c.OutroAlunoId, c.EscopoAluno));
        }

        [Fact]
        public async Task Aluno_nao_lista_os_colegas_da_turma()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            // Sem esta checagem o aluno recebia nome/e-mail/telefone dos colegas.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => classeService.ListarAlunosAsync(c.ClasseId, c.EscopoAluno));
        }

        [Fact]
        public async Task Professor_lista_os_alunos_matriculados_na_sua_turma()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            var alunos = await classeService.ListarAlunosAsync(c.ClasseId, c.EscopoProfessor);

            Assert.Contains(alunos, a => a.Id == c.AlunoId);
        }

        [Fact]
        public async Task Aluno_nao_pode_matricular_se()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => classeService.MatricularAsync(c.ClasseId, c.OutroAlunoId, c.EscopoAluno));
        }

        [Fact]
        public async Task Matricula_duplicada_gera_conflito()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            // O aluno ja esta matriculado pela fixture.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => classeService.MatricularAsync(c.ClasseId, c.AlunoId, c.EscopoProfessor));
        }

        [Fact]
        public async Task Desmatricula_e_logica_e_mantem_o_historico()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            await classeService.DesmatricularAsync(c.ClasseId, c.AlunoId, c.EscopoProfessor);

            await using var check = _banco.NovoContexto();
            var m = check.Matriculas.FirstOrDefault(x => x.ClasseId == c.ClasseId && x.AlunoId == c.AlunoId);
            Assert.NotNull(m);
            Assert.False(m!.Ativo);                    // RN10: nao apaga
            Assert.Equal("CANCELADA", m.Situacao);
        }

        // =====================================================================
        // CRI-014 -- TURMAS: um curso tem N turmas; o aluno nao se repete no curso
        // =====================================================================

        [Fact]
        public async Task Curso_tem_varias_turmas_de_turnos_e_semestres_diferentes()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            var manha = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = "Turma da Manha", Ano = "2026", Semestre = "1", Turno = "Manha"
            }, c.EscopoProfessor);
            var noite = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = "Turma da Noite", Ano = "2026", Semestre = "2", Turno = "Noite"
            }, c.EscopoProfessor);

            var turmas = await classeService.ListarAsync(c.ProjetoId, c.EscopoProfessor);
            Assert.Contains(turmas, t => t.Id == manha.Id && t.Turno == "Manha" && t.Semestre == "1");
            Assert.Contains(turmas, t => t.Id == noite.Id && t.Turno == "Noite" && t.Semestre == "2");
            Assert.All(turmas, t => Assert.Equal(c.ProjetoId, t.ProjetoId));
            // O nome do curso vem preenchido para a tela de Turmas.
            Assert.All(turmas, t => Assert.False(string.IsNullOrWhiteSpace(t.ProjetoNome)));
        }

        [Fact]
        public async Task Turma_com_nome_repetido_no_mesmo_curso_e_conflito()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(() => classeService.CriarAsync(
                new ClasseRequestDto { ProjetoId = c.ProjetoId, Nome = "Turma A" }, c.EscopoProfessor));
        }

        [Fact]
        public async Task Aluno_nao_se_repetenoutra_turma_do_mesmo_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);
            var outra = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = $"Turma Noite {Guid.NewGuid():N}", Turno = "Noite"
            }, c.EscopoProfessor);

            // O aluno ja esta ativo na Turma A do MESMO curso -> 409.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => classeService.MatricularAsync(outra.Id, c.AlunoId, c.EscopoProfessor));
        }

        [Fact]
        public async Task Desmatricular_do_curso_libera_a_matricula_em_outra_turma_do_mesmo_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);
            var outra = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = $"Turma Noite {Guid.NewGuid():N}", Turno = "Noite"
            }, c.EscopoProfessor);

            await classeService.DesmatricularAsync(c.ClasseId, c.AlunoId, c.EscopoProfessor);
            await classeService.MatricularAsync(outra.Id, c.AlunoId, c.EscopoProfessor);

            var alunos = await classeService.ListarAlunosAsync(outra.Id, c.EscopoProfessor);
            Assert.Contains(alunos, a => a.Id == c.AlunoId);
        }

        [Fact]
        public async Task Aluno_pode_estar_em_turmas_de_cursos_diferentes()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            // Outra turma em OUTRO curso (projeto do outro professor nao e visivel, entao
            // criamos um segundo curso do mesmo professor).
            var outroCurso = new ClassRoomIntelligence.Domain.Entities.ClassRoom.Projeto
            {
                Nome = $"Curso {Guid.NewGuid():N}", ProfessorId = c.ProfessorId, Ativo = true
            };
            db.Projetos.Add(outroCurso);
            await db.SaveChangesAsync();
            var turmaOutroCurso = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = outroCurso.Id, Nome = "Turma Unica"
            }, c.EscopoProfessor);

            await classeService.MatricularAsync(turmaOutroCurso.Id, c.AlunoId, c.EscopoProfessor);

            var alunos = await classeService.ListarAlunosAsync(turmaOutroCurso.Id, c.EscopoProfessor);
            Assert.Contains(alunos, a => a.Id == c.AlunoId);
        }

        [Fact]
        public async Task Editar_turma_muda_nome_turno_semana_e_semestre_mas_nao_o_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            var editada = await classeService.AtualizarAsync(c.ClasseId, new ClasseRequestDto
            {
                ProjetoId = c.OutroProjetoId, // ignorado: o curso da turma nao muda
                Nome = "Turma A - Noite", Ano = "2026", Semestre = "2", Turno = "Noite"
            }, c.EscopoProfessor);

            Assert.Equal(c.ProjetoId, editada.ProjetoId);
            Assert.Equal("Turma A - Noite", editada.Nome);
            Assert.Equal("Noite", editada.Turno);
            Assert.Equal("2", editada.Semestre);
        }

        [Fact]
        public async Task Desativar_turma_com_aluno_ativo_e_conflito()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => classeService.DesativarAsync(c.ClasseId, c.EscopoProfessor));

            await classeService.DesmatricularAsync(c.ClasseId, c.AlunoId, c.EscopoProfessor);
            await classeService.DesativarAsync(c.ClasseId, c.EscopoProfessor);
            var turmas = await classeService.ListarAsync(c.ProjetoId, c.EscopoProfessor);
            Assert.DoesNotContain(turmas, t => t.Id == c.ClasseId);
        }

        [Fact]
        public async Task Aluno_nao_lista_nem_cria_turmas()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => classeService.ListarTodasAsync(c.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => classeService.CriarAsync(
                new ClasseRequestDto { ProjetoId = c.ProjetoId, Nome = "Turma X" }, c.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => classeService.AtualizarAsync(
                c.ClasseId, new ClasseRequestDto { ProjetoId = c.ProjetoId, Nome = "Turma X" }, c.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => classeService.DesativarAsync(c.ClasseId, c.EscopoAluno));
        }

        [Fact]
        public async Task Professor_de_outro_curso_nao_edita_turma_alheia()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => classeService.AtualizarAsync(
                c.ClasseId, new ClasseRequestDto { ProjetoId = c.ProjetoId, Nome = "Invasao" }, c.EscopoOutroProfessor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => classeService.DesativarAsync(c.ClasseId, c.EscopoOutroProfessor));
        }

        [Fact]
        public async Task Alunos_elegiveis_mostram_quem_esta_em_outra_turma_do_mesmo_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);
            // Vinculo de CURSO do aluno (sem turma nova): o segundo aluno do
            // cenario so tem matricula na turma A do cenario.
            db.AlunoProjetos.Add(new ClassRoomIntelligence.Domain.Entities.ClassRoom.AlunoProjeto { ProjetoId = c.ProjetoId, AlunoId = c.AlunoId, Ativo = true });
            await db.SaveChangesAsync();
            var noite = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = $"Turma Noite {Guid.NewGuid():N}", Turno = "Noite"
            }, c.EscopoProfessor);

            var elegiveis = await classeService.AlunosElegiveisAsync(noite.Id, c.EscopoProfessor);

            // O aluno esta na Turma A do mesmo curso -> aparece BLOQUEADO com o nome da turma.
            var aluno = elegiveis.Single(a => a.Id == c.AlunoId);
            Assert.Equal("Turma A", aluno.OutraTurma);
            Assert.False(aluno.NestaTurma);
            // Na propria turma A ele aparece como ja matriculado.
            var naTurmaA = await classeService.AlunosElegiveisAsync(c.ClasseId, c.EscopoProfessor);
            Assert.True(naTurmaA.Single(a => a.Id == c.AlunoId).NestaTurma);
        }

        // =====================================================================
        // CRI-015 -- limMax de alunos por turma (ou ILIMITADO)
        // =====================================================================

        [Fact]
        public async Task Turma_sem_limite_e_ilimitada_e_aceita_qualquer_quantidade()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            var turma = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = $"Turma Ilimitada {Guid.NewGuid():N}"
            }, c.EscopoProfessor);

            Assert.True(turma.Ilimitada);
            Assert.Null(turma.QuantidadeMaximaAlunos);
            Assert.Null(turma.VagasDisponiveis);

            // Nao recusa por limite: um aluno fora da turma A entra na ilimitada.
            await classeService.MatricularAsync(turma.Id, c.OutroAlunoId, c.EscopoProfessor);
            var lida = (await classeService.ListarAsync(c.ProjetoId, c.EscopoProfessor)).Single(t => t.Id == turma.Id);
            Assert.Equal(1, lida.QuantidadeAlunos);
            Assert.Null(lida.VagasDisponiveis);
        }

        /// <summary>Cria um aluno novo (livre de turma) para os testes de limite.</summary>
        private static async Task<Guid> NovoAlunoAsync(ClassRoomIntelligence.Infrastructure.Persistence.ClassRoomDbContext db)
        {
            var u = new ClassRoomIntelligence.Domain.Entities.Usuarios.Usuario
            {
                Nome = $"Aluno Limite {Guid.NewGuid():N}",
                Email = $"limite{Guid.NewGuid():N}@teste.local",
                Perfil = "ALUNO", SenhaHash = "x", Ativo = true
            };
            db.Usuarios.Add(u);
            await db.SaveChangesAsync();
            return u.Id;
        }

        [Fact]
        public async Task Turma_com_limite_recusa_matricula_quando_lotada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);
            var aluno1 = await NovoAlunoAsync(db);
            var aluno2 = await NovoAlunoAsync(db);

            var turma = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = $"Turma Limite 1 {Guid.NewGuid():N}", QuantidadeMaximaAlunos = 1
            }, c.EscopoProfessor);
            Assert.False(turma.Ilimitada);
            Assert.Equal(1, turma.QuantidadeMaximaAlunos);
            Assert.Equal(1, turma.VagasDisponiveis);

            await classeService.MatricularAsync(turma.Id, aluno1, c.EscopoProfessor);
            var lotada = (await classeService.ListarAsync(c.ProjetoId, c.EscopoProfessor)).Single(t => t.Id == turma.Id);
            Assert.Equal(0, lotada.VagasDisponiveis);

            // O segundo aluno e recusado (409): a turma esta lotada.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => classeService.MatricularAsync(turma.Id, aluno2, c.EscopoProfessor));
        }

        [Fact]
        public async Task Limite_de_alunos_nao_pode_ser_menor_que_os_ja_matriculados()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            // A Turma A do cenario tem 1 aluno ativo.
            await Assert.ThrowsAsync<ArgumentException>(() => classeService.AtualizarAsync(c.ClasseId, new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = "Turma A", QuantidadeMaximaAlunos = 0
            }, c.EscopoProfessor));

            // Reduzir para 1 pode (bate exatamente com o matriculado); subir para 5 pode.
            var ok = await classeService.AtualizarAsync(c.ClasseId, new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = "Turma A", QuantidadeMaximaAlunos = 1
            }, c.EscopoProfessor);
            Assert.Equal(1, ok.QuantidadeMaximaAlunos);
            Assert.Equal(0, ok.VagasDisponiveis);

            // Tornar ILIMITADA de novo (nulo) tambem pode.
            var ilimitada = await classeService.AtualizarAsync(c.ClasseId, new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = "Turma A", QuantidadeMaximaAlunos = null
            }, c.EscopoProfessor);
            Assert.True(ilimitada.Ilimitada);
        }

        [Fact]
        public async Task Limite_invalido_zero_e_recusado_na_criacao()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            await Assert.ThrowsAsync<ArgumentException>(() => classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = $"Turma Zero {Guid.NewGuid():N}", QuantidadeMaximaAlunos = 0
            }, c.EscopoProfessor));
        }

        [Fact]
        public async Task Desmatricular_libera_vaga_na_turma_com_limite()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);
            var aluno1 = await NovoAlunoAsync(db);
            var aluno2 = await NovoAlunoAsync(db);

            var turma = await classeService.CriarAsync(new ClasseRequestDto
            {
                ProjetoId = c.ProjetoId, Nome = $"Turma Vaga {Guid.NewGuid():N}", QuantidadeMaximaAlunos = 1
            }, c.EscopoProfessor);
            await classeService.MatricularAsync(turma.Id, aluno1, c.EscopoProfessor);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => classeService.MatricularAsync(turma.Id, aluno2, c.EscopoProfessor));

            await classeService.DesmatricularAsync(turma.Id, aluno1, c.EscopoProfessor);
            await classeService.MatricularAsync(turma.Id, aluno2, c.EscopoProfessor);
            var lida = (await classeService.ListarAsync(c.ProjetoId, c.EscopoProfessor)).Single(t => t.Id == turma.Id);
            Assert.Equal(1, lida.QuantidadeAlunos);
            Assert.Equal(0, lida.VagasDisponiveis);
        }

        [Fact]
        public async Task Listar_todas_traz_as_turmas_dos_cursos_do_professor()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var classeService = new ClasseService(db);

            var todas = await classeService.ListarTodasAsync(c.EscopoProfessor);

            Assert.Contains(todas, t => t.Id == c.ClasseId && t.ProjetoId == c.ProjetoId && t.ProjetoNome != null);
            Assert.DoesNotContain(todas, t => t.Id == c.OutraClasseId);   // turma do outro professor
            Assert.Contains(todas, t => t.Id == c.ClasseId && t.Nome != null);
        }
    }
}

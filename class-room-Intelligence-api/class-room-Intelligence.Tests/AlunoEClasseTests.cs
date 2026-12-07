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
    }
}

#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Historia "experiencia do usuario na tela de Alunos":
    ///  - a foto do aluno (definida pelo proprio aluno ou pelo ADMIN) chega na
    ///    area de Alunos;
    ///  - a ficha traz, por aula, se o aluno CONCLUIU (e a nota) ou se esta
    ///    ATRASADO -- a decisao de "atraso" depende da Progresso + data.
    /// </summary>
    [Collection("Banco")]
    public sealed class AlunoExperienciaTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public AlunoExperienciaTests(BancoFixture banco) => _banco = banco;

        [Fact]
        public async Task O_aluno_define_a_propria_foto_e_ela_aparece_na_area_de_alunos()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var perfil = new PerfilService(db);
            var atualizado = await perfil.AtualizarAsync(
                new MeuPerfilRequestDto { Nome = "Aluno Teste", FotoFileId = "foto-aluno-01" }, c.EscopoAluno);

            Assert.Equal("foto-aluno-01", atualizado.FotoFileId);

            // O professor enxerga a foto na lista e na ficha.
            var alunoService = new AlunoService(db);
            var lista = await alunoService.ListarAsync(null, c.EscopoProfessor);
            Assert.Equal("foto-aluno-01", lista.Single(a => a.Id == c.AlunoId).FotoFileId);

            var ficha = await alunoService.ObterAsync(c.AlunoId, c.EscopoProfessor);
            Assert.Equal("foto-aluno-01", ficha.FotoFileId);
        }

        [Fact]
        public async Task Sem_foto_o_campo_e_nulo_e_a_tela_cai_para_a_inicial()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var alunoService = new AlunoService(db);
            var ficha = await alunoService.ObterAsync(c.AlunoId, c.EscopoProfessor);

            Assert.Null(ficha.FotoFileId);
        }

        [Fact]
        public async Task Perfil_nao_edita_outro_usuario_porque_o_id_vem_do_token()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var perfil = new PerfilService(db);

            // O escopo e do outro aluno: so o registro DELE muda.
            await perfil.AtualizarAsync(
                new MeuPerfilRequestDto { Nome = "Outro Aluno", FotoFileId = "foto-outro" }, c.EscopoAluno);

            var doAluno = await perfil.ObterAsync(c.EscopoAluno);
            Assert.Equal("foto-outro", doAluno.FotoFileId);

            var restaurar = new PerfilService(db);
            var outro = await restaurar.ObterAsync(new ClassRoomIntelligence.Application.Interfaces.EscopoUsuario(c.OutroAlunoId, "ALUNO", null, c.OutroAlunoId));
            Assert.Null(outro.FotoFileId);
        }

        [Fact]
        public async Task Ficha_traz_a_conclusao_da_aula_por_aluno()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // O aluno conclui a aula principal (a outra e de outro aluno e nao entra na ficha).
            var progresso = new AulaProgressoService(db);
            await progresso.ConcluirAsync(c.AulaId, c.EscopoAluno);
            await progresso.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 4 }, c.EscopoAluno);

            var ficha = await new AlunoService(db).ObterAsync(c.AlunoId, c.EscopoProfessor);

            var aula = ficha.Aulas.Single(a => a.Id == c.AulaId);
            Assert.True(aula.Progresso!.Concluida);
            Assert.Equal(4, aula.Progresso.Nota);

            // Aula do outro aluno nao aparece na ficha deste aluno.
            Assert.DoesNotContain(ficha.Aulas, a => a.Id == c.AulaDeOutroAlunoId);
        }

        [Fact]
        public async Task Aula_nao_concluida_chega_como_pendente_na_ficha()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var ficha = await new AlunoService(db).ObterAsync(c.AlunoId, c.EscopoProfessor);
            var aula = ficha.Aulas.Single(a => a.Id == c.AulaId);

            Assert.False(aula.Progresso!.Concluida);
            Assert.Null(aula.Progresso.Nota);
        }
    }
}

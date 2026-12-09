#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// O status da aula na tela do aluno depende do progresso vir JUNTO na
    /// LISTAGEM. Antes, o progresso so chegava no detalhe e a tela marcava a
    /// aula concluida como "em atraso" -- foi o defeito encontrado no navegador.
    /// </summary>
    [Collection("Banco")]
    public sealed class AulaStatusListagemTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public AulaStatusListagemTests(BancoFixture banco) => _banco = banco;

        [Fact]
        public async Task Listagem_traz_o_progresso_do_aluno()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var progresso = new AulaProgressoService(db);
            await progresso.ConcluirAsync(c.AulaId, c.EscopoAluno);
            await progresso.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 5 }, c.EscopoAluno);

            var aulas = await new AulaService(db).ListarAsync(null, null, null, c.EscopoAluno);
            var aula = aulas.Single(a => a.Id == c.AulaId);

            Assert.NotNull(aula.Progresso);
            Assert.True(aula.Progresso!.Concluida);
            Assert.Equal(5, aula.Progresso.Nota);

            // So as aulas do aluno chegam, todas com progresso preenchido (a de
            // outro aluno nem aparece: RN05).
            Assert.DoesNotContain(aulas, a => a.Id == c.AulaDeOutroAlunoId);
            Assert.All(aulas, a => Assert.NotNull(a.Progresso));
        }

        [Fact]
        public async Task Professor_nao_recebe_progresso_de_aluno_na_listagem()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var aulas = await new AulaService(db).ListarAsync(null, null, null, c.EscopoProfessor);

            Assert.All(aulas, a => Assert.Null(a.Progresso));
        }
    }
}

#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// RN11: o ALUNO marca a aula como concluida e, so depois, vota com 1..5
    /// estrelas. Regras cobertas aqui:
    ///   * professor/ADMIN nao concluem/avaliam (so o aluno);
    ///   * aluno so opera aula destinada a ele;
    ///   * avaliar antes de concluir -> conflito (409);
    ///   * nota fora de 1..5 -> 400;
    ///   * reavaliar sobrescreve (uma linha por aula/aluno);
    ///   * a media das notas aparece no detalhe da aula.
    /// </summary>
    [Collection("Banco")]
    public sealed class AulaProgressoTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public AulaProgressoTests(BancoFixture banco) => _banco = banco;

        [Fact]
        public async Task Aluno_conclui_e_avalia_a_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaProgressoService(db);

            var aposConcluir = await service.ConcluirAsync(c.AulaId, c.EscopoAluno);
            Assert.True(aposConcluir.Concluida);
            Assert.Null(aposConcluir.Nota);
            Assert.True(aposConcluir.PodeAvaliar);

            var aposAvaliar = await service.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 5 }, c.EscopoAluno);
            Assert.Equal(5, aposAvaliar.Nota);
            Assert.NotNull(aposAvaliar.AvaliadaEm);
        }

        [Fact]
        public async Task Avaliar_antes_de_concluir_e_rejeitado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaProgressoService(db);

            // Conflito (409): a nota sem a leitura concluida nao significa nada.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 4 }, c.EscopoAluno));
        }

        [Fact]
        public async Task Nota_fora_do_intervalo_e_rejeitada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaProgressoService(db);
            await service.ConcluirAsync(c.AulaId, c.EscopoAluno);

            await Assert.ThrowsAsync<ArgumentException>(
                () => service.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 6 }, c.EscopoAluno));
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 0 }, c.EscopoAluno));
        }

        [Fact]
        public async Task Reavaliar_sobrescreve_a_nota_e_nao_duplica_linha()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaProgressoService(db);

            await service.ConcluirAsync(c.AulaId, c.EscopoAluno);
            await service.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 2 }, c.EscopoAluno);
            var final = await service.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 4 }, c.EscopoAluno);

            Assert.Equal(4, final.Nota);

            await using var check = _banco.NovoContexto();
            var linhas = check.AulaProgressos.Count(p => p.AulaId == c.AulaId && p.AlunoId == c.AlunoId);
            Assert.Equal(1, linhas);
        }

        [Fact]
        public async Task Professor_nao_pode_concluir_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaProgressoService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.ConcluirAsync(c.AulaId, c.EscopoProfessor));
        }

        [Fact]
        public async Task Aluno_nao_conclui_aula_que_nao_e_para_ele()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaProgressoService(db);

            // AulaDeOutroAluno e destinada ao OutroAluno; o aluno do cenario nao ve.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.ConcluirAsync(c.AulaDeOutroAlunoId, c.EscopoAluno));
        }

        [Fact]
        public async Task Detalhe_da_aula_traz_a_media_das_notas_para_todos()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var progresso = new AulaProgressoService(db);
            await progresso.ConcluirAsync(c.AulaId, c.EscopoAluno);
            await progresso.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 4 }, c.EscopoAluno);

            var aulaService = new AulaService(db);
            var detalhe = await aulaService.ObterAsync(c.AulaId, c.EscopoProfessor);

            Assert.Equal(4, detalhe.MediaNotas);
            Assert.Equal(1, detalhe.QuantidadeAvaliacoes);
            // Professor nao tem progresso proprio.
            Assert.Null(detalhe.Progresso);
        }

        [Fact]
        public async Task Detalhe_da_aula_traz_o_progresso_do_aluno_logado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var progresso = new AulaProgressoService(db);
            await progresso.ConcluirAsync(c.AulaId, c.EscopoAluno);

            var aulaService = new AulaService(db);
            var detalhe = await aulaService.ObterAsync(c.AulaId, c.EscopoAluno);

            Assert.NotNull(detalhe.Progresso);
            Assert.True(detalhe.Progresso!.Concluida);
        }
    }
}

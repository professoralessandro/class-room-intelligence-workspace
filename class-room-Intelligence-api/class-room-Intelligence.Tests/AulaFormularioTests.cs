#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Formulario da aula (prova/questionario) + NOTA OPCIONAL. Regras cobertas:
    ///   * o formulario e criado JUNTO com a aula e projetado de volta;
    ///   * validacao do cadastro (Radio com exatamente uma correta, numerico com
    ///     gabarito numerico, ao menos uma pergunta);
    ///   * o GABARITO nao vaza para o aluno;
    ///   * o aluno responde, reenviar sobrescreve a resposta (e nao a nota);
    ///   * o professor lanca a nota (opcional) e a nota respeita o limite;
    ///   * a edicao sem o bloco REMOVE o formulario;
    ///   * professor de outro curso nao ve o painel (403).
    /// </summary>
    [Collection("Banco")]
    public sealed class AulaFormularioTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public AulaFormularioTests(BancoFixture banco) => _banco = banco;

        /// <summary>Prova de exemplo: uma questao radio (3 correta) e uma numerica (5).</summary>
        private static FormularioAulaRequestDto Prova(decimal? notaMaxima = 10) => new()
        {
            NotaMaxima = notaMaxima,
            Perguntas = new List<PerguntaFormularioRequestDto>
            {
                new()
                {
                    Enunciado = "Quantos R tem na palavra rua?",
                    Tipo = TipoPergunta.Radio,
                    Opcoes = new List<OpcaoFormularioRequestDto>
                    {
                        new() { Texto = "1" },
                        new() { Texto = "2" },
                        new() { Texto = "3", Correta = true },
                        new() { Texto = "4" },
                    }
                },
                new()
                {
                    Enunciado = "Quanto e 2 + 3?",
                    Tipo = TipoPergunta.Numerico,
                    RespostaEsperada = "5"
                }
            }
        };

        private static AulaRequestDto Dto(Guid classeId, DateTime data, FormularioAulaRequestDto? formulario) => new()
        {
            ClasseId = classeId,
            Titulo = "Prova de portugues",
            Conteudo = "Responda o questionario.",
            DataAula = data,
            EstreiaImediata = true,
            Formulario = formulario
        };

        [Fact]
        public async Task Aula_criada_com_formulario_devolve_as_perguntas()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);

            var criada = await aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(20), Prova()), c.EscopoProfessor);

            Assert.NotNull(criada.Formulario);
            Assert.Equal(2, criada.Formulario!.Perguntas.Count);
            Assert.Equal(TipoPergunta.Radio, criada.Formulario.Perguntas[0].Tipo);
            Assert.Equal(4, criada.Formulario.Perguntas[0].Opcoes.Count);
            // Quem corrige ve o gabarito.
            Assert.True(criada.Formulario.Perguntas[0].Opcoes.Count(o => o.Correta) == 1);
            Assert.Equal("5", criada.Formulario.Perguntas[1].RespostaEsperada);
        }

        [Fact]
        public async Task Radio_sem_uma_unica_correta_e_rejeitada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);

            var semCorreta = Prova();
            semCorreta.Perguntas[0].Opcoes.ForEach(o => o.Correta = false);
            await Assert.ThrowsAsync<ArgumentException>(
                () => aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(21), semCorreta), c.EscopoProfessor));

            var duasCorretas = Prova();
            duasCorretas.Perguntas[0].Opcoes.ForEach(o => o.Correta = true);
            await Assert.ThrowsAsync<ArgumentException>(
                () => aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(22), duasCorretas), c.EscopoProfessor));
        }

        [Fact]
        public async Task Gabarito_numerico_que_nao_e_numero_e_rejeitado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);

            var prova = Prova();
            prova.Perguntas[1].RespostaEsperada = "cinco";
            await Assert.ThrowsAsync<ArgumentException>(
                () => aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(23), prova), c.EscopoProfessor));
        }

        [Fact]
        public async Task Aluno_recebe_a_prova_sem_o_gabarito()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);
            var criada = await aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(24), Prova()), c.EscopoProfessor);

            var comoAluno = await new AulaService(_banco.NovoContexto()).ObterAsync(criada.Id, c.EscopoAluno);

            Assert.NotNull(comoAluno.Formulario);
            Assert.All(comoAluno.Formulario!.Perguntas[0].Opcoes, o => Assert.False(o.Correta));
            Assert.Null(comoAluno.Formulario.Perguntas[1].RespostaEsperada);
            // O aluno nao tem o que o professor ve: as respostas da turma.
            Assert.Null(comoAluno.Formulario.MinhaResposta);
        }

        [Fact]
        public async Task Aluno_responde_reenviando_sobrescreve_a_resposta_e_o_professor_lanca_a_nota()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);
            var criada = await aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(25), Prova()), c.EscopoProfessor);
            var formulario = criada.Formulario!;

            var radioErrada = formulario.Perguntas[0].Opcoes[0].Id;      // "1" (errada)
            var radioCerta = formulario.Perguntas[0].Opcoes[2].Id;       // "3" (correta)
            var numerica = formulario.Perguntas[1].Id;

            var service = new FormularioAulaService(db);
            var primeira = await service.ResponderAsync(criada.Id, new ResponderFormularioRequestDto
            {
                Itens = new List<RespostaItemRequestDto>
                {
                    new() { PerguntaId = formulario.Perguntas[0].Id, OpcaoId = radioErrada },
                    new() { PerguntaId = numerica, ValorNumero = 5 }
                }
            }, c.EscopoAluno);

            Assert.Equal(2, primeira.Itens.Count);
            Assert.False(primeira.Itens.Single(i => i.PerguntaId == formulario.Perguntas[0].Id).RespondidaCorretamente);
            Assert.True(primeira.Itens.Single(i => i.PerguntaId == numerica).RespondidaCorretamente);

            // Professor lanca nota 7,5.
            var painel = await service.LancarNotaAsync(criada.Id, c.AlunoId, new LancarNotaRequestDto { Nota = 7.5m }, c.EscopoProfessor);
            Assert.Equal(7.5m, painel.Nota);

            // Aluno corrige a resposta: sobrescreve e a NOTA continua.
            var segunda = await service.ResponderAsync(criada.Id, new ResponderFormularioRequestDto
            {
                Itens = new List<RespostaItemRequestDto>
                {
                    new() { PerguntaId = formulario.Perguntas[0].Id, OpcaoId = radioCerta },
                    new() { PerguntaId = numerica, ValorNumero = 5 }
                }
            }, c.EscopoAluno);

            Assert.True(segunda.Itens.Single(i => i.PerguntaId == formulario.Perguntas[0].Id).RespondidaCorretamente);
            Assert.Equal(7.5m, segunda.Nota);
        }

        [Fact]
        public async Task Nota_acima_do_maximo_e_rejeitada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);
            var criada = await aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(26), Prova(notaMaxima: 10)), c.EscopoProfessor);
            var formulario = criada.Formulario!;

            var service = new FormularioAulaService(db);
            await service.ResponderAsync(criada.Id, new ResponderFormularioRequestDto
            {
                Itens = new List<RespostaItemRequestDto>
                {
                    new() { PerguntaId = formulario.Perguntas[0].Id, OpcaoId = formulario.Perguntas[0].Opcoes[0].Id },
                    new() { PerguntaId = formulario.Perguntas[1].Id, ValorNumero = 4 }
                }
            }, c.EscopoAluno);

            await Assert.ThrowsAsync<ArgumentException>(
                () => service.LancarNotaAsync(criada.Id, c.AlunoId, new LancarNotaRequestDto { Nota = 11m }, c.EscopoProfessor));
        }

        [Fact]
        public async Task Resposta_incompleta_e_rejeitada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);
            var criada = await aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(27), Prova()), c.EscopoProfessor);
            var formulario = criada.Formulario!;

            var service = new FormularioAulaService(db);
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.ResponderAsync(criada.Id, new ResponderFormularioRequestDto
                {
                    Itens = new List<RespostaItemRequestDto>
                    {
                        new() { PerguntaId = formulario.Perguntas[0].Id, OpcaoId = formulario.Perguntas[0].Opcoes[0].Id }
                    }
                }, c.EscopoAluno));
        }

        [Fact]
        public async Task Editar_a_aula_sem_o_bloco_remove_o_formulario()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);
            var data = DateTime.UtcNow.Date.AddDays(28);
            var criada = await aulas.CriarAsync(Dto(c.ClasseId, data, Prova()), c.EscopoProfessor);

            var editada = await aulas.AtualizarAsync(criada.Id, Dto(c.ClasseId, data, null), c.EscopoProfessor);

            Assert.Null(editada.Formulario);
        }

        [Fact]
        public async Task Professor_de_outro_curso_nao_ve_o_painel()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);
            var criada = await aulas.CriarAsync(Dto(c.ClasseId, DateTime.UtcNow.Date.AddDays(29), Prova()), c.EscopoProfessor);

            var service = new FormularioAulaService(db);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.PainelAsync(criada.Id, c.EscopoOutroProfessor));
        }
    }
}

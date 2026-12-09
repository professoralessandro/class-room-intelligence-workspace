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
    /// Historia "tela de Projetos como vitrine de curso":
    ///  - o professor configura descricao, preco, capa e cor;
    ///  - a avaliacao do curso e CALCULADA a partir das notas das aulas;
    ///  - a cor e validada (nao entra CSS arbitrario no card);
    ///  - RN02 continua valendo: professor de outro projeto nao edita o curso.
    /// </summary>
    [Collection("Banco")]
    public sealed class ProjetoCursoTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public ProjetoCursoTests(BancoFixture banco) => _banco = banco;

        private static ProjetoRequestDto Curso(string nome) => new()
        {
            Nome = nome,
            Descricao = "Curso completo de matematica",
            Preco = 199.90m,
            Cor = "#4F46E5",
            ImagemCapaFileId = "capa-001",
        };

        [Fact]
        public async Task Professor_configura_preco_capa_cor_e_eles_chegam_na_listagem()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            var criado = await service.CriarAsync(Curso($"Curso {Guid.NewGuid():N}"), c.EscopoProfessor);

            Assert.Equal(199.90m, criado.Preco);
            Assert.Equal("capa-001", criado.ImagemCapaFileId);
            Assert.Equal("#4F46E5", criado.Cor);

            var lista = await service.ListarAsync(c.EscopoProfessor);
            var naLista = lista.Single(p => p.Id == criado.Id);
            Assert.Equal(199.90m, naLista.Preco);
            Assert.Equal("capa-001", naLista.ImagemCapaFileId);
            Assert.Equal("#4F46E5", naLista.Cor);
        }

        [Fact]
        public async Task Avaliacao_do_curso_e_a_media_das_notas_das_aulas()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // Duas notas de 4 e 2 na aula do projeto -> media 3.0, 2 avaliacoes.
            var progresso = new AulaProgressoService(db);
            await progresso.ConcluirAsync(c.AulaId, c.EscopoAluno);
            await progresso.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 4 }, c.EscopoAluno);

            // O segundo aluno e de OUTRA turma: matricula a ele e avalia a mesma aula.
            db.Matriculas.Add(new Domain.Entities.ClassRoom.Matricula
            {
                ClasseId = c.ClasseId, AlunoId = c.OutroAlunoId, Situacao = "ATIVA", Ativo = true
            });
            await db.SaveChangesAsync();

            var escopoOutroAluno = new EscopoUsuario(c.OutroAlunoId, "ALUNO", null, c.OutroAlunoId);
            await progresso.ConcluirAsync(c.AulaId, escopoOutroAluno);
            await progresso.AvaliarAsync(c.AulaId, new AvaliarAulaRequestDto { Nota = 2 }, escopoOutroAluno);

            var projeto = (await new ProjetoService(db).ListarAsync(c.EscopoProfessor))
                .Single(p => p.Id == c.ProjetoId);

            Assert.Equal(3.0, projeto.MediaAvaliacao, 3);
            Assert.Equal(2, projeto.QuantidadeAvaliacoes);
        }

        [Fact]
        public async Task Curso_sem_avaliacao_tem_media_zero()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var projeto = (await new ProjetoService(db).ListarAsync(c.EscopoProfessor))
                .Single(p => p.Id == c.ProjetoId);

            Assert.Equal(0, projeto.MediaAvaliacao);
            Assert.Equal(0, projeto.QuantidadeAvaliacoes);
        }

        [Fact]
        public async Task Cor_invalida_e_recusada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.Cor = "red; background-image: url(javascript:alert(1))";

            await Assert.ThrowsAsync<ArgumentException>(() => service.CriarAsync(dto, c.EscopoProfessor));
        }

        [Fact]
        public async Task Edicao_persiste_e_e_vista_por_outra_requisicao()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var criado = await new ProjetoService(db).CriarAsync(Curso($"Curso {Guid.NewGuid():N}"), c.EscopoProfessor);

            // Outra "requisicao": contexto novo, como a API faz por request.
            await using (var db2 = _banco.NovoContexto())
            {
                var edicao = Curso(criado.Nome);
                edicao.Preco = 179.50m;
                edicao.Cor = "#DB2777";
                edicao.Descricao = "descricao editada";
                edicao.ImagemCapaFileId = "capa-editada";
                await new ProjetoService(db2).AtualizarAsync(criado.Id, edicao, c.EscopoProfessor);
            }

            await using var db3 = _banco.NovoContexto();
            var lido = (await new ProjetoService(db3).ListarAsync(c.EscopoProfessor))
                .Single(p => p.Id == criado.Id);

            Assert.Equal(179.50m, lido.Preco);
            Assert.Equal("#DB2777", lido.Cor);
            Assert.Equal("descricao editada", lido.Descricao);
            Assert.Equal("capa-editada", lido.ImagemCapaFileId);
        }

        [Fact]
        public async Task Professor_de_outro_projeto_nao_edita_o_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => service.AtualizarAsync(c.ProjetoId, Curso("Renomeado"), c.EscopoOutroProfessor));
        }

        [Fact]
        public async Task Edicao_atualiza_a_vitrine_e_zera_o_preco_quando_gratuito()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            var criado = await service.CriarAsync(Curso($"Curso {Guid.NewGuid():N}"), c.EscopoProfessor);

            var edicao = Curso(criado.Nome);
            edicao.Descricao = "Nova descricao do curso";
            edicao.Preco = null;
            edicao.Cor = "#22c55e";

            var atualizado = await service.AtualizarAsync(criado.Id, edicao, c.EscopoProfessor);

            Assert.Equal("#22C55E", atualizado.Cor);
            Assert.Equal("Nova descricao do curso", atualizado.Descricao);
            Assert.Null(atualizado.Preco);
        }
    }
}

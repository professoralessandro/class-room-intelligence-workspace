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
    /// Historia "Melhorias na adicao do curso" (CRI-005):
    ///  - o curso tem data de inicio e de fim (janela da oferta);
    ///  - o select de categoria oferece os tipos de curso conhecidos;
    ///  - a aula estreia na hora OU numa data, e o aluno so a ve depois.
    /// </summary>
    [Collection("Banco")]
    public sealed class MelhoriasAdicaoCursoTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public MelhoriasAdicaoCursoTests(BancoFixture banco) => _banco = banco;

        private static ProjetoRequestDto Curso(string nome) => new()
        {
            Nome = nome,
            Descricao = "Curso completo",
            Categoria = "matematica",
        };

        [Fact]
        public async Task Curso_guarda_e_devolve_as_datas_de_inicio_e_fim()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.DataInicio = new DateTime(2026, 3, 2, 15, 30, 0);   // hora ignorada
            dto.DataFim = new DateTime(2026, 12, 18);

            var criado = await service.CriarAsync(dto, c.EscopoProfessor);
            Assert.Equal(new DateTime(2026, 3, 2), criado.DataInicio);
            Assert.Equal(new DateTime(2026, 12, 18), criado.DataFim);

            var lido = (await service.ListarAsync(c.EscopoProfessor)).Single(p => p.Id == criado.Id);
            Assert.Equal(new DateTime(2026, 3, 2), lido.DataInicio);
            Assert.Equal(new DateTime(2026, 12, 18), lido.DataFim);
        }

        [Fact]
        public async Task Fim_antes_do_inicio_e_recusado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.DataInicio = new DateTime(2026, 6, 1);
            dto.DataFim = new DateTime(2026, 5, 1);

            await Assert.ThrowsAsync<ArgumentException>(
                () => new ProjetoService(db).CriarAsync(dto, c.EscopoProfessor));
        }

        [Fact]
        public async Task Curso_sem_datas_continua_valido()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var criado = await new ProjetoService(db).CriarAsync(Curso($"Curso {Guid.NewGuid():N}"), c.EscopoProfessor);
            Assert.Null(criado.DataInicio);
            Assert.Null(criado.DataFim);
        }

        [Fact]
        public async Task Select_de_categoria_traz_os_tipos_conhecidos_e_os_ja_usados()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            // Um curso ja gravado com categoria fora do elenco.
            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.Categoria = "astronomia amadora";
            await service.CriarAsync(dto, c.EscopoProfessor);

            var opcoes = await service.CategoriasConhecidasAsync(c.EscopoProfessor);

            // Elenco fixo presente...
            Assert.Contains("Matematica", opcoes);
            Assert.Contains("Programacao", opcoes);
            // ...e a categoria inventada tambem, uma unica vez.
            Assert.Contains("Astronomia Amadora", opcoes);
            Assert.Single(opcoes, o => o.Equals("Astronomia Amadora", StringComparison.OrdinalIgnoreCase));
            // Nao repete o elenco (Matematica aparece uma vez).
            Assert.Single(opcoes, o => o == "Matematica");
        }

        [Fact]
        public async Task Aula_estreia_imediata_fica_visivel_para_o_aluno()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var criada = await new AulaService(db).CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Estreia agora", Conteudo = "C",
                DataAula = DateTime.UtcNow.Date.AddDays(5), EstreiaImediata = true
            }, c.EscopoProfessor);

            Assert.True(criada.EstreiaImediata);
            Assert.Null(criada.DataEstreia);

            var aulas = await new AulaService(db).ListarAsync(null, null, null, c.EscopoAluno);
            Assert.Contains(aulas, a => a.Id == criada.Id);
        }

        [Fact]
        public async Task Aula_agendada_nao_aparece_antes_da_data_de_estreia()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var criada = await new AulaService(db).CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Estreia futura", Conteudo = "C",
                DataAula = DateTime.UtcNow.Date.AddDays(6), EstreiaImediata = false,
                DataEstreia = DateTime.UtcNow.Date.AddDays(3)
            }, c.EscopoProfessor);

            Assert.False(criada.EstreiaImediata);
            Assert.Equal(DateTime.UtcNow.Date.AddDays(3), criada.DataEstreia);

            // Aluno: nao ve ainda (nem na lista, nem no detalhe)...
            var aulas = await new AulaService(db).ListarAsync(null, null, null, c.EscopoAluno);
            Assert.DoesNotContain(aulas, a => a.Id == criada.Id);
            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => new AulaService(db).ObterAsync(criada.Id, c.EscopoAluno));

            // ...nem consegue concluir por URL direta.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => new AulaProgressoService(db).ConcluirAsync(criada.Id, c.EscopoAluno));

            // O professor ve a aula que agendou (a regra de estreia e do aluno).
            var doProfessor = await new AulaService(db).ListarAsync(null, null, null, c.EscopoProfessor);
            Assert.Contains(doProfessor, a => a.Id == criada.Id);
        }

        [Fact]
        public async Task Aula_com_data_de_estreia_no_passado_estreia_na_hora()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var criada = await new AulaService(db).CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Ja passou", Conteudo = "C",
                DataAula = DateTime.UtcNow.Date.AddDays(11), EstreiaImediata = false,
                DataEstreia = DateTime.UtcNow.Date.AddDays(-2)
            }, c.EscopoProfessor);

            // Normaliza: data no passado nao cria uma "regra inutil" de estreia.
            Assert.True(criada.EstreiaImediata);
            Assert.Null(criada.DataEstreia);

            var aulas = await new AulaService(db).ListarAsync(null, null, null, c.EscopoAluno);
            Assert.Contains(aulas, a => a.Id == criada.Id);
        }

        [Fact]
        public async Task Estreia_imediata_com_data_e_recusada_e_estreia_sem_data_tambem()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);

            // Imediata + data: contradicao.
            await Assert.ThrowsAsync<ArgumentException>(() => aulas.CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "A", Conteudo = "C",
                DataAula = DateTime.UtcNow.Date.AddDays(7), EstreiaImediata = true,
                DataEstreia = DateTime.UtcNow.Date.AddDays(2)
            }, c.EscopoProfessor));

            // Nem imediata nem data: nao se sabe quando aparece.
            await Assert.ThrowsAsync<ArgumentException>(() => aulas.CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "B", Conteudo = "C",
                DataAula = DateTime.UtcNow.Date.AddDays(8), EstreiaImediata = false
            }, c.EscopoProfessor));
        }
    }
}

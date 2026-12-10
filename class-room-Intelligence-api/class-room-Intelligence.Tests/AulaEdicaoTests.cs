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
    /// Historia "editar aulas" (CRI-011).
    ///
    /// A regra de AUTORIDADE: PROFESSOR edita as aulas dos cursos em que esta
    /// (dono ou co-atuante); ADMIN edita qualquer aula; ALUNO nunca; professor
    /// de outro curso recebe 403. O servico ja tinha as checagens (GarantirGestor
    /// + GarantirClasse), mas nao havia teste cobrindo a EDICAO -- e a tela nao
    /// oferecia o botao.
    /// </summary>
    [Collection("Banco")]
    public sealed class AulaEdicaoTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public AulaEdicaoTests(BancoFixture banco) => _banco = banco;

        private static AulaRequestDto Dto(Guid classeId, string titulo, DateTime? data = null) => new()
        {
            ClasseId = classeId,
            Titulo = titulo,
            Conteudo = "Conteudo editado",
            DataAula = data ?? DateTime.UtcNow.Date.AddDays(9),
            EstreiaImediata = true,
        };

        [Fact]
        public async Task Professor_dono_edita_a_propria_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);

            var atualizada = await aulas.AtualizarAsync(c.AulaId, Dto(c.ClasseId, "Titulo novo"), c.EscopoProfessor);

            Assert.Equal("Titulo novo", atualizada.Titulo);
            Assert.Equal("Conteudo editado", atualizada.Conteudo);

            await using var db2 = _banco.NovoContexto();
            var lida = await new AulaService(db2).ObterAsync(c.AulaId, c.EscopoProfessor);
            Assert.Equal("Titulo novo", lida.Titulo);
        }

        [Fact]
        public async Task Co_atuante_edita_a_aula_do_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // O outro professor entra como co-atuante no curso do cenario.
            db.ProjetoProfessores.Add(new ProjetoProfessor { ProjetoId = c.ProjetoId, ProfessorId = c.OutroProfessorId });
            await db.SaveChangesAsync();

            var atualizada = await new AulaService(db)
                .AtualizarAsync(c.AulaId, Dto(c.ClasseId, "Editada pelo co-atuante"), c.EscopoOutroProfessor);

            Assert.Equal("Editada pelo co-atuante", atualizada.Titulo);
        }

        [Fact]
        public async Task Professor_de_outro_curso_recebe_403()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // O "outro" tem curso proprio e NAO e co-atuante deste: 403.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                new AulaService(db).AtualizarAsync(c.AulaId, Dto(c.ClasseId, "Invasao"), c.EscopoOutroProfessor));

            // E a aula continua com o titulo original.
            await using var db2 = _banco.NovoContexto();
            var lida = await new AulaService(db2).ObterAsync(c.AulaId, c.EscopoProfessor);
            Assert.Equal("Aula da turma", lida.Titulo);
        }

        [Fact]
        public async Task Aluno_nao_edita_nem_a_aula_da_propria_turma()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // O aluno VÊ a aula (matriculado), mas nao pode editá-la.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                new AulaService(db).AtualizarAsync(c.AulaId, Dto(c.ClasseId, "Aluno tentando"), c.EscopoAluno));
        }

        [Fact]
        public async Task Admin_edita_qualquer_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var atualizada = await new AulaService(db)
                .AtualizarAsync(c.AulaId, Dto(c.ClasseId, "Editada pelo ADMIN"), c.EscopoAdmin);

            Assert.Equal("Editada pelo ADMIN", atualizada.Titulo);
        }

        [Fact]
        public async Task Edicao_substitui_materiais_e_professores_da_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var dto = Dto(c.ClasseId, "Com material novo");
            dto.Materiais = new List<MaterialRequestDto>
            {
                new() { Tipo = TipoMaterial.Link, UrlExterna = "https://exemplo.com", Titulo = "Link novo" }
            };

            var atualizada = await new AulaService(db).AtualizarAsync(c.AulaId, dto, c.EscopoProfessor);

            var material = Assert.Single(atualizada.Materiais);
            Assert.Equal("Link novo", material.Titulo);

            // O conjunto anterior (se houver) nao sobrevive: PUT substitui.
            await using var db2 = _banco.NovoContexto();
            var total = await db2.AulaMateriais.CountAsync(m => m.AulaId == c.AulaId);
            Assert.Equal(1, total);
        }

        [Fact]
        public async Task Edicao_nao_reescreve_os_destinatarios()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // A aula vira individual do aluno do cenario.
            db.AulaAlunos.Add(new AulaAluno { AulaId = c.AulaId, AlunoId = c.AlunoId });
            await db.SaveChangesAsync();

            var dto = Dto(c.ClasseId, "Editada sem mexer em destinatario");
            dto.AlunosDestinatarios = new List<Guid>();   // form "turma inteira"

            var atualizada = await new AulaService(db).AtualizarAsync(c.AulaId, dto, c.EscopoProfessor);

            // A edicao NAO transforma uma aula individual em turma inteira.
            Assert.False(atualizada.ParaTurmaInteira);
            Assert.Contains(c.AlunoId, atualizada.AlunosDestinatarios);
        }

        [Fact]
        public async Task Aula_inexistente_ou_inativa_da_404()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                aulas.AtualizarAsync(Guid.NewGuid(), Dto(c.ClasseId, "Fantasma"), c.EscopoProfessor));

            await aulas.DesativarAsync(c.AulaId, c.EscopoProfessor);
            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                aulas.AtualizarAsync(c.AulaId, Dto(c.ClasseId, "Depois de removida"), c.EscopoProfessor));
        }
    }
}

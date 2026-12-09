#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Historia "cadastro de usuario": o ALUNO precisa de ao menos um projeto
    /// (curso) e pode ter varios; o ADMIN edita e a edicao sincroniza os
    /// vinculos (remocao e logica, RN10).
    /// </summary>
    [Collection("Banco")]
    public sealed class UsuarioProjetoTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public UsuarioProjetoTests(BancoFixture banco) => _banco = banco;

        private static UsuarioRequestDto Aluno(string email, params Guid[] projetos) => new()
        {
            Nome = "Aluno Novo",
            Email = email,
            Senha = "Senha@123",
            Perfil = "ALUNO",
            ProjetoIds = projetos.ToList(),
        };

        [Fact]
        public async Task Aluno_sem_projeto_e_recusado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new UsuarioService(db);

            var email = $"semprojeto{Guid.NewGuid():N}@teste.local";
            await Assert.ThrowsAsync<ArgumentException>(() => service.CriarAsync(Aluno(email)));

            Assert.False(await db.Usuarios.AnyAsync(u => u.Email == email));
        }

        [Fact]
        public async Task Aluno_pode_ser_cadastrado_em_varios_projetos()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new UsuarioService(db);

            // O cenario cria dois projetos (do professor e do "outro").
            var dto = await service.CriarAsync(
                Aluno($"duplo{Guid.NewGuid():N}@teste.local", c.ProjetoId, c.OutroProjetoId));

            Assert.Equal(2, dto.Projetos.Count);
        }

        [Fact]
        public async Task Profissional_nao_exige_projeto()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new UsuarioService(db);

            var dto = await service.CriarAsync(new UsuarioRequestDto
            {
                Nome = "Professor Novo",
                Email = $"profnovo{Guid.NewGuid():N}@teste.local",
                Senha = "Senha@123",
                Perfil = "PROFESSOR",
            });

            Assert.Empty(dto.Projetos);
        }

        [Fact]
        public async Task Projeto_inexistente_e_recusado()
        {
            await using var db = _banco.NovoContexto();
            await Cenario.CriarAsync(db);
            var service = new UsuarioService(db);

            await Assert.ThrowsAsync<ArgumentException>(
                () => service.CriarAsync(Aluno($"invalido{Guid.NewGuid():N}@teste.local", Guid.NewGuid())));
        }

        [Fact]
        public async Task Edicao_remove_projeto_de_forma_logica()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new UsuarioService(db);

            var email = $"edicao{Guid.NewGuid():N}@teste.local";
            var criado = await service.CriarAsync(Aluno(email, c.ProjetoId, c.OutroProjetoId));

            var edicao = Aluno(email, c.ProjetoId);
            edicao.Nome = "Aluno Renomeado";
            edicao.FotoFileId = "foto-123";

            var atualizado = await service.AtualizarAsync(criado.Id, edicao);

            Assert.Equal("Aluno Renomeado", atualizado.Nome);
            Assert.Equal("foto-123", atualizado.FotoFileId);
            Assert.Single(atualizado.Projetos);

            // O vinculo removido continua na tabela (historico), so inativo.
            var vinculos = await db.AlunoProjetos.Where(ap => ap.AlunoId == criado.Id).ToListAsync();
            Assert.Equal(2, vinculos.Count);
            Assert.Single(vinculos, v => v.Ativo);
        }

        [Fact]
        public async Task Edicao_recusa_aluno_sem_projeto()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new UsuarioService(db);

            var email = $"semprojetoedit{Guid.NewGuid():N}@teste.local";
            var criado = await service.CriarAsync(Aluno(email, c.ProjetoId));

            await Assert.ThrowsAsync<ArgumentException>(() => service.AtualizarAsync(criado.Id, Aluno(email)));

            Assert.True(await db.AlunoProjetos.AnyAsync(ap => ap.AlunoId == criado.Id && ap.Ativo));
        }
    }
}

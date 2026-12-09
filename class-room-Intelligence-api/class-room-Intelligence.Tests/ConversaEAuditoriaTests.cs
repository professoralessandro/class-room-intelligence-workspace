#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// RN08 (conversa so com aluno do professor, pela outbox) e RN09 (consulta
    /// da auditoria restrita ao ADMIN).
    /// </summary>
    [Collection("Banco")]
    public sealed class ConversaEAuditoriaTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public ConversaEAuditoriaTests(BancoFixture banco) => _banco = banco;

        // ------------------------------------------------------------------
        // RN08 - CONVERSA
        // ------------------------------------------------------------------

        [Fact]
        public async Task Professor_enfileira_conversa_para_aluno_da_sua_classe()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ConversaService(db);

            var r = await service.IniciarAsync(c.AlunoId, new ConversaRequestDto { Mensagem = "Ola, aluno" }, c.EscopoProfessor);

            Assert.NotEqual(Guid.Empty, r.MensagemId);
            Assert.Equal("PENDENTE", r.Situacao);
            Assert.Equal("5511999998888", r.Telefone);
            Assert.Equal("Ola, aluno", r.Mensagem);

            // A mensagem existe na OUTBOX (nao foi enviada por HTTP aqui).
            await using var check = _banco.NovoContexto();
            var msg = await check.WhatsAppMensagens.FindAsync(r.MensagemId);
            Assert.NotNull(msg);
            Assert.Equal("PENDENTE", msg!.Situacao);
            Assert.Equal(0, msg.Tentativas);
        }

        [Fact]
        public async Task Professor_nao_inicia_conversa_com_aluno_de_outra_classe()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ConversaService(db);

            // O outro professor nao tem o aluno matriculado.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.IniciarAsync(c.AlunoId, new ConversaRequestDto(), c.EscopoOutroProfessor));
        }

        [Fact]
        public async Task Aluno_nao_inicia_conversa()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ConversaService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.IniciarAsync(c.OutroAlunoId, new ConversaRequestDto(), c.EscopoAluno));
        }

        [Fact]
        public async Task Mensagem_vazia_usa_o_texto_padrao()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ConversaService(db);

            var r = await service.IniciarAsync(c.AlunoId, new ConversaRequestDto { Mensagem = "   " }, c.EscopoProfessor);

            Assert.False(string.IsNullOrWhiteSpace(r.Mensagem));
            Assert.Contains("professor", r.Mensagem, StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------------
        // RN09 - AUDITORIA (consulta)
        // ------------------------------------------------------------------

        [Fact]
        public async Task Somente_admin_consulta_a_auditoria()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AuditoriaService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.ListarAsync(null, null, null, null, 10, c.EscopoProfessor));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.ListarAsync(null, null, null, null, 10, c.EscopoAluno));
        }

        [Fact]
        public async Task Admin_consulta_a_auditoria_filtrando_por_recurso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            // Simula o que o middleware grava.
            db.LogsAuditoria.AddRange(
                new Domain.Entities.Usuarios.LogAuditoria
                {
                    UsuarioId = c.ProfessorId, UsuarioEmail = "p@teste.local", Perfil = "PROFESSOR",
                    Metodo = "POST", Caminho = "/api/aulas", StatusCode = 201, Recurso = "Aula", RecursoId = Guid.NewGuid()
                },
                new Domain.Entities.Usuarios.LogAuditoria
                {
                    UsuarioId = c.ProfessorId, UsuarioEmail = "p@teste.local", Perfil = "PROFESSOR",
                    Metodo = "POST", Caminho = "/api/projetos", StatusCode = 201, Recurso = "Projeto", RecursoId = Guid.NewGuid()
                });
            await db.SaveChangesAsync();

            var service = new AuditoriaService(db);
            var aulas = await service.ListarAsync("Aula", null, null, null, 100, c.EscopoAdmin);

            Assert.All(aulas, l => Assert.Equal("Aula", l.Recurso));
            Assert.NotEmpty(aulas);
        }

        [Fact]
        public async Task Auditoria_limita_o_tamanho_da_pagina()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            for (var i = 0; i < 15; i++)
            {
                db.LogsAuditoria.Add(new Domain.Entities.Usuarios.LogAuditoria
                {
                    Perfil = "ADMIN", Metodo = "POST", Caminho = "/api/aulas", StatusCode = 201, Recurso = "Aula"
                });
            }
            await db.SaveChangesAsync();

            var service = new AuditoriaService(db);
            var pagina = await service.ListarAsync(null, null, null, null, 5, c.EscopoAdmin);

            Assert.Equal(5, pagina.Count);
        }
    }
}

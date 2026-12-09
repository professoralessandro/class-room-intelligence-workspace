#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Inicio de conversa com o aluno por WhatsApp (RN08).
    ///
    /// Regras:
    ///   * so ADMIN/PROFESSOR (GarantirGestor) -- o aluno nao inicia chat com
    ///     outro aluno;
    ///   * o aluno precisa estar em alguma classe do professor
    ///     (GarantirAlunoDoProfessor) -- sem isto qualquer professor mandaria
    ///     mensagem para qualquer aluno da escola;
    ///   * o aluno precisa ter telefone -- sem destino a mensagem nao existe,
    ///     e responder 400 e melhor que gravar uma linha que nunca sai;
    ///   * a mensagem entra na OUTBOX na mesma chamada; o envio e do dispatcher.
    /// </summary>
    public sealed class ConversaService : IConversaService
    {
        /// <summary>Texto padrao quando o professor nao escreve nada.</summary>
        private const string MensagemPadrao = "Ola! Aqui e o seu professor. Podemos falar sobre as aulas?";

        private readonly ClassRoomDbContext _db;
        public ConversaService(ClassRoomDbContext db) => _db = db;

        public async Task<ConversaResponseDto> IniciarAsync(Guid alunoId, ConversaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirAlunoDoProfessorAsync(_db, alunoId, escopo, ct);

            var aluno = await _db.Usuarios.AsNoTracking()
                .Where(u => u.Id == alunoId && u.Ativo)
                .Select(u => new { u.Id, u.Nome, u.Telefone })
                .FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException($"Aluno {alunoId} nao encontrado.");

            if (string.IsNullOrWhiteSpace(aluno.Telefone))
                throw new ArgumentException("Aluno sem telefone cadastrado. Atualize o cadastro antes de iniciar a conversa.");

            var texto = string.IsNullOrWhiteSpace(dto.Mensagem) ? MensagemPadrao : dto.Mensagem.Trim();

            var mensagem = new MensagemWhatsApp
            {
                AlunoId = aluno.Id,
                Telefone = aluno.Telefone.Trim(),
                Texto = texto,
                AutorId = escopo.UsuarioId,
                Situacao = "PENDENTE"
            };

            _db.WhatsAppMensagens.Add(mensagem);
            await _db.SaveChangesAsync(ct);

            return new ConversaResponseDto
            {
                MensagemId = mensagem.Id,
                AlunoId = aluno.Id,
                AlunoNome = aluno.Nome,
                Telefone = mensagem.Telefone,
                Mensagem = texto,
                Situacao = mensagem.Situacao
            };
        }
    }
}

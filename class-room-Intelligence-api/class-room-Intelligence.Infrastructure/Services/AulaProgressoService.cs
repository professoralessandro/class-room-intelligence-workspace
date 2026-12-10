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
    /// Progresso do ALUNO na aula (RN11).
    ///
    /// Fluxo exigido: primeiro marcar a aula como CONCLUIDA; so depois e que se
    /// pode votar (1..5 estrelas). Tentar votar antes de concluir e 400 -- a nota
    /// sem a leitura concluida nao significa nada.
    ///
    /// Escopo vem do token (RN02): o AlunoId e o do JWT, nunca do corpo. So o
    /// aluno DESTINATARIO da aula (matriculado na classe e a aula e para ele)
    /// pode marcar/avaliar -- professor e ADMIN nao "concluem" aula.
    /// </summary>
    public sealed class AulaProgressoService : IAulaProgressoService
    {
        private readonly ClassRoomDbContext _db;
        public AulaProgressoService(ClassRoomDbContext db) => _db = db;

        public async Task<ProgressoAulaDto> ObterAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var alunoId = GarantirAluno(escopo);
            await GarantirAulaDoAlunoAsync(aulaId, alunoId, ct);

            var p = await _db.AulaProgressos.AsNoTracking()
                .FirstOrDefaultAsync(x => x.AulaId == aulaId && x.AlunoId == alunoId && x.Ativo, ct);

            return Mapear(p);
        }

        public async Task<ProgressoAulaDto> ConcluirAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var alunoId = GarantirAluno(escopo);
            await GarantirAulaDoAlunoAsync(aulaId, alunoId, ct);

            var p = await _db.AulaProgressos
                .FirstOrDefaultAsync(x => x.AulaId == aulaId && x.AlunoId == alunoId, ct);

            if (p is null)
            {
                p = new AulaProgresso { AulaId = aulaId, AlunoId = alunoId, Concluida = true, ConcluidaEm = DateTime.UtcNow };
                _db.AulaProgressos.Add(p);
            }
            else if (!p.Concluida)
            {
                // Idempotente: concluir de novo nao reinicia a nota ja dada.
                p.Concluida = true;
                p.ConcluidaEm = DateTime.UtcNow;
                p.Ativo = true;
            }

            await _db.SaveChangesAsync(ct);
            return Mapear(p);
        }

        public async Task<ProgressoAulaDto> AvaliarAsync(Guid aulaId, AvaliarAulaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var alunoId = GarantirAluno(escopo);
            await GarantirAulaDoAlunoAsync(aulaId, alunoId, ct);

            var p = await _db.AulaProgressos
                .FirstOrDefaultAsync(x => x.AulaId == aulaId && x.AlunoId == alunoId && x.Ativo, ct)
                ?? throw new InvalidOperationException("Marque a aula como concluida antes de avalia-la.");   // -> 409

            if (!p.Concluida)
                throw new InvalidOperationException("Marque a aula como concluida antes de avalia-la.");

            if (dto.Nota is < 1 or > 5)
                throw new ArgumentException("A nota deve ser de 1 a 5 estrelas.");                          // -> 400

            // Reavaliar sobrescreve (o aluno pode mudar de ideia); nao cria nova linha.
            p.Nota = dto.Nota;
            p.AvaliadaEm = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            return Mapear(p);
        }

        /// <summary>So ALUNO opera progresso; o id vem do token.</summary>
        private static Guid GarantirAluno(EscopoUsuario e)
        {
            if (!e.EhAluno || !e.AlunoId.HasValue)
                throw new UnauthorizedAccessException("Somente o aluno marca conclusao e avalia a aula.");
            return e.AlunoId.Value;
        }

        /// <summary>
        /// Garante que a aula existe, esta ativa, JA ESTREOU e e DESTINADA ao aluno:
        /// matriculado na classe (escopo) e sem AulaAluno restringindo a outros.
        /// Sem a checagem de estreia, o aluno concluia/avaliava por URL uma aula
        /// que ainda nao devia enxergar.
        /// </summary>
        private async Task GarantirAulaDoAlunoAsync(Guid aulaId, Guid alunoId, CancellationToken ct)
        {
            var hoje = DateTime.UtcNow.Date;
            var visivel = await _db.Aulas.AsNoTracking()
                .Where(a => a.Id == aulaId && a.Ativo &&
                            (a.EstreiaImediata || (a.DataEstreia != null && a.DataEstreia <= hoje)) &&
                            a.Classe!.Matriculas.Any(m => m.AlunoId == alunoId && m.Ativo) &&
                            (!a.Destinatarios.Any() || a.Destinatarios.Any(d => d.AlunoId == alunoId)))
                .AnyAsync(ct);

            if (!visivel) throw new UnauthorizedAccessException($"Aula {aulaId} nao pertence ao aluno.");
        }

        private static ProgressoAulaDto Mapear(AulaProgresso? p) => new()
        {
            Concluida = p?.Concluida ?? false,
            ConcluidaEm = p?.ConcluidaEm,
            Nota = p?.Nota,
            AvaliadaEm = p?.AvaliadaEm
        };
    }
}

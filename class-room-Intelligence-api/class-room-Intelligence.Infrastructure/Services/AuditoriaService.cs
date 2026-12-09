#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Consulta da trilha de auditoria (RN09). Somente ADMIN.
    ///
    /// A gravacao NAO esta aqui: quem escreve a trilha e o
    /// <c>AuditoriaMiddleware</c>, para que toda escrita seja coberta pelo
    /// verbo HTTP e nao pela lembranca de cada service.
    /// </summary>
    public sealed class AuditoriaService : IAuditoriaService
    {
        private const int LimiteMaximo = 500;

        private readonly ClassRoomDbContext _db;
        public AuditoriaService(ClassRoomDbContext db) => _db = db;

        public async Task<IReadOnlyList<AuditoriaDto>> ListarAsync(
            string? recurso, Guid? usuarioId, DateTime? de, DateTime? ate, int limite, EscopoUsuario escopo, CancellationToken ct = default)
        {
            // A trilha e da escola inteira: so ADMIN. Um professor veria acoes
            // de outros professores (e os e-mails deles) sem precisar.
            if (!escopo.EhAdmin)
                throw new UnauthorizedAccessException("Somente ADMIN consulta a auditoria.");

            var q = _db.LogsAuditoria.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(recurso))
                q = q.Where(l => l.Recurso == recurso);

            if (usuarioId.HasValue)
                q = q.Where(l => l.UsuarioId == usuarioId.Value);

            if (de.HasValue)
                q = q.Where(l => l.CreatedAt >= de.Value.Date);

            if (ate.HasValue)
                q = q.Where(l => l.CreatedAt < ate.Value.Date.AddDays(1));

            var tamanho = limite <= 0 ? 100 : Math.Min(limite, LimiteMaximo);

            return await q
                .OrderByDescending(l => l.Id)
                .Take(tamanho)
                .Select(l => new AuditoriaDto
                {
                    Id = l.Id,
                    Data = l.CreatedAt,
                    UsuarioId = l.UsuarioId,
                    UsuarioEmail = l.UsuarioEmail,
                    Perfil = l.Perfil,
                    Metodo = l.Metodo,
                    Caminho = l.Caminho,
                    StatusCode = l.StatusCode,
                    Recurso = l.Recurso,
                    RecursoId = l.RecursoId,
                    Detalhe = l.Detalhe,
                    Ip = l.Ip
                })
                .ToListAsync(ct);
        }
    }
}

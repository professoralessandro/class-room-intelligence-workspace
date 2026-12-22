#region REFERENCES
using ClassRoomIntelligence.Domain.Entities.Usuarios;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Grava a trilha de auditoria de toda ESCRITA (RN09).
    ///
    /// Fica no pipeline, nao nos services, por tres motivos:
    ///   1. um service novo nao esquece de auditar -- a cobertura vem do verbo;
    ///   2. o registro so acontece depois da resposta, com o status REAL: uma
    ///      escrita que falhou em 403/409 fica registrada como tentativa, e uma
    ///      que estourou no meio nao vira "sucesso" no log;
    ///   3. o escopo (quem escreveu) vem do token, nunca do corpo (RN02).
    ///
    /// Falha ao gravar auditoria NUNCA derruba a requisicao: o usuario ja teve
    /// a resposta. Perder uma linha de log e ruim; devolver 500 para quem ja
    /// publicou a aula e pior.
    /// </summary>
    public sealed class AuditoriaMiddleware
    {
        private static readonly HashSet<string> MetodosAuditados =
            new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "PATCH", "DELETE" };

        private readonly RequestDelegate _next;
        private readonly ILogger<AuditoriaMiddleware> _logger;

        public AuditoriaMiddleware(RequestDelegate next, ILogger<AuditoriaMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext ctx, ClassRoomDbContext db)
        {
            if (!MetodosAuditados.Contains(ctx.Request.Method))
            {
                await _next(ctx);
                return;
            }

            try
            {
                await _next(ctx);
            }
            catch
            {
                // O ExceptionMappingMiddleware esta DEPOIS deste no pipeline e
                // converte a excecao em status. Ainda assim registramos a
                // tentativa que estourou, e repassamos para nao engolir o erro.
                await RegistrarAsync(ctx, db, StatusCodes.Status500InternalServerError, "Excecao nao tratada.");
                throw;
            }

            await RegistrarAsync(ctx, db, ctx.Response.StatusCode, null);
        }

        private async Task RegistrarAsync(HttpContext ctx, ClassRoomDbContext db, int status, string? detalhe)
        {
            // Login audita sim (quem entrou e quando); o corpo nao e lido, so a
            // rota -- nunca ha senha nesta tabela.
            try
            {
                var (recurso, recursoId) = DescreverRota(ctx.Request.Path.Value ?? string.Empty);
                var perfil = ctx.User.FindFirstValue(ClaimTypes.Role);

                db.LogsAuditoria.Add(new LogAuditoria
                {
                    // Quem escreveu e Usuario.Id (GUID); o RecursoId (rota) segue int.
                    UsuarioId = Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null,
                    UsuarioEmail = ctx.User.FindFirstValue(ClaimTypes.Email),
                    Perfil = string.IsNullOrWhiteSpace(perfil) ? "ANONIMO" : perfil,
                    Metodo = ctx.Request.Method.ToUpperInvariant(),
                    Caminho = ctx.Request.Path.Value ?? string.Empty,
                    StatusCode = status,
                    Recurso = recurso,
                    RecursoId = recursoId,
                    Detalhe = detalhe,
                    Ip = ctx.Request.Headers["X-Forwarded-For"].FirstOrDefault()
                         ?? ctx.Connection.RemoteIpAddress?.ToString()
                });

                await db.SaveChangesAsync(ctx.RequestAborted);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Falha ao gravar auditoria de {Metodo} {Caminho}", ctx.Request.Method, ctx.Request.Path);
            }
        }

        /// <summary>
        /// Deriva recurso e id do caminho: /api/aulas/12/comentarios -> ("Aula", 12).
        /// O PRIMEIRO segmento depois de /api e o recurso; o primeiro numero
        /// encontrado e o id.
        /// </summary>
        private static (string? Recurso, Guid? RecursoId) DescreverRota(string caminho)
        {
            var segmentos = caminho.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segmentos.Length < 2 || !segmentos[0].Equals("api", StringComparison.OrdinalIgnoreCase))
                return (null, null);

            var recurso = segmentos[1].TrimEnd('s').ToLowerInvariant() switch
            {
                "projeto" => "Projeto",
                "classe" => "Classe",
                "matricula" => "Matricula",
                "aula" => "Aula",
                "comentario" => "Comentario",
                "aluno" => "Aluno",
                "usuario" => "Usuario",
                "auth" => "Autenticacao",
                "dossies-vocais" => "DossieVocal",
                _ => segmentos[1]
            };

            Guid? id = null;
            foreach (var s in segmentos.Skip(2))
            {
                if (Guid.TryParse(s, out var valor)) { id = valor; break; }
            }

            return (recurso, id);
        }
    }
}

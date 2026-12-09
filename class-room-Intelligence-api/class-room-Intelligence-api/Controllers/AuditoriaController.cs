#region REFERENCES
using ClassRoomIntelligence.Api.Controllers.Common;
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers
{
    /// <summary>
    /// Consulta da trilha de auditoria (RN09).
    ///
    /// Somente leitura e somente ADMIN. A GRAVACAO nao tem rota: quem escreve a
    /// trilha e o pipeline (AuditoriaMiddleware), e uma rota de escrita abriria
    /// a porta para "forjar" auditoria.
    /// </summary>
    [Route("api/auditoria"), Authorize(Roles = "ADMIN")]
    public sealed class AuditoriaController : CommonController
    {
        private readonly IAuditoriaService _service;
        public AuditoriaController(IAuditoriaService service) => _service = service;

        /// <summary>
        /// Ultimas escritas do sistema.
        /// Filtros opcionais: recurso (Aula, Classe, Projeto...), usuarioId, de/ate
        /// e limite (padrao 100, teto 500).
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<AuditoriaDto>>> Listar(
            [FromQuery] string? recurso,
            [FromQuery] Guid? usuarioId,
            [FromQuery] DateTime? de,
            [FromQuery] DateTime? ate,
            [FromQuery] int limite = 100,
            CancellationToken ct = default)
            => Ok(await _service.ListarAsync(recurso, usuarioId, de, ate, limite, Escopo, ct));
    }
}

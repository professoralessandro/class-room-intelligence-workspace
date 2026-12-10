#region REFERENCES
using ClassRoomIntelligence.Api.Controllers.Common;
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers
{
    /// <summary>
    /// Dashboard (CRI-010): painel do professor (seus cursos/alunos) e, para o
    /// ADMIN, tambem o da escola inteira.
    ///
    /// Nao ha parametro de id: o escopo vem do token (RN02). O ALUNO nao tem
    /// painel aqui -- a tela dele e o Inicio/Aulas.
    /// </summary>
    [Route("api/dashboard")]
    public sealed class DashboardController : CommonController
    {
        private readonly IDashboardService _service;
        public DashboardController(IDashboardService service) => _service = service;

        [HttpGet]
        public async Task<ActionResult<DashboardDto>> Obter(CancellationToken ct)
            => Ok(await _service.ObterAsync(Escopo, ct));
    }
}

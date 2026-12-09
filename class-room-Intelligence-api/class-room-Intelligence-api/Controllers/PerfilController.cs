#region REFERENCES
using ClassRoomIntelligence.Api.Controllers.Common;
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers
{
    /// <summary>
    /// Perfil do usuario logado. A rota NAO tem id: o alvo e sempre o dono do
    /// token (RN02), o que elimina qualquer IDOR por construcao. Serve para o
    /// aluno (ou qualquer perfil) definir a propria foto, que aparece na area
    /// de Alunos e no cabecalho do sistema.
    /// </summary>
    [Route("api/perfil")]
    public sealed class PerfilController : CommonController
    {
        private readonly IPerfilService _service;
        public PerfilController(IPerfilService service) => _service = service;

        [HttpGet]
        public async Task<ActionResult<MeuPerfilDto>> Obter(CancellationToken ct)
            => Ok(await _service.ObterAsync(Escopo, ct));

        [HttpPut]
        public async Task<ActionResult<MeuPerfilDto>> Atualizar([FromBody] MeuPerfilRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarAsync(dto, Escopo, ct));
    }
}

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
    /// Cadastro de professores e alunos. Somente ADMIN cria e edita.
    ///
    /// Nao existe auto-cadastro de proposito: numa plataforma escolar quem
    /// define quem e aluno de quem e a escola, nao o visitante. Um endpoint
    /// publico de "criar ALUNO" permitiria a qualquer pessoa entrar numa turma.
    /// As regras (ao menos um projeto para ALUNO, foto, vinculos) ficam em
    /// <see cref="IUsuarioService"/>.
    /// </summary>
    [Route("api/usuarios"), Authorize(Roles = "ADMIN")]
    public sealed class UsuariosController : CommonController
    {
        private readonly IUsuarioService _service;
        public UsuariosController(IUsuarioService service) => _service = service;

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<UsuarioDto>>> Listar(
            [FromQuery] string? perfil, CancellationToken ct)
            => Ok(await _service.ListarAsync(perfil, ct));

        [HttpPost]
        public async Task<ActionResult<UsuarioDto>> Criar([FromBody] UsuarioRequestDto dto, CancellationToken ct)
            => Ok(await _service.CriarAsync(dto, ct));

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<UsuarioDto>> Atualizar(
            Guid id, [FromBody] UsuarioRequestDto dto, CancellationToken ct)
            => Ok(await _service.AtualizarAsync(id, dto, ct));
    }
}

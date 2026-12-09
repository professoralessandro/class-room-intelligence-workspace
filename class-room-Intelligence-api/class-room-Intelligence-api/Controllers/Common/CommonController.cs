#region REFERENCES
using ClassRoomIntelligence.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers.Common
{
    /// <summary>
    /// Base de todos os controllers (padrao do balcao-Intelligence):
    /// [ApiController] + rota api/[controller] + [Authorize].
    /// </summary>
    [ApiController, Route("api/[controller]"), Authorize]
    public abstract class CommonController : ControllerBase
    {
        /// <summary>
        /// Escopo do usuario a partir do TOKEN (RN02).
        ///
        /// As claims vem do JWT emitido pelo AuthController:
        ///   sub / NameIdentifier -> UsuarioId
        ///   role                 -> ADMIN | PROFESSOR | ALUNO
        ///   professorId / alunoId -> vinculo do perfil
        ///
        /// Nenhum valor aqui e lido do corpo da requisicao. Foi o defeito
        /// ISSUE-006 da Storage API: o dono vinha do JSON e qualquer usuario
        /// carimbava registro no nome de outro (IDOR).
        /// </summary>
        protected EscopoUsuario Escopo
        {
            get
            {
                // Usuario.Id e GUID: parse GUID, nao int. Se o token nao trouxer o
                // id (ex.: token antigo), Guid.Empty -> nao eh escopo valido.
                var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
                var perfil = User.FindFirstValue(ClaimTypes.Role) ?? "ALUNO";

                Guid? Parse(string tipo) =>
                    Guid.TryParse(User.FindFirstValue(tipo), out var v) ? v : null;

                return new EscopoUsuario(
                    Guid.TryParse(id, out var usuarioId) ? usuarioId : Guid.Empty,
                    perfil,
                    Parse("professorId"),
                    Parse("alunoId"));
            }
        }
    }
}

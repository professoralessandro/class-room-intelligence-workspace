#region REFERENCES
using ClassRoomIntelligence.Api.Controllers.Common;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers
{
    public sealed class UsuarioRequestDto
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [Required, MaxLength(200), EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, MinLength(8)]
        public string Senha { get; set; } = string.Empty;

        /// <summary>PROFESSOR | ALUNO (ADMIN nao e criado por esta rota).</summary>
        [Required]
        public string Perfil { get; set; } = "ALUNO";

        [MaxLength(30)]
        public string? Telefone { get; set; }
    }

    public sealed class UsuarioDto
    {
        /// <summary>Usuario.Id (GUID) -- o mesmo id que identifica o dono dos arquivos.</summary>
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Perfil { get; set; } = string.Empty;
        public string? Telefone { get; set; }
        public bool Ativo { get; set; }
    }

    /// <summary>
    /// Cadastro de professores e alunos. Somente ADMIN cria.
    ///
    /// Nao existe auto-cadastro de proposito: numa plataforma escolar quem
    /// define quem e aluno de quem e a escola, nao o visitante. Um endpoint
    /// publico de "criar ALUNO" permitiria a qualquer pessoa entrar numa turma.
    /// </summary>
    [Route("api/usuarios"), Authorize(Roles = "ADMIN")]
    public sealed class UsuariosController : CommonController
    {
        private readonly ClassRoomDbContext _db;
        private readonly PasswordHasher<object> _hasher = new();

        public UsuariosController(ClassRoomDbContext db) => _db = db;

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<UsuarioDto>>> Listar(
            [FromQuery] string? perfil, CancellationToken ct)
        {
            var q = _db.Usuarios.AsNoTracking().Where(u => u.Ativo);
            if (!string.IsNullOrWhiteSpace(perfil))
                q = q.Where(u => u.Perfil == perfil.ToUpperInvariant());

            return Ok(await q.OrderBy(u => u.Nome).Select(u => new UsuarioDto
            {
                Id = u.Id, Nome = u.Nome, Email = u.Email,
                Perfil = u.Perfil, Telefone = u.Telefone, Ativo = u.Ativo
            }).ToListAsync(ct));
        }

        [HttpPost]
        public async Task<ActionResult<UsuarioDto>> Criar([FromBody] UsuarioRequestDto dto, CancellationToken ct)
        {
            var perfil = dto.Perfil.Trim().ToUpperInvariant();
            if (perfil is not ("PROFESSOR" or "ALUNO"))
                return BadRequest(new { message = "Perfil deve ser PROFESSOR ou ALUNO." });

            var email = dto.Email.Trim().ToLowerInvariant();
            if (await _db.Usuarios.AnyAsync(u => u.Email.ToLower() == email, ct))
                return Conflict(new { message = "E-mail ja cadastrado." });   // 409

            var usuario = new ClassRoomIntelligence.Domain.Entities.Usuarios.Usuario
            {
                Nome = dto.Nome.Trim(),
                Email = email,
                Perfil = perfil,
                Telefone = dto.Telefone,
                Ativo = true,
                SenhaHash = string.Empty
            };
            // Hash SEMPRE em C# (PBKDF2 v3 do Identity). Hash gerado por T-SQL
            // nao valida no login -- ISSUE-021 do balcao.
            usuario.SenhaHash = _hasher.HashPassword(new object(), dto.Senha);

            _db.Usuarios.Add(usuario);
            await _db.SaveChangesAsync(ct);

            return Ok(new UsuarioDto
            {
                Id = usuario.Id, Nome = usuario.Nome, Email = usuario.Email,
                Perfil = usuario.Perfil, Telefone = usuario.Telefone, Ativo = true
            });
        }
    }
}

#region REFERENCES
using ClassRoomIntelligence.Api.Controllers.Common;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Controllers
{
    public sealed class LoginRequestDto
    {
        public string Email { get; set; } = string.Empty;
        public string Senha { get; set; } = string.Empty;
    }

    public sealed class LoginResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public string Nome { get; set; } = string.Empty;
        public string Perfil { get; set; } = string.Empty;
        public Guid UsuarioId { get; set; }
        public Guid? ProfessorId { get; set; }
        public Guid? AlunoId { get; set; }
    }

    [Route("api/auth")]
    public sealed class AuthController : ControllerBase
    {
        private readonly ClassRoomDbContext _db;
        private readonly IConfiguration _config;
        private readonly PasswordHasher<object> _hasher = new();

        public AuthController(ClassRoomDbContext db, IConfiguration config)
        {
            _db = db;
            _config = config;
        }

        /// <summary>
        /// Login. O JWT carrega o PERFIL e o vinculo (professorId/alunoId) --
        /// e de onde todo o resto do sistema tira o escopo (RN02).
        ///
        /// O hash e PBKDF2 do ASP.NET Identity (v3). Hash gerado por T-SQL
        /// (HASHBYTES) nunca valida -- ISSUE-021 do balcao.
        /// </summary>
        [HttpPost("login"), AllowAnonymous]
        public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto dto, CancellationToken ct)
        {
            var email = dto.Email.Trim().ToLowerInvariant();
            var usuario = await _db.Usuarios.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.Ativo, ct);

            if (usuario is null)
                return Unauthorized(new { message = "Credenciais invalidas." });

            // Senha pendente do bootstrap: o hash ainda nao foi gerado em C#.
            if (usuario.SenhaHash == "PENDENTE_HASH_BOOTSTRAP")
                return Unauthorized(new { message = "Senha ainda nao inicializada. Rode o bootstrap." });

            var resultado = _hasher.VerifyHashedPassword(new object(), usuario.SenhaHash, dto.Senha);
            if (resultado == PasswordVerificationResult.Failed)
                return Unauthorized(new { message = "Credenciais invalidas." });

            var token = GerarToken(usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil);

            return Ok(new LoginResponseDto
            {
                Token = token,
                Nome = usuario.Nome,
                Perfil = usuario.Perfil,
                UsuarioId = usuario.Id,
                ProfessorId = usuario.Perfil == "PROFESSOR" ? usuario.Id : null,
                AlunoId = usuario.Perfil == "ALUNO" ? usuario.Id : null
            });
        }

        private string GerarToken(Guid id, string nome, string email, string perfil)
        {
            var key = _config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key nao configurada.");
            if (Encoding.UTF8.GetByteCount(key) < 32)
                throw new InvalidOperationException("Jwt:Key deve ter ao menos 32 bytes.");

            // O Usuario.Id e GUID. O claim `PrimarySid` e o que a Storage API le
            // para saber o DONO do arquivo (storagefiles.useraddedid): e assim que
            // o mesmo id identifica o usuario aqui e os arquivos dele na Storage.
            // NameIdentifier/sub continuam com o mesmo GUID, para o escopo local.
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, id.ToString()),
                new(ClaimTypes.PrimarySid, id.ToString()),
                new(JwtRegisteredClaimNames.Sub, id.ToString()),
                new(ClaimTypes.Name, nome),
                new(ClaimTypes.Email, email),
                new(ClaimTypes.Role, perfil)
            };

            // Vinculo do perfil: o escopo dos servicos sai daqui, nunca do corpo.
            if (perfil == "PROFESSOR") claims.Add(new Claim("professorId", id.ToString()));
            if (perfil == "ALUNO") claims.Add(new Claim("alunoId", id.ToString()));

            var creds = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"] ?? "ChatbotConversacional.Api",
                audience: _config["Jwt:Audience"] ?? "ChatbotConversacional.Frontend",
                claims: claims,
                expires: DateTime.UtcNow.AddHours(8),
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}

#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Domain.Entities.Usuarios;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Cadastro e edicao de usuarios (ADMIN).
    ///
    /// A regra que a historia introduz: o ALUNO precisa de AO MENOS UM projeto
    /// (curso) e pode ter varios. O vinculo aluno x projeto e proprio, separado
    /// da matricula em turma -- o ADMIN cadastra o aluno antes de existir turma.
    ///
    /// A regra vive aqui, e nao no controller, para ser exercitada pelos testes
    /// sem HTTP (a suite referencia Infrastructure, nao o projeto da API).
    /// </summary>
    public sealed class UsuarioService : IUsuarioService
    {
        private readonly ClassRoomDbContext _db;
        private readonly PasswordHasher<object> _hasher = new();

        public UsuarioService(ClassRoomDbContext db) => _db = db;

        public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(string? perfil, CancellationToken ct = default)
        {
            var q = _db.Usuarios.AsNoTracking().Where(u => u.Ativo);
            if (!string.IsNullOrWhiteSpace(perfil))
                q = q.Where(u => u.Perfil == perfil.ToUpperInvariant());

            var usuarios = await q.OrderBy(u => u.Nome).ToListAsync(ct);
            var ids = usuarios.Select(u => u.Id).ToList();

            // Vinculos ativos de aluno x projeto, numa consulta so (evita N+1).
            var vinculos = await _db.AlunoProjetos.AsNoTracking()
                .Where(ap => ap.Ativo && ids.Contains(ap.AlunoId))
                .Join(_db.Projetos.AsNoTracking().Where(p => p.Ativo),
                      ap => ap.ProjetoId, p => p.Id,
                      (ap, p) => new { ap.AlunoId, Projeto = new UsuarioProjetoDto { Id = p.Id, Nome = p.Nome } })
                .ToListAsync(ct);

            return usuarios.Select(u => new UsuarioDto
            {
                Id = u.Id, Nome = u.Nome, Email = u.Email,
                Perfil = u.Perfil, Telefone = u.Telefone,
                FotoFileId = u.FotoFileId, Ativo = u.Ativo,
                Projetos = vinculos.Where(v => v.AlunoId == u.Id)
                                   .Select(v => v.Projeto)
                                   .OrderBy(p => p.Nome)
                                   .ToList()
            }).ToList();
        }

        public async Task<UsuarioDto> CriarAsync(UsuarioRequestDto dto, CancellationToken ct = default)
        {
            var perfil = NormalizarPerfil(dto.Perfil);

            if (string.IsNullOrWhiteSpace(dto.Senha) || dto.Senha.Length < 8)
                throw new ArgumentException("A senha inicial deve ter ao menos 8 caracteres.");

            var email = dto.Email.Trim().ToLowerInvariant();
            if (await _db.Usuarios.AnyAsync(u => u.Email.ToLower() == email, ct))
                throw new InvalidOperationException("E-mail ja cadastrado.");   // -> 409

            var projetos = await ResolverProjetosAsync(perfil, dto.ProjetoIds, ct)
                ?? throw new ArgumentException("Informe ao menos um projeto para o aluno.");

            var usuario = new Usuario
            {
                Nome = dto.Nome.Trim(),
                Email = email,
                Perfil = perfil,
                Telefone = dto.Telefone,
                FotoFileId = Limpar(dto.FotoFileId),
                Ativo = true,
                SenhaHash = string.Empty
            };
            // Hash SEMPRE em C# (PBKDF2 v3 do Identity). Hash gerado por T-SQL
            // nao valida no login -- ISSUE-021 do balcao.
            usuario.SenhaHash = _hasher.HashPassword(new object(), dto.Senha!);

            _db.Usuarios.Add(usuario);
            foreach (var projetoId in projetos)
                _db.AlunoProjetos.Add(new AlunoProjeto { AlunoId = usuario.Id, ProjetoId = projetoId });

            await _db.SaveChangesAsync(ct);
            return await MontarDtoAsync(usuario, ct);
        }

        public async Task<UsuarioDto> AtualizarAsync(Guid id, UsuarioRequestDto dto, CancellationToken ct = default)
        {
            var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Id == id && u.Ativo, ct)
                ?? throw new KeyNotFoundException("Usuario nao encontrado.");

            if (usuario.Perfil == "ADMIN")
                throw new ArgumentException("Administradores nao sao editados por esta tela.");

            var perfil = NormalizarPerfil(dto.Perfil);

            var email = dto.Email.Trim().ToLowerInvariant();
            if (await _db.Usuarios.AnyAsync(u => u.Id != id && u.Email.ToLower() == email, ct))
                throw new InvalidOperationException("E-mail ja cadastrado.");   // -> 409

            var projetos = await ResolverProjetosAsync(perfil, dto.ProjetoIds, ct)
                ?? throw new ArgumentException("Informe ao menos um projeto para o aluno.");

            usuario.Nome = dto.Nome.Trim();
            usuario.Email = email;
            usuario.Perfil = perfil;
            usuario.Telefone = dto.Telefone;
            usuario.FotoFileId = Limpar(dto.FotoFileId);

            // Senha so muda quando o ADMIN digita uma nova.
            if (!string.IsNullOrWhiteSpace(dto.Senha))
            {
                if (dto.Senha.Length < 8)
                    throw new ArgumentException("A senha deve ter ao menos 8 caracteres.");
                usuario.SenhaHash = _hasher.HashPassword(new object(), dto.Senha);
            }

            await SincronizarProjetosAsync(usuario.Id, projetos, ct);
            await _db.SaveChangesAsync(ct);

            return await MontarDtoAsync(usuario, ct);
        }

        private static string NormalizarPerfil(string perfil)
        {
            var p = perfil.Trim().ToUpperInvariant();
            if (p is not ("PROFESSOR" or "ALUNO"))
                throw new ArgumentException("Perfil deve ser PROFESSOR ou ALUNO.");
            return p;
        }

        private static string? Limpar(string? valor) =>
            string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

        /// <summary>
        /// Valida os projetos do ALUNO. Devolve os ids quando o perfil aceita
        /// projetos (ALUNO), lista vazia para PROFESSOR, ou null quando a regra
        /// falha (ALUNO sem projeto ou projeto inexistente).
        /// </summary>
        private async Task<List<Guid>?> ResolverProjetosAsync(
            string perfil, List<Guid>? projetoIds, CancellationToken ct)
        {
            if (perfil != "ALUNO") return new List<Guid>();

            var ids = (projetoIds ?? new List<Guid>()).Distinct().ToList();
            if (ids.Count == 0) return null;

            var existentes = await _db.Projetos.AsNoTracking()
                .Where(p => p.Ativo && ids.Contains(p.Id))
                .Select(p => p.Id)
                .ToListAsync(ct);

            // Um id invalido nao pode passar silenciosamente: o aluno ficaria
            // sem o curso que o ADMIN acha que atribuiu.
            return existentes.Count == ids.Count ? existentes : null;
        }

        /// <summary>
        /// Aplica a lista de projetos do aluno por DIFERENCA. Vinculo removido e
        /// desativado (RN10), nunca apagado, e vinculo que volta e reativado em
        /// vez de duplicar -- o indice unico (ProjetoId, AlunoId) impediria o
        /// segundo insert.
        /// </summary>
        private async Task SincronizarProjetosAsync(Guid alunoId, List<Guid> desejados, CancellationToken ct)
        {
            var atuais = await _db.AlunoProjetos
                .Where(ap => ap.AlunoId == alunoId)
                .ToListAsync(ct);

            foreach (var vinculo in atuais)
            {
                var deveEstar = desejados.Contains(vinculo.ProjetoId);
                if (deveEstar && !vinculo.Ativo) vinculo.Ativo = true;
                else if (!deveEstar && vinculo.Ativo) vinculo.Ativo = false;
            }

            var jaExistem = atuais.Select(a => a.ProjetoId).ToHashSet();
            foreach (var projetoId in desejados.Where(p => !jaExistem.Contains(p)))
                _db.AlunoProjetos.Add(new AlunoProjeto { AlunoId = alunoId, ProjetoId = projetoId });
        }

        private async Task<UsuarioDto> MontarDtoAsync(Usuario usuario, CancellationToken ct)
        {
            var projetos = await _db.AlunoProjetos.AsNoTracking()
                .Where(ap => ap.AlunoId == usuario.Id && ap.Ativo)
                .Join(_db.Projetos.AsNoTracking().Where(p => p.Ativo),
                      ap => ap.ProjetoId, p => p.Id,
                      (ap, p) => new UsuarioProjetoDto { Id = p.Id, Nome = p.Nome })
                .OrderBy(p => p.Nome)
                .ToListAsync(ct);

            return new UsuarioDto
            {
                Id = usuario.Id, Nome = usuario.Nome, Email = usuario.Email,
                Perfil = usuario.Perfil, Telefone = usuario.Telefone,
                FotoFileId = usuario.FotoFileId, Ativo = usuario.Ativo,
                Projetos = projetos
            };
        }
    }
}

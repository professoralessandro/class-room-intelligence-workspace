#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Perfil do proprio usuario. O ALUNO passa a poder subir a sua foto (o ADMIN
    /// tambem faz isso no cadastro), e a foto dele aparece na area de Alunos do
    /// professor e na sua propria tela.
    ///
    /// O identificador vem do TOKEN (RN02): nenhuma rota aqui aceita id de
    /// usuario, entao nao existe como editar o perfil de outra pessoa.
    /// </summary>
    public sealed class PerfilService : IPerfilService
    {
        private readonly ClassRoomDbContext _db;
        public PerfilService(ClassRoomDbContext db) => _db = db;

        public async Task<MeuPerfilDto> ObterAsync(EscopoUsuario escopo, CancellationToken ct = default)
        {
            var usuario = await _db.Usuarios.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == escopo.UsuarioId, ct)
                ?? throw new KeyNotFoundException("Usuario nao encontrado.");
            return Projetar(usuario);
        }

        public async Task<MeuPerfilDto> AtualizarAsync(MeuPerfilRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            // O escopo com Guid.Empty veio de um token sem id: nao e um usuario.
            if (escopo.UsuarioId == Guid.Empty)
                throw new UnauthorizedAccessException("Sessao invalida. Entre novamente.");

            var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Id == escopo.UsuarioId && u.Ativo, ct)
                ?? throw new KeyNotFoundException("Usuario nao encontrado.");

            var nome = (dto.Nome ?? string.Empty).Trim();
            if (nome.Length == 0) throw new ArgumentException("Informe o nome.");

            usuario.Nome = nome;
            usuario.FotoFileId = string.IsNullOrWhiteSpace(dto.FotoFileId) ? null : dto.FotoFileId.Trim();

            await _db.SaveChangesAsync(ct);
            return Projetar(usuario);
        }

        private static MeuPerfilDto Projetar(Domain.Entities.Usuarios.Usuario u) => new()
        {
            Id = u.Id, Nome = u.Nome, Email = u.Email, Perfil = u.Perfil,
            Telefone = u.Telefone, FotoFileId = u.FotoFileId
        };
    }
}

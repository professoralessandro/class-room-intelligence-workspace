#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Regras de escopo compartilhadas pelos servicos.
    ///
    /// Tudo aqui parte do principio RN02: o escopo vem do token. Um metodo que
    /// recebe `professorId` do DTO e um IDOR -- foi o ISSUE-006 da Storage API.
    /// </summary>
    internal static class Escopo
    {
        /// <summary>Ids de projeto que o usuario pode ver (ADMIN: todos).</summary>
        public static IQueryable<Guid> ProjetosVisiveis(ClassRoomDbContext db, EscopoUsuario e)
        {
            var q = db.Projetos.AsNoTracking().Where(p => p.Ativo);
            if (e.EhAdmin) return q.Select(p => p.Id);
            if (e.EhProfessor && e.ProfessorId.HasValue)
                return q.Where(p => p.ProfessorId == e.ProfessorId.Value).Select(p => p.Id);
            if (e.EhAluno && e.AlunoId.HasValue)
            {
                return q.Where(p => p.Classes.Any(c => c.Matriculas.Any(m => m.AlunoId == e.AlunoId.Value && m.Ativo)))
                        .Select(p => p.Id);
            }
            return q.Where(_ => false).Select(p => p.Id);
        }

        /// <summary>Ids de classe que o usuario pode ver.</summary>
        public static IQueryable<Guid> ClassesVisiveis(ClassRoomDbContext db, EscopoUsuario e)
        {
            var projetos = ProjetosVisiveis(db, e);
            var q = db.Classes.AsNoTracking().Where(c => c.Ativo && projetos.Contains(c.ProjetoId));
            if (e.EhAluno && e.AlunoId.HasValue)
                q = q.Where(c => c.Matriculas.Any(m => m.AlunoId == e.AlunoId.Value && m.Ativo));
            return q.Select(c => c.Id);
        }

        /// <summary>Garante que a classe pertence ao escopo; senao 403.</summary>
        public static async Task GarantirClasseAsync(ClassRoomDbContext db, Guid classeId, EscopoUsuario e, CancellationToken ct)
        {
            if (!await ClassesVisiveis(db, e).AnyAsync(id => id == classeId, ct))
                throw new UnauthorizedAccessException($"Classe {classeId} nao pertence ao usuario.");
        }

        /// <summary>
        /// Garante que o usuario e ADMIN ou PROFESSOR; senao 403.
        ///
        /// Existe porque ESCOPO nao e o mesmo que PERMISSAO. O ALUNO enxerga a
        /// classe em que esta matriculado, e por isso `GarantirClasseAsync`
        /// passa -- mas ele nao pode PUBLICAR, EDITAR, REMOVER aula, MATRICULAR
        /// aluno nem criar projeto/turma. Sem esta checagem, `[Authorize]`
        /// (que so exige estar logado) deixava o aluno escrever na turma do
        /// professor: a varredura de permissoes provou que um ALUNO conseguiu
        /// criar e desativar aulas.
        ///
        /// ADMIN e PROFESSOR passam aqui e a checagem de escopo continua
        /// valendo para eles -- o professor so age nas classes dele.
        /// </summary>
        public static void GarantirGestor(EscopoUsuario e)
        {
            if (!e.EhAdmin && !e.EhProfessor)
                throw new UnauthorizedAccessException("Somente professor ou ADMIN pode alterar projetos, classes e aulas.");
        }

        /// <summary>Garante que o aluno tem matricula ativa em alguma classe do professor.</summary>
        public static async Task GarantirAlunoDoProfessorAsync(ClassRoomDbContext db, Guid alunoId, EscopoUsuario e, CancellationToken ct)
        {
            if (e.EhAdmin) return;
            if (!e.EhProfessor || !e.ProfessorId.HasValue)
                throw new UnauthorizedAccessException("Somente professor ou ADMIN acessa a area de alunos.");

            var projetos = ProjetosVisiveis(db, e);
            var ok = await db.Matriculas.AsNoTracking()
                .Where(m => m.AlunoId == alunoId && m.Ativo)
                .Join(db.Classes.AsNoTracking(), m => m.ClasseId, c => c.Id, (m, c) => c)
                .AnyAsync(c => projetos.Contains(c.ProjetoId), ct);

            if (!ok) throw new UnauthorizedAccessException($"Aluno {alunoId} nao pertence a nenhuma classe do professor.");
        }
    }

    // =========================================================================
    // PROJETO
    // =========================================================================
    public sealed class ProjetoService : IProjetoService
    {
        private readonly ClassRoomDbContext _db;
        public ProjetoService(ClassRoomDbContext db) => _db = db;

        public async Task<IReadOnlyList<ProjetoDto>> ListarAsync(EscopoUsuario escopo, CancellationToken ct = default)
        {
            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            return await _db.Projetos.AsNoTracking()
                .Where(p => visiveis.Contains(p.Id))
                .OrderBy(p => p.Nome)
                .Select(p => new ProjetoDto
                {
                    Id = p.Id,
                    Nome = p.Nome,
                    Descricao = p.Descricao,
                    Ativo = p.Ativo,
                    QuantidadeClasses = p.Classes.Count(c => c.Ativo)
                })
                .ToListAsync(ct);
        }

        public async Task<ProjetoDto> CriarAsync(ProjetoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            // RN02: o dono vem do token.
            var professorId = escopo.EhAdmin
                ? (escopo.ProfessorId ?? escopo.UsuarioId)
                : (escopo.ProfessorId ?? throw new UnauthorizedAccessException("Usuario sem vinculo de professor."));

            var nome = dto.Nome.Trim();
            if (await _db.Projetos.AnyAsync(p => p.ProfessorId == professorId && p.Nome == nome && p.Ativo, ct))
                throw new InvalidOperationException("Ja existe um projeto com este nome.");   // -> 409

            var projeto = new Projeto { Nome = nome, Descricao = dto.Descricao, ProfessorId = professorId };
            _db.Projetos.Add(projeto);
            await _db.SaveChangesAsync(ct);

            return new ProjetoDto { Id = projeto.Id, Nome = projeto.Nome, Descricao = projeto.Descricao, Ativo = true };
        }

        public async Task<ProjetoDto> AtualizarAsync(Guid id, ProjetoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            var projeto = await _db.Projetos.FirstOrDefaultAsync(p => p.Id == id && visiveis.Contains(p.Id), ct)
                ?? throw new KeyNotFoundException($"Projeto {id} nao encontrado.");

            projeto.Nome = dto.Nome.Trim();
            projeto.Descricao = dto.Descricao;
            await _db.SaveChangesAsync(ct);

            return new ProjetoDto { Id = projeto.Id, Nome = projeto.Nome, Descricao = projeto.Descricao, Ativo = projeto.Ativo };
        }
    }

    // =========================================================================
    // CLASSE
    // =========================================================================
    public sealed class ClasseService : IClasseService
    {
        private readonly ClassRoomDbContext _db;
        public ClasseService(ClassRoomDbContext db) => _db = db;

        public async Task<IReadOnlyList<ClasseDto>> ListarAsync(Guid projetoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var projetos = Escopo.ProjetosVisiveis(_db, escopo);
            if (!await projetos.AnyAsync(p => p == projetoId, ct))
                throw new UnauthorizedAccessException($"Projeto {projetoId} nao pertence ao usuario.");

            return await _db.Classes.AsNoTracking()
                .Where(c => c.ProjetoId == projetoId && c.Ativo)
                .OrderBy(c => c.Nome)
                .Select(c => new ClasseDto
                {
                    Id = c.Id, ProjetoId = c.ProjetoId, Nome = c.Nome, Ano = c.Ano,
                    Semestre = c.Semestre, Ativo = c.Ativo,
                    QuantidadeAlunos = c.Matriculas.Count(m => m.Ativo)
                })
                .ToListAsync(ct);
        }

        public async Task<ClasseDto> CriarAsync(ClasseRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            var projetos = Escopo.ProjetosVisiveis(_db, escopo);
            if (!await projetos.AnyAsync(p => p == dto.ProjetoId, ct))
                throw new UnauthorizedAccessException($"Projeto {dto.ProjetoId} nao pertence ao usuario.");

            var nome = dto.Nome.Trim();
            if (await _db.Classes.AnyAsync(c => c.ProjetoId == dto.ProjetoId && c.Nome == nome && c.Ativo, ct))
                throw new InvalidOperationException("Ja existe uma classe com este nome neste projeto.");  // -> 409

            var classe = new Classe { ProjetoId = dto.ProjetoId, Nome = nome, Ano = dto.Ano, Semestre = dto.Semestre };
            _db.Classes.Add(classe);
            await _db.SaveChangesAsync(ct);

            return new ClasseDto { Id = classe.Id, ProjetoId = classe.ProjetoId, Nome = classe.Nome, Ano = classe.Ano, Semestre = classe.Semestre, Ativo = true };
        }

        public async Task<IReadOnlyList<AlunoResumoDto>> ListarAlunosAsync(Guid classeId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            // Escopo sozinho nao basta: o ALUNO enxerga a propria turma e, sem
            // esta checagem, recebia nome/e-mail/telefone dos colegas.
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirClasseAsync(_db, classeId, escopo, ct);

            return await _db.Matriculas.AsNoTracking()
                .Where(m => m.ClasseId == classeId && m.Ativo)
                .Join(_db.Usuarios.AsNoTracking().Where(u => u.Ativo), m => m.AlunoId, u => u.Id, (m, u) => new AlunoResumoDto
                {
                    Id = u.Id, Nome = u.Nome, Email = u.Email, Telefone = u.Telefone, Situacao = m.Situacao
                })
                .OrderBy(a => a.Nome)
                .ToListAsync(ct);
        }

        public async Task MatricularAsync(Guid classeId, Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirClasseAsync(_db, classeId, escopo, ct);

            var alunoExiste = await _db.Usuarios.AnyAsync(u => u.Id == alunoId && u.Ativo && u.Perfil == "ALUNO", ct);
            if (!alunoExiste) throw new KeyNotFoundException($"Aluno {alunoId} nao encontrado.");

            if (await _db.Matriculas.AnyAsync(m => m.ClasseId == classeId && m.AlunoId == alunoId && m.Ativo, ct))
                throw new InvalidOperationException("Aluno ja matriculado nesta classe.");   // -> 409

            _db.Matriculas.Add(new Matricula { ClasseId = classeId, AlunoId = alunoId });
            await _db.SaveChangesAsync(ct);
        }

        public async Task DesmatricularAsync(Guid classeId, Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirClasseAsync(_db, classeId, escopo, ct);

            var matricula = await _db.Matriculas.FirstOrDefaultAsync(m => m.ClasseId == classeId && m.AlunoId == alunoId && m.Ativo, ct)
                ?? throw new KeyNotFoundException("Matricula nao encontrada.");

            matricula.Ativo = false;                       // RN10: exclusao logica
            matricula.Situacao = "CANCELADA";
            await _db.SaveChangesAsync(ct);
        }
    }
}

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
    /// Comentarios de aula.
    ///
    /// A regra RN03/RN04 e a mais sensivel do sistema:
    ///   * autor ALUNO     -> Visibilidade SEMPRE Publico (403 se pedir Privado);
    ///   * autor PROFESSOR -> Publico ou Privado;
    ///   * Privado         -> lido SOMENTE por ADMIN/PROFESSOR.
    ///
    /// O filtro do privado fica no SERVIDOR. Filtrar no template (Angular) e o
    /// erro classico: o dado ja foi enviado na resposta e aparece no DevTools,
    /// no cache do navegador e em qualquer print de tela.
    /// </summary>
    public sealed class ComentarioService : IComentarioService
    {
        private readonly ClassRoomDbContext _db;
        public ComentarioService(ClassRoomDbContext db) => _db = db;

        public async Task<IReadOnlyList<ComentarioDto>> ListarDaAulaAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var classes = Escopo.ClassesVisiveis(_db, escopo);
            var aulaVisivel = await _db.Aulas.AsNoTracking()
                .Where(a => a.Id == aulaId && a.Ativo && classes.Contains(a.ClasseId))
                .AnyAsync(ct);
            if (!aulaVisivel) throw new UnauthorizedAccessException($"Aula {aulaId} nao pertence ao usuario.");

            var q = _db.AulaComentarios.AsNoTracking().Where(c => c.AulaId == aulaId && c.Ativo);

            // RN04: o filtro e do servidor, nao do cliente.
            if (!escopo.PodeLerPrivado)
                q = q.Where(c => c.Visibilidade == VisibilidadeComentario.Publico);

            return await q
                .OrderBy(c => c.CreatedAt)
                .Join(_db.Usuarios.AsNoTracking(), c => c.AutorId, u => u.Id, (c, u) => new ComentarioDto
                {
                    Id = c.Id, AutorId = c.AutorId, AutorNome = u.Nome,
                    Texto = c.Texto, Visibilidade = c.Visibilidade, CreatedAt = c.CreatedAt
                })
                .ToListAsync(ct);
        }

        public async Task<ComentarioDto> ComentarAulaAsync(Guid aulaId, ComentarioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var classes = Escopo.ClassesVisiveis(_db, escopo);
            var aulaVisivel = await _db.Aulas.AsNoTracking()
                .Where(a => a.Id == aulaId && a.Ativo && classes.Contains(a.ClasseId))
                .AnyAsync(ct);
            if (!aulaVisivel) throw new UnauthorizedAccessException($"Aula {aulaId} nao pertence ao usuario.");

            // RN03: comentario de ALUNO e SEMPRE publico. O servidor forca
            // Publico (ignora o que vier no corpo), para que o aluno nunca consiga
            // criar um comentario privado -- nem por engano, nem por requisicao
            // manual. Professor/ADMIN continua podendo escolher a visibilidade.
            var visibilidade = escopo.EhAluno ? VisibilidadeComentario.Publico : dto.Visibilidade;

            var comentario = new AulaComentario
            {
                AulaId = aulaId,
                AutorId = escopo.UsuarioId,
                Texto = dto.Texto.Trim(),
                Visibilidade = visibilidade
            };

            _db.AulaComentarios.Add(comentario);
            await _db.SaveChangesAsync(ct);

            var autor = await _db.Usuarios.AsNoTracking().Where(u => u.Id == escopo.UsuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct);

            return new ComentarioDto
            {
                Id = comentario.Id, AutorId = comentario.AutorId, AutorNome = autor ?? string.Empty,
                Texto = comentario.Texto, Visibilidade = comentario.Visibilidade, CreatedAt = comentario.CreatedAt
            };
        }

        public async Task RemoverAsync(Guid comentarioId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var c = await _db.AulaComentarios.FirstOrDefaultAsync(x => x.Id == comentarioId && x.Ativo, ct)
                ?? throw new KeyNotFoundException($"Comentario {comentarioId} nao encontrado.");

            // Autor remove o proprio; ADMIN remove qualquer um.
            if (!escopo.EhAdmin && c.AutorId != escopo.UsuarioId)
                throw new UnauthorizedAccessException("Somente o autor ou ADMIN remove o comentario.");

            c.Ativo = false;                        // RN10
            await _db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Area do professor sobre o aluno.</summary>
    public sealed class AlunoService : IAlunoService
    {
        private readonly ClassRoomDbContext _db;
        public AlunoService(ClassRoomDbContext db) => _db = db;

        public async Task<IReadOnlyList<AlunoResumoDto>> ListarAsync(Guid? classeId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            // Area de alunos e do professor/ADMIN. Sem isto o ALUNO listava os
            // colegas de turma com e-mail e telefone (o escopo o deixava ver a
            // classe, mas nao deveria deixa-lo ver as PESSOAS).
            Escopo.GarantirGestor(escopo);

            var classes = Escopo.ClassesVisiveis(_db, escopo);
            var matriculas = _db.Matriculas.AsNoTracking().Where(m => m.Ativo && classes.Contains(m.ClasseId));
            if (classeId.HasValue) matriculas = matriculas.Where(m => m.ClasseId == classeId.Value);

            return await matriculas
                .Join(_db.Usuarios.AsNoTracking().Where(u => u.Ativo && u.Perfil == "ALUNO"), m => m.AlunoId, u => u.Id, (m, u) => new AlunoResumoDto
                {
                    Id = u.Id, Nome = u.Nome, Email = u.Email, Telefone = u.Telefone,
                    Situacao = m.Situacao, FotoFileId = u.FotoFileId
                })
                .Distinct()
                .OrderBy(a => a.Nome)
                .ToListAsync(ct);
        }

        public async Task<AlunoDetalheDto> ObterAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            await Escopo.GarantirAlunoDoProfessorAsync(_db, alunoId, escopo, ct);

            var aluno = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == alunoId, ct)
                ?? throw new KeyNotFoundException($"Aluno {alunoId} nao encontrado.");

            var classes = Escopo.ClassesVisiveis(_db, escopo);

            var classesDoAluno = await _db.Matriculas.AsNoTracking()
                .Where(m => m.AlunoId == alunoId && m.Ativo && classes.Contains(m.ClasseId))
                .Join(_db.Classes.AsNoTracking(), m => m.ClasseId, c => c.Id, (m, c) => new ClasseDto
                {
                    Id = c.Id, ProjetoId = c.ProjetoId, Nome = c.Nome, Ano = c.Ano, Semestre = c.Semestre, Ativo = c.Ativo
                })
                .ToListAsync(ct);

            var aulas = await _db.Aulas.AsNoTracking()
                .Where(a => a.Ativo && classes.Contains(a.ClasseId) &&
                            (!a.Destinatarios.Any() || a.Destinatarios.Any(d => d.AlunoId == alunoId)))
                .OrderByDescending(a => a.DataAula)
                .Select(a => new AulaDto
                {
                    Id = a.Id, ClasseId = a.ClasseId, ClasseNome = a.Classe!.Nome,
                    Titulo = a.Titulo, Conteudo = a.Conteudo, DataAula = a.DataAula, Ativo = a.Ativo
                })
                .ToListAsync(ct);

            // Progresso do aluno DA FICHA (nao do usuario logado): e o que deixa
            // a area do professor ver, por aula, se ele concluiu ou esta atrasado.
            // Uma consulta so; o DTO de cada aula e casado em memoria.
            var progressos = await _db.AulaProgressos.AsNoTracking()
                .Where(p => p.AlunoId == alunoId && p.Ativo)
                .Select(p => new { p.AulaId, p.Concluida, p.ConcluidaEm, p.Nota, p.AvaliadaEm })
                .ToListAsync(ct);
            foreach (var aula in aulas)
            {
                var p = progressos.FirstOrDefault(x => x.AulaId == aula.Id);
                aula.Progresso = new ProgressoAulaDto
                {
                    Concluida = p?.Concluida ?? false,
                    ConcluidaEm = p?.ConcluidaEm,
                    Nota = p?.Nota,
                    AvaliadaEm = p?.AvaliadaEm
                };
            }

            var comentarios = await ListarComentariosAsync(alunoId, escopo, ct);

            return new AlunoDetalheDto
            {
                Id = aluno.Id, Nome = aluno.Nome, Email = aluno.Email, Telefone = aluno.Telefone,
                FotoFileId = aluno.FotoFileId,
                Classes = classesDoAluno, Aulas = aulas, Comentarios = comentarios.ToList()
            };
        }

        public async Task<IReadOnlyList<ComentarioAlunoDto>> ListarComentariosAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            await Escopo.GarantirAlunoDoProfessorAsync(_db, alunoId, escopo, ct);

            var q = _db.AlunoComentarios.AsNoTracking().Where(c => c.AlunoId == alunoId && c.Ativo);
            if (!escopo.PodeLerPrivado)
                q = q.Where(c => c.Visibilidade == VisibilidadeComentario.Publico);

            return await q
                .OrderBy(c => c.CreatedAt)
                .Join(_db.Usuarios.AsNoTracking(), c => c.AutorId, u => u.Id, (c, u) => new ComentarioAlunoDto
                {
                    Id = c.Id, AlunoId = c.AlunoId, AutorId = c.AutorId, AutorNome = u.Nome,
                    Texto = c.Texto, Visibilidade = c.Visibilidade, CreatedAt = c.CreatedAt
                })
                .ToListAsync(ct);
        }

        public async Task<ComentarioAlunoDto> ComentarAsync(Guid alunoId, ComentarioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            await Escopo.GarantirAlunoDoProfessorAsync(_db, alunoId, escopo, ct);

            var c = new AlunoComentario
            {
                AlunoId = alunoId,
                AutorId = escopo.UsuarioId,
                Texto = dto.Texto.Trim(),
                Visibilidade = dto.Visibilidade
            };

            _db.AlunoComentarios.Add(c);
            await _db.SaveChangesAsync(ct);

            var autor = await _db.Usuarios.AsNoTracking().Where(u => u.Id == escopo.UsuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct);

            return new ComentarioAlunoDto
            {
                Id = c.Id, AlunoId = alunoId, AutorId = c.AutorId, AutorNome = autor ?? string.Empty,
                Texto = c.Texto, Visibilidade = c.Visibilidade, CreatedAt = c.CreatedAt
            };
        }
    }
}

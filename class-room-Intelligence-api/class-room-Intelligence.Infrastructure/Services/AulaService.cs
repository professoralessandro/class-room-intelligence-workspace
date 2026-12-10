#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    public sealed class AulaService : IAulaService
    {
        private readonly ClassRoomDbContext _db;
        public AulaService(ClassRoomDbContext db) => _db = db;

        /// <summary>
        /// Aulas que o usuario pode ver.
        ///
        /// ALUNO: matriculado na classe E (aula para a turma OU destinada a ele).
        /// E a regra RN05, e e o ponto onde uma query errada vaza aula de outro
        /// aluno -- por isso ela mora num metodo so, reutilizado por todos os
        /// GET, em vez de repetida em cada endpoint.
        /// </summary>
        private IQueryable<Aula> Visiveis(EscopoUsuario e)
        {
            var classes = Escopo.ClassesVisiveis(_db, e);
            var q = _db.Aulas.AsNoTracking().Where(a => a.Ativo && classes.Contains(a.ClasseId));

            if (e.EhAluno && e.AlunoId.HasValue)
            {
                var alunoId = e.AlunoId.Value;
                q = q.Where(a => !a.Destinatarios.Any() || a.Destinatarios.Any(d => d.AlunoId == alunoId));
                // Estreia: aula agendada so existe para o aluno a partir do dia.
                // Fica AQUI (e nao no controller) para valer em lista, detalhe,
                // calendario e progresso -- um esquecimento noutro endpoint
                // entregaria a aula antes da hora.
                var hoje = DateTime.UtcNow.Date;
                q = q.Where(a => a.EstreiaImediata || (a.DataEstreia != null && a.DataEstreia <= hoje));
            }
            return q;
        }

        public async Task<IReadOnlyList<AulaDto>> ListarAsync(Guid? classeId, DateTime? de, DateTime? ate, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var q = Visiveis(escopo);
            if (classeId.HasValue) q = q.Where(a => a.ClasseId == classeId.Value);
            if (de.HasValue) q = q.Where(a => a.DataAula >= de.Value.Date);
            if (ate.HasValue) q = q.Where(a => a.DataAula < ate.Value.Date.AddDays(1));

            var aulas = await Projetar(q.OrderByDescending(a => a.DataAula)).ToListAsync(ct);
            await PreencherProgressoDoSolicitanteAsync(aulas, escopo, ct);
            return aulas;
        }

        /// <summary>
        /// Preenche, em cada aula, o progresso do ALUNO que fez a requisicao.
        ///
        /// Sem isto a LISTAGEM nao sabia se o aluno ja concluiu: a tela mostrava
        /// a aula concluida como "em atraso" ate o detalhe ser aberto. Continua
        /// valendo RN11 (so o ALUNO tem progresso) e evita N+1: uma consulta
        /// para todas as aulas da pagina.
        /// </summary>
        private async Task PreencherProgressoDoSolicitanteAsync(
            IReadOnlyList<AulaDto> aulas, EscopoUsuario escopo, CancellationToken ct)
        {
            if (!escopo.EhAluno || !escopo.AlunoId.HasValue || aulas.Count == 0) return;

            var alunoId = escopo.AlunoId.Value;
            var ids = aulas.Select(a => a.Id).ToList();
            var progressos = await _db.AulaProgressos.AsNoTracking()
                .Where(p => p.AlunoId == alunoId && p.Ativo && ids.Contains(p.AulaId))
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
        }

        public async Task<AulaDto> ObterAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            var dto = await Projetar(Visiveis(escopo).Where(a => a.Id == id)).FirstOrDefaultAsync(ct);
            if (dto is null) throw new KeyNotFoundException($"Aula {id} nao encontrada.");   // -> 404

            // Secao 4.2 do FEATURE: o DETALHE traz os comentarios visiveis. A
            // regra de visibilidade e a mesma do endpoint de comentarios (RN04),
            // aplicada no servidor -- nunca no template. Fica fora do Projetar
            // para nao custar nada na LISTAGEM (N aulas x comentarios).
            dto.Comentarios = await CarregarComentariosAsync(id, escopo, ct);

            // RN11: o progresso e SO do aluno logado; para professor/ADMIN fica
            // nulo. Mesmo helper da listagem, para os dois caminhos nunca
            // divergirem no criterio de "concluida".
            await PreencherProgressoDoSolicitanteAsync(new[] { dto }, escopo, ct);

            return dto;
        }

        private async Task<List<ComentarioDto>> CarregarComentariosAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct)
        {
            var q = _db.AulaComentarios.AsNoTracking().Where(c => c.AulaId == aulaId && c.Ativo);

            // RN04: o filtro e do servidor. Aluno recebe so Publico.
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

        public async Task<AulaDto> CriarAsync(AulaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirClasseAsync(_db, dto.ClasseId, escopo, ct);

            var data = dto.DataAula.Date;
            if (await _db.Aulas.AnyAsync(a => a.ClasseId == dto.ClasseId && a.DataAula == data && a.Ativo, ct))
                throw new InvalidOperationException("Ja existe uma aula nesta data para a classe.");   // -> 409

            // RN06: cada material precisa de exatamente uma fonte.
            foreach (var m in dto.Materiais)
            {
                if (!m.ConteudoValido)
                    throw new ArgumentException(
                        $"Material '{m.Titulo ?? m.Tipo.ToString()}': informe arquivo OU link externo, nunca os dois e nunca nenhum.");
            }

            var (estreiaImediata, dataEstreia) = ResolverEstreia(dto);

            var aula = new Aula
            {
                ClasseId = dto.ClasseId,
                Titulo = dto.Titulo.Trim(),
                Conteudo = dto.Conteudo,
                DataAula = data,
                CargaHoraria = ValidarCarga(dto.CargaHoraria),
                EstreiaImediata = estreiaImediata,
                DataEstreia = dataEstreia,
                Materiais = dto.Materiais.Select((m, i) => new AulaMaterial
                {
                    Tipo = m.Tipo,
                    ArquivoFileId = m.ArquivoFileId,
                    UrlExterna = string.IsNullOrWhiteSpace(m.UrlExterna) ? null : m.UrlExterna.Trim(),
                    Titulo = m.Titulo,
                    Descricao = m.Descricao,
                    Ordem = i
                }).ToList()
            };

            // RN05: destinatarios explicitos; lista vazia = turma inteira.
            foreach (var alunoId in dto.AlunosDestinatarios.Distinct())
                aula.Destinatarios.Add(new AulaAluno { AlunoId = alunoId });

            _db.Aulas.Add(aula);
            await _db.SaveChangesAsync(ct);

            return await ObterAsync(aula.Id, escopo, ct);
        }

        public async Task<AulaDto> AtualizarAsync(Guid id, AulaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            var aula = await _db.Aulas
                .Include(a => a.Materiais)
                .FirstOrDefaultAsync(a => a.Id == id && a.Ativo, ct)
                ?? throw new KeyNotFoundException($"Aula {id} nao encontrada.");

            await Escopo.GarantirClasseAsync(_db, aula.ClasseId, escopo, ct);

            foreach (var m in dto.Materiais)
                if (!m.ConteudoValido)
                    throw new ArgumentException("Material sem conteudo: informe arquivo OU link externo.");

            aula.Titulo = dto.Titulo.Trim();
            aula.Conteudo = dto.Conteudo;
            aula.DataAula = dto.DataAula.Date;
            aula.CargaHoraria = ValidarCarga(dto.CargaHoraria);
            (aula.EstreiaImediata, aula.DataEstreia) = ResolverEstreia(dto);

            // Materiais: substitui o conjunto (mais simples que diff e o volume e
            // pequeno). NAO apaga o arquivo na Storage -- a exclusao logica da
            // aula tambem nao apaga; limpeza de orfaos e rotina separada.
            _db.AulaMateriais.RemoveRange(aula.Materiais);
            aula.Materiais = dto.Materiais.Select((m, i) => new AulaMaterial
            {
                AulaId = aula.Id,
                Tipo = m.Tipo,
                ArquivoFileId = m.ArquivoFileId,
                UrlExterna = string.IsNullOrWhiteSpace(m.UrlExterna) ? null : m.UrlExterna.Trim(),
                Titulo = m.Titulo,
                Descricao = m.Descricao,
                Ordem = i
            }).ToList();

            // Destinatarios: edicao NAO reescreve quem ja recebeu (mesma logica do
            // contrato assinado do balcao). So sao recalculados na criacao.

            await _db.SaveChangesAsync(ct);
            return await ObterAsync(id, escopo, ct);
        }

        public async Task DesativarAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            var aula = await _db.Aulas.FirstOrDefaultAsync(a => a.Id == id && a.Ativo, ct)
                ?? throw new KeyNotFoundException($"Aula {id} nao encontrada.");

            await Escopo.GarantirClasseAsync(_db, aula.ClasseId, escopo, ct);

            aula.Ativo = false;                     // RN10
            await _db.SaveChangesAsync(ct);
        }

        public async Task<IReadOnlyList<EventoCalendarioDto>> CalendarioAsync(Guid classeId, int ano, int mes, EscopoUsuario escopo, CancellationToken ct = default)
        {
            await Escopo.GarantirClasseAsync(_db, classeId, escopo, ct);

            var inicio = new DateTime(ano, mes, 1);
            var fim = inicio.AddMonths(1);

            return await Visiveis(escopo)
                .Where(a => a.ClasseId == classeId && a.DataAula >= inicio && a.DataAula < fim)
                .OrderBy(a => a.DataAula)
                .Select(a => new EventoCalendarioDto { AulaId = a.Id, Titulo = a.Titulo, DataAula = a.DataAula, ClasseId = a.ClasseId })
                .ToListAsync(ct);
        }

        private IQueryable<AulaDto> Projetar(IQueryable<Aula> q) =>
            q.Select(a => new AulaDto
            {
                Id = a.Id,
                ClasseId = a.ClasseId,
                ClasseNome = a.Classe!.Nome,
                Titulo = a.Titulo,
                Conteudo = a.Conteudo,
                DataAula = a.DataAula,
                CargaHoraria = a.CargaHoraria,
                EstreiaImediata = a.EstreiaImediata,
                DataEstreia = a.DataEstreia,
                Ativo = a.Ativo,
                ParaTurmaInteira = !a.Destinatarios.Any(),
                AlunosDestinatarios = a.Destinatarios.Select(d => d.AlunoId).ToList(),
                Materiais = a.Materiais.OrderBy(m => m.Ordem).Select(m => new MaterialDto
                {
                    Id = m.Id, Tipo = m.Tipo, ArquivoFileId = m.ArquivoFileId,
                    UrlExterna = m.UrlExterna, Titulo = m.Titulo, Descricao = m.Descricao, Ordem = m.Ordem
                }).ToList(),
                // RN11: o rating e publico a quem ve a aula.
                MediaNotas = _db.AulaProgressos.Where(p => p.AulaId == a.Id && p.Ativo && p.Nota != null)
                                               .Average(p => (double?)p.Nota) ?? 0,
                QuantidadeAvaliacoes = _db.AulaProgressos.Count(p => p.AulaId == a.Id && p.Ativo && p.Nota != null)
            });

        /// <summary>
        /// Estreia da aula: imediata OU numa data, nunca as duas e nunca nenhuma.
        /// Data ja passada = a aula estreou (normaliza para imediata, para o
        /// aluno nao ficar com uma regra inutil de "estrear ontem").
        /// </summary>
        private static (bool Imediata, DateTime? Data) ResolverEstreia(AulaRequestDto dto)
        {
            if (dto.EstreiaImediata)
            {
                if (dto.DataEstreia.HasValue)
                    throw new ArgumentException("Aula com estreia imediata nao leva data de estreia.");
                return (true, null);
            }

            if (!dto.DataEstreia.HasValue)
                throw new ArgumentException("Informe a data de estreia ou marque a aula como estreando na hora.");

            var data = dto.DataEstreia.Value.Date;
            if (data <= DateTime.UtcNow.Date) return (true, null);
            return (false, data);
        }

        /// <summary>
        /// Carga da aula em horas, com 1 decimal. Null = nao informada (o card
        /// nao mostra carga). Mesmo criterio do curso, faixa 0..999.
        /// </summary>
        private static decimal? ValidarCarga(decimal? carga)
        {
            if (carga is null) return null;
            if (carga < 0 || carga > 999)
                throw new ArgumentException("Carga horaria da aula deve estar entre 0 e 999 horas.");
            return Math.Round(carga.Value, 1, MidpointRounding.AwayFromZero);
        }
    }
}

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
            await PreencherVideosAsync(aulas, ct);
            await PreencherProfessoresAsync(aulas, ct);
            await PreencherFormularioAsync(aulas, escopo, ct);
            await PreencherProgressoDoSolicitanteAsync(aulas, escopo, ct);
            return aulas;
        }

        /// <summary>
        /// Anexa os professores de cada aula (uma consulta para a pagina, nao uma
        /// por aula). Aula SEM autores explicitos herda a equipe do curso -- o
        /// professor RESPONSAVEL primeiro e marcado.
        /// </summary>
        private async Task PreencherProfessoresAsync(IReadOnlyList<AulaDto> aulas, CancellationToken ct)
        {
            if (aulas.Count == 0) return;

            var aulaIds = aulas.Select(a => a.Id).ToList();

            var autores = await _db.AulaProfessores.AsNoTracking()
                .Where(ap => aulaIds.Contains(ap.AulaId))
                .Join(_db.Usuarios.AsNoTracking(), ap => ap.ProfessorId, u => u.Id,
                      (ap, u) => new { ap.AulaId, u.Id, u.Nome, u.Email, u.FotoFileId })
                .ToListAsync(ct);

            // Curso de cada aula (para a heranca da equipe quando a aula nao tem autores).
            var cursoPorAula = await _db.Aulas.AsNoTracking()
                .Where(a => aulaIds.Contains(a.Id))
                .Select(a => new {
                    a.Id,
                    ProjetoId = a.Classe!.ProjetoId,
                    DonoId = a.Classe!.Projeto!.ProfessorId,
                    ResponsavelId = a.Classe!.Projeto!.ResponsavelProfessorId ?? a.Classe!.Projeto!.ProfessorId
                })
                .ToListAsync(ct);

            var projetoIds = cursoPorAula.Select(x => x.ProjetoId).Distinct().ToList();
            var coautores = await _db.ProjetoProfessores.AsNoTracking()
                .Where(pp => projetoIds.Contains(pp.ProjetoId))
                .Join(_db.Usuarios.AsNoTracking(), pp => pp.ProfessorId, u => u.Id,
                      (pp, u) => new { pp.ProjetoId, u.Id, u.Nome, u.Email, u.FotoFileId })
                .ToListAsync(ct);

            var pessoasIds = autores.Select(a => a.Id)
                .Concat(cursoPorAula.Select(c => c.DonoId))
                .Concat(cursoPorAula.Select(c => c.ResponsavelId))
                .Distinct().ToList();
            var pessoas = await _db.Usuarios.AsNoTracking()
                .Where(u => pessoasIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Nome, u.Email, u.FotoFileId })
                .ToListAsync(ct);

            foreach (var aula in aulas)
            {
                var proprio = autores.Where(a => a.AulaId == aula.Id)
                    .OrderBy(a => a.Nome)
                    .Select(a => new ProfessorResumoDto { Id = a.Id, Nome = a.Nome, Email = a.Email, FotoFileId = a.FotoFileId })
                    .ToList();

                if (proprio.Count > 0)
                {
                    // Responsavel do curso marcado, mesmo quando da a aula.
                    var curso = cursoPorAula.FirstOrDefault(c => c.Id == aula.Id);
                    foreach (var p in proprio) p.Responsavel = curso is not null && p.Id == curso.ResponsavelId;
                    aula.Professores.AddRange(proprio);
                    continue;
                }

                // Sem autores explicitos: herda a equipe do curso -- exatamente o
                // que o detalhe do CURSO mostra: responsavel, dono, e os demais
                // co-atuantes, cada um uma vez so.
                var cur = cursoPorAula.FirstOrDefault(c => c.Id == aula.Id);
                if (cur is null) continue;

                var jaIncluidos = new HashSet<Guid>();
                var responsavel = pessoas.FirstOrDefault(u => u.Id == cur.ResponsavelId);
                if (responsavel is not null)
                {
                    aula.Professores.Add(new ProfessorResumoDto {
                        Id = responsavel.Id, Nome = responsavel.Nome, Email = responsavel.Email, FotoFileId = responsavel.FotoFileId,
                        Responsavel = true, Principal = responsavel.Id == cur.DonoId });
                    jaIncluidos.Add(responsavel.Id);
                }
                var dono = pessoas.FirstOrDefault(u => u.Id == cur.DonoId);
                if (dono is not null && jaIncluidos.Add(dono.Id))
                {
                    aula.Professores.Add(new ProfessorResumoDto {
                        Id = dono.Id, Nome = dono.Nome, Email = dono.Email, FotoFileId = dono.FotoFileId,
                        Principal = true
                    });
                }
                aula.Professores.AddRange(coautores
                    .Where(c => c.ProjetoId == cur.ProjetoId && !jaIncluidos.Contains(c.Id))
                    .OrderBy(c => c.Nome)
                    .Select(c => new ProfessorResumoDto { Id = c.Id, Nome = c.Nome, Email = c.Email, FotoFileId = c.FotoFileId }));
            }
        }

        /// <summary>
        /// Preenche <see cref="MaterialDto.Video"/> depois da consulta (CRI-009).
        ///
        /// Os dados para a decisao vem do BANCO: o DTO projetado nao traz
        /// <c>MaterialVideo</c> (e propriedade [NotMapped]) e ler Tipo/FileId/Url
        /// dele daria sempre null. Nao da para decidir dentro do SQL: envolve
        /// regex (YouTube) e <c>NotMapped</c>, que o provider nao traduz.
        ///
        /// A URL do ARQUIVO nao e montada aqui: o cliente a deriva do FileId com
        /// o mesmo helper da foto/PDF (`storage.publicFileUrl`), que ja resolve o
        /// prefixo do proxy. Uma URL absoluta aqui exigiria a API saber a URL
        /// publica da Storage (depende do ambiente).
        /// </summary>
        private async Task PreencherVideosAsync(IReadOnlyList<AulaDto> aulas, CancellationToken ct)
        {
            var ids = aulas.Select(a => a.Id).ToList();
            if (ids.Count == 0) return;

            var brutos = await _db.AulaMateriais.AsNoTracking()
                .Where(m => ids.Contains(m.AulaId))
                .Select(m => new { m.Id, m.Tipo, m.ArquivoFileId, m.UrlExterna })
                .ToListAsync(ct);

            var porId = brutos.ToDictionary(m => m.Id);

            foreach (var material in aulas.SelectMany(a => a.Materiais))
            {
                // Materiais novos (DTO sem Id vindo do banco) nao tem decisao.
                if (!porId.TryGetValue(material.Id, out var bruto)) continue;

                var decisao = MaterialVideoResolver.Resolver(bruto.Tipo, bruto.ArquivoFileId, bruto.UrlExterna);
                if (decisao is null) continue;

                material.Video = new VideoReproducaoDto
                {
                    Fonte = decisao.Fonte,
                    VideoYoutubeId = decisao.YouTubeId,
                    Url = decisao.Url
                };
            }
        }

        /// <summary>
        /// Anexa o formulario (prova/questionario) de cada aula. O GABARITO so
        /// vai para quem corrige (professor/ADMIN) e a resposta so para o ALUNO
        /// que pediu -- <see cref="FormularioAulaService.ProjetarAsync"/> decide
        /// o que sai, para o filtro nunca depender do template.
        /// </summary>
        private async Task PreencherFormularioAsync(
            IReadOnlyList<AulaDto> aulas, EscopoUsuario escopo, CancellationToken ct)
        {
            if (aulas.Count == 0) return;

            var podeCorrigir = escopo.EhAdmin || escopo.EhProfessor;
            var formularioService = new FormularioAulaService(_db);

            foreach (var aula in aulas)
            {
                var formulario = await FormularioAulaService.ProjetarAsync(_db, aula.Id, podeCorrigir, ct);
                if (formulario is null) continue;

                if (!podeCorrigir)
                    formulario.MinhaResposta = await formularioService.ObterMinhaRespostaAsync(aula.Id, escopo, ct);

                aula.Formulario = formulario;
            }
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

            await PreencherVideosAsync(new[] { dto }, ct);
            await PreencherProfessoresAsync(new[] { dto }, ct);
            await PreencherFormularioAsync(new[] { dto }, escopo, ct);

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
            var professoresDaAula = await ResolverProfessoresDaAulaAsync(dto.ClasseId, dto.ProfessorIds, ct);

            var aula = new Aula
            {
                ClasseId = dto.ClasseId,
                Titulo = dto.Titulo.Trim(),
                Conteudo = dto.Conteudo,
                DataAula = data,
                CargaHoraria = ValidarCarga(dto.CargaHoraria),
                EstreiaImediata = estreiaImediata,
                DataEstreia = dataEstreia,
                Professores = professoresDaAula.Select(p => new AulaProfessor { ProfessorId = p }).ToList(),
                Formulario = FormularioAulaService.Construir(dto.Formulario),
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
                .Include(a => a.Professores)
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

            // Professores da aula: substitui o conjunto. Mesma regra dos
            // materiais: so o DbSet, nunca a colecao de navegacao.
            var professoresDaAula = await ResolverProfessoresDaAulaAsync(aula.ClasseId, dto.ProfessorIds, ct);
            foreach (var vinculo in aula.Professores.ToList())
                _db.AulaProfessores.Remove(vinculo);
            _db.AulaProfessores.AddRange(
                professoresDaAula.Select(p => new AulaProfessor { AulaId = aula.Id, ProfessorId = p }));

            // Materiais: substitui o conjunto (mais simples que diff e o volume e
            // pequeno). NAO apaga o arquivo na Storage -- a exclusao logica da
            // aula tambem nao apaga; limpeza de orfaos e rotina separada.
            //
            // ATENCAO: NAO mexer em `aula.Materiais` (a colecao de navegacao).
            // Limpar/atribuir a colecao faz o EF descartar o Remove das linhas
            // antigas -- elas viram "detached" e o DELETE nao acha a linha
            // (DbUpdateConcurrencyException: esperava 1, afetou 0). O caminho
            // seguro e marcar o Remove no DbSet e inserir as novas com AulaId.
            foreach (var material in aula.Materiais.ToList())
                _db.AulaMateriais.Remove(material);

            var novosMateriais = dto.Materiais.Select((m, i) => new AulaMaterial
            {
                AulaId = aula.Id,
                Tipo = m.Tipo,
                ArquivoFileId = m.ArquivoFileId,
                UrlExterna = string.IsNullOrWhiteSpace(m.UrlExterna) ? null : m.UrlExterna.Trim(),
                Titulo = m.Titulo,
                Descricao = m.Descricao,
                Ordem = i
            }).ToList();
            _db.AulaMateriais.AddRange(novosMateriais);

            await SubstituirFormularioAsync(aula.Id, dto.Formulario, ct);

            // Destinatarios: edicao NAO reescreve quem ja recebeu (mesma logica do
            // contrato assinado do balcao). So sao recalculados na criacao.

            await _db.SaveChangesAsync(ct);
            return await ObterAsync(id, escopo, ct);
        }

        /// <summary>
        /// Substitui o formulario da aula na EDICAO. Mesmo caminho seguro dos
        /// materiais: o Remove vai no DbSet, nunca na colecao de navegacao
        /// (limpar a colecao faz o EF descartar o DELETE -- ver AtualizarAsync).
        ///
        /// Formulario nulo/zerado REMOVE o formulario: as perguntas e opcoes caem
        /// por cascade, e as RESPOSTAS junto. Por isso a remocao e explicita aqui
        /// -- apagar uma prova com respostas e uma decisao do usuario, nunca um
        /// efeito colateral de um PUT incompleto (o cliente sempre manda o bloco).
        /// </summary>
        private async Task SubstituirFormularioAsync(
            Guid aulaId, FormularioAulaRequestDto? dto, CancellationToken ct)
        {
            var atual = await _db.AulaFormularios
                .Include(f => f.Perguntas)
                .FirstOrDefaultAsync(f => f.AulaId == aulaId, ct);

            var novo = FormularioAulaService.Construir(dto);

            if (atual is not null)
            {
                _db.AulaFormularios.Remove(atual);
                // Flush imediato: as RESPOSTAS antigas apontam para perguntas que
                // vao morrer -- a ordem de exclusao precisa ser respeitada antes
                // do INSERT do formulario novo.
                await _db.SaveChangesAsync(ct);
            }

            if (novo is null) return;

            novo.AulaId = aulaId;
            _db.AulaFormularios.Add(novo);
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

            var eventos = await Visiveis(escopo)
                .Where(a => a.ClasseId == classeId && a.DataAula >= inicio && a.DataAula < fim)
                .OrderBy(a => a.DataAula)
                .Select(a => new EventoCalendarioDto
                {
                    AulaId = a.Id,
                    Titulo = a.Titulo,
                    DataAula = a.DataAula,
                    ClasseId = a.ClasseId,
                    ClasseNome = a.Classe!.Nome,
                    ProjetoId = a.Classe!.ProjetoId,
                    ProjetoNome = a.Classe!.Projeto!.Nome,
                    ProjetoCor = a.Classe!.Projeto!.Cor,
                    CargaHoraria = a.CargaHoraria,
                    QuantidadeMateriais = a.Materiais.Count(),
                    ParaTurmaInteira = !a.Destinatarios.Any()
                })
                .ToListAsync(ct);

            // Professores por evento: mesmo criterio do detalhe da aula (autores
            // explicitos ou, na falta deles, o responsavel + dono do curso).
            await PreencherAutoresDoCalendarioAsync(eventos, ct);
            return eventos;
        }

        private async Task PreencherAutoresDoCalendarioAsync(
            IReadOnlyList<EventoCalendarioDto> eventos, CancellationToken ct)
        {
            if (eventos.Count == 0) return;

            var ids = eventos.Select(e => e.AulaId).ToList();
            var autores = await _db.AulaProfessores.AsNoTracking()
                .Where(ap => ids.Contains(ap.AulaId))
                .Join(_db.Usuarios.AsNoTracking(), ap => ap.ProfessorId, u => u.Id,
                      (ap, u) => new { ap.AulaId, u.Nome })
                .ToListAsync(ct);

            // Responsavel e dono de cada curso presente no mes.
            var projetoIds = eventos.Select(e => e.ProjetoId).Distinct().ToList();
            var cursos = await _db.Projetos.AsNoTracking()
                .Where(p => projetoIds.Contains(p.Id))
                .Select(p => new {
                    p.Id,
                    EdicaoPor = p.ResponsavelProfessorId ?? p.ProfessorId,
                    Dono = p.ProfessorId
                })
                .ToListAsync(ct);

            var pessoasIds = cursos.Select(c => c.EdicaoPor).Concat(cursos.Select(c => c.Dono)).Distinct().ToList();
            var nomes = await _db.Usuarios.AsNoTracking()
                .Where(u => pessoasIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Nome })
                .ToListAsync(ct);

            string? Nome(Guid? id) => id.HasValue ? nomes.FirstOrDefault(n => n.Id == id.Value)?.Nome : null;

            foreach (var evento in eventos)
            {
                var proprio = autores.Where(a => a.AulaId == evento.AulaId)
                    .Select(a => a.Nome).OrderBy(n => n).ToList();
                if (proprio.Count > 0) { evento.Professores = proprio; continue; }

                var curso = cursos.FirstOrDefault(c => c.Id == evento.ProjetoId);
                if (curso is null) continue;

                var responsavel = Nome(curso.EdicaoPor);
                var dono = Nome(curso.Dono);
                if (responsavel is not null) evento.Professores.Add(responsavel);
                if (dono is not null && dono != responsavel) evento.Professores.Add(dono);
            }
        }

        private IQueryable<AulaDto> Projetar(IQueryable<Aula> q) =>
            q.Select(a => new AulaDto
            {
                Id = a.Id,
                ClasseId = a.ClasseId,
                ClasseNome = a.Classe!.Nome,
                ProjetoId = a.Classe!.ProjetoId,
                ProjetoNome = a.Classe!.Projeto!.Nome,
                ProjetoCor = a.Classe!.Projeto!.Cor,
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
                    UrlExterna = m.UrlExterna, Titulo = m.Titulo, Descricao = m.Descricao, Ordem = m.Ordem,
                    // A DECISAO de reproducao vem do dominio, mas fica para depois
                    // da materializacao: ela envolve regex (YouTube) e a URL do
                    // arquivo, que o SQL nao traduz. Ver PreencherVideos.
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
        /// Valida os professores da AULA: todos precisam existir, ser PROFESSOR
        /// ativo e pertencer a EQUIPE DO CURSO da classe (dono, co-atuante ou
        /// responsavel). Vazio = a aula herda a equipe do curso. Devolve ids
        /// distintos.
        /// </summary>
        private async Task<List<Guid>> ResolverProfessoresDaAulaAsync(Guid classeId, List<Guid> pedidos, CancellationToken ct)
        {
            var ids = pedidos.Distinct().ToList();
            if (ids.Count == 0) return ids;

            var curso = await _db.Classes.AsNoTracking()
                .Where(c => c.Id == classeId)
                .Select(c => new {
                    DonoId = c.Projeto!.ProfessorId,
                    ResponsavelId = c.Projeto!.ResponsavelProfessorId
                })
                .FirstAsync(ct);

            var equipe = new HashSet<Guid> { curso.DonoId };
            if (curso.ResponsavelId.HasValue) equipe.Add(curso.ResponsavelId.Value);
            var coatuantes = await _db.ProjetoProfessores.AsNoTracking()
                .Where(pp => pp.ProjetoId == _db.Classes.Where(c => c.Id == classeId).Select(c => c.ProjetoId).First())
                .Select(pp => pp.ProfessorId)
                .ToListAsync(ct);
            equipe.UnionWith(coatuantes);

            var foraDaEquipe = ids.Where(id => !equipe.Contains(id)).ToList();
            if (foraDaEquipe.Count > 0)
                throw new ArgumentException("Professor da aula precisa pertencer a equipe do curso.");

            var validos = await _db.Usuarios.AsNoTracking()
                .Where(u => ids.Contains(u.Id) && u.Ativo && u.Perfil == "PROFESSOR")
                .Select(u => u.Id)
                .ToListAsync(ct);
            if (validos.Count != ids.Count)
                throw new ArgumentException("Professor(es) da aula nao existe(m) ou nao e(sao) PROFESSOR.");

            return ids;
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

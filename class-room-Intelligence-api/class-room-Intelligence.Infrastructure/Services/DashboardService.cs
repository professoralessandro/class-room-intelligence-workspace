#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Dashboard (CRI-010).
    ///
    /// <para>
    /// <b>Principio:</b> o painel responde a TRES perguntas -- "preciso agir
    /// agora?", "onde estou perdendo aluno?" e "o que esta por vir?" -- e cada
    /// numero leva a uma acao. Metrica que nao muda decisao nao entra.
    /// </para>
    ///
    /// <para>
    /// <b>Precisao:</b> tudo e agregado no SQL (COUNT/AVG/SUM) e o "hoje" vem do
    /// SERVIDOR (UTC). O painel nao carrega entidades para contar na memoria --
    /// com mil alunos isso deixaria de ser um dashboard e viraria uma varredura.
    /// </para>
    ///
    /// <para>
    /// <b>Escopo (RN02):</b> PROFESSOR ve os cursos em que esta (dono ou
    /// co-atuante) e SO os alunos dessas turmas. ADMIN ve o bloco da escola
    /// inteira. Nao ha parametro de id: o escopo vem do token.
    /// </para>
    /// </summary>
    public sealed class DashboardService : IDashboardService
    {
        private readonly ClassRoomDbContext _db;
        public DashboardService(ClassRoomDbContext db) => _db = db;

        public async Task<DashboardDto> ObterAsync(EscopoUsuario escopo, CancellationToken ct = default)
        {
            // A mesma lista que o resto da API usa: dono ou co-atuante (RN18).
            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            var meusProjetos = await visiveis.ToListAsync(ct);

            var hoje = DateTime.UtcNow.Date;
            var daquiSete = hoje.AddDays(7);

            var dto = new DashboardDto
            {
                Perfil = escopo.Perfil.ToUpperInvariant(),
                GeradoEm = DateTime.UtcNow,
                Professor = meusProjetos.Count == 0 ? null : await MontarProfessorAsync(meusProjetos, hoje, daquiSete, ct),
                Escola = escopo.EhAdmin ? await MontarEscolaAsync(hoje, daquiSete, ct) : null
            };

            return dto;
        }

        // =====================================================================
        // BLOCO DO PROFESSOR
        // =====================================================================
        private async Task<DashboardProfessorDto> MontarProfessorAsync(
            List<Guid> projetos, DateTime hoje, DateTime daquiSete, CancellationToken ct)
        {
            var classes = _db.Classes.AsNoTracking().Where(c => c.Ativo && projetos.Contains(c.ProjetoId));
            var classeIds = await classes.Select(c => c.Id).ToListAsync(ct);

            var aulas = _db.Aulas.AsNoTracking().Where(a => a.Ativo && classeIds.Contains(a.ClasseId));
            var aulaIds = await aulas.Select(a => a.Id).ToListAsync(ct);

            // ---- contadores base ----
            var turmas = classeIds.Count;
            var quantidadeAulas = aulaIds.Count;

            // Alunos: matriculas ativas nas minhas turmas (distintas).
            var alunos = await _db.Matriculas.AsNoTracking()
                .Where(m => m.Ativo && classeIds.Contains(m.ClasseId))
                .Select(m => m.AlunoId).Distinct().CountAsync(ct);

            // ---- agenda ----
            var aulasHoje = await aulas.CountAsync(a => a.DataAula == hoje, ct);
            var aulasProximas = await aulas.CountAsync(a => a.DataAula >= hoje, ct);

            // ---- progresso (RN11): so aulas PASSADAS e visiveis ao aluno ----
            // "Passada" = DataAula < hoje. "Visivel" = ja estreou. Aula futura nao
            // pode contar como atraso: ninguem deveria ter concluido ainda.
            var aulasPassadas = aulas.Where(a => a.DataAula < hoje &&
                (a.EstreiaImediata || (a.DataEstreia != null && a.DataEstreia <= hoje)));

            var progressos = _db.AulaProgressos.AsNoTracking()
                .Where(p => p.Ativo && aulaIds.Contains(p.AulaId));

            var concluidas = await progressos.CountAsync(p => p.Concluida, ct);
            var totalProgresso = await progressos.CountAsync(ct);

            // Taxa por AULA: quantas aulas passadas tiveram ao menos uma conclusao.
            var aulasComConclusao = await aulasPassadas
                .CountAsync(a => _db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && p.Concluida), ct);
            var aulasPassadasTotal = await aulasPassadas.CountAsync(ct);

            // ---- avaliacao (media das notas dadas nas minhas aulas) ----
            var notas = _db.AulaProgressos.AsNoTracking()
                .Where(p => p.Ativo && p.Nota != null && aulaIds.Contains(p.AulaId));
            var quantidadeAvaliacoes = await notas.CountAsync(ct);
            var mediaAvaliacao = quantidadeAvaliacoes == 0 ? 0 : Math.Round(await notas.AverageAsync(p => (double)p.Nota!.Value), 2);

            // ---- aulas sem engajamento: passadas, nenhuma conclusao e nenhum comentario ----
            var aulasSemEngajamento = await aulasPassadas
                .Where(a => !_db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && p.Concluida) &&
                            !_db.AulaComentarios.Any(c => c.AulaId == a.Id && c.Ativo))
                .CountAsync(ct);

            var aulasSemConclusao = await aulasPassadas
                .Where(a => !_db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && p.Concluida))
                .CountAsync(ct);

            // ---- distribuicao da situacao das aulas passadas ----
            var situacao = new List<ContagemDto>
            {
                new() { Rotulo = "Concluida por todos", Quantidade = await aulasPassadas.CountAsync(a =>
                    _db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && p.Concluida) &&
                    !_db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && !p.Concluida), ct) },
                new() { Rotulo = "Conclusao parcial", Quantidade = await aulasPassadas.CountAsync(a =>
                    _db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && p.Concluida) &&
                     _db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && !p.Concluida), ct) },
                new() { Rotulo = "Sem conclusao", Quantidade = await aulasPassadas.CountAsync(a =>
                    !_db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && p.Concluida), ct) }
            };

            // ---- cursos ----
            var cursos = await MontarCursosAsync(projetos, hoje, daquiSete, ct);

            // ---- alunos em risco (sem progresso ou em atraso) ----
            var alunosEmRisco = await MontarAlunosEmRiscoAsync(classeIds, aulaIds, hoje, ct);

            // ---- proximas aulas ----
            var proximas = await aulas
                .Where(a => a.DataAula >= hoje)
                .OrderBy(a => a.DataAula)
                .Take(6)
                .Select(a => new AulaPainelDto
                {
                    Id = a.Id,
                    Titulo = a.Titulo,
                    CursoNome = a.Classe!.Projeto!.Nome,
                    ClasseNome = a.Classe!.Nome,
                    DataAula = a.DataAula,
                    Concluidas = _db.AulaProgressos.Count(p => p.AulaId == a.Id && p.Ativo && p.Concluida),
                    Destinatarios = a.Destinatarios.Count()
                })
                .ToListAsync(ct);

            var painel = new DashboardProfessorDto
            {
                QuantidadeCursos = projetos.Count,
                Turmas = turmas,
                Alunos = alunos,
                Aulas = quantidadeAulas,
                AulasHoje = aulasHoje,
                AulasProximas = aulasProximas,
                AulasSemEngajamento = aulasSemEngajamento,
                AulasSemConclusao = aulasSemConclusao,
                MediaAvaliacao = mediaAvaliacao,
                QuantidadeAvaliacoes = quantidadeAvaliacoes,
                Conclusao = new ConclusaoDto { Concluidas = aulasComConclusao, Total = aulasPassadasTotal },
                AlunosSemProgresso = alunosEmRisco.Count(a => a.SemProgresso),
                SituacaoDasAulas = situacao,
                Cursos = cursos,
                AlunosEmRisco = alunosEmRisco.Take(8).ToList(),
                ProximasAulas = proximas
            };

            painel.Decisoes = MontarDecisoesProfessor(painel);
            return painel;
        }

        private async Task<List<CursoPainelDto>> MontarCursosAsync(
            List<Guid> projetos, DateTime hoje, DateTime daquiSete, CancellationToken ct)
        {
            // Uma consulta por curso com subqueries agregadas. O numero de cursos
            // de um professor e pequeno (dezenas), entao a leitura fica legivel
            // sem cair no N+1 de carregar turmas/alunos/aulas para cada um.
            var lista = await _db.Projetos.AsNoTracking()
                .Where(p => projetos.Contains(p.Id))
                .OrderBy(p => p.Nome)
                .Select(p => new
                {
                    p.Id, p.Nome, p.Categoria, p.Ativo,
                    ResponsavelNome = p.ResponsavelProfessorId == null
                        ? _db.Usuarios.Where(u => u.Id == p.ProfessorId).Select(u => u.Nome).FirstOrDefault()
                        : _db.Usuarios.Where(u => u.Id == p.ResponsavelProfessorId).Select(u => u.Nome).FirstOrDefault(),
                    Turmas = p.Classes.Count(c => c.Ativo),
                    Alunos = _db.Matriculas
                        .Where(m => m.Ativo && p.Classes.Any(c => c.Id == m.ClasseId))
                        .Select(m => m.AlunoId).Distinct().Count(),
                    Aulas = p.Classes.Where(c => c.Ativo)
                        .SelectMany(c => c.Aulas).Count(a => a.Ativo),
                    AulasProximas = p.Classes.Where(c => c.Ativo)
                        .SelectMany(c => c.Aulas).Count(a => a.Ativo && a.DataAula >= hoje && a.DataAula <= daquiSete),
                    AulasSemEngajamento = p.Classes.Where(c => c.Ativo)
                        .SelectMany(c => c.Aulas)
                        .Count(a => a.Ativo && a.DataAula < hoje &&
                            !_db.AulaProgressos.Any(pr => pr.AulaId == a.Id && pr.Ativo && pr.Concluida) &&
                            !_db.AulaComentarios.Any(cm => cm.AulaId == a.Id && cm.Ativo)),
                    Notas = _db.AulaProgressos
                        .Where(pr => pr.Ativo && pr.Nota != null &&
                            p.Classes.Any(c => c.Aulas.Any(a => a.Id == pr.AulaId)))
                        .Select(pr => pr.Nota!.Value).ToList(),
                    Concluidas = _db.AulaProgressos.Count(pr => pr.Ativo && pr.Concluida &&
                        p.Classes.Any(c => c.Aulas.Any(a => a.Id == pr.AulaId))),
                    TotalProgresso = p.Classes.Where(c => c.Ativo)
                        .SelectMany(c => c.Aulas)
                        .Count(a => a.Ativo && a.DataAula < hoje)
                })
                .ToListAsync(ct);

            return lista.Select(x => new CursoPainelDto
            {
                Id = x.Id,
                Nome = x.Nome,
                Categoria = x.Categoria,
                Ativo = x.Ativo,
                ResponsavelNome = x.ResponsavelNome,
                QuantidadeTurmas = x.Turmas,
                QuantidadeAlunos = x.Alunos,
                QuantidadeAulas = x.Aulas,
                AulasProximas = x.AulasProximas,
                AulasSemEngajamento = x.AulasSemEngajamento,
                MediaAvaliacao = x.Notas.Count == 0 ? 0 : Math.Round(x.Notas.Average(), 2),
                QuantidadeAvaliacoes = x.Notas.Count,
                Conclusao = new ConclusaoDto { Concluidas = x.Concluidas, Total = x.TotalProgresso }
            })
            .OrderByDescending(x => x.AulasSemEngajamento)
            .ThenBy(x => x.Conclusao.Percentual)
            .ToList();
        }

        private async Task<List<AlunoPainelDto>> MontarAlunosEmRiscoAsync(
            List<Guid> classeIds, List<Guid> aulaIds, DateTime hoje, CancellationToken ct)
        {
            // Alunos das minhas turmas com o progresso agregado. As aulas
            // "disponiveis" sao as passadas e ja estreadas -- o mesmo criterio
            // que o aluno ve na tela.
            var alunos = await _db.Matriculas.AsNoTracking()
                .Where(m => m.Ativo && classeIds.Contains(m.ClasseId))
                .Select(m => m.AlunoId).Distinct()
                .Join(_db.Usuarios.AsNoTracking().Where(u => u.Ativo && u.Perfil == "ALUNO"),
                      id => id, u => u.Id, (id, u) => new { u.Id, u.Nome, u.Email, u.Telefone })
                .ToListAsync(ct);

            var disponiveis = await _db.Aulas.AsNoTracking()
                .Where(a => a.Ativo && aulaIds.Contains(a.Id) && a.DataAula < hoje &&
                            (a.EstreiaImediata || (a.DataEstreia != null && a.DataEstreia <= hoje)))
                .Select(a => a.Id).ToListAsync(ct);

            var progressos = await _db.AulaProgressos.AsNoTracking()
                .Where(p => p.Ativo && disponiveis.Contains(p.AulaId))
                .Select(p => new { p.AlunoId, p.Concluida, p.Nota })
                .ToListAsync(ct);

            return alunos.Select(a =>
            {
                var meus = progressos.Where(p => p.AlunoId == a.Id).ToList();
                var concluidas = meus.Count(p => p.Concluida);
                var notas = meus.Where(p => p.Nota != null).Select(p => (double)p.Nota!.Value).ToList();
                return new AlunoPainelDto
                {
                    Id = a.Id,
                    Nome = a.Nome,
                    Email = a.Email,
                    Telefone = a.Telefone,
                    AulasDisponiveis = disponiveis.Count,
                    Concluidas = concluidas,
                    EmAtraso = Math.Max(0, disponiveis.Count - concluidas),
                    MediaNotas = notas.Count == 0 ? 0 : Math.Round(notas.Average(), 2),
                    Avaliacoes = notas.Count
                };
            })
            // So entra quem tem aula para concluir: aluno sem aula disponivel nao
            // esta "em risco", esta esperando conteudo -- lista-lo como 0% aqui
            // era um alarme falso (visto na tela).
            .Where(a => a.AulasDisponiveis > 0)
            // Risco primeiro: sem progresso, depois menor % de conclusao.
            .OrderByDescending(a => a.SemProgresso)
            .ThenBy(a => a.PercentualConclusao)
            .ToList();
        }

        /// <summary>
        /// Decisoes do professor, em ordem de urgencia. Cada item aponta para a
        /// tela onde a acao acontece -- o painel nao "avisa", ele leva.
        /// </summary>
        private static List<DecisaoDto> MontarDecisoesProfessor(DashboardProfessorDto p)
        {
            var lista = new List<DecisaoDto>();

            if (p.AlunosSemProgresso > 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "ALTA",
                    Titulo = $"{p.AlunosSemProgresso} aluno(s) sem nenhuma aula concluida",
                    Detalhe = "Eles tem aulas disponiveis e nao marcaram nenhuma como concluida. Vale uma conversa ou um lembrete.",
                    Rota = "/app/alunos",
                    Acao = "Ver alunos"
                });
            }

            if (p.AulasSemEngajamento > 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "ALTA",
                    Titulo = $"{p.AulasSemEngajamento} aula(s) passada(s) sem conclusao nem comentario",
                    Detalhe = "Conteudo publicado que ninguem consumiu: revisar o material ou reengajar a turma.",
                    Rota = "/app/aulas",
                    Acao = "Revisar aulas"
                });
            }

            var cursoFraco = p.Cursos
                .Where(c => c.QuantidadeAvaliacoes >= 3 && c.MediaAvaliacao < 3.5)
                .OrderBy(c => c.MediaAvaliacao)
                .FirstOrDefault();
            if (cursoFraco is not null)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "MEDIA",
                    Titulo = $"\"{cursoFraco.Nome}\" esta com nota {cursoFraco.MediaAvaliacao:0.0}",
                    Detalhe = $"{cursoFraco.QuantidadeAvaliacoes} avaliacoes abaixo de 3,5. Revise o formato das aulas deste curso.",
                    Rota = "/app/projetos",
                    Acao = "Abrir curso"
                });
            }

            var cursoVazio = p.Cursos.FirstOrDefault(c => c.Ativo && c.AulasProximas == 0);
            if (cursoVazio is not null)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "MEDIA",
                    Titulo = $"\"{cursoVazio.Nome}\" sem aula nos proximos 7 dias",
                    Detalhe = "Um curso ativo sem aula agendada esfria. Programe a proxima.",
                    Rota = "/app/aulas",
                    Acao = "Agendar aula"
                });
            }

            if (p.AulasHoje > 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "BAIXA",
                    Titulo = $"{p.AulasHoje} aula(s) hoje",
                    Detalhe = "Confira materiais e destinatarios antes do horario.",
                    Rota = "/app/aulas",
                    Acao = "Ver aulas de hoje"
                });
            }

            if (lista.Count == 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "BAIXA",
                    Titulo = "Tudo em dia",
                    Detalhe = "Nenhum aluno sem progresso, nenhuma aula esquecida e a avaliacao em dia.",
                    Rota = "/app/aulas",
                    Acao = "Ver aulas"
                });
            }

            return lista;
        }

        // =====================================================================
        // BLOCO DA ESCOLA (ADMIN)
        // =====================================================================
        private async Task<DashboardEscolaDto> MontarEscolaAsync(DateTime hoje, DateTime daquiSete, CancellationToken ct)
        {
            var usuarios = _db.Usuarios.AsNoTracking();
            var professores = await usuarios.CountAsync(u => u.Ativo && u.Perfil == "PROFESSOR", ct);
            var alunos = await usuarios.CountAsync(u => u.Ativo && u.Perfil == "ALUNO", ct);
            var ativos = await usuarios.CountAsync(u => u.Ativo, ct);
            var inativos = await usuarios.CountAsync(u => !u.Ativo, ct);

            var alunosSemCurso = await usuarios
                .Where(u => u.Ativo && u.Perfil == "ALUNO")
                .Where(u => !_db.AlunoProjetos.Any(ap => ap.AlunoId == u.Id && ap.Ativo))
                .CountAsync(ct);

            var alunosSemTelefone = await usuarios
                .Where(u => u.Ativo && u.Perfil == "ALUNO" && (u.Telefone == null || u.Telefone == ""))
                .CountAsync(ct);

            var cursos = await _db.Projetos.CountAsync(p => p.Ativo, ct);
            var turmas = await _db.Classes.CountAsync(c => c.Ativo, ct);
            var aulas = await _db.Aulas.CountAsync(a => a.Ativo, ct);

            var aulasHoje = await _db.Aulas.CountAsync(a => a.Ativo && a.DataAula == hoje, ct);
            var aulasProximas = await _db.Aulas.CountAsync(a => a.Ativo && a.DataAula >= hoje, ct);

            var aulasSemEngajamento = await _db.Aulas
                .Where(a => a.Ativo && a.DataAula < hoje)
                .Where(a => !_db.AulaProgressos.Any(p => p.AulaId == a.Id && p.Ativo && p.Concluida) &&
                            !_db.AulaComentarios.Any(c => c.AulaId == a.Id && c.Ativo))
                .CountAsync(ct);

            var notas = _db.AulaProgressos.Where(p => p.Ativo && p.Nota != null);
            var quantidadeAvaliacoes = await notas.CountAsync(ct);
            var mediaAvaliacao = quantidadeAvaliacoes == 0 ? 0 : Math.Round(await notas.AverageAsync(p => (double)p.Nota!.Value), 2);

            var concluidas = await _db.AulaProgressos.CountAsync(p => p.Ativo && p.Concluida, ct);
            var totalProgresso = await _db.AulaProgressos.CountAsync(p => p.Ativo, ct);

            var porCategoria = await _db.Projetos.AsNoTracking()
                .Where(p => p.Ativo)
                .GroupBy(p => p.Categoria ?? "Sem categoria")
                .Select(g => new ContagemDto { Rotulo = g.Key, Quantidade = g.Count() })
                .OrderByDescending(c => c.Quantidade).Take(10)
                .ToListAsync(ct);

            var alunosPorCurso = await _db.Projetos.AsNoTracking()
                .Where(p => p.Ativo)
                .Select(p => new ContagemDto
                {
                    Rotulo = p.Nome,
                    Quantidade = _db.Matriculas.Where(m => m.Ativo && p.Classes.Any(c => c.Id == m.ClasseId))
                                               .Select(m => m.AlunoId).Distinct().Count()
                })
                .OrderByDescending(c => c.Quantidade).Take(10)
                .ToListAsync(ct);

            var aulasPorProfessor = await _db.Usuarios.AsNoTracking()
                .Where(u => u.Ativo && u.Perfil == "PROFESSOR")
                .Select(u => new ContagemDto
                {
                    Rotulo = u.Nome,
                    // Aula dada = autoria declarada (AulaProfessores) OU, sem
                    // autoria, o dono do curso. Contar so pela propriedade do
                    // curso escondia as aulas do ADMIN e dos co-atuantes.
                    Quantidade = _db.AulaProfessores.Count(ap => ap.ProfessorId == u.Id)
                                 + _db.Aulas.Count(a => a.Ativo &&
                                     a.Classe!.Projeto!.ProfessorId == u.Id &&
                                     !a.Professores.Any())
                })
                // Professor sem aula nao entra no ranking: uma barra vazia nao
                // ajuda a decisao e sugere "zero produtividade" sem contexto.
                .Where(x => x.Quantidade > 0)
                .OrderByDescending(c => c.Quantidade).Take(10)
                .ToListAsync(ct);

            var inicioDia = hoje;
            var escritasHoje = await _db.LogsAuditoria.CountAsync(l => l.CreatedAt >= inicioDia, ct);
            var ultimas = await _db.LogsAuditoria.AsNoTracking()
                .OrderByDescending(l => l.CreatedAt)
                .Take(5)
                .Select(l => new AuditoriaDto
                {
                    Id = l.Id, Data = l.CreatedAt, UsuarioId = l.UsuarioId, UsuarioEmail = l.UsuarioEmail,
                    Perfil = l.Perfil, Metodo = l.Metodo, Caminho = l.Caminho, StatusCode = l.StatusCode,
                    Recurso = l.Recurso, RecursoId = l.RecursoId
                })
                .ToListAsync(ct);

            var dto = new DashboardEscolaDto
            {
                Professores = professores,
                Alunos = alunos,
                QuantidadeCursos = cursos,
                Turmas = turmas,
                Aulas = aulas,
                UsuariosAtivos = ativos,
                UsuariosInativos = inativos,
                AlunosSemCurso = alunosSemCurso,
                AlunosSemTelefone = alunosSemTelefone,
                AulasHoje = aulasHoje,
                AulasProximas = aulasProximas,
                AulasSemEngajamento = aulasSemEngajamento,
                MediaAvaliacao = mediaAvaliacao,
                Conclusao = new ConclusaoDto { Concluidas = concluidas, Total = totalProgresso },
                CursosPorCategoria = porCategoria,
                AlunosPorCurso = alunosPorCurso,
                AulasPorProfessor = aulasPorProfessor,
                EscritasHoje = escritasHoje,
                UltimasEscritas = ultimas
            };

            dto.Decisoes = MontarDecisoesEscola(dto);
            return dto;
        }

        private static List<DecisaoDto> MontarDecisoesEscola(DashboardEscolaDto e)
        {
            var lista = new List<DecisaoDto>();

            if (e.AlunosSemCurso > 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "ALTA",
                    Titulo = $"{e.AlunosSemCurso} aluno(s) sem nenhum curso",
                    Detalhe = "Conta ativa fora de qualquer curso: nao recebe aula nem entra na turma. Matricular ou inativar.",
                    Rota = "/app/usuarios",
                    Acao = "Ver usuarios"
                });
            }

            if (e.AulasSemEngajamento > 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "ALTA",
                    Titulo = $"{e.AulasSemEngajamento} aula(s) sem consumo na escola",
                    Detalhe = "Aulas passadas sem conclusao nem comentario em todos os cursos. Pode ser conteudo mal distribuido.",
                    Rota = "/app/aulas",
                    Acao = "Investigar"
                });
            }

            if (e.AlunosSemTelefone > 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "MEDIA",
                    Titulo = $"{e.AlunosSemTelefone} aluno(s) sem telefone",
                    Detalhe = "Sem telefone, o aviso por WhatsApp (RN08) nao chega. Atualizar o cadastro.",
                    Rota = "/app/usuarios",
                    Acao = "Completar cadastro"
                });
            }

            var concentracao = e.AulasPorProfessor.Where(p => p.Quantidade > 0).ToList();
            if (concentracao.Count >= 2)
            {
                var media = concentracao.Average(p => p.Quantidade);
                var topo = concentracao.First();
                if (topo.Quantidade >= media * 2)
                {
                    lista.Add(new DecisaoDto
                    {
                        Prioridade = "MEDIA",
                        Titulo = $"{topo.Rotulo} concentra {topo.Quantidade} aulas",
                        Detalhe = "Um professor com o dobro da media de aulas da escola: risco de sobrecarga e de dependencia.",
                        Rota = "/app/usuarios",
                        Acao = "Ver professores"
                    });
                }
            }

            if (lista.Count == 0)
            {
                lista.Add(new DecisaoDto
                {
                    Prioridade = "BAIXA",
                    Titulo = "Escola sem pendencias criticas",
                    Detalhe = "Nenhum aluno fora de curso, nenhuma aula esquecida e cadastros completos.",
                    Rota = "/app/usuarios",
                    Acao = "Ver usuarios"
                });
            }

            return lista;
        }
    }
}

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
            // SEM AsNoTracking: No EF Core 10 o modificador de tracking de uma
            // SUBQUERY e propagado para a consulta externa. Com AsNoTracking
            // aqui, `FirstOrDefaultAsync(p => visiveis.Contains(p.Id))`
            // devolvia a entidade DETACHED -- e o SaveChanges da edicao nao
            // gravava nada (a edicao "sumia"). O no-tracking necessario fica
            // nos proprios GETs, que projetam o DTO direto.
            var q = db.Projetos.Where(p => p.Ativo);
            if (e.EhAdmin) return q.Select(p => p.Id);
            if (e.EhProfessor && e.ProfessorId.HasValue)
            {
                // RN18: co-professor (vinculo em ProjetoProfessores) enxerga e
                // edita o curso igual ao dono. Sem isto, o professor convidado
                // nao conseguia abrir a turma que da.
                var professorId = e.ProfessorId.Value;
                return q.Where(p => p.ProfessorId == professorId ||
                                    p.Professores.Any(pp => pp.ProfessorId == professorId))
                        .Select(p => p.Id);
            }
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
            // Mesma razao do ProjetosVisiveis: sem AsNoTracking na subquery.
            var q = db.Classes.Where(c => c.Ativo && projetos.Contains(c.ProjetoId));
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

        /// <summary>
        /// Garante que o aluno pertence a algum curso do professor: matricula
        /// ativa em alguma classe de um curso dele OU vinculo ativo com o
        /// proprio curso (AlunoProjetos -- o ADMIN cadastra o aluno no curso
        /// antes de existir turma; RN86 do dossie aceita as duas formas).
        /// </summary>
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

            if (!ok)
            {
                ok = await db.AlunoProjetos.AsNoTracking()
                    .AnyAsync(ap => ap.AlunoId == alunoId && ap.Ativo && projetos.Contains(ap.ProjetoId), ct);
            }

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

        public async Task<IReadOnlyList<ProjetoDto>> ListarAsync(EscopoUsuario escopo, string? categoria = null, CancellationToken ct = default)
        {
            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            var projetos = _db.Projetos.AsNoTracking()
                .Where(p => visiveis.Contains(p.Id));

            // Filtro do catalogo. Comparado em LOWER() dos dois lados para nao
            // depender da collation do banco (a busca e do usuario, nao do DDL).
            var filtro = Limpar(categoria);
            if (filtro is not null)
            {
                var chave = filtro.ToLowerInvariant();
                projetos = projetos.Where(p => p.Categoria != null && p.Categoria.ToLower() == chave);
            }

            var lista = await Projetar(projetos.OrderBy(p => p.Nome)).ToListAsync(ct);
            await PreencherProfessoresAsync(lista, ct);
            return lista;
        }

        /// <summary>
        /// Anexa o DONO (primeiro, marcado Principal) e os CO-ATUANTES (em ordem
        /// de nome) aos cursos ja projetados. Uma consulta para a pagina inteira,
        /// e nao uma por curso (N+1). Fora do Projetar de proposito: mexer no DTO
        /// rastreado pelo EF perde o valor (ver comentario no Projetar).
        /// </summary>
        private async Task PreencherProfessoresAsync(IReadOnlyList<ProjetoDto> projetos, CancellationToken ct)
        {
            if (projetos.Count == 0) return;

            var ids = projetos.Select(p => p.Id).ToList();
            var donos = projetos.Select(p => p.ProfessorId).Distinct().ToList();

            var pessoas = await _db.Usuarios.AsNoTracking()
                .Where(u => donos.Contains(u.Id))
                .Select(u => new ProfessorResumoDto { Id = u.Id, Nome = u.Nome, Email = u.Email, FotoFileId = u.FotoFileId })
                .ToListAsync(ct);

            // Responsaveis: so quem nao e o dono precisa ser buscado.
            var responsaveisIds = projetos
                .Where(p => p.ResponsavelId.HasValue && p.ResponsavelId != p.ProfessorId)
                .Select(p => p.ResponsavelId!.Value).Distinct().ToList();
            var responsaveis = responsaveisIds.Count == 0
                ? new List<ProfessorResumoDto>()
                : await _db.Usuarios.AsNoTracking()
                    .Where(u => responsaveisIds.Contains(u.Id))
                    .Select(u => new ProfessorResumoDto { Id = u.Id, Nome = u.Nome, Email = u.Email, FotoFileId = u.FotoFileId })
                    .ToListAsync(ct);

            // Co-atuantes (o dono nao tem linha aqui).
            var coautores = await _db.ProjetoProfessores.AsNoTracking()
                .Where(pp => ids.Contains(pp.ProjetoId))
                .Join(_db.Usuarios.AsNoTracking(), pp => pp.ProfessorId, u => u.Id,
                      (pp, u) => new { pp.ProjetoId, u.Id, u.Nome, u.Email, u.FotoFileId })
                .ToListAsync(ct);

            foreach (var projeto in projetos)
            {
                var responsavelId = projeto.ResponsavelId ?? projeto.ProfessorId;

                // 1) DONO primeiro e marcado Principal.
                var dono = pessoas.FirstOrDefault(u => u.Id == projeto.ProfessorId);
                if (dono is not null)
                {
                    dono.Principal = true;
                    dono.Responsavel = projeto.ProfessorId == responsavelId;
                    projeto.Professores.Add(dono);
                }

                // 2) RESPONSAVEL, se nao for o dono (uma vez so).
                if (responsavelId != projeto.ProfessorId)
                {
                    var resp = responsaveis.FirstOrDefault(u => u.Id == responsavelId)
                        ?? coautores.Where(c => c.ProjetoId == projeto.Id && c.Id == responsavelId)
                            .Select(c => new ProfessorResumoDto { Id = c.Id, Nome = c.Nome, Email = c.Email, FotoFileId = c.FotoFileId })
                            .FirstOrDefault();
                    if (resp is not null)
                    {
                        resp.Responsavel = true;
                        projeto.Professores.Add(resp);
                    }
                }

                // 3) Os DEMAIS co-atuantes, sem repetir quem ja entrou.
                var jaIncluidos = projeto.Professores.Select(p => p.Id).ToHashSet();
                projeto.Professores.AddRange(coautores
                    .Where(c => c.ProjetoId == projeto.Id && !jaIncluidos.Contains(c.Id))
                    .OrderBy(c => c.Nome)
                    .Select(c => new ProfessorResumoDto
                    {
                        Id = c.Id, Nome = c.Nome, Email = c.Email, FotoFileId = c.FotoFileId
                    }));
            }
        }

        /// <summary>
        /// Projecao do curso (vitrine + avaliacao). Fica num helper para a
        /// listagem e o retorno da EDICAO nunca divergirem.
        /// </summary>
        private IQueryable<ProjetoDto> Projetar(IQueryable<Projeto> q) =>
            q.Select(p => new ProjetoDto
            {
                Id = p.Id,
                Nome = p.Nome,
                Descricao = p.Descricao,
                Preco = p.Preco,
                ImagemCapaFileId = p.ImagemCapaFileId,
                Cor = p.Cor,
                Ativo = p.Ativo,
                QuantidadeClasses = p.Classes.Count(c => c.Ativo),
                // Avaliacao do curso = notas das aulas ATIVAS do projeto.
                // Feita num SELECT aninhado para o banco agregar tudo numa
                // consulta so (sem N+1 por projeto).
                MediaAvaliacao = _db.AulaProgressos
                    .Where(ap => ap.Ativo && ap.Nota != null &&
                                 _db.Aulas.Any(a => a.Id == ap.AulaId && a.Ativo &&
                                                    _db.Classes.Any(c => c.Id == a.ClasseId && c.ProjetoId == p.Id)))
                    .Average(ap => (double?)ap.Nota) ?? 0,
                QuantidadeAvaliacoes = _db.AulaProgressos
                    .Count(ap => ap.Ativo && ap.Nota != null &&
                                 _db.Aulas.Any(a => a.Id == ap.AulaId && a.Ativo &&
                                                    _db.Classes.Any(c => c.Id == a.ClasseId && c.ProjetoId == p.Id))),
                Resumo = p.Resumo,
                Categoria = p.Categoria,
                CargaHoraria = p.CargaHoraria,
                DataInicio = p.DataInicio,
                DataFim = p.DataFim,
                // Aulas ativas das turmas do curso + soma das cargas INFORMADAS.
                // '"?? 0' porque SUM de conjunto vazio devolve NULL no SQL.
                QuantidadeAulas = _db.Aulas
                    .Count(a => a.Ativo && _db.Classes.Any(c => c.Id == a.ClasseId && c.ProjetoId == p.Id)),
                CargaHorariaAulas = _db.Aulas
                    .Where(a => a.Ativo && a.CargaHoraria != null &&
                                _db.Classes.Any(c => c.Id == a.ClasseId && c.ProjetoId == p.Id))
                    .Sum(a => a.CargaHoraria) ?? 0,
                // O dono e o responsavel NAO saem daqui: o EF rastreia este DTO
                // e alterar fora do materializador (o Add em
                // PreencherProfessoresAsync) perde o valor. Sao anexados la.
                ProfessorId = p.ProfessorId,
                ResponsavelId = p.ResponsavelProfessorId ?? p.ProfessorId
            });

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

            var projeto = new Projeto
            {
                Nome = nome,
                Descricao = dto.Descricao,
                Resumo = Limpar(dto.Resumo),
                Categoria = NormalizarCategoria(dto.Categoria),
                CargaHoraria = ValidarCarga(dto.CargaHoraria, 99999, "curso"),
                DataInicio = ValidarData(dto.DataInicio),
                DataFim = ValidarData(dto.DataFim),
                Preco = dto.Preco,
                ImagemCapaFileId = Limpar(dto.ImagemCapaFileId),
                Cor = NormalizarCor(dto.Cor),
                ProfessorId = professorId
            };
            ValidarPeriodo(projeto.DataInicio, projeto.DataFim);
            _db.Projetos.Add(projeto);
            await _db.SaveChangesAsync(ct);

            // Co-atuantes: so o ADMIN define quem da o curso. O professor cria o
            // curso dele com ele mesmo como dono, sem precisar de linha extra.
            if (escopo.EhAdmin && dto.ProfessorIds.Count > 0)
            {
                var ids = await ResolverProfessoresAsync(dto.ProfessorIds, projeto.Id, ct);
                foreach (var id in ids)
                    _db.ProjetoProfessores.Add(new ProjetoProfessor { ProjetoId = projeto.Id, ProfessorId = id });

                // Responsavel: precisa estar na equipe (dono + co-atuantes).
                projeto.ResponsavelProfessorId = ResolverResponsavel(dto.ResponsavelId, professorId, ids);
                await _db.SaveChangesAsync(ct);
            }
            else if (escopo.EhAdmin && dto.ResponsavelId.HasValue)
            {
                // Sem co-atuantes, so o dono pode ser responsavel.
                projeto.ResponsavelProfessorId = ResolverResponsavel(dto.ResponsavelId, professorId, new List<Guid>());
                await _db.SaveChangesAsync(ct);
            }

            return await ReobterAsync(projeto.Id, ct);
        }

        public async Task<ProjetoDto> AtualizarAsync(Guid id, ProjetoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            var projeto = await _db.Projetos.FirstOrDefaultAsync(p => p.Id == id && visiveis.Contains(p.Id), ct)
                ?? throw new KeyNotFoundException($"Projeto {id} nao encontrado.");

            projeto.Nome = dto.Nome.Trim();
            projeto.Descricao = dto.Descricao;
            projeto.Resumo = Limpar(dto.Resumo);
            projeto.Categoria = NormalizarCategoria(dto.Categoria);
            projeto.CargaHoraria = ValidarCarga(dto.CargaHoraria, 99999, "curso");
            projeto.DataInicio = ValidarData(dto.DataInicio);
            projeto.DataFim = ValidarData(dto.DataFim);
            ValidarPeriodo(projeto.DataInicio, projeto.DataFim);
            // Reenviar o formulario sem mexer na capa nao pode apaga-la: o
            // cliente manda o MESMO fileId e aqui so substitui quando vier um.
            projeto.Preco = dto.Preco;
            projeto.ImagemCapaFileId = Limpar(dto.ImagemCapaFileId);
            projeto.Cor = NormalizarCor(dto.Cor);

            // RN19: SO o ADMIN troca os professores. O professor (dono ou
            // co-autor) edita o curso, mas nao a lista de colegas -- sem isto ele
            // removeria o dono do proprio curso, ou se auto-promoveria em outro.
            if (escopo.EhAdmin)
            {
                var ids = await ResolverProfessoresAsync(dto.ProfessorIds, projeto.Id, ct);
                var atuais = await _db.ProjetoProfessores.Where(pp => pp.ProjetoId == projeto.Id).ToListAsync(ct);
                _db.ProjetoProfessores.RemoveRange(atuais);
                foreach (var professorId in ids)
                    _db.ProjetoProfessores.Add(new ProjetoProfessor { ProjetoId = projeto.Id, ProfessorId = professorId });

                // O responsavel e resolvido DEPOIS da equipe nova: trocar a equipe
                // pode remover quem era responsavel (cai para o dono).
                projeto.ResponsavelProfessorId = ResolverResponsavel(
                    dto.ResponsavelId, projeto.ProfessorId, ids);
            }

            await _db.SaveChangesAsync(ct);

            // Rele do banco depois do commit: os agregados (professores,
            // avaliacao, aulas) sao consultas, e a entidade rastreada devolveria
            // o estado anterior para qualquer AsNoTracking no mesmo contexto.
            return await ReobterAsync(projeto.Id, ct);
        }

        /// <summary>
        /// Le o curso ja com tudo o que a vitrine mostra. E o retorno de criar e
        /// editar -- assim o cliente recebe exatamente o mesmo formato da listagem.
        /// </summary>
        private async Task<ProjetoDto> ReobterAsync(Guid id, CancellationToken ct)
        {
            var dto = await Projetar(_db.Projetos.AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException($"Projeto {id} nao encontrado.");
            await PreencherProfessoresAsync(new[] { dto }, ct);
            return dto;
        }

        /// <summary>Categorias distintas dos cursos visiveis, em ordem alfabetica.</summary>
        public async Task<IReadOnlyList<string>> CategoriasAsync(EscopoUsuario escopo, CancellationToken ct = default)
        {
            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            return await _db.Projetos.AsNoTracking()
                .Where(p => visiveis.Contains(p.Id) && p.Categoria != null && p.Categoria != "")
                .Select(p => p.Categoria!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync(ct);
        }

        /// <summary>
        /// Valida os professores co-atuantes: existem, estao ativos, sao
        /// PROFESSOR e NAO sao o dono do curso (o dono entra automaticamente).
        /// Devolve os ids distintos e limpos.
        /// </summary>
        private async Task<List<Guid>> ResolverProfessoresAsync(List<Guid> pedidos, Guid projetoId, CancellationToken ct)
        {
            var donoId = await _db.Projetos.AsNoTracking().Where(p => p.Id == projetoId).Select(p => p.ProfessorId).FirstAsync(ct);

            var ids = pedidos.Distinct().Where(id => id != donoId).ToList();
            if (ids.Count == 0) return ids;

            var existentes = await _db.Usuarios.AsNoTracking()
                .Where(u => ids.Contains(u.Id) && u.Ativo && u.Perfil == "PROFESSOR")
                .Select(u => u.Id)
                .ToListAsync(ct);

            var invalidos = ids.Except(existentes).ToList();
            if (invalidos.Count > 0)
                throw new ArgumentException("Professor(es) informado(s) nao existe(m) ou nao e(sao) PROFESSOR.");  // -> 400
            return ids;
        }

        /// <summary>
        /// Categorias do filtro mais os tipos de curso conhecidos. Nao repete
        /// (comparacao sem caixa): "Informatica" fixa e "INFORMATICA" gravada
        /// sao a mesma opcao.
        /// </summary>
        public async Task<IReadOnlyList<string>> CategoriasConhecidasAsync(EscopoUsuario escopo, CancellationToken ct = default)
        {
            var usadas = await CategoriasAsync(escopo, ct);
            var vistas = new HashSet<string>(CategoriasConhecidas.Todas, StringComparer.OrdinalIgnoreCase);
            var lista = new List<string>(CategoriasConhecidas.Todas);

            foreach (var categoria in usadas)
                if (vistas.Add(categoria)) lista.Add(categoria);

            // Conhecidas primeiro (a ordem do elenco), depois as inventadas;
            // o formulario mostra na mesma ordem em que o dominio pensa.
            return lista;
        }

        /// <summary>
        /// Valida o responsavel: precisa estar na equipe do curso (dono ou
        /// co-atuante). Nulo = o dono responde. Devolve o id efetivo (o dono quando
        /// o responsavel e ele, para nao gravar redundancia).
        /// </summary>
        private static Guid? ResolverResponsavel(Guid? pedido, Guid donoId, List<Guid> coatuantes)
        {
            if (!pedido.HasValue || pedido.Value == donoId) return null;
            if (coatuantes.Contains(pedido.Value)) return pedido.Value;
            // A autoridade e a EQUIPE que acaba de ser definida -- nao "alguma
            // linha de ProjetoProfessores", que aceitaria professor de outro curso.
            throw new ArgumentException("O professor responsavel precisa pertencer a equipe do curso.");
        }

        private static decimal? ValidarCarga(decimal? carga, decimal maximo, string alvo)
        {
            if (carga is null) return null;
            if (carga < 0 || carga > maximo)
                throw new ArgumentException($"Carga horaria do {alvo} deve estar entre 0 e {maximo} horas.");
            // Arredonda em 1 decimal (hora com 6 minutos de precisao) para nao
            // gravar 1.666666... e exibir "1.7h" como se fosse o informado.
            return Math.Round(carga.Value, 1, MidpointRounding.AwayFromZero);
        }

        /// <summary>Data sem hora: guardar o horario faria a vitrine comparar instantes.</summary>
        private static DateTime? ValidarData(DateTime? data) => data?.Date;

        /// <summary>
        /// Janela da oferta: fim antes do inicio e erro (400). Fim nulo = curso
        /// continuo; inicio nulo = a vitrine nao mostra o periodo.
        /// </summary>
        private static void ValidarPeriodo(DateTime? inicio, DateTime? fim)
        {
            if (inicio.HasValue && fim.HasValue && fim.Value < inicio.Value)
                throw new ArgumentException("A data de fim do curso nao pode ser anterior a data de inicio.");
        }

        /// <summary>
        /// Categoria e rotulo: Title Case ("informatica" e "INFORMATICA" viram o
        /// mesmo artigo no filtro) e vazio vira nulo.
        /// </summary>
        private static string? NormalizarCategoria(string? categoria)
        {
            var valor = Limpar(categoria);
            if (valor is null) return null;
            if (valor.Length > 60)
                throw new ArgumentException("Categoria deve ter no maximo 60 caracteres.");
            return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(valor.ToLowerInvariant());
        }

        private static string? Limpar(string? valor) =>
            string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

        /// <summary>
        /// Aceita so #RRGGBB (ou #RRGGBBAA). Gravar string arbitraria permitiria
        /// a cor virar CSS injetado no style do card.
        /// </summary>
        private static string? NormalizarCor(string? cor)
        {
            var valor = Limpar(cor);
            if (valor is null) return null;
            if (!System.Text.RegularExpressions.Regex.IsMatch(valor, "^#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?$"))
                throw new ArgumentException("Cor deve estar no formato #RRGGBB.");
            return valor.ToUpperInvariant();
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
                    Id = c.Id, ProjetoId = c.ProjetoId, ProjetoNome = c.Projeto!.Nome,
                    Nome = c.Nome, Ano = c.Ano, Semestre = c.Semestre, Turno = c.Turno,
                    QuantidadeMaximaAlunos = c.QuantidadeMaximaAlunos,
                    Ativo = c.Ativo,
                    QuantidadeAlunos = c.Matriculas.Count(m => m.Ativo)
                })
                .ToListAsync(ct);
        }

        public async Task<IReadOnlyList<ClasseDto>> ListarTodasAsync(EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var projetos = Escopo.ProjetosVisiveis(_db, escopo);
            return await _db.Classes.AsNoTracking()
                .Where(c => c.Ativo && projetos.Contains(c.ProjetoId))
                .OrderBy(c => c.Projeto!.Nome).ThenBy(c => c.Nome)
                .Select(c => new ClasseDto
                {
                    Id = c.Id, ProjetoId = c.ProjetoId, ProjetoNome = c.Projeto!.Nome,
                    Nome = c.Nome, Ano = c.Ano, Semestre = c.Semestre, Turno = c.Turno,
                    QuantidadeMaximaAlunos = c.QuantidadeMaximaAlunos,
                    Ativo = c.Ativo,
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
                throw new InvalidOperationException("Ja existe uma turma com este nome neste curso.");  // -> 409

            // RN101: o turnover e rotulo opcional; a unicidade e do NOME dentro do
            // curso -- o mesmo curso pode ter N turmas (Manha, Noite, 1o/2o semestre).
            // RN108: QuantidadeMaximaAlunos nulo = ILIMITADA.
            var classe = new Classe
            {
                ProjetoId = dto.ProjetoId, Nome = nome, Ano = Limpar(dto.Ano),
                Semestre = Limpar(dto.Semestre), Turno = Limpar(dto.Turno),
                QuantidadeMaximaAlunos = ValidarLimite(dto.QuantidadeMaximaAlunos, 0)
            };
            _db.Classes.Add(classe);
            await _db.SaveChangesAsync(ct);

            var projetoNome = await _db.Projetos.AsNoTracking()
                .Where(p => p.Id == classe.ProjetoId).Select(p => p.Nome).FirstOrDefaultAsync(ct);
            return new ClasseDto
            {
                Id = classe.Id, ProjetoId = classe.ProjetoId, ProjetoNome = projetoNome,
                Nome = classe.Nome, Ano = classe.Ano, Semestre = classe.Semestre,
                Turno = classe.Turno, QuantidadeMaximaAlunos = classe.QuantidadeMaximaAlunos,
                Ativo = true
            };
        }

        public async Task<ClasseDto> AtualizarAsync(Guid classeId, ClasseRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirClasseAsync(_db, classeId, escopo, ct);

            var classe = await _db.Classes.FirstOrDefaultAsync(c => c.Id == classeId && c.Ativo, ct)
                ?? throw new KeyNotFoundException($"Turma {classeId} nao encontrada.");

            var nome = dto.Nome.Trim();
            if (await _db.Classes.AnyAsync(c => c.Id != classeId && c.ProjetoId == classe.ProjetoId && c.Nome == nome && c.Ativo, ct))
                throw new InvalidOperationException("Ja existe uma turma com este nome neste curso.");  // -> 409

            // O CURSO da turma nao muda na edicao (mover mudaria meses de historico).
            var qtd = await _db.Matriculas.CountAsync(m => m.ClasseId == classeId && m.Ativo, ct);
            classe.Nome = nome;
            classe.Ano = Limpar(dto.Ano);
            classe.Semestre = Limpar(dto.Semestre);
            classe.Turno = Limpar(dto.Turno);
            // RN108: novo limite (nulo = ilimitado); nao pode ficar abaixo de quem
            // ja esta matriculado (senao a turma nasceria "lotada").
            classe.QuantidadeMaximaAlunos = ValidarLimite(dto.QuantidadeMaximaAlunos, qtd);
            await _db.SaveChangesAsync(ct);

            var projetoNome = await _db.Projetos.AsNoTracking()
                .Where(p => p.Id == classe.ProjetoId).Select(p => p.Nome).FirstOrDefaultAsync(ct);
            return new ClasseDto
            {
                Id = classe.Id, ProjetoId = classe.ProjetoId, ProjetoNome = projetoNome,
                Nome = classe.Nome, Ano = classe.Ano, Semestre = classe.Semestre,
                Turno = classe.Turno, QuantidadeMaximaAlunos = classe.QuantidadeMaximaAlunos,
                Ativo = true, QuantidadeAlunos = qtd
            };
        }

        public async Task DesativarAsync(Guid classeId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirClasseAsync(_db, classeId, escopo, ct);

            var classe = await _db.Classes.FirstOrDefaultAsync(c => c.Id == classeId && c.Ativo, ct)
                ?? throw new KeyNotFoundException($"Turma {classeId} nao encontrada.");

            // Turma com aluno ativo nao some: a matricula e o historico do aluno.
            if (await _db.Matriculas.AnyAsync(m => m.ClasseId == classeId && m.Ativo, ct))
                throw new InvalidOperationException("A turma tem alunos ativos. Remova os alunos antes de desativar.");

            classe.Ativo = false;                         // RN10: exclusao logica
            await _db.SaveChangesAsync(ct);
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

            // RN100: o aluno NAO SE REPETE NO MESMO CURSO. Um curso pode ter N
            // turmas (Manha, Noite, 1o/2o semestre), mas o aluno so pode estar
            // ativo em UMA delas. Desmatricular antes de mover de turma.
            var projetoDaTurma = await _db.Classes.AsNoTracking()
                .Where(c => c.Id == classeId).Select(c => c.ProjetoId).FirstAsync(ct);
            var outraTurmaDoMesmoCurso = await _db.Matriculas.AsNoTracking()
                .Where(m => m.AlunoId == alunoId && m.Ativo && m.ClasseId != classeId)
                .Join(_db.Classes.AsNoTracking(), m => m.ClasseId, c => c.Id, (m, c) => c)
                .Where(c => c.Ativo && c.ProjetoId == projetoDaTurma)
                .Select(c => c.Nome)
                .FirstOrDefaultAsync(ct);
            if (outraTurmaDoMesmoCurso is not null)
                throw new InvalidOperationException(
                    $"O aluno ja esta na turma '{outraTurmaDoMesmoCurso}' deste curso. " +
                    "Desmatricule-o dessa turma antes de matricula-lo em outra do mesmo curso.");  // -> 409

            // RN109: LIMITE DE ALUNOS da turma. Limite nulo = ilimitada. Quando
            // ha limite, o numero de matriculas ATIVAS nao pode alcancar o maximo
            // (a matricula que passaria do limite e recusada com 409).
            var limite = await _db.Classes.AsNoTracking()
                .Where(c => c.Id == classeId).Select(c => c.QuantidadeMaximaAlunos).FirstAsync(ct);
            if (limite.HasValue)
            {
                var ativos = await _db.Matriculas.CountAsync(m => m.ClasseId == classeId && m.Ativo, ct);
                if (ativos >= limite.Value)
                    throw new InvalidOperationException(
                        $"A turma esta lotada ({ativos} de {limite.Value} alunos). " +
                        "Aumente o limite da turma ou desmatricule alguem para matricular.");  // -> 409
            }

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

        public async Task<IReadOnlyList<AlunoElegivelDto>> AlunosElegiveisAsync(Guid classeId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await Escopo.GarantirClasseAsync(_db, classeId, escopo, ct);

            var turma = await _db.Classes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == classeId && c.Ativo, ct)
                ?? throw new KeyNotFoundException($"Turma {classeId} nao encontrada.");

            // Alunos vinculados ao CURSO (AlunoProjetos) + quem ja tem matricula em
            // alguma turma do curso (mesmo que o vinculo de curso nao exista).
            var vinculados = await _db.AlunoProjetos.AsNoTracking()
                .Where(ap => ap.ProjetoId == turma.ProjetoId && ap.Ativo)
                .Select(ap => ap.AlunoId).ToListAsync(ct);
            var turmasDoCurso = await _db.Classes.AsNoTracking()
                .Where(c => c.ProjetoId == turma.ProjetoId && c.Ativo)
                .Select(c => new { c.Id, c.Nome }).ToListAsync(ct);
            var idsTurmasDoCurso = turmasDoCurso.Select(c => c.Id).ToList();
            var matriculadosEmAlguma = await _db.Matriculas.AsNoTracking()
                .Where(m => m.Ativo && idsTurmasDoCurso.Contains(m.ClasseId))
                .Select(m => new { m.AlunoId, m.ClasseId }).ToListAsync(ct);

            var ids = vinculados.Concat(matriculadosEmAlguma.Select(x => x.AlunoId)).Distinct().ToList();
            var usuarios = await _db.Usuarios.AsNoTracking()
                .Where(u => ids.Contains(u.Id) && u.Ativo && u.Perfil == "ALUNO")
                .Select(u => new { u.Id, u.Nome, u.Email, u.Telefone, u.FotoFileId })
                .OrderBy(u => u.Nome)
                .ToListAsync(ct);

            var nomeTurma = turmasDoCurso.ToDictionary(c => c.Id, c => c.Nome);
            return usuarios.Select(u =>
            {
                var minhaTurma = matriculadosEmAlguma.FirstOrDefault(m => m.AlunoId == u.Id);
                var nesta = minhaTurma?.ClasseId == classeId;
                string? outra = null;
                if (minhaTurma is not null && !nesta)
                    outra = nomeTurma.GetValueOrDefault(minhaTurma.ClasseId);
                return new AlunoElegivelDto
                {
                    Id = u.Id, Nome = u.Nome, Email = u.Email, Telefone = u.Telefone,
                    FotoFileId = u.FotoFileId, OutraTurma = outra, NestaTurma = nesta
                };
            }).ToList();
        }

        private static string? Limpar(string? valor) =>
            string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

        /// <summary>
        /// RN108: valida o limite de alunos. NULO = ilimitado; preenchido precisa
        /// ser >= 1 e >= o que ja esta matriculado (<paramref name="matriculados"/>).
        /// </summary>
        private static int? ValidarLimite(int? limite, int matriculados)
        {
            if (limite is null) return null;
            if (limite.Value < 1)
                throw new ArgumentException("A quantidade de alunos da turma precisa ser de pelo menos 1 (ou vazia para ilimitado).");
            if (limite.Value < matriculados)
                throw new ArgumentException(
                    $"A turma ja tem {matriculados} aluno(s). O limite nao pode ser menor que isso.");
            return limite.Value;
        }
    }
}

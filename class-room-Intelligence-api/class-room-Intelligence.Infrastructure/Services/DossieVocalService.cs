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
    /// DOSSIE VOCAL (CRI-012).
    ///
    /// Regras que este servico garante (a autoridade e aqui, nao na tela):
    ///   RN80 -- o dossie e documento PEDAGOGICO INTERNO: o ALUNO nunca o ve.
    ///           Todo metodo chama GarantirGestor: ALUNO recebe 403 em qualquer
    ///           leitura ou escrita. (O aluno nao tem rota de dossie nenhuma no
    ///           frontend e o servidor nega mesmo se ele chamar a URL na mao.)
    ///   RN81 -- o dossie so e LIBERADO para aluno vinculado a um curso de CANTO:
    ///           o curso tem Categoria "Canto" (comparacao sem caixa) e o aluno
    ///           precisa estar vinculado ao curso (AlunoProjeto) OU matriculado
    ///           em alguma turma dele. Curso de outra modalidade -> 400.
    ///   RN82 -- quem pode operar: ADMIN em qualquer curso; PROFESSOR dono,
    ///           co-atuante ou responsavel pelo curso a que o dossie pertence.
    ///           Professor de outro curso -> 403.
    ///   RN83 -- conteudo DINAMICO: secoes, parametros e conjuntos (colunas) sao
    ///           editaveis. Remover e LOGICO (Ativo=false). O valor de um
    ///           parametro novo nao perde historico: o item e semeado por NOME.
    ///   RN84 -- exclusao LOGICA da dossie (Ativo=false); historico preservado.
    ///   RN85 -- toda escrita e auditada (RN09) pelo AuditoriaMiddleware.
    /// </summary>
    public sealed class DossieVocalService : IDossieVocalService
    {
        /// <summary>Categoria de curso que libera o dossie vocal (RN81).</summary>
        public const string CategoriaCanto = "Canto";

        private readonly ClassRoomDbContext _db;
        public DossieVocalService(ClassRoomDbContext db) => _db = db;

        // =====================================================================
        // CATALOGO
        // =====================================================================
        public async Task<DossieCatalogoDto> CatalogoAsync(EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            return await MontarCatalogoAsync(ct);
        }

        private async Task<DossieCatalogoDto> MontarCatalogoAsync(CancellationToken ct)
        {
            var conjuntos = await _db.DossieVocalConjuntos.AsNoTracking()
                .Where(c => c.Ativo)
                .OrderBy(c => c.Ordem).ThenBy(c => c.Nome)
                .Select(c => new DossieConjuntoDto { Id = c.Id, Nome = c.Nome, Ordem = c.Ordem })
                .ToListAsync(ct);

            var secoes = await _db.DossieVocalSecoes.AsNoTracking()
                .Where(s => s.Ativo)
                .OrderBy(s => s.Ordem).ThenBy(s => s.Nome)
                .Select(s => new DossieSecaoDto
                {
                    Id = s.Id, Nome = s.Nome, Descricao = s.Descricao, Tipo = s.Tipo, Ordem = s.Ordem
                })
                .ToListAsync(ct);

            var ids = secoes.Select(s => s.Id).ToList();
            var itens = await _db.DossieVocalItens.AsNoTracking()
                .Where(i => i.Ativo && ids.Contains(i.SecaoId))
                .OrderBy(i => i.Ordem).ThenBy(i => i.Nome)
                .ToListAsync(ct);

            var porSecao = itens.GroupBy(i => i.SecaoId).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var secao in secoes)
            {
                if (!porSecao.TryGetValue(secao.Id, out var lista)) continue;
                secao.Itens = lista.Select(i => new DossieItemDto
                {
                    Id = i.Id, SecaoId = i.SecaoId, Nome = i.Nome, Descricao = i.Descricao,
                    Sugestoes = Separar(i.SugestoesCsv), Ordem = i.Ordem
                }).ToList();
            }

            return new DossieCatalogoDto
            {
                Conjuntos = conjuntos,
                Secoes = secoes,
                ClassificacoesVocais = DossieVocalModelo.ClasificacoesVocaisPadrao.ToList(),
                PerguntasAutoavaliacao = DossieVocalModelo.PerguntasAutoavaliacao.ToList(),
                EscalaPedagogica = DossieVocalModelo.EscalaPedagogica
            };
        }

        // ---- secoes ----

        public async Task<DossieSecaoDto> CriarSecaoAsync(DossieSecaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            var nome = dto.Nome.Trim();
            if (await _db.DossieVocalSecoes.AnyAsync(s => s.Nome == nome && s.Ativo, ct))
                throw new InvalidOperationException("Ja existe uma secao com este nome na dossie.");

            var ordem = dto.Ordem ?? (await _db.DossieVocalSecoes.MaxAsync(s => (int?)s.Ordem, ct) ?? 0) + 1;
            var secao = new DossieVocalSecao
            {
                Nome = nome,
                Descricao = Limpar(dto.Descricao),
                Tipo = NormalizarTipo(dto.Tipo),
                Ordem = ordem
            };
            _db.DossieVocalSecoes.Add(secao);
            await _db.SaveChangesAsync(ct);
            return Mapear(secao);
        }

        public async Task<DossieSecaoDto> AtualizarSecaoAsync(Guid id, DossieSecaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var secao = await _db.DossieVocalSecoes.FirstOrDefaultAsync(s => s.Id == id && s.Ativo, ct)
                ?? throw new KeyNotFoundException($"Secao {id} nao encontrada.");

            var nome = dto.Nome.Trim();
            if (await _db.DossieVocalSecoes.AnyAsync(s => s.Id != id && s.Nome == nome && s.Ativo, ct))
                throw new InvalidOperationException("Ja existe uma secao com este nome na dossie.");

            secao.Nome = nome;
            secao.Descricao = Limpar(dto.Descricao);
            secao.Tipo = NormalizarTipo(dto.Tipo);
            if (dto.Ordem.HasValue) secao.Ordem = dto.Ordem.Value;
            await _db.SaveChangesAsync(ct);
            return Mapear(secao);
        }

        public async Task RemoverSecaoAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var secao = await _db.DossieVocalSecoes.FirstOrDefaultAsync(s => s.Id == id && s.Ativo, ct)
                ?? throw new KeyNotFoundException($"Secao {id} nao encontrada.");
            secao.Ativo = false;                        // RN83/RN10: exclusao logica
            await _db.SaveChangesAsync(ct);
        }

        // ---- itens (parametros) ----

        public async Task<DossieItemDto> CriarItemAsync(DossieItemRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var secao = await _db.DossieVocalSecoes.FirstOrDefaultAsync(s => s.Id == dto.SecaoId && s.Ativo, ct)
                ?? throw new KeyNotFoundException($"Secao {dto.SecaoId} nao encontrada.");

            var nome = dto.Nome.Trim();
            var itens = await _db.DossieVocalItens.Where(i => i.SecaoId == secao.Id && i.Ativo).ToListAsync(ct);
            if (itens.Any(i => i.Nome.Equals(nome, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Ja existe um parametro com este nome nesta secao.");

            var ordem = dto.Ordem ?? (itens.Count == 0 ? 1 : itens.Max(i => i.Ordem) + 1);
            var item = new DossieVocalItem
            {
                SecaoId = secao.Id,
                Nome = nome,
                Descricao = Limpar(dto.Descricao),
                SugestoesCsv = Limpar(dto.Sugestoes),
                Ordem = ordem
            };
            _db.DossieVocalItens.Add(item);
            await _db.SaveChangesAsync(ct);
            return Mapear(item);
        }

        public async Task<DossieItemDto> AtualizarItemAsync(Guid id, DossieItemRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var item = await _db.DossieVocalItens.FirstOrDefaultAsync(i => i.Id == id && i.Ativo, ct)
                ?? throw new KeyNotFoundException($"Parametro {id} nao encontrado.");

            var nome = dto.Nome.Trim();
            if (await _db.DossieVocalItens.AnyAsync(i => i.Id != id && i.SecaoId == item.SecaoId && i.Ativo && i.Nome == nome, ct))
                throw new InvalidOperationException("Ja existe um parametro com este nome nesta secao.");

            item.Nome = nome;
            item.Descricao = Limpar(dto.Descricao);
            item.SugestoesCsv = Limpar(dto.Sugestoes);
            if (dto.Ordem.HasValue) item.Ordem = dto.Ordem.Value;
            await _db.SaveChangesAsync(ct);
            return Mapear(item);
        }

        public async Task RemoverItemAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var item = await _db.DossieVocalItens.FirstOrDefaultAsync(i => i.Id == id && i.Ativo, ct)
                ?? throw new KeyNotFoundException($"Parametro {id} nao encontrado.");
            item.Ativo = false;                         // RN83/RN10
            await _db.SaveChangesAsync(ct);
        }

        // ---- conjuntos (colunas da grade) ----

        public async Task<DossieConjuntoDto> CriarConjuntoAsync(DossieConjuntoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            var nome = dto.Nome.Trim();
            if (await _db.DossieVocalConjuntos.AnyAsync(c => c.Nome == nome && c.Ativo, ct))
                throw new InvalidOperationException("Ja existe um conjunto com este nome na dossie.");

            var ordem = dto.Ordem ?? (await _db.DossieVocalConjuntos.MaxAsync(c => (int?)c.Ordem, ct) ?? 0) + 1;
            var conjunto = new DossieVocalConjunto { Nome = nome, Ordem = ordem };
            _db.DossieVocalConjuntos.Add(conjunto);
            await _db.SaveChangesAsync(ct);
            return Mapear(conjunto);
        }

        public async Task<DossieConjuntoDto> AtualizarConjuntoAsync(Guid id, DossieConjuntoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var conjunto = await _db.DossieVocalConjuntos.FirstOrDefaultAsync(c => c.Id == id && c.Ativo, ct)
                ?? throw new KeyNotFoundException($"Conjunto {id} nao encontrado.");

            var nome = dto.Nome.Trim();
            if (await _db.DossieVocalConjuntos.AnyAsync(c => c.Id != id && c.Nome == nome && c.Ativo, ct))
                throw new InvalidOperationException("Ja existe um conjunto com este nome na dossie.");

            conjunto.Nome = nome;
            if (dto.Ordem.HasValue) conjunto.Ordem = dto.Ordem.Value;
            await _db.SaveChangesAsync(ct);
            return Mapear(conjunto);
        }

        public async Task RemoverConjuntoAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var conjunto = await _db.DossieVocalConjuntos.FirstOrDefaultAsync(c => c.Id == id && c.Ativo, ct)
                ?? throw new KeyNotFoundException($"Conjunto {id} nao encontrado.");

            // Um conjunto com valores registrados nao pode sumir sem o gestor
            // querer: e o "Inicial" e as reavaliacoes da grade. Garante ao menos
            // um conjunto ativo (a grade precisa de coluna).
            var ativos = await _db.DossieVocalConjuntos.CountAsync(c => c.Ativo && c.Id != id, ct);
            if (ativos == 0)
                throw new InvalidOperationException("A dossie precisa de ao menos um conjunto de parametros.");
            var temValores = await _db.DossieVocalRespostas.AnyAsync(r => r.ConjuntoId == id && r.Valor != null && r.Valor != "", ct);
            if (temValores)
                throw new InvalidOperationException("Este conjunto ja tem valores na grade e nao pode ser removido.");

            conjunto.Ativo = false;                     // RN83/RN10
            await _db.SaveChangesAsync(ct);
        }

        // =====================================================================
        // DOSSIES DO ALUNO
        // =====================================================================
        public async Task<IReadOnlyList<DossieResumoDto>> ListarAsync(Guid? projetoId, Guid? alunoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            var projetos = Escopo.ProjetosVisiveis(_db, escopo);
            var q = _db.DossieVocais.AsNoTracking()
                .Where(d => d.Ativo && projetos.Contains(d.ProjetoId));
            if (projetoId.HasValue) q = q.Where(d => d.ProjetoId == projetoId.Value);
            if (alunoId.HasValue) q = q.Where(d => d.AlunoId == alunoId.Value);

            var dossies = await q.OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
            var idsAlunos = dossies.Select(d => d.AlunoId).Distinct().ToList();
            var nomesAlunos = await _db.Usuarios.AsNoTracking()
                .Where(u => idsAlunos.Contains(u.Id))
                .Select(u => new { u.Id, u.Nome })
                .ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
            var idsProjetos = dossies.Select(d => d.ProjetoId).Distinct().ToList();
            var nomesProjetos = await _db.Projetos.AsNoTracking()
                .Where(p => idsProjetos.Contains(p.Id))
                .Select(p => new { p.Id, p.Nome })
                .ToDictionaryAsync(p => p.Id, p => p.Nome, ct);
            var idsDossies = dossies.Select(d => d.Id).ToList();
            var qtdSessoes = await _db.DossieVocalSessoes.AsNoTracking()
                .Where(s => idsDossies.Contains(s.DossieId))
                .GroupBy(s => s.DossieId)
                .Select(g => new { g.Key, Total = g.Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Total, ct);

            return dossies.Select(d => new DossieResumoDto
            {
                Id = d.Id,
                AlunoId = d.AlunoId,
                AlunoNome = nomesAlunos.GetValueOrDefault(d.AlunoId) ?? string.Empty,
                ProjetoId = d.ProjetoId,
                ProjetoNome = nomesProjetos.GetValueOrDefault(d.ProjetoId) ?? string.Empty,
                DataAvaliacao = d.DataAvaliacao,
                ClassificacaoVocal = d.ClassificacaoVocal,
                AtualizadoEm = d.UpdatedAt ?? d.CreatedAt,
                QuantidadeSessoes = qtdSessoes.GetValueOrDefault(d.Id)
            }).ToList();
        }

        public async Task<DossieAlunoDisponibilidadeDto> DisponibilidadeDoAlunoAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            await Escopo.GarantirAlunoDoProfessorAsync(_db, alunoId, escopo, ct);

            var aluno = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == alunoId, ct)
                ?? throw new KeyNotFoundException($"Aluno {alunoId} nao encontrado.");

            var cursosCanto = await CursosDeCantoDoAlunoAsync(alunoId, escopo, ct);
            var dossies = await _db.DossieVocais.AsNoTracking()
                .Where(d => d.AlunoId == alunoId && d.Ativo)
                .Select(d => new { d.Id, d.ProjetoId })
                .ToListAsync(ct);

            return new DossieAlunoDisponibilidadeDto
            {
                AlunoId = aluno.Id,
                AlunoNome = aluno.Nome,
                DossieLiberado = cursosCanto.Count > 0,
                CursosCanto = cursosCanto.Select(c => new DossieCursoCantoDto
                {
                    ProjetoId = c.Id,
                    ProjetoNome = c.Nome,
                    Categoria = c.Categoria,
                    DossieId = dossies.FirstOrDefault(d => d.ProjetoId == c.Id)?.Id
                }).ToList()
            };
        }

        public async Task<DossieVocalDto> ObterAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            var dossie = await _db.DossieVocais.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id && d.Ativo, ct)
                ?? throw new KeyNotFoundException($"Dossie {id} nao encontrada.");

            await GarantirAcessoAoCursoAsync(dossie.ProjetoId, escopo, ct);

            var aluno = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == dossie.AlunoId, ct);
            var projeto = await _db.Projetos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == dossie.ProjetoId, ct);
            var respostas = await _db.DossieVocalRespostas.AsNoTracking()
                .Where(r => r.AlunoId == dossie.AlunoId && r.Valor != null && r.Valor != "")
                .Select(r => new DossieRespostaDto
                {
                    SecaoId = r.SecaoId, ItemId = r.ItemId, ItemNome = r.ItemNome,
                    ConjuntoId = r.ConjuntoId, Valor = r.Valor
                })
                .ToListAsync(ct);
            var sessoes = await _db.DossieVocalSessoes.AsNoTracking()
                .Where(s => s.DossieId == dossie.Id)
                .OrderBy(s => s.Ordem).ThenBy(s => s.Data)
                .Select(s => new DossieSessaoDto
                {
                    Id = s.Id, Data = s.Data, ObjetivoAula = s.ObjetivoAula,
                    ExerciciosAplicados = s.ExerciciosAplicados, RespostaVocal = s.RespostaVocal,
                    Orientacoes = s.Orientacoes, Ordem = s.Ordem
                })
                .ToListAsync(ct);

            return new DossieVocalDto
            {
                Id = dossie.Id,
                AlunoId = dossie.AlunoId,
                AlunoNome = aluno?.Nome ?? string.Empty,
                AlunoEmail = aluno?.Email ?? string.Empty,
                ProjetoId = dossie.ProjetoId,
                ProjetoNome = projeto?.Nome ?? string.Empty,
                ProjetoCategoria = projeto?.Categoria,
                PodeEditar = true,
                Nome = dossie.Nome,
                Idade = dossie.Idade,
                DataAvaliacao = dossie.DataAvaliacao,
                ExperienciaMusical = dossie.ExperienciaMusical,
                EstiloMusical = dossie.EstiloMusical,
                DificuldadeRelatada = dossie.DificuldadeRelatada,
                ObjetivosVocais = dossie.ObjetivosVocais,
                ClassificacaoVocal = dossie.ClassificacaoVocal,
                ClassificacaoVocalOutra = dossie.ClassificacaoVocalOutra,
                TimbrePassagem = dossie.TimbrePassagem,
                Reavaliacao30 = dossie.Reavaliacao30,
                Reavaliacao60 = dossie.Reavaliacao60,
                Reavaliacao90 = dossie.Reavaliacao90,
                AutoSenteFacilidade = dossie.AutoSenteFacilidade,
                AutoReducaoEsforco = dossie.AutoReducaoEsforco,
                AutoCansaco = dossie.AutoCansaco,
                AutoNotasMaisConforto = dossie.AutoNotasMaisConforto,
                AutoSegurancaRepertorio = dossie.AutoSegurancaRepertorio,
                PrincipaisAvancos = dossie.PrincipaisAvancos,
                PontosADesenvolver = dossie.PontosADesenvolver,
                MetasProximoPeriodo = dossie.MetasProximoPeriodo,
                ObservacoesAdicionais = dossie.ObservacoesAdicionais,
                PeriodoAcompanhamento = dossie.PeriodoAcompanhamento,
                Respostas = respostas,
                Sessoes = sessoes,
                CreatedAt = dossie.CreatedAt,
                AtualizadoEm = dossie.UpdatedAt ?? dossie.CreatedAt
            };
        }

        public async Task<DossieVocalDto> CriarAsync(DossieVocalCriarRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            var aluno = await _db.Usuarios.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == dto.AlunoId && u.Ativo, ct)
                ?? throw new KeyNotFoundException($"Aluno {dto.AlunoId} nao encontrado.");
            if (!aluno.Perfil.Equals("ALUNO", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("O dossie vocal e de um ALUNO.");

            var projeto = await _db.Projetos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == dto.ProjetoId && p.Ativo, ct)
                ?? throw new KeyNotFoundException($"Curso {dto.ProjetoId} nao encontrado.");
            await GarantirAcessoAoCursoAsync(projeto.Id, escopo, ct);

            // RN81: so curso de CANTO libera a dossie.
            if (!EhCursoDeCanto(projeto))
                throw new ArgumentException(
                    "O dossie vocal so e liberado para cursos de canto (categoria 'Canto'). " +
                    "Ajuste a categoria do curso para usar o dossie.");

            await GarantirAlunoNoCursoAsync(aluno.Id, projeto.Id, ct);

            // Um dossie ativo por (aluno, curso); o reenvio devolve o existente.
            var existente = await _db.DossieVocais.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Ativo && d.AlunoId == aluno.Id && d.ProjetoId == projeto.Id, ct);
            if (existente is not null)
                return await ObterAsync(existente.Id, escopo, ct);

            var dossie = new DossieVocal
            {
                AlunoId = aluno.Id,
                ProjetoId = projeto.Id,
                Nome = aluno.Nome,
                CriadoPorId = escopo.UsuarioId,
                DataAvaliacao = DateTime.UtcNow.Date
            };
            _db.DossieVocais.Add(dossie);
            await _db.SaveChangesAsync(ct);

            return await ObterAsync(dossie.Id, escopo, ct);
        }

        public async Task<DossieVocalDto> AtualizarAsync(Guid id, DossieVocalRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            var dossie = await _db.DossieVocais.FirstOrDefaultAsync(d => d.Id == id && d.Ativo, ct)
                ?? throw new KeyNotFoundException($"Dossie {id} nao encontrada.");
            await GarantirAcessoAoCursoAsync(dossie.ProjetoId, escopo, ct);

            dossie.Nome = Limpar(dto.Nome) ?? dossie.Nome;
            dossie.Idade = Limpar(dto.Idade);
            dossie.DataAvaliacao = dto.DataAvaliacao?.Date;
            dossie.ExperienciaMusical = Limpar(dto.ExperienciaMusical);
            dossie.EstiloMusical = Limpar(dto.EstiloMusical);
            dossie.DificuldadeRelatada = Limpar(dto.DificuldadeRelatada);
            dossie.ObjetivosVocais = Limpar(dto.ObjetivosVocais);
            dossie.ClassificacaoVocal = Limpar(dto.ClassificacaoVocal);
            dossie.ClassificacaoVocalOutra = Limpar(dto.ClassificacaoVocalOutra);
            dossie.TimbrePassagem = Limpar(dto.TimbrePassagem);
            dossie.Reavaliacao30 = dto.Reavaliacao30?.Date;
            dossie.Reavaliacao60 = dto.Reavaliacao60?.Date;
            dossie.Reavaliacao90 = dto.Reavaliacao90?.Date;
            dossie.AutoSenteFacilidade = Limpar(dto.AutoSenteFacilidade);
            dossie.AutoReducaoEsforco = Limpar(dto.AutoReducaoEsforco);
            dossie.AutoCansaco = Limpar(dto.AutoCansaco);
            dossie.AutoNotasMaisConforto = Limpar(dto.AutoNotasMaisConforto);
            dossie.AutoSegurancaRepertorio = Limpar(dto.AutoSegurancaRepertorio);
            dossie.PrincipaisAvancos = Limpar(dto.PrincipaisAvancos);
            dossie.PontosADesenvolver = Limpar(dto.PontosADesenvolver);
            dossie.MetasProximoPeriodo = Limpar(dto.MetasProximoPeriodo);
            dossie.ObservacoesAdicionais = Limpar(dto.ObservacoesAdicionais);
            dossie.PeriodoAcompanhamento = Limpar(dto.PeriodoAcompanhamento);

            await SalvarRespostasAsync(dossie, dto.Respostas, escopo, ct);
            dossie.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            return await ObterAsync(dossie.Id, escopo, ct);
        }

        /// <summary>
        /// Upsert das celulas da grade. A chave e (aluno, conjunto, item): o
        /// parametro e resolvido pelo ID quando vem, ou pelo NOME (semeia o item
        /// na secao quando o nome e novo -- RN83). Valor vazio APAGA a celula
        /// (remove a linha) para a grade nao guardar "lixo" branco.
        /// </summary>
        private async Task SalvarRespostasAsync(
            DossieVocal dossie, List<DossieRespostaRequestDto> respostas, EscopoUsuario escopo, CancellationToken ct)
        {
            if (respostas.Count == 0) return;

            var conjuntosValidos = await _db.DossieVocalConjuntos.AsNoTracking()
                .Where(c => c.Ativo).Select(c => c.Id).ToListAsync(ct);
            var secoesValidas = await _db.DossieVocalSecoes.AsNoTracking()
                .Where(s => s.Ativo).Select(s => s.Id).ToListAsync(ct);
            var itens = await _db.DossieVocalItens
                .Where(i => i.Ativo)
                .ToListAsync(ct);

            // Carga das celulas ja existentes deste aluno, uma vez, para o upsert em memoria.
            var existentes = await _db.DossieVocalRespostas
                .Where(r => r.AlunoId == dossie.AlunoId)
                .ToListAsync(ct);

            foreach (var pedido in respostas)
            {
                if (!conjuntosValidos.Contains(pedido.ConjuntoId))
                    throw new ArgumentException($"Conjunto {pedido.ConjuntoId} invalido ou inativo.");
                if (!secoesValidas.Contains(pedido.SecaoId))
                    throw new ArgumentException($"Secao {pedido.SecaoId} invalida ou inativa.");

                var item = pedido.ItemId.HasValue
                    ? itens.FirstOrDefault(i => i.Id == pedido.ItemId.Value && i.SecaoId == pedido.SecaoId)
                    : null;
                var nome = (pedido.ItemNome ?? item?.Nome ?? string.Empty).Trim();
                if (item is null && nome.Length == 0)
                    throw new ArgumentException("Informe o parametro (ItemId ou ItemNome) da celula.");

                // Parametro NOMEADO que ainda nao existe na secao: semeia (RN83).
                if (item is null && nome.Length > 0)
                {
                    item = itens.FirstOrDefault(i => i.SecaoId == pedido.SecaoId &&
                                                     i.Nome.Equals(nome, StringComparison.OrdinalIgnoreCase));
                    if (item is null)
                    {
                        item = new DossieVocalItem
                        {
                            SecaoId = pedido.SecaoId,
                            Nome = nome.Length > 200 ? nome[..200] : nome,
                            Ordem = itens.Where(i => i.SecaoId == pedido.SecaoId).Select(i => i.Ordem).DefaultIfEmpty(0).Max() + 1
                        };
                        _db.DossieVocalItens.Add(item);
                        itens.Add(item);
                        await _db.SaveChangesAsync(ct);
                    }
                }
                if (item is null) continue;

                var celula = existentes.FirstOrDefault(r =>
                    r.AlunoId == dossie.AlunoId && r.ConjuntoId == pedido.ConjuntoId && r.ItemId == item.Id);
                if (celula is null)
                {
                    celula = new DossieVocalResposta
                    {
                        AlunoId = dossie.AlunoId, SecaoId = pedido.SecaoId,
                        ItemId = item.Id, ItemNome = item.Nome, ConjuntoId = pedido.ConjuntoId
                    };
                    _db.DossieVocalRespostas.Add(celula);
                    existentes.Add(celula);
                }

                var valor = Limpar(pedido.Valor);
                celula.SecaoId = pedido.SecaoId;
                celula.ItemNome = item.Nome;
                celula.Valor = valor;
                celula.AtualizadoEm = DateTime.UtcNow;
                celula.AtualizadoPorId = escopo.UsuarioId;
            }
        }

        public async Task RemoverAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var dossie = await _db.DossieVocais.FirstOrDefaultAsync(d => d.Id == id && d.Ativo, ct)
                ?? throw new KeyNotFoundException($"Dossie {id} nao encontrada.");
            await GarantirAcessoAoCursoAsync(dossie.ProjetoId, escopo, ct);

            dossie.Ativo = false;                        // RN84/RN10
            dossie.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        // =====================================================================
        // SESSOES (secao 6)
        // =====================================================================
        public async Task<DossieSessaoDto> AdicionarSessaoAsync(Guid dossieId, DossieSessaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var dossie = await _db.DossieVocais.FirstOrDefaultAsync(d => d.Id == dossieId && d.Ativo, ct)
                ?? throw new KeyNotFoundException($"Dossie {dossieId} nao encontrada.");
            await GarantirAcessoAoCursoAsync(dossie.ProjetoId, escopo, ct);

            var ordem = (await _db.DossieVocalSessoes
                .Where(s => s.DossieId == dossieId)
                .MaxAsync(s => (int?)s.Ordem, ct) ?? 0) + 1;
            var sessao = new DossieVocalSessao
            {
                DossieId = dossieId,
                Data = dto.Data?.Date ?? DateTime.UtcNow.Date,
                ObjetivoAula = Limpar(dto.ObjetivoAula),
                ExerciciosAplicados = Limpar(dto.ExerciciosAplicados),
                RespostaVocal = Limpar(dto.RespostaVocal),
                Orientacoes = Limpar(dto.Orientacoes),
                Ordem = ordem
            };
            _db.DossieVocalSessoes.Add(sessao);
            dossie.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return Mapear(sessao);
        }

        public async Task<DossieSessaoDto> AtualizarSessaoAsync(Guid dossieId, Guid sessaoId, DossieSessaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var dossie = await _db.DossieVocais.FirstOrDefaultAsync(d => d.Id == dossieId && d.Ativo, ct)
                ?? throw new KeyNotFoundException($"Dossie {dossieId} nao encontrada.");
            await GarantirAcessoAoCursoAsync(dossie.ProjetoId, escopo, ct);

            var sessao = await _db.DossieVocalSessoes
                .FirstOrDefaultAsync(s => s.Id == sessaoId && s.DossieId == dossieId, ct)
                ?? throw new KeyNotFoundException($"Sessao {sessaoId} nao encontrada.");

            sessao.Data = dto.Data?.Date ?? sessao.Data;
            sessao.ObjetivoAula = Limpar(dto.ObjetivoAula);
            sessao.ExerciciosAplicados = Limpar(dto.ExerciciosAplicados);
            sessao.RespostaVocal = Limpar(dto.RespostaVocal);
            sessao.Orientacoes = Limpar(dto.Orientacoes);
            dossie.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return Mapear(sessao);
        }

        public async Task RemoverSessaoAsync(Guid dossieId, Guid sessaoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var dossie = await _db.DossieVocais.FirstOrDefaultAsync(d => d.Id == dossieId && d.Ativo, ct)
                ?? throw new KeyNotFoundException($"Dossie {dossieId} nao encontrada.");
            await GarantirAcessoAoCursoAsync(dossie.ProjetoId, escopo, ct);

            var sessao = await _db.DossieVocalSessoes
                .FirstOrDefaultAsync(s => s.Id == sessaoId && s.DossieId == dossieId, ct)
                ?? throw new KeyNotFoundException($"Sessao {sessaoId} nao encontrada.");

            _db.DossieVocalSessoes.Remove(sessao);       // linha de registro livre: nao ha historico dependente
            dossie.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        // =====================================================================
        // ESCOPO / REGRAS COMPARTILHADAS
        // =====================================================================

        /// <summary>RN82: ADMIN tudo; PROFESSOR so nos cursos onde e dono/co-atuante/responsavel.</summary>
        private async Task GarantirAcessoAoCursoAsync(Guid projetoId, EscopoUsuario escopo, CancellationToken ct)
        {
            if (escopo.EhAdmin) return;
            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            var ok = await visiveis.AnyAsync(id => id == projetoId, ct);
            if (!ok)
                throw new UnauthorizedAccessException($"O curso {projetoId} nao pertence ao usuario.");
        }

        /// <summary>
        /// RN81: o aluno precisa estar no curso para a dossie existir -- vinculo
        /// ativo em AlunoProjetos OU matricula ativa em alguma turma do curso.
        /// Isso aceita o aluno cadastrado no curso antes de existir a turma.
        /// </summary>
        private async Task GarantirAlunoNoCursoAsync(Guid alunoId, Guid projetoId, CancellationToken ct)
        {
            var vinculo = await _db.AlunoProjetos.AsNoTracking()
                .AnyAsync(ap => ap.AlunoId == alunoId && ap.ProjetoId == projetoId && ap.Ativo, ct);
            if (vinculo) return;

            var matricula = await _db.Matriculas.AsNoTracking()
                .AnyAsync(m => m.AlunoId == alunoId && m.Ativo &&
                               _db.Classes.Any(c => c.Id == m.ClasseId && c.ProjetoId == projetoId && c.Ativo), ct);
            if (matricula) return;

            throw new UnauthorizedAccessException(
                "O aluno nao esta vinculado a este curso. Matricule o aluno no curso de canto para criar a dossie.");
        }

        /// <summary>Curso de canto = categoria "Canto" (sem caixa).</summary>
        private static bool EhCursoDeCanto(Projeto p) =>
            !string.IsNullOrWhiteSpace(p.Categoria) &&
            p.Categoria.Trim().Equals(CategoriaCanto, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Cursos visiveis ao gestor que sao de CANTO (RN81), onde o aluno tem
        /// vinculo ativo (vinculo por curso ou matricula em turma do curso).
        /// </summary>
        private async Task<List<DossieProjetoMini>> CursosDeCantoDoAlunoAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct)
        {
            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            var canto = await _db.Projetos.AsNoTracking()
                .Where(p => visiveis.Contains(p.Id) && p.Categoria != null &&
                            p.Categoria.ToLower() == CategoriaCanto.ToLower())
                .OrderBy(p => p.Nome)
                .ToListAsync(ct);

            var result = new List<DossieProjetoMini>();
            foreach (var p in canto)
            {
                var vinculo = await _db.AlunoProjetos.AsNoTracking()
                    .AnyAsync(ap => ap.AlunoId == alunoId && ap.ProjetoId == p.Id && ap.Ativo, ct);
                if (!vinculo)
                {
                    vinculo = await _db.Matriculas.AsNoTracking()
                        .AnyAsync(m => m.AlunoId == alunoId && m.Ativo &&
                                       _db.Classes.Any(c => c.Id == m.ClasseId && c.ProjetoId == p.Id && c.Ativo), ct);
                }
                if (vinculo)
                    result.Add(new DossieProjetoMini(p.Id, p.Nome, p.Categoria));
            }
            return result;
        }

        private sealed record DossieProjetoMini(Guid Id, string Nome, string? Categoria);

        // ---- mapeadores ----

        private static DossieSecaoDto Mapear(DossieVocalSecao s) => new()
        {
            Id = s.Id, Nome = s.Nome, Descricao = s.Descricao, Tipo = s.Tipo, Ordem = s.Ordem
        };

        private static DossieItemDto Mapear(DossieVocalItem i) => new()
        {
            Id = i.Id, SecaoId = i.SecaoId, Nome = i.Nome, Descricao = i.Descricao,
            Sugestoes = Separar(i.SugestoesCsv), Ordem = i.Ordem
        };

        private static DossieConjuntoDto Mapear(DossieVocalConjunto c) => new()
        {
            Id = c.Id, Nome = c.Nome, Ordem = c.Ordem
        };

        private static DossieSessaoDto Mapear(DossieVocalSessao s) => new()
        {
            Id = s.Id, Data = s.Data, ObjetivoAula = s.ObjetivoAula,
            ExerciciosAplicados = s.ExerciciosAplicados, RespostaVocal = s.RespostaVocal,
            Orientacoes = s.Orientacoes, Ordem = s.Ordem
        };

        private static string NormalizarTipo(string? tipo)
        {
            var t = (tipo ?? "ESCALA").Trim().ToUpperInvariant();
            return t is "ESCALA" or "MEDIDAS" or "REGISTROS" or "SESSOES" ? t : "ESCALA";
        }

        private static List<string> Separar(string? csv) =>
            string.IsNullOrWhiteSpace(csv)
                ? new List<string>()
                : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                     .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        private static string? Limpar(string? valor) =>
            string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    }
}


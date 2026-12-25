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
        public const string CategoriaCanto = DossieVocalModelo.CategoriaCanto;

        private readonly ClassRoomDbContext _db;
        public DossieVocalService(ClassRoomDbContext db) => _db = db;

        // =====================================================================
        // TIPOS DE DOSSIE (o menu "Dossie" e generico)
        // =====================================================================
        public async Task<IReadOnlyList<DossieTipoDto>> TiposAsync(bool somenteDisponiveis, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearTiposAsync(_db, ct);

            var q = _db.DossieTipos.AsNoTracking().Where(t => t.Ativo);
            if (somenteDisponiveis) q = q.Where(t => t.Disponivel);
            var tipos = await q.OrderBy(t => t.Ordem).ThenBy(t => t.Nome).ToListAsync(ct);

            // Contagem de sessoes/itens do formulario de cada tipo (para a tela de
            // Tipos de Dossie -- CRI-013). Duas consultas para a pagina inteira.
            var ids = tipos.Select(t => t.Id).ToList();
            var secoes = await _db.DossieVocalSecoes.AsNoTracking()
                .Where(s => s.Ativo && s.DossieTipoId != null && ids.Contains(s.DossieTipoId.Value))
                .Select(s => new { s.Id, s.DossieTipoId })
                .ToListAsync(ct);
            var secaoTipo = secoes.ToDictionary(s => s.Id, s => s.DossieTipoId!.Value);
            var secaoIds = secoes.Select(s => s.Id).ToList();
            var itensPorTipo = (await _db.DossieVocalItens.AsNoTracking()
                .Where(i => i.Ativo && secaoIds.Contains(i.SecaoId))
                .Select(i => i.SecaoId)
                .ToListAsync(ct))
                .GroupBy(id => secaoTipo[id])
                .ToDictionary(g => g.Key, g => g.Count());
            var secoesPorTipo = secoes.GroupBy(s => s.DossieTipoId!.Value)
                .ToDictionary(g => g.Key, g => g.Count());

            return tipos.Select(t =>
            {
                var dto = Mapear(t);
                dto.QuantidadeSecoes = secoesPorTipo.GetValueOrDefault(t.Id);
                dto.QuantidadeItens = itensPorTipo.GetValueOrDefault(t.Id);
                return dto;
            }).ToList();
        }

        public async Task<DossieTipoDto> CriarTipoAsync(DossieTipoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var codigo = NormalizarCodigo(dto.Codigo);
            if (codigo.Length == 0)
                throw new ArgumentException("Informe o codigo do tipo de dossie (ex.: TECLADO).");
            if (await _db.DossieTipos.AnyAsync(t => t.Codigo == codigo, ct))
                throw new InvalidOperationException($"Ja existe um tipo de dossie com o codigo '{codigo}'.");

            var tipo = new DossieTipo
            {
                Codigo = codigo,
                Nome = dto.Nome.Trim(),
                TituloDocumento = Limpar(dto.TituloDocumento),
                Descricao = Limpar(dto.Descricao),
                CategoriaCurso = NormalizarCategoriaCurso(dto.CategoriaCurso),
                Disponivel = dto.Disponivel,
                Ordem = dto.Ordem ?? (await _db.DossieTipos.MaxAsync(t => (int?)t.Ordem, ct) ?? 0) + 1,
                Ativo = true
            };
            _db.DossieTipos.Add(tipo);
            await _db.SaveChangesAsync(ct);
            return Mapear(tipo);
        }

        public async Task<DossieTipoDto> AtualizarTipoAsync(Guid id, DossieTipoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var tipo = await _db.DossieTipos.FirstOrDefaultAsync(t => t.Id == id && t.Ativo, ct)
                ?? throw new KeyNotFoundException($"Tipo de dossie {id} nao encontrado.");

            var codigo = NormalizarCodigo(dto.Codigo);
            if (await _db.DossieTipos.AnyAsync(t => t.Id != id && t.Codigo == codigo, ct))
                throw new InvalidOperationException($"Ja existe um tipo de dossie com o codigo '{codigo}'.");

            tipo.Codigo = codigo;
            tipo.Nome = dto.Nome.Trim();
            tipo.TituloDocumento = Limpar(dto.TituloDocumento);
            tipo.Descricao = Limpar(dto.Descricao);
            tipo.CategoriaCurso = NormalizarCategoriaCurso(dto.CategoriaCurso);
            tipo.Disponivel = dto.Disponivel;
            if (dto.Ordem.HasValue) tipo.Ordem = dto.Ordem.Value;
            await _db.SaveChangesAsync(ct);
            return Mapear(tipo);
        }

        public async Task RemoverTipoAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var tipo = await _db.DossieTipos.FirstOrDefaultAsync(t => t.Id == id && t.Ativo, ct)
                ?? throw new KeyNotFoundException($"Tipo de dossie {id} nao encontrado.");

            if (tipo.Codigo == DossieVocalModelo.CodigoVocal)
                throw new InvalidOperationException("O tipo VOCAL e o tipo base do sistema e nao pode ser removido.");
            if (await _db.DossieVocais.AnyAsync(d => d.DossieTipoId == id && d.Ativo, ct))
                throw new InvalidOperationException("Existem dossies deste tipo; remova-os antes de desativar o tipo.");

            tipo.Ativo = false;                         // RN10: exclusao logica
            await _db.SaveChangesAsync(ct);
        }

        // =====================================================================
        // FORMULARIO DO TIPO (CRI-013) -- secoes e itens LIVRES
        // =====================================================================
        public async Task<DossieTipoDto> CriarTipoComFormularioAsync(
            DossieTipoComFormularioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var codigo = NormalizarCodigo(dto.Codigo);
            if (codigo.Length == 0)
                throw new ArgumentException("Informe o codigo do tipo de dossie (ex.: TECLADO).");
            if (await _db.DossieTipos.AnyAsync(t => t.Codigo == codigo, ct))
                throw new InvalidOperationException($"Ja existe um tipo de dossie com o codigo '{codigo}'.");

            var categoria = NormalizarCategoriaCurso(dto.CategoriaCurso);
            if (categoria.Length == 0)
                throw new ArgumentException("Informe a categoria de curso que libera o tipo (ex.: Teclado).");

            // Valida o formulario ANTES de gravar qualquer coisa: secoes sem
            // item ou com nome vazio sao erro 400, nao tipo vazio no banco.
            var secoes = ValidarFormulario(dto.Secoes);

            var tipo = new DossieTipo
            {
                Codigo = codigo,
                Nome = dto.Nome.Trim(),
                TituloDocumento = Limpar(dto.TituloDocumento),
                Descricao = Limpar(dto.Descricao),
                CategoriaCurso = categoria,
                // Um tipo NOVO nasce como DISPONIVEL quando tem formulario (para
                // aparecer no "+ Novo dossie"). Sem formulario, so cadastra o tipo.
                Disponivel = dto.Disponivel && secoes.Count > 0,
                Ordem = dto.Ordem ?? (await _db.DossieTipos.MaxAsync(t => (int?)t.Ordem, ct) ?? 0) + 1,
                Ativo = true
            };
            _db.DossieTipos.Add(tipo);
            await _db.SaveChangesAsync(ct);

            GravarSecoes(tipo.Id, secoes);
            await _db.SaveChangesAsync(ct);
            var criado = Mapear(await _db.DossieTipos.AsNoTracking().FirstAsync(t => t.Id == tipo.Id, ct));
            criado.QuantidadeSecoes = secoes.Count;
            criado.QuantidadeItens = secoes.Sum(s => s.Itens.Count);
            return criado;
        }

        public async Task<DossieCatalogoDto> SalvarFormularioTipoAsync(
            Guid id, DossieFormularioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            var tipo = await _db.DossieTipos.FirstOrDefaultAsync(t => t.Id == id && t.Ativo, ct)
                ?? throw new KeyNotFoundException($"Tipo de dossie {id} nao encontrado.");

            // O VOCAL e o tipo base: o formulario dele e editado na propria dossie
            // (secao/itens) e NAO por esta tela -- protege o documento existente.
            if (tipo.Codigo == DossieVocalModelo.CodigoVocal)
                throw new InvalidOperationException("O formulario do tipo VOCAL e editado na propria dossie e nao por esta tela.");

            var secoes = ValidarFormulario(dto.Secoes);

            // Substituir o formulario e LOGICO: as secoes/itens antigos viram
            // Ativo=false (nada e apagado) e as respostas ja gravadas continuam
            // existindo (celulas por (aluno, secao, item, conjunto)). Os dossies
            // ativos do tipo nao sao reescritos.
            var antigas = await _db.DossieVocalSecoes.Where(s => s.DossieTipoId == tipo.Id).ToListAsync(ct);
            foreach (var s in antigas) s.Ativo = false;
            await _db.SaveChangesAsync(ct);

            GravarSecoes(tipo.Id, secoes);
            if (secoes.Count > 0) tipo.Disponivel = true;
            await _db.SaveChangesAsync(ct);

            return await MontarCatalogoAsync(tipo, ct);
        }

        /// <summary>
        /// Valida e normaliza o formulario enviado: cada secao precisa de nome e
        /// de ao menos um item; os itens nao podem repetir nome dentro da secao
        /// (comparacao sem caixa). Ordem segue a ordem da lista enviada.
        /// </summary>
        private static List<DossieSecaoNormalizada> ValidarFormulario(IEnumerable<DossieFormularioSecaoRequestDto>? secoes)
        {
            var saida = new List<DossieSecaoNormalizada>();
            var ordem = 1;
            foreach (var secao in secoes ?? Enumerable.Empty<DossieFormularioSecaoRequestDto>())
            {
                var nomeSecao = Limpar(secao.Nome);
                if (nomeSecao is null)
                    throw new ArgumentException("Toda sessao precisa de um nome.");
                var itens = new List<DossieItemNormalizado>();
                var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var ordemItem = 1;
                foreach (var item in secao.Itens ?? Enumerable.Empty<DossieFormularioItemRequestDto>())
                {
                    var nomeItem = Limpar(item.Nome);
                    if (nomeItem is null)
                        throw new ArgumentException($"Item sem nome na sessao '{nomeSecao}'.");
                    if (!nomes.Add(nomeItem))
                        throw new ArgumentException($"O item '{nomeItem}' aparece mais de uma vez na sessao '{nomeSecao}'.");
                    itens.Add(new DossieItemNormalizado(nomeItem, Limpar(item.Descricao), Limpar(item.Sugestoes), ordemItem++));
                }
                if (itens.Count == 0)
                    throw new ArgumentException($"A sessao '{nomeSecao}' precisa de ao menos um item.");

                saida.Add(new DossieSecaoNormalizada(
                    nomeSecao, Limpar(secao.Descricao), NormalizarTipo(secao.Tipo), ordem++, itens));
            }
            return saida;
        }

        private void GravarSecoes(Guid dossieTipoId, List<DossieSecaoNormalizada> secoes)
        {
            foreach (var s in secoes)
            {
                var secao = new DossieVocalSecao
                {
                    DossieTipoId = dossieTipoId,
                    Nome = s.Nome,
                    Descricao = s.Descricao,
                    Tipo = s.Tipo,
                    Ordem = s.Ordem,
                    Ativo = true
                };
                _db.DossieVocalSecoes.Add(secao);
                var ordem = 1;
                foreach (var i in s.Itens)
                {
                    _db.DossieVocalItens.Add(new DossieVocalItem
                    {
                        Secao = secao,
                        Nome = i.Nome,
                        Descricao = i.Descricao,
                        SugestoesCsv = i.Sugestoes,
                        Ordem = i.Ordem,
                        Ativo = true
                    });
                    ordem++;
                }
            }
        }

        private sealed record DossieItemNormalizado(string Nome, string? Descricao, string? Sugestoes, int Ordem);
        private sealed record DossieSecaoNormalizada(string Nome, string? Descricao, string Tipo, int Ordem, List<DossieItemNormalizado> Itens);

        // =====================================================================
        // CATALOGO
        // =====================================================================
        public async Task<DossieCatalogoDto> CatalogoAsync(
            EscopoUsuario escopo, Guid? dossieTipoId = null, string? categoriaCurso = null, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);
            await DossieVocalSeeder.SemearAsync(_db, ct);

            var tipo = await ResolverTipoDoCatalogoAsync(dossieTipoId, categoriaCurso, ct);
            if (!tipo.Disponivel)
                throw new InvalidOperationException($"O tipo de dossie '{tipo.Nome}' ainda nao tem formulario proprio.");

            return await MontarCatalogoAsync(tipo, ct);
        }

        /// <summary>
        /// Resolve o tipo do catalogo: por id, ou pela categoria do curso, ou o
        /// VOCAL (tipo padrao) quando nada foi informado.
        /// </summary>
        private async Task<DossieTipo> ResolverTipoDoCatalogoAsync(Guid? dossieTipoId, string? categoriaCurso, CancellationToken ct)
        {
            if (dossieTipoId.HasValue)
            {
                return await _db.DossieTipos.AsNoTracking()
                           .FirstOrDefaultAsync(t => t.Id == dossieTipoId.Value && t.Ativo, ct)
                       ?? throw new KeyNotFoundException($"Tipo de dossie {dossieTipoId} nao encontrado.");
            }
            var cat = NormalizarCategoriaCurso(categoriaCurso);
            if (cat.Length > 0)
            {
                var porCategoria = await _db.DossieTipos.AsNoTracking()
                    .Where(t => t.Ativo && t.CategoriaCurso.ToLower() == cat.ToLower())
                    .OrderBy(t => t.Ordem).FirstOrDefaultAsync(ct);
                if (porCategoria is not null) return porCategoria;
            }
            return await _db.DossieTipos.AsNoTracking()
                .FirstOrDefaultAsync(t => t.Codigo == DossieVocalModelo.CodigoVocal, ct)
                ?? throw new KeyNotFoundException("Tipo de dossie VOCAL nao encontrado.");
        }

        private async Task<DossieCatalogoDto> MontarCatalogoAsync(DossieTipo tipo, CancellationToken ct)
        {
            var conjuntos = await _db.DossieVocalConjuntos.AsNoTracking()
                .Where(c => c.Ativo)
                .OrderBy(c => c.Ordem).ThenBy(c => c.Nome)
                .Select(c => new DossieConjuntoDto { Id = c.Id, Nome = c.Nome, Ordem = c.Ordem })
                .ToListAsync(ct);

            var secoes = await _db.DossieVocalSecoes.AsNoTracking()
                .Where(s => s.Ativo && s.DossieTipoId == tipo.Id)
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
                DossieTipoId = tipo.Id,
                TipoCodigo = tipo.Codigo,
                TipoNome = tipo.Nome,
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
            var vocal = await DossieVocalSeeder.SemearTiposAsync(_db, ct);

            var tipoId = dto.DossieTipoId ?? vocal.Id;
            var tipo = await _db.DossieTipos.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tipoId && t.Ativo, ct)
                ?? throw new KeyNotFoundException($"Tipo de dossie {tipoId} nao encontrado.");

            var nome = dto.Nome.Trim();
            if (await _db.DossieVocalSecoes.AnyAsync(s => s.DossieTipoId == tipo.Id && s.Nome == nome && s.Ativo, ct))
                throw new InvalidOperationException("Ja existe uma secao com este nome na dossie.");

            var ordem = dto.Ordem ?? (await _db.DossieVocalSecoes.MaxAsync(s => (int?)s.Ordem, ct) ?? 0) + 1;
            var secao = new DossieVocalSecao
            {
                DossieTipoId = tipo.Id,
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
            if (await _db.DossieVocalSecoes.AnyAsync(s => s.Id != id && s.DossieTipoId == secao.DossieTipoId && s.Nome == nome && s.Ativo, ct))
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
            var tipos = await _db.DossieTipos.AsNoTracking().ToListAsync(ct);
            var tipoPorId = tipos.ToDictionary(t => t.Id);
            DossieTipo? TipoDe(DossieVocal d) =>
                (d.DossieTipoId.HasValue && tipoPorId.TryGetValue(d.DossieTipoId.Value, out var t) ? t : null)
                ?? tipoPorId.Values.FirstOrDefault(x => x.Codigo == DossieVocalModelo.CodigoVocal);

            return dossies.Select(d =>
            {
                var tipo = TipoDe(d);
                return new DossieResumoDto
                {
                    Id = d.Id,
                    AlunoId = d.AlunoId,
                    AlunoNome = nomesAlunos.GetValueOrDefault(d.AlunoId) ?? string.Empty,
                    ProjetoId = d.ProjetoId,
                    ProjetoNome = nomesProjetos.GetValueOrDefault(d.ProjetoId) ?? string.Empty,
                    DossieTipoId = tipo?.Id ?? d.DossieTipoId,
                    TipoCodigo = tipo?.Codigo ?? DossieVocalModelo.CodigoVocal,
                    TipoNome = tipo?.Nome ?? DossieVocalModelo.NomeVocal,
                    DataAvaliacao = d.DataAvaliacao,
                    ClassificacaoVocal = d.ClassificacaoVocal,
                    AtualizadoEm = d.UpdatedAt ?? d.CreatedAt,
                    QuantidadeSessoes = qtdSessoes.GetValueOrDefault(d.Id)
                };
            }).ToList();
        }

        public async Task<DossieAlunoDisponibilidadeDto> DisponibilidadeDoAlunoAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            await Escopo.GarantirAlunoDoProfessorAsync(_db, alunoId, escopo, ct);
            var vocal = await DossieVocalSeeder.SemearTiposAsync(_db, ct);

            var aluno = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == alunoId, ct)
                ?? throw new KeyNotFoundException($"Aluno {alunoId} nao encontrado.");

            // RN89: o tipo de dossie e liberado para o aluno quando ele tem
            // vinculo com um curso da CATEGORIA que o tipo atende (VOCAL -> Canto).
            // Cada curso rende UMA opcao por tipo disponivel daquela categoria.
            var visiveis = Escopo.ProjetosVisiveis(_db, escopo);
            var cursos = await _db.Projetos.AsNoTracking()
                .Where(p => visiveis.Contains(p.Id) && p.Categoria != null && p.Categoria != "")
                .OrderBy(p => p.Nome)
                .ToListAsync(ct);
            var cursosDoAluno = new List<Projeto>();
            foreach (var p in cursos)
            {
                var vinculo = await _db.AlunoProjetos.AsNoTracking()
                    .AnyAsync(ap => ap.AlunoId == alunoId && ap.ProjetoId == p.Id && ap.Ativo, ct);
                if (!vinculo)
                {
                    vinculo = await _db.Matriculas.AsNoTracking()
                        .AnyAsync(m => m.AlunoId == alunoId && m.Ativo &&
                                       _db.Classes.Any(c => c.Id == m.ClasseId && c.ProjetoId == p.Id && c.Ativo), ct);
                }
                if (vinculo) cursosDoAluno.Add(p);
            }

            var tiposDisponiveis = await _db.DossieTipos.AsNoTracking()
                .Where(t => t.Ativo && t.Disponivel)
                .OrderBy(t => t.Ordem).ThenBy(t => t.Nome)
                .ToListAsync(ct);
            var dossies = await _db.DossieVocais.AsNoTracking()
                .Where(d => d.AlunoId == alunoId && d.Ativo)
                .Select(d => new { d.Id, d.ProjetoId, d.DossieTipoId })
                .ToListAsync(ct);

            var opcoes = new List<DossieOpcaoDto>();
            foreach (var tipo in tiposDisponiveis)
            {
                foreach (var p in cursosDoAluno)
                {
                    if (!CategoriaDe(p).Equals(tipo.CategoriaCurso, StringComparison.OrdinalIgnoreCase)) continue;
                    var existente = dossies.FirstOrDefault(d =>
                        d.ProjetoId == p.Id &&
                        (d.DossieTipoId == tipo.Id || d.DossieTipoId == null));
                    opcoes.Add(new DossieOpcaoDto
                    {
                        DossieTipoId = tipo.Id,
                        TipoCodigo = tipo.Codigo,
                        TipoNome = tipo.Nome,
                        TituloDocumento = tipo.TituloDocumento,
                        ProjetoId = p.Id,
                        ProjetoNome = p.Nome,
                        ProjetoCategoria = CategoriaDe(p),
                        DossieId = existente?.Id
                    });
                }
            }

            var cursoCanto = opcoes.Where(o => o.TipoCodigo == DossieVocalModelo.CodigoVocal)
                .Select(o => new DossieCursoCantoDto
                {
                    ProjetoId = o.ProjetoId, ProjetoNome = o.ProjetoNome,
                    Categoria = o.ProjetoCategoria, DossieId = o.DossieId
                }).ToList();

            return new DossieAlunoDisponibilidadeDto
            {
                AlunoId = aluno.Id,
                AlunoNome = aluno.Nome,
                DossieLiberado = opcoes.Count > 0,
                Opcoes = opcoes,
                CursosCanto = cursoCanto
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
            var tipo = await _db.DossieTipos.AsNoTracking().FirstOrDefaultAsync(t =>
                (dossie.DossieTipoId != null && t.Id == dossie.DossieTipoId) ||
                (dossie.DossieTipoId == null && t.Codigo == DossieVocalModelo.CodigoVocal), ct);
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
                DossieTipoId = tipo?.Id ?? dossie.DossieTipoId,
                TipoCodigo = tipo?.Codigo ?? DossieVocalModelo.CodigoVocal,
                TipoNome = tipo?.Nome ?? DossieVocalModelo.NomeVocal,
                TituloDocumento = tipo?.TituloDocumento,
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

            // RN81: o CURSO precisa ter a categoria do TIPO escolhido.
            // Tipo nulo = o tipo disponivel da categoria do curso (VOCAL para
            // curso de canto).
            var categoria = CategoriaDe(projeto);
            var tipoDoCurso = await _db.DossieTipos.AsNoTracking()
                .Where(t => t.Ativo && t.Disponivel && t.CategoriaCurso.ToLower() == categoria.ToLower())
                .OrderBy(t => t.Ordem).FirstOrDefaultAsync(ct);
            if (tipoDoCurso is null)
                throw new ArgumentException(
                    $"O curso '{projeto.Nome}' (categoria '{categoria}') nao libera nenhum tipo de dossie. " +
                    "Ajuste a categoria do curso para uma das que tem tipo de dossie disponivel (hoje: Canto).");

            var tipo = tipoDoCurso;
            if (dto.DossieTipoId.HasValue)
            {
                tipo = await _db.DossieTipos.AsNoTracking()
                           .FirstOrDefaultAsync(t => t.Id == dto.DossieTipoId.Value && t.Ativo, ct)
                       ?? throw new KeyNotFoundException($"Tipo de dossie {dto.DossieTipoId} nao encontrado.");
                if (!tipo.Disponivel)
                    throw new InvalidOperationException($"O tipo de dossie '{tipo.Nome}' ainda nao tem formulario proprio.");
                if (!tipo.CategoriaCurso.Equals(categoria, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException(
                        $"O tipo de dossie '{tipo.Nome}' nao e liberado para o curso '{projeto.Nome}' " +
                        $"(categoria '{categoria}', o tipo exige '{tipo.CategoriaCurso}').");
            }

            await GarantirAlunoNoCursoAsync(aluno.Id, projeto.Id, ct);

            // Um dossie ativo por (aluno, curso, tipo); o reenvio devolve o existente.
            var existente = await _db.DossieVocais.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Ativo && d.AlunoId == aluno.Id && d.ProjetoId == projeto.Id &&
                                          (d.DossieTipoId == tipo.Id || d.DossieTipoId == null), ct);
            if (existente is not null)
                return await ObterAsync(existente.Id, escopo, ct);

            var dossie = new DossieVocal
            {
                AlunoId = aluno.Id,
                ProjetoId = projeto.Id,
                DossieTipoId = tipo.Id,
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
                "O aluno nao esta vinculado a este curso. Matricule o aluno no curso para criar a dossie.");
        }

        /// <summary>Categoria normalizada do curso ("" se o curso nao tem categoria).</summary>
        private static string CategoriaDe(Projeto p) => NormalizarCategoriaCurso(p.Categoria);

        // ---- mapeadores ----

        private static DossieTipoDto Mapear(DossieTipo t) => new()
        {
            Id = t.Id, Codigo = t.Codigo, Nome = t.Nome, TituloDocumento = t.TituloDocumento,
            Descricao = t.Descricao, CategoriaCurso = t.CategoriaCurso,
            Disponivel = t.Disponivel, Ordem = t.Ordem, Ativo = t.Ativo
        };

        private static string NormalizarCodigo(string? codigo) =>
            (codigo ?? string.Empty).Trim().ToUpperInvariant().Replace(" ", "_");

        private static string NormalizarCategoriaCurso(string? categoria) =>
            (categoria ?? string.Empty).Trim();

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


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
    /// Formulario da aula (prova/questionario) + NOTA OPCIONAL.
    ///
    /// Tres regras que moram AQUI, num lugar so:
    ///   * GABARITO: a opcao correta e a resposta esperada do Numerico so sao
    ///     projetadas para quem corrige (professor/ADMIN). O aluno recebe as
    ///     perguntas sem gabarito -- filtrar no template nao bastaria, o dado ja
    ///     teria viajado no JSON.
    ///   * NOTA: e do professor e e OPCIONAL. A resposta vem do aluno; nota nula
    ///     no lancamento REMOVE a nota (o professor desistiu de lancar).
    ///   * RESPOSTA: o aluno so responde aula DESTINADA a ele (mesma regra do
    ///     progresso) e reenviar sobrescreve a resposta, nunca a nota.
    /// </summary>
    public sealed class FormularioAulaService : IFormularioAulaService
    {
        private readonly ClassRoomDbContext _db;
        public FormularioAulaService(ClassRoomDbContext db) => _db = db;

        /// <summary>
        /// Projeta o formulario de UMA aula: perguntas em ordem e, quando o
        /// escopo pode corrigir, o gabarito. Nao carrega respostas -- quem preenche
        /// <see cref="FormularioAulaDto.MinhaResposta"/> e o AulaService (caminho
        /// de listagem/detalhe) ou <see cref="ObterMinhaRespostaAsync"/>.
        /// </summary>
        internal static async Task<FormularioAulaDto?> ProjetarAsync(
            ClassRoomDbContext db, Guid aulaId, bool podeCorrigir, CancellationToken ct)
        {
            var f = await db.AulaFormularios.AsNoTracking()
                .FirstOrDefaultAsync(x => x.AulaId == aulaId, ct);
            if (f is null) return null;

            var perguntas = await db.AulaFormularioPerguntas.AsNoTracking()
                .Where(p => p.FormularioId == f.Id)
                .OrderBy(p => p.Ordem)
                .Select(p => new PerguntaFormularioDto
                {
                    Id = p.Id,
                    Enunciado = p.Enunciado,
                    Tipo = p.Tipo,
                    Ordem = p.Ordem,
                    RespostaEsperada = podeCorrigir ? p.RespostaEsperada : null,
                    Opcoes = db.AulaFormularioOpcoes.AsNoTracking()
                        .Where(o => o.PerguntaId == p.Id)
                        .OrderBy(o => o.Ordem)
                        .Select(o => new OpcaoFormularioDto
                        {
                            Id = o.Id,
                            Texto = o.Texto,
                            Correta = podeCorrigir && o.Correta
                        })
                        .ToList()
                })
                .ToListAsync(ct);

            return new FormularioAulaDto
            {
                Id = f.Id,
                NotaMaxima = f.NotaMaxima,
                Ativo = f.Ativo,
                Perguntas = perguntas
            };
        }

        /// <summary>
        /// Valida o formulario vindo do criar/editar aula e, quando pedido,
        /// materializa as entidades. Regras:
        ///   * ao menos uma pergunta;
        ///   * Radio: 2..10 opcoes, exatamente UMA correta;
        ///   * Texto/Textarea: nao levam opcoes nem gabarito;
        ///   * Numerico: gabarito opcional, mas se vier precisa ser numero.
        /// Devolve null quando o formulario e nulo (aula sem formulario).
        /// </summary>
        internal static AulaFormulario? Construir(FormularioAulaRequestDto? dto)
        {
            if (dto is null) return null;

            var pedidas = dto.Perguntas ?? new List<PerguntaFormularioRequestDto>();
            var perguntas = pedidas.Where(p => p is not null).ToList();

            if (perguntas.Count == 0)
                throw new ArgumentException("O formulario precisa de ao menos uma pergunta.");
            if (perguntas.Count > 100)
                throw new ArgumentException("O formulario aceita no maximo 100 perguntas.");

            var formulario = new AulaFormulario
            {
                NotaMaxima = dto.NotaMaxima,
                Perguntas = new List<PerguntaAulaFormulario>()
            };

            for (var i = 0; i < perguntas.Count; i++)
            {
                var p = perguntas[i];
                var enunciado = (p.Enunciado ?? string.Empty).Trim();
                if (enunciado.Length == 0)
                    throw new ArgumentException($"Questao {i + 1}: informe o enunciado.");
                if (enunciado.Length > 500)
                    throw new ArgumentException($"Questao {i + 1}: o enunciado aceita no maximo 500 caracteres.");
                if (!Enum.IsDefined(typeof(TipoPergunta), p.Tipo))
                    throw new ArgumentException($"Questao {i + 1}: tipo de campo invalido.");

                var pergunta = new PerguntaAulaFormulario
                {
                    Enunciado = enunciado,
                    Tipo = p.Tipo,
                    Ordem = i,
                    Opcoes = new List<OpcaoAulaFormulario>()
                };

                if (p.Tipo == TipoPergunta.Radio)
                {
                    var opcoes = (p.Opcoes ?? new List<OpcaoFormularioRequestDto>())
                        .Where(o => o is not null && !string.IsNullOrWhiteSpace(o.Texto))
                        .ToList();
                    if (opcoes.Count < 2)
                        throw new ArgumentException($"Questao {i + 1}: a multipla escolha precisa de ao menos 2 opcoes.");
                    if (opcoes.Count > 10)
                        throw new ArgumentException($"Questao {i + 1}: a multipla escolha aceita no maximo 10 opcoes.");
                    if (opcoes.Count(o => o.Correta) != 1)
                        throw new ArgumentException($"Questao {i + 1}: marque exatamente UMA opcao correta.");

                    for (var j = 0; j < opcoes.Count; j++)
                    {
                        pergunta.Opcoes.Add(new OpcaoAulaFormulario
                        {
                            Texto = opcoes[j].Texto.Trim(),
                            Correta = opcoes[j].Correta,
                            Ordem = j
                        });
                    }

                    // Radio nao tem "resposta esperada" em texto: a correta e a opcao.
                    pergunta.RespostaEsperada = null;
                }
                else if (p.Tipo == TipoPergunta.Numerico)
                {
                    var esperada = string.IsNullOrWhiteSpace(p.RespostaEsperada) ? null : p.RespostaEsperada.Trim();
                    if (esperada is not null && !TryDecimal(esperada, out _))
                        throw new ArgumentException(
                            $"Questao {i + 1}: a resposta esperada do campo numerico precisa ser um numero.");
                    pergunta.RespostaEsperada = esperada;
                }
                // Texto/Textarea: correcao sempre manual; nada de gabarito.

                formulario.Perguntas.Add(pergunta);
            }

            return formulario;
        }

        /// <summary>
        /// Projeta a resposta de um aluno e diz, por pergunta, se acertou pela
        /// correcao automatica (Radio/Numerico). Nulo = correcao manual.
        /// </summary>
        private static async Task<RespostaFormularioDto> ProjetarRespostaAsync(
            ClassRoomDbContext db, Guid formularioId, Guid alunoId, CancellationToken ct)
        {
            var r = await db.AulaFormularioRespostas.AsNoTracking()
                .FirstOrDefaultAsync(x => x.FormularioId == formularioId && x.AlunoId == alunoId, ct)
                ?? throw new KeyNotFoundException("Resposta nao encontrada.");

            var nome = await db.Usuarios.AsNoTracking()
                .Where(u => u.Id == alunoId).Select(u => u.Nome).FirstOrDefaultAsync(ct) ?? string.Empty;

            var itens = await ProjetarItensAsync(db, formularioId, new[] { r.Id }, ct);
            return new RespostaFormularioDto
            {
                AlunoId = r.AlunoId,
                AlunoNome = nome,
                RespondidaEm = r.RespondidaEm,
                Nota = r.Nota,
                LancadaEm = r.LancadaEm,
                Itens = itens.TryGetValue(r.Id, out var lista) ? lista : new List<RespostaItemDto>()
            };
        }

        /// <summary>
        /// Itens de resposta por RespostaId, ja com o resultado da correcao
        /// automatica. O mapa e montado em memoria (poucas dezenas de linhas por
        /// aluno): comparar decimal no SQL com tolerancia seria dependente do
        /// provider.
        /// </summary>
        private static async Task<Dictionary<Guid, List<RespostaItemDto>>> ProjetarItensAsync(
            ClassRoomDbContext db, Guid formularioId, IEnumerable<Guid> respostaIds, CancellationToken ct)
        {
            var ids = respostaIds.ToList();
            if (ids.Count == 0) return new();

            var gabarito = await db.AulaFormularioPerguntas.AsNoTracking()
                .Where(p => p.FormularioId == formularioId)
                .Select(p => new { p.Id, p.Tipo, p.RespostaEsperada })
                .ToListAsync(ct);
            // Opcoes corretas do formulario: a resposta de Radio acertou se marcou uma delas.
            var opcoesCorretas = (await db.AulaFormularioOpcoes.AsNoTracking()
                .Where(o => o.Correta && db.AulaFormularioPerguntas.Any(p => p.Id == o.PerguntaId && p.FormularioId == formularioId))
                .Select(o => o.Id)
                .ToListAsync(ct)).ToHashSet();

            var itens = await db.AulaFormularioRespostasItens.AsNoTracking()
                .Where(i => ids.Contains(i.RespostaId))
                .Select(i => new { i.RespostaId, i.PerguntaId, i.ValorTexto, i.ValorNumero, i.OpcaoId })
                .ToListAsync(ct);

            var porPergunta = gabarito.ToDictionary(g => g.Id);
            var resultado = ids.ToDictionary(id => id, _ => new List<RespostaItemDto>());

            foreach (var i in itens)
            {
                porPergunta.TryGetValue(i.PerguntaId, out var g);

                bool? acertou = null;
                if (g is not null && g.Tipo == TipoPergunta.Radio)
                {
                    acertou = i.OpcaoId.HasValue && opcoesCorretas.Contains(i.OpcaoId.Value);
                }
                else if (g is not null && g.Tipo == TipoPergunta.Numerico && !string.IsNullOrWhiteSpace(g.RespostaEsperada))
                {
                    if (i.ValorNumero.HasValue && TryDecimal(g.RespostaEsperada, out var esperado))
                        acertou = Math.Abs(i.ValorNumero.Value - esperado) < 0.0001m;
                    else
                        acertou = false;
                }

                resultado[i.RespostaId].Add(new RespostaItemDto
                {
                    PerguntaId = i.PerguntaId,
                    ValorTexto = i.ValorTexto,
                    ValorNumero = i.ValorNumero,
                    OpcaoId = i.OpcaoId,
                    RespondidaCorretamente = acertou
                });
            }

            return resultado;
        }



        public async Task<RespostaFormularioDto?> ObterMinhaRespostaAsync(
            Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            if (!escopo.EhAluno || !escopo.AlunoId.HasValue)
                return null;   // professor/ADMIN nao "respondem"

            var formularioId = await _db.AulaFormularios.AsNoTracking()
                .Where(f => f.AulaId == aulaId).Select(f => (Guid?)f.Id).FirstOrDefaultAsync(ct);
            if (formularioId is null) return null;

            var existe = await _db.AulaFormularioRespostas.AsNoTracking()
                .AnyAsync(r => r.FormularioId == formularioId.Value && r.AlunoId == escopo.AlunoId.Value, ct);
            if (!existe) return null;

            return await ProjetarRespostaAsync(_db, formularioId.Value, escopo.AlunoId.Value, ct);
        }

        public async Task<RespostaFormularioDto> ResponderAsync(
            Guid aulaId, ResponderFormularioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            if (!escopo.EhAluno || !escopo.AlunoId.HasValue)
                throw new UnauthorizedAccessException("Somente o aluno responde o formulario da aula.");
            var alunoId = escopo.AlunoId.Value;

            // Mesma regra do progresso: aula ativa, ja estreada e destinada a ele.
            var hoje = DateTime.UtcNow.Date;
            var pertence = await _db.Aulas.AsNoTracking()
                .AnyAsync(a => a.Id == aulaId && a.Ativo &&
                               (a.EstreiaImediata || (a.DataEstreia != null && a.DataEstreia <= hoje)) &&
                               a.Classe!.Matriculas.Any(m => m.AlunoId == alunoId && m.Ativo) &&
                               (!a.Destinatarios.Any() || a.Destinatarios.Any(d => d.AlunoId == alunoId)), ct);
            if (!pertence) throw new UnauthorizedAccessException($"Aula {aulaId} nao pertence ao aluno.");

            var formulario = await _db.AulaFormularios
                .FirstOrDefaultAsync(f => f.AulaId == aulaId, ct);
            if (formulario is null) throw new KeyNotFoundException($"A aula {aulaId} nao tem formulario.");   // -> 404
            if (!formulario.Ativo)
                throw new InvalidOperationException("O formulario desta aula nao esta mais aceitando respostas.");   // -> 409

            var perguntas = await _db.AulaFormularioPerguntas.AsNoTracking()
                .Where(p => p.FormularioId == formulario.Id)
                .Select(p => new { p.Id, p.Tipo, p.Enunciado })
                .ToListAsync(ct);
            var porId = perguntas.ToDictionary(p => p.Id);

            // Cada pergunta do formulario precisa de UMA resposta valida.
            var respostas = (dto.Itens ?? new List<RespostaItemRequestDto>()).Where(i => i is not null).ToList();
            var agrupadas = new Dictionary<Guid, RespostaItemRequestDto>();
            foreach (var item in respostas)
            {
                if (!porId.ContainsKey(item.PerguntaId))
                    throw new ArgumentException("A resposta se refere a uma pergunta que nao e deste formulario.");
                if (!agrupadas.TryAdd(item.PerguntaId, item))
                    throw new ArgumentException("A mesma pergunta foi respondida mais de uma vez.");
            }

            foreach (var pergunta in perguntas)
            {
                if (!agrupadas.TryGetValue(pergunta.Id, out var item))
                    throw new ArgumentException($"Responda a questao \"{Resumo(pergunta.Enunciado)}\".");

                switch (pergunta.Tipo)
                {
                    case TipoPergunta.Radio:
                        if (!item.OpcaoId.HasValue)
                            throw new ArgumentException($"Escolha uma opcao na questao \"{Resumo(pergunta.Enunciado)}\".");
                        var opcaoPertence = await _db.AulaFormularioOpcoes.AsNoTracking()
                            .AnyAsync(o => o.Id == item.OpcaoId.Value && o.PerguntaId == pergunta.Id, ct);
                        if (!opcaoPertence)
                            throw new ArgumentException($"A opcao escolhida nao e da questao \"{Resumo(pergunta.Enunciado)}\".");
                        item.ValorTexto = null;
                        item.ValorNumero = null;
                        break;

                    case TipoPergunta.Numerico:
                        var texto = item.ValorTexto?.Trim();
                        decimal? numero = item.ValorNumero;
                        if (numero is null && !string.IsNullOrWhiteSpace(texto) && TryDecimal(texto, out var parsed))
                            numero = parsed;
                        if (numero is null)
                            throw new ArgumentException($"Informe um numero na questao \"{Resumo(pergunta.Enunciado)}\".");
                        item.ValorNumero = numero;
                        item.ValorTexto = null;
                        item.OpcaoId = null;
                        break;

                    default: // Texto / Textarea
                        var valor = item.ValorTexto?.Trim();
                        if (string.IsNullOrWhiteSpace(valor))
                            throw new ArgumentException($"Responda a questao \"{Resumo(pergunta.Enunciado)}\".");
                        if (valor.Length > 4000)
                            throw new ArgumentException($"A resposta da questao \"{Resumo(pergunta.Enunciado)}\" aceita no maximo 4000 caracteres.");
                        item.ValorTexto = valor;
                        item.ValorNumero = null;
                        item.OpcaoId = null;
                        break;
                }
            }

            var resposta = await _db.AulaFormularioRespostas
                .Include(r => r.Itens)
                .FirstOrDefaultAsync(r => r.FormularioId == formulario.Id && r.AlunoId == alunoId, ct);

            var agora = DateTime.UtcNow;
            if (resposta is null)
            {
                resposta = new RespostaAulaFormulario
                {
                    FormularioId = formulario.Id,
                    AlunoId = alunoId,
                    RespondidaEm = agora,
                    Itens = new List<RespostaAulaFormularioItem>()
                };
                _db.AulaFormularioRespostas.Add(resposta);
            }
            else
            {
                // Reenviar sobrescreve a RESPOSTA. A Nota/LancadaEm ficam: a
                // correcao do professor nao e desfeita por um novo envio.
                resposta.RespondidaEm = agora;
            }

            foreach (var pergunta in perguntas)
            {
                var item = agrupadas[pergunta.Id];
                var linha = resposta.Itens.FirstOrDefault(i => i.PerguntaId == pergunta.Id);
                if (linha is null)
                {
                    linha = new RespostaAulaFormularioItem { PerguntaId = pergunta.Id };
                    resposta.Itens.Add(linha);
                }
                linha.ValorTexto = item.ValorTexto;
                linha.ValorNumero = item.ValorNumero;
                linha.OpcaoId = item.OpcaoId;
            }

            await _db.SaveChangesAsync(ct);
            return await ProjetarRespostaAsync(_db, formulario.Id, alunoId, ct);
        }

        public async Task<AulaFormularioDetalheDto> PainelAsync(
            Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            var aula = await _db.Aulas.AsNoTracking()
                .Where(a => a.Id == aulaId && a.Ativo)
                .Select(a => new { a.Id, a.Titulo, a.ClasseId })
                .FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException($"Aula {aulaId} nao encontrada.");
            await Escopo.GarantirClasseAsync(_db, aula.ClasseId, escopo, ct);

            var formulario = await ProjetarAsync(_db, aulaId, podeCorrigir: true, ct);
            if (formulario is null) throw new KeyNotFoundException($"A aula {aulaId} nao tem formulario.");

            var respostas = await _db.AulaFormularioRespostas.AsNoTracking()
                .Where(r => r.FormularioId == formulario.Id)
                .Select(r => new { r.Id, r.AlunoId, r.RespondidaEm, r.Nota, r.LancadaEm })
                .ToListAsync(ct);

            var nomes = await _db.Usuarios.AsNoTracking()
                .Where(u => respostas.Select(r => r.AlunoId).Contains(u.Id))
                .Select(u => new { u.Id, u.Nome })
                .ToListAsync(ct);

            var itens = await ProjetarItensAsync(_db, formulario.Id, respostas.Select(r => r.Id), ct);
            var corrigiveis = formulario.Perguntas.Count(p => p.Tipo is TipoPergunta.Radio or TipoPergunta.Numerico);

            var painel = respostas
                .Select(r =>
                {
                    var lista = itens.TryGetValue(r.Id, out var l) ? l : new List<RespostaItemDto>();
                    return new RespostaFormularioPainelDto
                    {
                        AlunoId = r.AlunoId,
                        AlunoNome = nomes.FirstOrDefault(n => n.Id == r.AlunoId)?.Nome ?? string.Empty,
                        RespondidaEm = r.RespondidaEm,
                        Nota = r.Nota,
                        LancadaEm = r.LancadaEm,
                        Itens = lista,
                        Acertos = lista.Count(i => i.RespondidaCorretamente == true),
                        TotalCorrigiveis = corrigiveis
                    };
                })
                .OrderBy(r => r.AlunoNome)
                .ToList();

            // Destinatarios: turma inteira (sem AulaAluno) ou os alunos marcados.
            var destinatarios = await DestinatariosAsync(aula.Id, aula.ClasseId, ct);
            var responderam = respostas.Select(r => r.AlunoId).ToHashSet();
            var pendentes = destinatarios
                .Where(d => !responderam.Contains(d.Id))
                .OrderBy(d => d.Nome)
                .ToList();

            return new AulaFormularioDetalheDto
            {
                AulaId = aula.Id,
                AulaTitulo = aula.Titulo,
                Formulario = formulario,
                Respostas = painel,
                Pendentes = pendentes
            };
        }

        public async Task<RespostaFormularioPainelDto> LancarNotaAsync(
            Guid aulaId, Guid alunoId, LancarNotaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default)
        {
            Escopo.GarantirGestor(escopo);

            var aula = await _db.Aulas.AsNoTracking()
                .Where(a => a.Id == aulaId && a.Ativo)
                .Select(a => new { a.Id, a.ClasseId })
                .FirstOrDefaultAsync(ct)
                ?? throw new KeyNotFoundException($"Aula {aulaId} nao encontrada.");
            await Escopo.GarantirClasseAsync(_db, aula.ClasseId, escopo, ct);

            var formulario = await _db.AulaFormularios.FirstOrDefaultAsync(f => f.AulaId == aulaId, ct)
                ?? throw new KeyNotFoundException($"A aula {aulaId} nao tem formulario.");

            if (dto.Nota.HasValue)
            {
                if (dto.Nota.Value < 0)
                    throw new ArgumentException("A nota nao pode ser negativa.");                            // -> 400
                if (formulario.NotaMaxima.HasValue && dto.Nota.Value > formulario.NotaMaxima.Value)
                    throw new ArgumentException($"A nota maxima deste formulario e {formulario.NotaMaxima.Value}.");  // -> 400
            }

            var resposta = await _db.AulaFormularioRespostas
                .FirstOrDefaultAsync(r => r.FormularioId == formulario.Id && r.AlunoId == alunoId, ct)
                ?? throw new KeyNotFoundException("O aluno ainda nao respondeu o formulario.");             // -> 404

            // Nota nula = REMOVE a nota (o professor pode desistir de lancar).
            resposta.Nota = dto.Nota;
            resposta.LancadaEm = dto.Nota.HasValue ? DateTime.UtcNow : null;
            await _db.SaveChangesAsync(ct);

            var painel = (await ProjetarRespostaAsync(_db, formulario.Id, alunoId, ct));
            var corrigiveis = await _db.AulaFormularioPerguntas.AsNoTracking()
                .CountAsync(p => p.FormularioId == formulario.Id && (p.Tipo == TipoPergunta.Radio || p.Tipo == TipoPergunta.Numerico), ct);

            return new RespostaFormularioPainelDto
            {
                AlunoId = painel.AlunoId,
                AlunoNome = painel.AlunoNome,
                RespondidaEm = painel.RespondidaEm,
                Nota = painel.Nota,
                LancadaEm = painel.LancadaEm,
                Itens = painel.Itens,
                Acertos = painel.Itens.Count(i => i.RespondidaCorretamente == true),
                TotalCorrigiveis = corrigiveis
            };
        }

        /// <summary>Alunos que recebem a aula: turma inteira ou os destinatarios marcados.</summary>
        private async Task<List<AlunoResumoDto>> DestinatariosAsync(Guid aulaId, Guid classeId, CancellationToken ct)
        {
            var restritos = await _db.AulaAlunos.AsNoTracking()
                .Where(d => d.AulaId == aulaId).Select(d => d.AlunoId).ToListAsync(ct);

            var alunos = _db.Matriculas.AsNoTracking()
                .Where(m => m.ClasseId == classeId && m.Ativo);
            if (restritos.Count > 0)
                alunos = alunos.Where(m => restritos.Contains(m.AlunoId));

            return await alunos
                .Join(_db.Usuarios.AsNoTracking().Where(u => u.Ativo), m => m.AlunoId, u => u.Id,
                      (m, u) => new AlunoResumoDto { Id = u.Id, Nome = u.Nome, Email = u.Email })
                .ToListAsync(ct);
        }

        private static string Resumo(string enunciado) =>
            enunciado.Length <= 60 ? enunciado : enunciado[..60] + "...";

        /// <summary>
        /// Decimal em formato do usuario (aceita "3", "3,5" e "3.5"): a tela e
        /// brasileira, mas o JSON e o teclado do celular mandam os dois.
        /// </summary>
        private static bool TryDecimal(string? valor, out decimal numero)
        {
            numero = 0;
            if (string.IsNullOrWhiteSpace(valor)) return false;
            var normalizado = valor.Trim().Replace(',', '.');
            return decimal.TryParse(normalizado,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out numero);
        }
    }
}

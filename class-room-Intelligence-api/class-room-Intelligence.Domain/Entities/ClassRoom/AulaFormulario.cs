#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>Tipo de pergunta do formulario da aula (prova/questionario).</summary>
    public enum TipoPergunta
    {
        /// <summary>Resposta em uma linha.</summary>
        Texto = 1,
        /// <summary>Resposta longa.</summary>
        Textarea = 2,
        /// <summary>Numero; a nota vem da AUTOCORRECAO contra a resposta esperada.</summary>
        Numerico = 3,
        /// <summary>Uma opcao entre varias (radio). A correta vale nota cheia.</summary>
        Radio = 4
    }

    /// <summary>
    /// Formulario de uma aula (prova/questionario), inserido JUNTO com a aula.
    ///
    /// Uma linha por aula: ou a aula tem formulario (com 1..N perguntas) ou nao
    /// tem. Ele NAO substitui os materiais nem o progresso -- e um bloco a mais
    /// da mesma aula.
    ///
    /// A NOTA do formulario e OPCIONAL. Quando existe, vive em
    /// <see cref="RespostaAulaFormulario.Nota"/> e e lancada pelo professor; a
    /// resposta em si e sempre do aluno (e reenviar sobrescreve).
    ///
    /// Mapa de correcao automatica (base para o professor):
    ///   * Radio    -> RespondidaCorretamente (opcao correta marcada);
    ///   * Numerico -> RespondidaCorretamente contra <see cref="PerguntaAulaFormulario.RespostaEsperada"/>;
    ///   * Texto/Textarea -> corrigidos so a mao (a nota e do professor).
    /// </summary>
    [Table("AulaFormularios", Schema = "ESCOLA")]
    public sealed class AulaFormulario : BaseEntity
    {
        [Required]
        public Guid AulaId { get; set; }

        /// <summary>Valor maximo que o professor pode lancar como nota (ex.: 10).</summary>
        public decimal? NotaMaxima { get; set; }

        /// <summary>False = apenas leitura (notas lancadas continuam visiveis).</summary>
        public bool Ativo { get; set; } = true;

        public Aula? Aula { get; set; }
        public ICollection<PerguntaAulaFormulario> Perguntas { get; set; } = new List<PerguntaAulaFormulario>();
    }

    /// <summary>
    /// Pergunta do formulario. Texto livre, numero ou multipla escolha (radio).
    /// A ordem e a do cadastro (posicao na lista do formulario).
    /// </summary>
    [Table("AulaFormularioPerguntas", Schema = "ESCOLA")]
    public sealed class PerguntaAulaFormulario : BaseEntity
    {
        [Required]
        public Guid FormularioId { get; set; }

        [Required, MaxLength(500)]
        public string Enunciado { get; set; } = string.Empty;

        [Required]
        public TipoPergunta Tipo { get; set; }

        public int Ordem { get; set; }

        /// <summary>
        /// Gabarito do tipo Numerico (ex.: "3"). Nulo = corrigida so a mao.
        /// Texto narrativo demais para virar decimal nao derruba o cadastro: a
        /// pergunta simplesmente fica sem correcao automatica.
        /// </summary>
        [MaxLength(100)]
        public string? RespostaEsperada { get; set; }

        public AulaFormulario? Formulario { get; set; }
        public ICollection<OpcaoAulaFormulario> Opcoes { get; set; } = new List<OpcaoAulaFormulario>();
    }

    /// <summary>Opcao de uma pergunta do tipo Radio. Exatamente uma e a correta.</summary>
    [Table("AulaFormularioOpcoes", Schema = "ESCOLA")]
    public sealed class OpcaoAulaFormulario : BaseEntity
    {
        [Required]
        public Guid PerguntaId { get; set; }

        [Required, MaxLength(500)]
        public string Texto { get; set; } = string.Empty;

        public bool Correta { get; set; }

        public int Ordem { get; set; }

        public PerguntaAulaFormulario? Pergunta { get; set; }
    }

    /// <summary>
    /// Resposta de UM aluno ao formulario de UMA aula: o texto/numero/opcao
    /// escolhido e, opcionalmente, a nota lancada pelo professor.
    ///
    /// Uma linha por par (FormularioId, AlunoId) -- indice unico. Reenviar
    /// sobrescreve a RESPOSTA, nunca a NOTA (o professor pode ter lancado depois;
    /// um novo envio nao pode apagar a correcao).
    /// </summary>
    [Table("AulaFormularioRespostas", Schema = "ESCOLA")]
    public sealed class RespostaAulaFormulario : BaseEntity
    {
        [Required]
        public Guid FormularioId { get; set; }

        [Required]
        public Guid AlunoId { get; set; }

        /// <summary>Nota lancada pelo professor (opcional).</summary>
        public decimal? Nota { get; set; }

        public DateTime? LancadaEm { get; set; }

        public DateTime? RespondidaEm { get; set; }

        public AulaFormulario? Formulario { get; set; }
        public ICollection<RespostaAulaFormularioItem> Itens { get; set; } = new List<RespostaAulaFormularioItem>();
    }

    /// <summary>
    /// Resposta a UMA pergunta. Guarda o que foi digitado e, quando a pergunta e
    /// Radio, a opcao escolhida -- o texto da opcao NAO e copiado para ca: se o
    /// professor corrigir o enunciado da opcao, a leitura continua coerente.
    /// </summary>
    [Table("AulaFormularioRespostasItens", Schema = "ESCOLA")]
    public sealed class RespostaAulaFormularioItem : BaseEntity
    {
        [Required]
        public Guid RespostaId { get; set; }

        [Required]
        public Guid PerguntaId { get; set; }

        [MaxLength(4000)]
        public string? ValorTexto { get; set; }

        public decimal? ValorNumero { get; set; }

        public Guid? OpcaoId { get; set; }

        public RespostaAulaFormulario? Resposta { get; set; }
    }
}

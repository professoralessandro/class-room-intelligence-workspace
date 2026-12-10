#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>Tipo de conteudo de um material de aula (CRI-001).</summary>
    public enum TipoMaterial
    {
        Imagem = 1,
        Pdf = 2,
        Video = 3,
        Youtube = 4,
        Link = 5
    }

    /// <summary>
    /// Visibilidade de comentario. A regra que mais expoe dado no sistema:
    ///   * autor ALUNO   -> sempre Publico (o servico forca, nao confia no DTO);
    ///   * autor PROFESSOR -> Publico ou Privado;
    ///   * Privado e lido SOMENTE por professores/ADMIN.
    /// Filtrar no template nao basta: a projecao do servidor ja remove Privado
    /// para quem nao e professor.
    /// </summary>
    public enum VisibilidadeComentario
    {
        Publico = 1,
        Privado = 2
    }

    /// <summary>
    /// Aula semanal de uma classe.
    ///
    /// Publicacao para a turma inteira = nenhum registro em AulaAluno.
    /// Publicacao individual = um AulaAluno por aluno escolhido. NAO duplique a
    /// aula por aluno: o calendario passaria a mostrar N entradas iguais e a
    /// edicao deixaria de ser unica.
    /// </summary>
    [Table("Aulas", Schema = "ESCOLA")]
    public sealed class Aula : BaseEntity
    {
        [Required]
        public Guid ClasseId { get; set; }

        [Required, MaxLength(200)]
        public string Titulo { get; set; } = string.Empty;

        [Required]
        public string Conteudo { get; set; } = string.Empty;

        /// <summary>Data da semana em que a aula acontece.</summary>
        [Required]
        public DateTime DataAula { get; set; }

        /// <summary>
        /// Carga horaria DA AULA, em horas (ex.: 1.5 = 1h30). Nula = nao informada
        /// (o card simplesmente nao mostra a carga). Separada da carga do curso:
        /// a curso e a soma; a aula e o que se passa em cada encontro.
        /// </summary>
        public decimal? CargaHoraria { get; set; }

        /// <summary>
        /// Data de ESTRÉIA da aula (data, sem hora). O aluno so passa a ver a
        /// aula a partir dela -- aula futura NAO aparece na lista nem no detalhe.
        /// Nula quando a estreia e imediata (<see cref="EstreiaImediata"/>).
        /// </summary>
        public DateTime? DataEstreia { get; set; }

        /// <summary>
        /// True = a aula estreia assim que e publicada (visivel de imediato, sem
        /// <see cref="DataEstreia"/>
        /// ). False = so a partir de <see cref="DataEstreia"/>
        /// . As duas opcoes se excluem: o servico exige exatamente uma.
        /// </summary>
        public bool EstreiaImediata { get; set; } = true;

        public bool Ativo { get; set; } = true;

        public Classe? Classe { get; set; }
        public ICollection<AulaMaterial> Materiais { get; set; } = new List<AulaMaterial>();
        public ICollection<AulaComentario> Comentarios { get; set; } = new List<AulaComentario>();
        public ICollection<AulaAluno> Destinatarios { get; set; } = new List<AulaAluno>();

        /// <summary>
        /// Professores que dao ESTA aula (recorte da equipe do curso). Vazio = a
        /// aula nao tem autores explicitos e vale a equipe do curso.
        /// </summary>
        public ICollection<AulaProfessor> Professores { get; set; } = new List<AulaProfessor>();
    }

    /// <summary>
    /// Material de aula. O arquivo (PDF, imagem, video) NAO e gravado aqui:
    /// vai para a Storage API existente e este registro guarda so o FileId.
    ///
    /// INVARIANTE: ArquivoFileId XOR UrlExterna -- nunca os dois, nunca nenhum.
    /// Sem conteudo e linha orfa; com os dois nao se sabe qual exibir.
    /// </summary>
    [Table("AulaMateriais", Schema = "ESCOLA")]
    public sealed class AulaMaterial : BaseEntity
    {
        [Required]
        public Guid AulaId { get; set; }

        [Required]
        public TipoMaterial Tipo { get; set; }

        /// <summary>Arquivo enviado a Storage API (imagem, PDF ou video).</summary>
        public Guid? ArquivoFileId { get; set; }

        /// <summary>Link externo (YouTube ou URL qualquer).</summary>
        [MaxLength(1000)]
        public string? UrlExterna { get; set; }

        [MaxLength(150)]
        public string? Titulo { get; set; }

        [MaxLength(500)]
        public string? Descricao { get; set; }

        public int Ordem { get; set; }

        public Aula? Aula { get; set; }

        /// <summary>True quando o material tem exatamente uma fonte de conteudo.</summary>
        [NotMapped]
        public bool ConteudoValido =>
            (ArquivoFileId.HasValue && string.IsNullOrWhiteSpace(UrlExterna)) ||
            (!ArquivoFileId.HasValue && !string.IsNullOrWhiteSpace(UrlExterna));
    }

    /// <summary>Comentario de uma aula.</summary>
    [Table("AulaComentarios", Schema = "ESCOLA")]
    public sealed class AulaComentario : BaseEntity
    {
        [Required]
        public Guid AulaId { get; set; }

        [Required]
        public Guid AutorId { get; set; }

        [Required, MaxLength(2000)]
        public string Texto { get; set; } = string.Empty;

        [Required]
        public VisibilidadeComentario Visibilidade { get; set; } = VisibilidadeComentario.Publico;

        public bool Ativo { get; set; } = true;

        public Aula? Aula { get; set; }
    }

    /// <summary>
    /// Destinatario explicito de uma aula. Ausencia de linhas = turma inteira.
    /// </summary>
    [Table("AulaAlunos", Schema = "ESCOLA")]
    public sealed class AulaAluno : BaseEntity
    {
        [Required]
        public Guid AulaId { get; set; }

        [Required]
        public Guid AlunoId { get; set; }

        public Aula? Aula { get; set; }
    }

    /// <summary>
    /// Observacao do professor sobre um aluno (area de Alunos).
    /// Mesma regra de visibilidade do comentario de aula.
    /// </summary>
    [Table("AlunoComentarios", Schema = "ESCOLA")]
    public sealed class AlunoComentario : BaseEntity
    {
        [Required]
        public Guid AlunoId { get; set; }

        [Required]
        public Guid AutorId { get; set; }

        [Required, MaxLength(2000)]
        public string Texto { get; set; } = string.Empty;

        [Required]
        public VisibilidadeComentario Visibilidade { get; set; } = VisibilidadeComentario.Publico;

        public bool Ativo { get; set; } = true;
    }
}

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>
    /// Progresso de UM aluno em UMA aula: se concluiu e, depois disso, quantas
    /// estrelas deu (1..5).
    ///
    /// Uma linha por par (AulaId, AlunoId) -- indice unico no DbContext. O
    /// historico de conclusao/nota faz parte do produto (o aluno "terminou a
    /// aula e avaliou"), por isso a exclusao e LOGICA (Ativo=false), como nas
    /// demais entidades.
    ///
    /// Regra: a nota SO existe depois da conclusao. O servico garante a ordem
    /// (concluir -> avaliar); aqui a invariante aplicada e a mesma dos materiais
    /// (ConteudoValido) -- nao expressavel como CHECK de forma portavel.
    /// </summary>
    [Table("AulaProgressos", Schema = "ESCOLA")]
    public sealed class AulaProgresso : BaseEntity
    {
        [Required]
        public Guid AulaId { get; set; }

        [Required]
        public Guid AlunoId { get; set; }

        public bool Concluida { get; set; }

        /// <summary>Quando marcou como concluida (UTC).</summary>
        public DateTime? ConcluidaEm { get; set; }

        /// <summary>Nota de 1 a 5; nula enquanto nao avaliar.</summary>
        public int? Nota { get; set; }

        /// <summary>Quando votou (UTC).</summary>
        public DateTime? AvaliadaEm { get; set; }

        public bool Ativo { get; set; } = true;

        public Aula? Aula { get; set; }
    }
}

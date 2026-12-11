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

        /// <summary>
        /// Formulario da aula (prova/questionario), inserido junto com ela. Nulo =
        /// aula sem formulario. A nota lancada nele e OPCIONAL e vive nas
        /// respostas (<see cref="RespostaAulaFormulario"/>).
        /// </summary>
        public AulaFormulario? Formulario { get; set; }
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

        /// <summary>
        /// Como o material de VIDEO pode ser reproduzido DENTRO da plataforma
        /// (CRI-009). Null = nao e video ou nao ha player embutivel. A regra fica
        /// no dominio (`MaterialVideoResolver`) para o front nao repetir o regex
        /// do YouTube -- ele so renderiza o que vier decidido daqui.
        /// </summary>
        [NotMapped]
        public MaterialVideo? Video => MaterialVideoResolver.Resolver(Tipo, ArquivoFileId, UrlExterna);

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

    /// <summary>Como um material de video se reproduz (CRI-009).</summary>
    public enum VideoFonte
    {
        /// <summary>Iframe do YouTube (id em <see cref="MaterialVideo.YouTubeId"/>).</summary>
        Youtube = 1,
        /// <summary>Arquivo da Storage API: player &lt;video&gt; direto na URL do FileId.</summary>
        Arquivo = 2,
        /// <summary>Pagina externa que nao aceita embed (abre em nova aba).</summary>
        Link = 3,
        /// <summary>Material de video sem arquivo e sem link (cadastro incompleto).</summary>
        Desconhecido = 4
    }

    /// <summary>
    /// Decisao "como isso se reproduz" para um material. A URL do ARQUIVO nao
    /// vem aqui: o cliente monta a partir do FileId, o mesmo caminho da foto e
    /// do PDF.
    /// </summary>
    public sealed record MaterialVideo(VideoFonte Fonte, string? YouTubeId = null, string? Url = null);

    /// <summary>
    /// Regra UNICA de "isso e um video reproduzivel?" -- usada pelo servico ao
    /// projetar o DTO. A ordem importa: YouTube ganha de arquivo (um link do
    /// YouTube colado como "Video" tambem deve tocar embutido), arquivo ganha
    /// de link (o arquivo e nosso e sempre reproduz), e um link qualquer de
    /// video e a ultima tentativa (o site pode recusar embed).
    /// </summary>
    public static class MaterialVideoResolver
    {
        public static MaterialVideo? Resolver(TipoMaterial tipo, Guid? arquivoFileId, string? urlExterna)
        {
            if (tipo is not (TipoMaterial.Video or TipoMaterial.Youtube)) return null;

            var yt = ExtrairId(urlExterna);
            if (yt is not null) return new MaterialVideo(VideoFonte.Youtube, yt);

            if (arquivoFileId.HasValue) return new MaterialVideo(VideoFonte.Arquivo);

            // Link DIRETO de arquivo de video (.mp4/.webm/.ogg...): toca no player
            // nativo. Tratar como "pagina externa" foi o defeito do E2E -- o aluno
            // caia num botao "Assistir em nova aba" para um MP4 que toca aqui.
            if (EhArquivoDeVideo(urlExterna)) return new MaterialVideo(VideoFonte.Arquivo);

            return string.IsNullOrWhiteSpace(urlExterna)
                ? new MaterialVideo(VideoFonte.Desconhecido)
                : new MaterialVideo(VideoFonte.Link, Url: urlExterna);
        }

        /// <summary>URL aponta para um arquivo de video que o &lt;video&gt; sabe tocar?</summary>
        public static bool EhArquivoDeVideo(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;

            // Sem extensao (ou com query string), o Content-Type decide. Nao vale
            // fazer HEAD aqui (o resolver e puro/sincrono): o criterio e a
            // extensao conhecida ou o padrao /arquivo.mp4?...
            var caminho = url.Split('?', '#')[0];
            return System.Text.RegularExpressions.Regex.IsMatch(
                caminho, @"\.(mp4|m4v|webm|ogv|ogg|mov)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Id de 11 caracteres do YouTube em qualquer formato de URL
        /// (watch?v=, youtu.be/, embed/, shorts/, live/). Null = nao e YouTube.
        /// </summary>
        public static string? ExtrairId(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(
                url, @"(?:youtube\.com/(?:watch\?v=|embed/|shorts/|live/)|youtu\.be/)([A-Za-z0-9_-]{11})",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }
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

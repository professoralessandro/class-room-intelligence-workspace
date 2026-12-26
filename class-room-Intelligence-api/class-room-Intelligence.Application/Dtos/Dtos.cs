#region REFERENCES
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
#endregion REFERENCES

namespace ClassRoomIntelligence.Application.Dtos
{
    // =========================================================================
    // PROJETO
    // =========================================================================
    public sealed class ProjetoRequestDto
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>Preco do curso em reais. Nulo ou 0 = gratuito.</summary>
        [Range(0, 999999.99, ErrorMessage = "O preco deve estar entre 0 e 999.999,99.")]
        public decimal? Preco { get; set; }

        /// <summary>fileId da capa na Storage API (RN07).</summary>
        [MaxLength(100)]
        public string? ImagemCapaFileId { get; set; }

        /// <summary>Cor do card em #RRGGBB (o servico valida o formato).</summary>
        [MaxLength(9)]
        public string? Cor { get; set; }

        /// <summary>Resumo curto da oferta (2 a 3 linhas) para o card/detalhe.</summary>
        [MaxLength(300)]
        public string? Resumo { get; set; }

        /// <summary>Categoria do catalogo (livre, ate 60). Nula = "Sem categoria".</summary>
        [MaxLength(60)]
        public string? Categoria { get; set; }

        /// <summary>Carga horaria do curso em HORAS (ex.: 40.5). Nula = nao informada.</summary>
        [Range(0, 99999, ErrorMessage = "A carga horaria deve estar entre 0 e 99.999 horas.")]
        public decimal? CargaHoraria { get; set; }

        /// <summary>Inicio do curso (data). Nula = periodo nao informado.</summary>
        public DateTime? DataInicio { get; set; }

        /// <summary>Fim do curso (data). Nula = curso continuo. Deve ser >= inicio.</summary>
        public DateTime? DataFim { get; set; }

        /// <summary>
        /// Professor RESPONSAVEL pelo curso (Usuario.Id). Pertence a equipe. Nulo =
        /// o dono e o responsavel.
        /// </summary>
        public Guid? ResponsavelId { get; set; }

        /// <summary>
        /// Professores CO-ATUANTES alem do dono (Usuario.Id). O dono NAO vai nesta
        /// lista -- ele e o ProfessorId do curso e entra na vitrine automaticamente.
        /// So o ADMIN troca esta lista (o professor nao se auto-promove).
        /// </summary>
        public List<Guid> ProfessorIds { get; set; } = new();

        // NAO existe ProfessorId aqui de proposito (RN02). O dono vem do token;
        // um campo no DTO seria um IDOR esperando para acontecer.
    }

    /// <summary>Professor do curso, como aparece na vitrine/detalhe.</summary>
    public sealed class ProfessorResumoDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? FotoFileId { get; set; }

        /// <summary>True quando e o dono do curso (o primeiro nome exibido).</summary>
        public bool Principal { get; set; }

        /// <summary>
        /// True para o professor RESPONSAVEL pelo curso hoje (nao necessariamente
        /// o dono). Usado no detalhe do curso e na aula.
        /// </summary>
        public bool Responsavel { get; set; }
    }

    public sealed class ProjetoDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Descricao { get; set; }
        public decimal? Preco { get; set; }
        public string? ImagemCapaFileId { get; set; }
        public string? Cor { get; set; }
        public bool Ativo { get; set; }
        public int QuantidadeClasses { get; set; }

        /// <summary>
        /// Avaliacao do curso, calculada a partir das notas que os alunos dao nas
        /// aulas (RN15): media 1..5 e quantas avaliacoes entraram nessa media.
        /// </summary>
        public double MediaAvaliacao { get; set; }
        public int QuantidadeAvaliacoes { get; set; }

        public string? Resumo { get; set; }
        public string? Categoria { get; set; }
        public decimal? CargaHoraria { get; set; }

        /// <summary>Inicio e fim do curso (nulos = periodo nao informado).</summary>
        public DateTime? DataInicio { get; set; }
        public DateTime? DataFim { get; set; }

        /// <summary>Professor responsavel (o dono quando nulo).</summary>
        public Guid? ResponsavelId { get; set; }

        /// <summary>Dono primeiro, depois os co-atuantes em ordem de nome.</summary>
        public List<ProfessorResumoDto> Professores { get; set; } = new();

        /// <summary>
        /// Dono do curso (Usuario.Id). So uso INTERNO: nao vai no JSON, e o que
        /// permite anexar o dono aos Professores sem sair do Projetar.
        /// </summary>
        [JsonIgnore]
        public Guid ProfessorId { get; set; }

        /// <summary>Aulas ATIVAS das turmas do curso e a soma das cargas informadas.</summary>
        public int QuantidadeAulas { get; set; }
        public decimal CargaHorariaAulas { get; set; }
    }

    // =========================================================================
    // CLASSE / MATRICULA
    // =========================================================================
    public class ClasseRequestDto
    {
        [Required]
        public Guid ProjetoId { get; set; }

        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Ano { get; set; }

        [MaxLength(20)]
        public string? Semestre { get; set; }

        /// <summary>Turno opcional (ex.: "Manha", "Tarde", "Noite").</summary>
        [MaxLength(30)]
        public string? Turno { get; set; }

        /// <summary>
        /// Quantidade maxima de alunos da turma (CRI-015). NULO = ILIMITADA.
        /// Preenchida nao pode ser menor que 1 nem que os alunos ja matriculados.
        /// </summary>
        [Range(1, 100000, ErrorMessage = "A quantidade de alunos deve ser de 1 a 100.000 (ou deixe vazio para ilimitado).")]
        public int? QuantidadeMaximaAlunos { get; set; }
    }

    public sealed class ClasseDto
    {
        public Guid Id { get; set; }
        public Guid ProjetoId { get; set; }
        /// <summary>Nome do curso (preenchido nas listagens de turmas).</summary>
        public string? ProjetoNome { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Ano { get; set; }
        public string? Semestre { get; set; }
        public string? Turno { get; set; }
        /// <summary>Quantidade maxima de alunos; nulo = ILIMITADA (CRI-015).</summary>
        public int? QuantidadeMaximaAlunos { get; set; }
        /// <summary>True quando a turma aceita qualquer numero de alunos (limite nulo).</summary>
        public bool Ilimitada => QuantidadeMaximaAlunos is null;
        /// <summary>Quantas vagas ainda existem; nulo = ilimitada. Nunca negativo.</summary>
        public int? VagasDisponiveis => QuantidadeMaximaAlunos is int max
            ? Math.Max(0, max - QuantidadeAlunos)
            : null;
        public bool Ativo { get; set; }
        public int QuantidadeAlunos { get; set; }
    }

    public sealed class AlunoResumoDto
    {
        /// <summary>Usuario.Id (GUID). Recurso/entidade continuam int.</summary>
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Telefone { get; set; }
        public string Situacao { get; set; } = string.Empty;

        /// <summary>fileId da foto de perfil na Storage API (nulo = sem foto).</summary>
        public string? FotoFileId { get; set; }
    }

    public sealed class MatriculaRequestDto
    {
        [Required]
        public Guid AlunoId { get; set; }
    }

    /// <summary>
    /// Aluno elegivel para matricula numa turma (CRI-014). <see cref="OutraTurma"/> e
    /// o nome da turma do MESMO CURSO em que ele ja esta ativo (nulo = livre).
    /// </summary>
    public sealed class AlunoElegivelDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Telefone { get; set; }
        public string? FotoFileId { get; set; }
        /// <summary>Turma do mesmo curso em que o aluno ja esta ativo (RN100); nulo = disponivel.</summary>
        public string? OutraTurma { get; set; }
        /// <summary>Ja matriculado NESTA turma.</summary>
        public bool NestaTurma { get; set; }
    }

    // =========================================================================
    // AULA / MATERIAL
    // =========================================================================
    public sealed class MaterialRequestDto
    {
        [Required]
        public TipoMaterial Tipo { get; set; }

        public Guid? ArquivoFileId { get; set; }

        [MaxLength(1000)]
        public string? UrlExterna { get; set; }

        [MaxLength(150)]
        public string? Titulo { get; set; }

        [MaxLength(500)]
        public string? Descricao { get; set; }

        /// <summary>RN06: exatamente UMA fonte de conteudo.</summary>
        public bool ConteudoValido =>
            (ArquivoFileId.HasValue && string.IsNullOrWhiteSpace(UrlExterna)) ||
            (!ArquivoFileId.HasValue && !string.IsNullOrWhiteSpace(UrlExterna));
    }

    public sealed class MaterialDto
    {
        public Guid Id { get; set; }
        public TipoMaterial Tipo { get; set; }
        public Guid? ArquivoFileId { get; set; }
        public string? UrlExterna { get; set; }
        public string? Titulo { get; set; }
        public string? Descricao { get; set; }
        public int Ordem { get; set; }

        /// <summary>
        /// Reproducao de VIDEO pronta para a tela (CRI-009). Nulo = nao e video.
        /// O front nao decide nada: usa <see cref="VideoReproducaoDto.Fonte"/>.
        /// </summary>
        public VideoReproducaoDto? Video { get; set; }
    }

    /// <summary>
    /// Como tocar o video (CRI-009). <see cref="Fonte"/>:
    ///   Youtube -> <see cref="VideoReproducaoDto.VideoYoutubeId"/> (iframe do youtube-nocookie);
    ///   Arquivo -> <see cref="Url"/> (URL publica do FileId; player &lt;video&gt;);
    ///   Link    -> <see cref="Url"/> (externo, sem garantia de embed).
    /// </summary>
    public sealed class VideoReproducaoDto
    {
        public VideoFonte Fonte { get; set; }

        /// <summary>
        /// Id do YouTube. Nome sem "YouTubeId" de proposito: o JSON sai em
        /// camelCase e `YouTubeId` viraria `youTubeId` (o Y inicial e uma letra
        /// no meio do PascalCase) -- o front esperava `youtubeId` e recebia null.
        /// </summary>
        public string? VideoYoutubeId { get; set; }

        public string? Url { get; set; }
    }

    public sealed class AulaRequestDto
    {
        [Required]
        public Guid ClasseId { get; set; }

        [Required, MaxLength(200)]
        public string Titulo { get; set; } = string.Empty;

        [Required]
        public string Conteudo { get; set; } = string.Empty;

        [Required]
        public DateTime DataAula { get; set; }

        /// <summary>Carga da aula em HORAS (ex.: 1.5). Nula = nao informada.</summary>
        [Range(0, 999, ErrorMessage = "A carga horaria da aula deve estar entre 0 e 999 horas.")]
        public decimal? CargaHoraria { get; set; }

        /// <summary>
        /// True = a aula estreia na hora (visivel assim que publicada). False =
        /// so a partir de <see cref="DataEstreia"/>. Exatamente uma das duas.
        /// </summary>
        public bool EstreiaImediata { get; set; } = true;

        /// <summary>Data de estreia quando <see cref="EstreiaImediata"/> e false.</summary>
        public DateTime? DataEstreia { get; set; }

        /// <summary>
        /// Professores que dao ESTA aula (Usuario.Id). Precisam pertencer a equipe
        /// do curso (dono/co-atuantes/responsavel). Vazio = vale a equipe do curso.
        /// </summary>
        public List<Guid> ProfessorIds { get; set; } = new();

        /// <summary>Vazio = turma inteira (RN05). Usuario.Id (GUID) de cada aluno.</summary>
        public List<Guid> AlunosDestinatarios { get; set; } = new();

        public List<MaterialRequestDto> Materiais { get; set; } = new();

        /// <summary>
        /// Formulario da aula (prova/questionario), inserido junto com a aula.
        /// Nulo = sem formulario; na EDICAO, um formulario omitido/zerado REMOVE
        /// o formulario da aula (as respostas e notas caem junto).
        /// </summary>
        public FormularioAulaRequestDto? Formulario { get; set; }
    }

    public sealed class AulaDto
    {
        public Guid Id { get; set; }
        public Guid ClasseId { get; set; }
        public string ClasseNome { get; set; } = string.Empty;
        /// <summary>Curso da turma -- contexto para o calendario/lista.</summary>
        public Guid ProjetoId { get; set; }
        public string ProjetoNome { get; set; } = string.Empty;
        public string? ProjetoCor { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string Conteudo { get; set; } = string.Empty;
        public DateTime DataAula { get; set; }
        public decimal? CargaHoraria { get; set; }
        /// <summary>Estreia: imediata ou a partir de <see cref="DataEstreia"/>.</summary>
        public bool EstreiaImediata { get; set; }
        public DateTime? DataEstreia { get; set; }
        public bool Ativo { get; set; }
        public bool ParaTurmaInteira { get; set; }
        public List<Guid> AlunosDestinatarios { get; set; } = new();

        /// <summary>
        /// Professores da aula (dono/co-atuantes/responsavel, como o curso). Vazio =
        /// a aula nao tem autores explicitos e vale a equipe do curso.
        /// </summary>
        public List<ProfessorResumoDto> Professores { get; set; } = new();

        public List<MaterialDto> Materiais { get; set; } = new();

        /// <summary>
        /// Comentarios VISIVEIS para quem pediu (secao 4.2 do FEATURE: o detalhe
        /// traz "materiais e comentarios visiveis").
        ///
        /// A regra RN04 continua no servidor: para ALUNO a lista so contem
        /// Publico. So e preenchida no GET /api/aulas/{id}; na listagem fica
        /// vazia para nao carregar comentarios de N aulas sem necessidade.
        /// </summary>
        public List<ComentarioDto> Comentarios { get; set; } = new();

        /// <summary>
        /// Progresso do ALUNO que pediu (RN11): concluiu? nota? Nulo para
        /// ADMIN/PROFESSOR (eles nao concluem/avaliam). Preenchido so no detalhe.
        ///
        /// Na ficha do aluno (area do professor) este campo e preenchido com o
        /// progresso DAQUELE aluno, para o professor ver conclusao e atraso.
        /// </summary>
        public ProgressoAulaDto? Progresso { get; set; }

        /// <summary>
        /// Media das notas dos alunos (1..5) e quantos votaram. Visivel a todos
        /// que veem a aula: e o "rating" que o aluno/professor enxergam.
        /// </summary>
        public double MediaNotas { get; set; }
        public int QuantidadeAvaliacoes { get; set; }

        /// <summary>
        /// Formulario (prova/questionario) da aula. Preenchido na listagem e no
        /// detalhe; o GABARITO e a lista completa de respostas ficam no detalhe
        /// (<see cref="AulaFormularioDetalheDto"/>) e so para quem corrige.
        /// </summary>
        public FormularioAulaDto? Formulario { get; set; }
    }

    /// <summary>
    /// Detalhe da aula com o que so o GESTOR ve sobre o formulario: as respostas
    /// de cada aluno e as notas. O gabarito ja vem nas perguntas de
    /// <see cref="FormularioAulaDto"/> quando o escopo pode corrigir.
    /// </summary>
    public sealed class AulaFormularioDetalheDto
    {
        public Guid AulaId { get; set; }
        public string AulaTitulo { get; set; } = string.Empty;
        public FormularioAulaDto? Formulario { get; set; }
        /// <summary>Respostas de todos os alunos destinatarios que responderam.</summary>
        public List<RespostaFormularioPainelDto> Respostas { get; set; } = new();
        /// <summary>Alunos destinatarios que ainda nao responderam.</summary>
        public List<AlunoResumoDto> Pendentes { get; set; } = new();
    }

    /// <summary>
    /// Progresso de um aluno numa aula: marca "concluida" e, DEPOIS disso,
    /// vota com 1..5 estrelas (RN11).
    /// </summary>
    public sealed class ProgressoAulaDto
    {
        public bool Concluida { get; set; }
        public DateTime? ConcluidaEm { get; set; }
        public int? Nota { get; set; }
        public DateTime? AvaliadaEm { get; set; }

        /// <summary>A nota so pode ser dada depois de concluir.</summary>
        public bool PodeAvaliar => Concluida;
    }

    /// <summary>Corpo do POST de avaliacao (RN11).</summary>
    public sealed class AvaliarAulaRequestDto
    {
        [Range(1, 5, ErrorMessage = "A nota deve ser de 1 a 5 estrelas.")]
        public int Nota { get; set; }
    }

    // =========================================================================
    // FORMULARIO DA AULA (prova/questionario) + NOTA OPCIONAL
    // =========================================================================
    /// <summary>Pergunta como o professor a cadastra (junto com a aula).</summary>
    public sealed class PerguntaFormularioRequestDto
    {
        [Required, MaxLength(500)]
        public string Enunciado { get; set; } = string.Empty;

        /// <summary>Texto | Textarea | Numerico | Radio (JSON aceita nome ou numero).</summary>
        public TipoPergunta Tipo { get; set; }

        /// <summary>Gabarito do tipo Numerico (opcional; sem ele, correcao manual).</summary>
        [MaxLength(100)]
        public string? RespostaEsperada { get; set; }

        /// <summary>Opcoes do Radio, em ordem. A que tiver <c>Correta = true</c> vale nota.</summary>
        public List<OpcaoFormularioRequestDto> Opcoes { get; set; } = new();
    }

    public sealed class OpcaoFormularioRequestDto
    {
        [Required, MaxLength(500)]
        public string Texto { get; set; } = string.Empty;

        public bool Correta { get; set; }
    }

    /// <summary>
    /// Formulario da aula, inserido no MESMO corpo do criar/editar aula. Nulo =
    /// a aula nao tem (ou deixa de ter) formulario.
    /// </summary>
    public sealed class FormularioAulaRequestDto
    {
        /// <summary>Nota maxima que o professor pode lancar (nula = so a nota crua).</summary>
        [Range(0, 9999, ErrorMessage = "A nota maxima deve estar entre 0 e 9999.")]
        public decimal? NotaMaxima { get; set; }

        public List<PerguntaFormularioRequestDto> Perguntas { get; set; } = new();
    }

    public sealed class OpcaoFormularioDto
    {
        public Guid Id { get; set; }
        public string Texto { get; set; } = string.Empty;
        /// <summary>So chega para quem PODE corrigir (professor/ADMIN).</summary>
        public bool Correta { get; set; }
    }

    public sealed class PerguntaFormularioDto
    {
        public Guid Id { get; set; }
        public string Enunciado { get; set; } = string.Empty;
        public TipoPergunta Tipo { get; set; }
        public int Ordem { get; set; }
        /// <summary>Gabarito do Numerico; so chega para quem PODE corrigir.</summary>
        public string? RespostaEsperada { get; set; }
        public List<OpcaoFormularioDto> Opcoes { get; set; } = new();
    }

    /// <summary>
    /// Formulario como o aluno o VE e RESPONDE. Nao traz gabarito (Correta /
    /// RespostaEsperada): o aluno so recebe o proprio resultado.
    /// </summary>
    public sealed class FormularioAulaDto
    {
        public Guid Id { get; set; }
        public decimal? NotaMaxima { get; set; }
        public bool Ativo { get; set; }
        public List<PerguntaFormularioDto> Perguntas { get; set; } = new();

        /// <summary>Resposta do ALUNO que pediu; nulo para professor/ADMIN.</summary>
        public RespostaFormularioDto? MinhaResposta { get; set; }
    }

    /// <summary>
    /// Resposta do aluno ao formulario. <see cref="Nota"/> e OPCIONAL (o
    /// professor pode lancar ou nao) e, para o aluno, so aparece DEPOIS de
    /// lancada.
    /// </summary>
    public sealed class RespostaFormularioDto
    {
        public Guid AlunoId { get; set; }
        public string AlunoNome { get; set; } = string.Empty;
        public DateTime? RespondidaEm { get; set; }
        public decimal? Nota { get; set; }
        public DateTime? LancadaEm { get; set; }
        public List<RespostaItemDto> Itens { get; set; } = new();
    }

    public sealed class RespostaItemDto
    {
        public Guid PerguntaId { get; set; }
        public string? ValorTexto { get; set; }
        public decimal? ValorNumero { get; set; }
        public Guid? OpcaoId { get; set; }
        /// <summary>
        /// Acertou pela correcao automatica (Radio/Numerico). Nulo = correcao
        /// manual (Texto/Textarea) ou pergunta sem gabarito. So descreve: a nota
        /// lancada continua sendo a do professor.
        /// </summary>
        public bool? RespondidaCorretamente { get; set; }
    }

    /// <summary>Corpo do POST de resposta do aluno (uma entrada por pergunta).</summary>
    public sealed class ResponderFormularioRequestDto
    {
        public List<RespostaItemRequestDto> Itens { get; set; } = new();
    }

    public sealed class RespostaItemRequestDto
    {
        public Guid PerguntaId { get; set; }
        public string? ValorTexto { get; set; }
        public decimal? ValorNumero { get; set; }
        public Guid? OpcaoId { get; set; }
    }

    /// <summary>Nota lancada pelo professor para UM aluno. Nula = remove a nota.</summary>
    public sealed class LancarNotaRequestDto
    {
        [Range(0, 9999, ErrorMessage = "A nota deve estar entre 0 e 9999.")]
        public decimal? Nota { get; set; }
    }

    /// <summary>Linha da tela de correcao: aluno, resposta e nota.</summary>
    public sealed class RespostaFormularioPainelDto
    {
        public Guid AlunoId { get; set; }
        public string AlunoNome { get; set; } = string.Empty;
        public DateTime? RespondidaEm { get; set; }
        public decimal? Nota { get; set; }
        public DateTime? LancadaEm { get; set; }
        public int Acertos { get; set; }
        public int TotalCorrigiveis { get; set; }
        public List<RespostaItemDto> Itens { get; set; } = new();
    }

    public sealed class EventoCalendarioDto
    {
        public Guid AulaId { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public DateTime DataAula { get; set; }
        public Guid ClasseId { get; set; }

        // Contexto para o calendario nao precisar abrir a aula para saber o que e.
        public string ClasseNome { get; set; } = string.Empty;
        public Guid ProjetoId { get; set; }
        public string ProjetoNome { get; set; } = string.Empty;
        public string? ProjetoCor { get; set; }
        public decimal? CargaHoraria { get; set; }
        public int QuantidadeMateriais { get; set; }
        public List<string> Professores { get; set; } = new();
        public bool ParaTurmaInteira { get; set; }
    }

    // =========================================================================
    // COMENTARIO
    // =========================================================================
    public sealed class ComentarioRequestDto
    {
        [Required, MaxLength(2000)]
        public string Texto { get; set; } = string.Empty;

        /// <summary>
        /// Ignorado quando o autor e ALUNO: o servico forca Publico (RN03) e
        /// responde 403 se o aluno pedir Privado -- silencio aqui esconderia
        /// do cliente que o comentario nao saiu como ele pediu.
        /// </summary>
        public VisibilidadeComentario Visibilidade { get; set; } = VisibilidadeComentario.Publico;
    }

    public sealed class ComentarioDto
    {
        public Guid Id { get; set; }
        public Guid AutorId { get; set; }
        public string AutorNome { get; set; } = string.Empty;
        public string Texto { get; set; } = string.Empty;
        public VisibilidadeComentario Visibilidade { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public sealed class ComentarioAlunoDto
    {
        public Guid Id { get; set; }
        public Guid AlunoId { get; set; }
        public Guid AutorId { get; set; }
        public string AutorNome { get; set; } = string.Empty;
        public string Texto { get; set; } = string.Empty;
        public VisibilidadeComentario Visibilidade { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public sealed class AlunoDetalheDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Telefone { get; set; }

        /// <summary>fileId da foto de perfil na Storage API (nulo = sem foto).</summary>
        public string? FotoFileId { get; set; }

        public List<ClasseDto> Classes { get; set; } = new();
        public List<AulaDto> Aulas { get; set; } = new();
        public List<ComentarioAlunoDto> Comentarios { get; set; } = new();
    }

    // =========================================================================
    // USUARIO (cadastro/edicao pelo ADMIN)
    // =========================================================================
    public sealed class UsuarioRequestDto
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [Required, MaxLength(200), EmailAddress]
        public string Email { get; set; } = string.Empty;

        /// <summary>Obrigatoria na CRIACAO; na EDICAO e opcional (vazio = mantem).</summary>
        [MinLength(8)]
        public string? Senha { get; set; }

        /// <summary>PROFESSOR | ALUNO (ADMIN nao e criado/editado por esta rota).</summary>
        [Required]
        public string Perfil { get; set; } = "ALUNO";

        [MaxLength(30)]
        public string? Telefone { get; set; }

        /// <summary>
        /// fileId da foto na Storage API (RN07). O binario nao passa por aqui --
        /// o frontend envia para a Storage e manda so o id. Nulo = sem foto.
        /// </summary>
        [MaxLength(100)]
        public string? FotoFileId { get; set; }

        /// <summary>
        /// Projetos (cursos) do ALUNO. Obrigatorio ao menos UM quando o perfil e
        /// ALUNO -- um aluno sem curso nao tem escopo na plataforma.
        /// </summary>
        public List<Guid> ProjetoIds { get; set; } = new();
    }

    public sealed class UsuarioProjetoDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
    }

    public sealed class UsuarioDto
    {
        /// <summary>Usuario.Id (GUID) -- o mesmo id que identifica o dono dos arquivos.</summary>
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Perfil { get; set; } = string.Empty;
        public string? Telefone { get; set; }
        public string? FotoFileId { get; set; }
        public bool Ativo { get; set; }
        public List<UsuarioProjetoDto> Projetos { get; set; } = new();
    }

    // PERFIL (o proprio usuario)
    // =========================================================================
    /// <summary>Edicao do proprio perfil: apenas nome e foto (RN02 - o id vem do token).</summary>
    public sealed class MeuPerfilRequestDto
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        /// <summary>fileId da foto na Storage API; nulo remove a foto.</summary>
        [MaxLength(100)]
        public string? FotoFileId { get; set; }
    }

    public sealed class MeuPerfilDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Perfil { get; set; } = string.Empty;
        public string? Telefone { get; set; }
        public string? FotoFileId { get; set; }
    }

    // =========================================================================
    // RESPOSTA PADRAO (igual ao balcao-Intelligence)
    // =========================================================================
    public sealed class BaseResponseDto
    {
        public string Message { get; set; } = string.Empty;
        public int StatusCode { get; set; }
        public bool IsSuccess { get; set; }
        public object? JsonObject { get; set; }
    }
}

namespace ClassRoomIntelligence.Application.Dtos
{
    // =========================================================================
    // AUDITORIA (RN09)
    // =========================================================================
    /// <summary>Linha da trilha de auditoria, como o ADMIN a consulta.</summary>
    public sealed class AuditoriaDto
    {
        public Guid Id { get; set; }
        public DateTime? Data { get; set; }
        public Guid? UsuarioId { get; set; }
        public string? UsuarioEmail { get; set; }
        public string Perfil { get; set; } = string.Empty;
        public string Metodo { get; set; } = string.Empty;
        public string Caminho { get; set; } = string.Empty;
        public int StatusCode { get; set; }
        public string? Recurso { get; set; }
        public Guid? RecursoId { get; set; }
        public string? Detalhe { get; set; }
        public string? Ip { get; set; }
    }

    // =========================================================================
    // CONVERSA (RN08) - inicio de chat por WhatsApp
    // =========================================================================
    public sealed class ConversaRequestDto
    {
        /// <summary>Mensagem inicial. Opcional: sem ela vai um texto padrao.</summary>
        [MaxLength(1000)]
        public string? Mensagem { get; set; }
    }

    public sealed class ConversaResponseDto
    {
        /// <summary>Id do item na outbox (fila de envio).</summary>
        public Guid MensagemId { get; set; }
        public Guid AlunoId { get; set; }
        public string AlunoNome { get; set; } = string.Empty;
        public string Telefone { get; set; } = string.Empty;
        public string Mensagem { get; set; } = string.Empty;

        /// <summary>PENDENTE | ENVIADA | FALHA. Sem dispatcher ativo, fica PENDENTE.</summary>
        public string Situacao { get; set; } = "PENDENTE";
    }
}

namespace ClassRoomIntelligence.Application.Dtos
{
    // =========================================================================
    // DASHBOARD (CRI-010)
    // =========================================================================
    // Regra de ouro do painel: cada numero responde a UMA pergunta de decisao
    // ("preciso agir agora?") e e CALCULADO, nunca digitado. Por isso as datas
    // de "hoje" e "daqui a 7 dias" sao as do SERVIDOR (UTC), e todas as
    // agregoes sao feitas no SQL (COUNT/AVG/SUM) -- o painel nao carrega
    // entidades na memoria.
    // =========================================================================

    /// <summary>
    /// Painel do usuario logado. PROFESSOR recebe o bloco dos SEUS cursos;
    /// ADMIN recebe o dos seus cursos E o da escola inteira (Escola != null).
    /// </summary>
    public sealed class DashboardDto
    {
        public string Perfil { get; set; } = string.Empty;
        public DateTime GeradoEm { get; set; }

        /// <summary>Meus cursos (professor/ADMIN). Nulo se nao houver vinculo de professor.</summary>
        public DashboardProfessorDto? Professor { get; set; }

        /// <summary>Visao da escola inteira. So para ADMIN.</summary>
        public DashboardEscolaDto? Escola { get; set; }
    }

    /// <summary>Par de (rotulo, quantidade) para os graficos de barra horizontal.</summary>
    public sealed class ContagemDto
    {
        public string Rotulo { get; set; } = string.Empty;
        public int Quantidade { get; set; }
    }

    /// <summary>
    /// Taxa de conclusao das AULAS PASSADAS: quantas ja tiveram pelo menos um
    /// aluno concluindo, de quantas ja aconteceram. O denominador e a AULA (e
    /// nao a linha de progresso): sem nenhum progresso registrado, "0 de 0"
    /// nao dizia nada -- visto na tela.
    /// </summary>
    public sealed class ConclusaoDto
    {
        public int Concluidas { get; set; }
        public int Total { get; set; }
        public double Percentual => Total == 0 ? 0 : Math.Round(Concluidas * 100d / Total, 1);
    }

    /// <summary>Curso do professor com as metricas que pedem decisao.</summary>
    public sealed class CursoPainelDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Categoria { get; set; }
        public bool Ativo { get; set; }

        /// <summary>Aluno responsavel apontado pelo ADMIN (null = o dono).</summary>
        public string? ResponsavelNome { get; set; }

        public int QuantidadeTurmas { get; set; }
        public int QuantidadeAlunos { get; set; }
        public int QuantidadeAulas { get; set; }

        /// <summary>Aulas da semana que vem (hoje..+7) -- o que esta por vir.</summary>
        public int AulasProximas { get; set; }

        /// <summary>Aulas com data no PASSADO que nenhum aluno concluiu nem comentou: conteudo afogado.</summary>
        public int AulasSemEngajamento { get; set; }

        public double MediaAvaliacao { get; set; }
        public int QuantidadeAvaliacoes { get; set; }
        public ConclusaoDto Conclusao { get; set; } = new();
    }

    /// <summary>Aluno sob o professor, com o que decide acompanhamento.</summary>
    public sealed class AlunoPainelDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Telefone { get; set; }

        /// <summary>Quantas aulas do professor este aluno JA podia ver.</summary>
        public int AulasDisponiveis { get; set; }
        public int Concluidas { get; set; }
        public int EmAtraso { get; set; }

        /// <summary>0..100 (concluidas / aulas disponiveis).</summary>
        public double PercentualConclusao => AulasDisponiveis == 0 ? 0 : Math.Round(Concluidas * 100d / AulasDisponiveis, 1);

        /// <summary>Media das estrelas que ele deu (0 = nunca avaliou).</summary>
        public double MediaNotas { get; set; }
        public int Avaliacoes { get; set; }

        /// <summary>Aluno sem nenhuma conclusao de um conjunto com aulas disponiveis.</summary>
        public bool SemProgresso => AulasDisponiveis > 0 && Concluidas == 0;
    }

    /// <summary>Item acionavel: "o que fazer agora", com o destino da tela.</summary>
    public sealed class DecisaoDto
    {
        /// <summary>ALTA | MEDIA | BAIXA.</summary>
        public string Prioridade { get; set; } = "MEDIA";
        public string Titulo { get; set; } = string.Empty;
        public string Detalhe { get; set; } = string.Empty;
        /// <summary>Rota do frontend (ex.: /app/aulas) e o texto do botao.</summary>
        public string Rota { get; set; } = string.Empty;
        public string Acao { get; set; } = "Ver";
    }

    /// <summary>Bloco do professor: os SEUS cursos, alunos e numeros somados.</summary>
    public sealed class DashboardProfessorDto
    {
        public int QuantidadeCursos { get; set; }
        public int Turmas { get; set; }
        public int Alunos { get; set; }
        public int Aulas { get; set; }

        /// <summary>Aulas de hoje em diante (todas as turmas dos meus cursos).</summary>
        public int AulasProximas { get; set; }
        /// <summary>Aulas HOJE (o que acontece agora).</summary>
        public int AulasHoje { get; set; }
        /// <summary>Aulas passadas que ninguem concluiu nem comentou.</summary>
        public int AulasSemEngajamento { get; set; }
        /// <summary>Aulas com data passada e zero alunos que concluiram.</summary>
        public int AulasSemConclusao { get; set; }

        public double MediaAvaliacao { get; set; }
        public int QuantidadeAvaliacoes { get; set; }
        public ConclusaoDto Conclusao { get; set; } = new();

        /// <summary>Alunos com aula disponivel e nenhuma conclusao -- o \"quem sumiu\".</summary>
        public int AlunosSemProgresso { get; set; }

        /// <summary>Lista de decisoes (ordenada por prioridade).</summary>
        public List<DecisaoDto> Decisoes { get; set; } = new();

        /// <summary>Ranking de cursos (o que esta em risco primeiro).</summary>
        public List<CursoPainelDto> Cursos { get; set; } = new();

        /// <summary>Alunos em risco (sem progresso / em atraso), do maior risco para o menor.</summary>
        public List<AlunoPainelDto> AlunosEmRisco { get; set; } = new();

        /// <summary>Proximas aulas (hoje em diante) para o "o que vem agora".</summary>
        public List<AulaPainelDto> ProximasAulas { get; set; } = new();

        /// <summary>Distribuicao de conclusao das aulas passadas (Concluida / Parcial / Sem conclusao).</summary>
        public List<ContagemDto> SituacaoDasAulas { get; set; } = new();
    }

    public sealed class AulaPainelDto
    {
        public Guid Id { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string CursoNome { get; set; } = string.Empty;
        public string ClasseNome { get; set; } = string.Empty;
        public DateTime DataAula { get; set; }
        public int Concluidas { get; set; }
        public int Destinatarios { get; set; }
    }

    /// <summary>Bloco da escola inteira (ADMIN).</summary>
    public sealed class DashboardEscolaDto
    {
        public int Professores { get; set; }
        public int Alunos { get; set; }
        public int QuantidadeCursos { get; set; }
        public int Turmas { get; set; }
        public int Aulas { get; set; }

        /// <summary>Usuarios ativos x inativos (o ADMIN decide sobre contas).</summary>
        public int UsuariosAtivos { get; set; }
        public int UsuariosInativos { get; set; }

        /// <summary>Alunos ativos sem NENHUM curso (fora do escopo da plataforma).</summary>
        public int AlunosSemCurso { get; set; }

        /// <summary>Alunos sem telefone (WhatsApp nao alcança).</summary>
        public int AlunosSemTelefone { get; set; }

        public int AulasProximas { get; set; }
        public int AulasHoje { get; set; }
        public int AulasSemEngajamento { get; set; }
        public double MediaAvaliacao { get; set; }
        public ConclusaoDto Conclusao { get; set; } = new();

        /// <summary>Cursos do catalogo por categoria (top 10) -- onde a oferta se concentra.</summary>
        public List<ContagemDto> CursosPorCategoria { get; set; } = new();

        /// <summary>Alunos por curso (top 10) -- onde esta a base.</summary>
        public List<ContagemDto> AlunosPorCurso { get; set; } = new();

        /// <summary>Aulas por professor (da aula) -- quem esta carregando o conteudo.</summary>
        public List<ContagemDto> AulasPorProfessor { get; set; } = new();

        public List<DecisaoDto> Decisoes { get; set; } = new();

        /// <summary>Escritas do dia na trilha de auditoria (RN09): atividade recente.</summary>
        public int EscritasHoje { get; set; }

        /// <summary>Ultimas escritas (5), para o ADMIN ver o que mudou.</summary>
        public List<AuditoriaDto> UltimasEscritas { get; set; } = new();
    }
}

namespace ClassRoomIntelligence.Application.Dtos
{
    // =========================================================================
    // DOSSIE VOCAL (CRI-012) -- formulario DINAMICO de acompanhamento vocal
    // =========================================================================
    // Nada aqui e um campo fixo do formulario: as SECOES, os ITENS (parametros)
    // e os CONJUNTOS (colunas: Inicial, 30 dias...) sao CATALOGO editavel pelo
    // gestor. O frontend monta a grade a partir do catalogo e o valor de cada
    // celula vai em Respostas. Ver docs/user-stories/CRI-012-dossie-vocal.md.

    /// <summary>Conjunto de parametros = UMA COLUNA da grade (ex.: "Inicial").</summary>
    public sealed class DossieConjuntoDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public int Ordem { get; set; }
    }

    public sealed class DossieConjuntoRequestDto
    {
        [Required, MaxLength(80)]
        public string Nome { get; set; } = string.Empty;

        /// <summary>Nulo = vai para o fim da grade.</summary>
        public int? Ordem { get; set; }
    }

    /// <summary>Parametro (linha) de uma secao da dossie.</summary>
    public sealed class DossieItemDto
    {
        public Guid Id { get; set; }
        public Guid SecaoId { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Descricao { get; set; }
        /// <summary>Valores sugeridos do autocomplete (vazio = texto livre).</summary>
        public List<string> Sugestoes { get; set; } = new();
        public int Ordem { get; set; }
    }

    public sealed class DossieItemRequestDto
    {
        [Required]
        public Guid SecaoId { get; set; }

        [Required, MaxLength(200)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>Sugestoes do autocomplete, separadas por virgula (opcional).</summary>
        [MaxLength(2000)]
        public string? Sugestoes { get; set; }

        public int? Ordem { get; set; }
    }

    /// <summary>Secao da dossie (ex.: "2. Evolucao dos parametros vocais").</summary>
    public sealed class DossieSecaoDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Descricao { get; set; }
        /// <summary>ESCALA | MEDIDAS | REGISTROS | SESSOES.</summary>
        public string Tipo { get; set; } = "ESCALA";
        public int Ordem { get; set; }
        public List<DossieItemDto> Itens { get; set; } = new();
    }

    public sealed class DossieSecaoRequestDto
    {
        /// <summary>Tipo dono da secao; nulo = VOCAL.</summary>
        public Guid? DossieTipoId { get; set; }

        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>ESCALA | MEDIDAS | REGISTROS (SESSOES tem rota propria).</summary>
        [MaxLength(20)]
        public string Tipo { get; set; } = "ESCALA";

        public int? Ordem { get; set; }
    }

    /// <summary>
    /// Catalogo completo do formulario: o frontend NAO conhece as secoes nem os
    /// parametros -- ele desenha o que vier daqui. Inclui tambem as listas que
    /// antes eram fixas no documento (classificacao vocal e autoavaliacao).
    /// </summary>
    public sealed class DossieCatalogoDto
    {
        /// <summary>Tipo dono do catalogo (VOCAL; nulo = tipo VOCAL).</summary>
        public Guid? DossieTipoId { get; set; }
        public string? TipoCodigo { get; set; }
        public string? TipoNome { get; set; }
        public List<DossieConjuntoDto> Conjuntos { get; set; } = new();
        public List<DossieSecaoDto> Secoes { get; set; } = new();
        public List<string> ClassificacoesVocais { get; set; } = new();
        public List<string> PerguntasAutoavaliacao { get; set; } = new();
        /// <summary>Escala pedagogica (texto de apoio da secao ESCALA).</summary>
        public string EscalaPedagogica { get; set; } = string.Empty;
    }

    /// <summary>Valor de UMA celula da grade (conjunto x item).</summary>
    public sealed class DossieRespostaDto
    {
        public Guid SecaoId { get; set; }
        public Guid? ItemId { get; set; }
        public string ItemNome { get; set; } = string.Empty;
        public Guid ConjuntoId { get; set; }
        public string? Valor { get; set; }
    }

    public sealed class DossieRespostaRequestDto
    {
        public Guid SecaoId { get; set; }
        public Guid? ItemId { get; set; }
        [MaxLength(200)]
        public string? ItemNome { get; set; }
        public Guid ConjuntoId { get; set; }
        [MaxLength(500)]
        public string? Valor { get; set; }
    }

    /// <summary>Linha do acompanhamento por sessao/aula (secao 6).</summary>
    public sealed class DossieSessaoDto
    {
        public Guid Id { get; set; }
        public DateTime? Data { get; set; }
        public string? ObjetivoAula { get; set; }
        public string? ExerciciosAplicados { get; set; }
        public string? RespostaVocal { get; set; }
        public string? Orientacoes { get; set; }
        public int Ordem { get; set; }
    }

    public sealed class DossieSessaoRequestDto
    {
        public DateTime? Data { get; set; }
        [MaxLength(200)]
        public string? ObjetivoAula { get; set; }
        [MaxLength(500)]
        public string? ExerciciosAplicados { get; set; }
        [MaxLength(500)]
        public string? RespostaVocal { get; set; }
        [MaxLength(500)]
        public string? Orientacoes { get; set; }
    }

    /// <summary>Dossie completo de um aluno (cabecalho + grade + sessoes).</summary>
    public sealed class DossieVocalDto
    {
        public Guid Id { get; set; }
        public Guid AlunoId { get; set; }
        public string AlunoNome { get; set; } = string.Empty;
        public string AlunoEmail { get; set; } = string.Empty;
        public Guid ProjetoId { get; set; }
        public string ProjetoNome { get; set; } = string.Empty;
        public string? ProjetoCategoria { get; set; }
        /// <summary>Tipo do dossie (VOCAL...), com o titulo do documento.</summary>
        public Guid? DossieTipoId { get; set; }
        public string TipoCodigo { get; set; } = string.Empty;
        public string TipoNome { get; set; } = string.Empty;
        public string? TituloDocumento { get; set; }
        public bool PodeEditar { get; set; }

        // 1. Identificacao do cantor
        public string? Nome { get; set; }
        public string? Idade { get; set; }
        public DateTime? DataAvaliacao { get; set; }
        public string? ExperienciaMusical { get; set; }
        public string? EstiloMusical { get; set; }
        public string? DificuldadeRelatada { get; set; }
        public string? ObjetivosVocais { get; set; }
        public string? ClassificacaoVocal { get; set; }
        public string? ClassificacaoVocalOutra { get; set; }
        public string? TimbrePassagem { get; set; }
        public DateTime? Reavaliacao30 { get; set; }
        public DateTime? Reavaliacao60 { get; set; }
        public DateTime? Reavaliacao90 { get; set; }

        // 4. Autoavaliacao do cantor
        public string? AutoSenteFacilidade { get; set; }
        public string? AutoReducaoEsforco { get; set; }
        public string? AutoCansaco { get; set; }
        public string? AutoNotasMaisConforto { get; set; }
        public string? AutoSegurancaRepertorio { get; set; }

        // 5. Sintese e planejamento
        public string? PrincipaisAvancos { get; set; }
        public string? PontosADesenvolver { get; set; }
        public string? MetasProximoPeriodo { get; set; }
        public string? ObservacoesAdicionais { get; set; }
        public string? PeriodoAcompanhamento { get; set; }

        public List<DossieRespostaDto> Respostas { get; set; } = new();
        public List<DossieSessaoDto> Sessoes { get; set; } = new();
        public DateTime? CreatedAt { get; set; }
        public DateTime? AtualizadoEm { get; set; }
    }

    /// <summary>Corpo do PUT: cabecalho + grade inteira (upsert das celulas).</summary>
    public sealed class DossieVocalRequestDto
    {
        [MaxLength(150)]
        public string? Nome { get; set; }
        [MaxLength(10)]
        public string? Idade { get; set; }
        public DateTime? DataAvaliacao { get; set; }
        [MaxLength(200)]
        public string? ExperienciaMusical { get; set; }
        [MaxLength(200)]
        public string? EstiloMusical { get; set; }
        [MaxLength(500)]
        public string? DificuldadeRelatada { get; set; }
        [MaxLength(500)]
        public string? ObjetivosVocais { get; set; }
        [MaxLength(60)]
        public string? ClassificacaoVocal { get; set; }
        [MaxLength(100)]
        public string? ClassificacaoVocalOutra { get; set; }
        [MaxLength(500)]
        public string? TimbrePassagem { get; set; }
        public DateTime? Reavaliacao30 { get; set; }
        public DateTime? Reavaliacao60 { get; set; }
        public DateTime? Reavaliacao90 { get; set; }
        [MaxLength(2000)]
        public string? AutoSenteFacilidade { get; set; }
        [MaxLength(2000)]
        public string? AutoReducaoEsforco { get; set; }
        [MaxLength(2000)]
        public string? AutoCansaco { get; set; }
        [MaxLength(2000)]
        public string? AutoNotasMaisConforto { get; set; }
        [MaxLength(2000)]
        public string? AutoSegurancaRepertorio { get; set; }
        [MaxLength(4000)]
        public string? PrincipaisAvancos { get; set; }
        [MaxLength(4000)]
        public string? PontosADesenvolver { get; set; }
        [MaxLength(4000)]
        public string? MetasProximoPeriodo { get; set; }
        [MaxLength(4000)]
        public string? ObservacoesAdicionais { get; set; }
        [MaxLength(100)]
        public string? PeriodoAcompanhamento { get; set; }

        public List<DossieRespostaRequestDto> Respostas { get; set; } = new();
    }

    // =========================================================================
    // TIPO DE DOSSIE (CRI-012) -- o menu "Dossie" e generico
    // =========================================================================
    /// <summary>
    /// Tipo de dossie. Hoje so VOCAL (Ficha de Evolucao Vocal), mas o sistema
    /// permite cadastrar outros (ex.: TECLADO). Um tipo diz qual CATEGORIA DE
    /// CURSO o libera; Disponivel=false = cadastrado, mas ainda sem formulario
    /// proprio (nao aparece na escolha do Novo dossie).
    /// </summary>
    public sealed class DossieTipoDto
    {
        public Guid Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nome { get; set; } = string.Empty;
        public string? TituloDocumento { get; set; }
        public string? Descricao { get; set; }
        public string CategoriaCurso { get; set; } = string.Empty;
        public bool Disponivel { get; set; }
        public int Ordem { get; set; }
        public bool Ativo { get; set; }
        /// <summary>Quantas sessoes (secoes) e itens o formulario do tipo tem hoje.</summary>
        public int QuantidadeSecoes { get; set; }
        public int QuantidadeItens { get; set; }
    }

    public class DossieTipoRequestDto
    {
        [Required, MaxLength(40)]
        public string Codigo { get; set; } = string.Empty;
        [Required, MaxLength(120)]
        public string Nome { get; set; } = string.Empty;
        [MaxLength(200)]
        public string? TituloDocumento { get; set; }
        [MaxLength(300)]
        public string? Descricao { get; set; }
        [Required, MaxLength(60)]
        public string CategoriaCurso { get; set; } = string.Empty;
        public bool Disponivel { get; set; } = true;
        public int? Ordem { get; set; }
    }

    // =========================================================================
    // FORMULARIO DO TIPO DE DOSSIE (CRI-013) -- secoes e itens LIVRES
    // =========================================================================
    /// <summary>
    /// Um ITEM (linha/campo) que o gestor digita para uma secao do formulario
    /// de um tipo. Tudo e livre: nome, descricao (instrucao) e sugestoes do
    /// autocomplete. O nome e obrigatorio; o resto e opcional.
    /// </summary>
    public sealed class DossieFormularioItemRequestDto
    {
        [Required, MaxLength(200)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>Sugestoes do autocomplete, separadas por virgula (opcional).</summary>
        [MaxLength(2000)]
        public string? Sugestoes { get; set; }
    }

    /// <summary>
    /// Uma SESSAO (secao) do formulario. O nome e o titulo que aparece no
    /// documento ("1. Identificacao do cantor" e so um exemplo; o gestor nomeia
    /// livremente). <see cref="Tipo"/> define como os itens sao EXPOSTOS:
    ///   ESCALA    -> grade 1..5 / N/A centrada na escala pedagogica;
    ///   MEDIDAS   -> grade de valor livre (texto/numero);
    ///   REGISTROS -> registros (grave/aguda) com oitava.
    /// </summary>
    public sealed class DossieFormularioSecaoRequestDto
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>ESCALA | MEDIDAS | REGISTROS. Vazio = MEDIDAS.</summary>
        [MaxLength(20)]
        public string? Tipo { get; set; }

        public List<DossieFormularioItemRequestDto> Itens { get; set; } = new();
    }

    /// <summary>So o FORMULARIO (secoes e itens) de um tipo existente.</summary>
    public sealed class DossieFormularioRequestDto
    {
        public List<DossieFormularioSecaoRequestDto> Secoes { get; set; } = new();
    }

    /// <summary>Corpo do POST de tipo COMPLETO: dados do tipo + formulario.</summary>
    public sealed class DossieTipoComFormularioRequestDto : DossieTipoRequestDto
    {
        public List<DossieFormularioSecaoRequestDto> Secoes { get; set; } = new();
    }

    /// <summary>Corpo do POST (criar dossie de um aluno num curso).</summary>
    public sealed class DossieVocalCriarRequestDto
    {
        [Required]
        public Guid AlunoId { get; set; }

        [Required]
        public Guid ProjetoId { get; set; }

        /// <summary>
        /// Tipo de dossie escolhido. Nulo = o tipo unico disponivel para a
        /// categoria do curso (hoje: VOCAL para curso de canto).
        /// </summary>
        public Guid? DossieTipoId { get; set; }
    }

    /// <summary>Linha da listagem de dossies.</summary>
    public sealed class DossieResumoDto
    {
        public Guid Id { get; set; }
        public Guid AlunoId { get; set; }
        public string AlunoNome { get; set; } = string.Empty;
        public Guid ProjetoId { get; set; }
        public string ProjetoNome { get; set; } = string.Empty;
        /// <summary>Tipo do dossie (VOCAL, TECLADO...).</summary>
        public Guid? DossieTipoId { get; set; }
        public string TipoCodigo { get; set; } = string.Empty;
        public string TipoNome { get; set; } = string.Empty;
        public DateTime? DataAvaliacao { get; set; }
        public string? ClassificacaoVocal { get; set; }
        public DateTime? AtualizadoEm { get; set; }
        public int QuantidadeSessoes { get; set; }
    }

    /// <summary>
    /// Situacao do aluno na area do dossie (GET /api/dossies-vocais/aluno/{id}):
    /// quais OPCOES (tipo de dossie x curso) estao liberadas para ele e se ja
    /// existe dossie em cada uma.
    /// </summary>
    public sealed class DossieAlunoDisponibilidadeDto
    {
        public Guid AlunoId { get; set; }
        public string AlunoNome { get; set; } = string.Empty;

        /// <summary>True quando o aluno tem ao menos uma opcao (tipo x curso).</summary>
        public bool DossieLiberado { get; set; }

        /// <summary>Opcoes liberadas: tipo de dossie x curso do aluno.</summary>
        public List<DossieOpcaoDto> Opcoes { get; set; } = new();

        /// <summary>Compatibilidade: cursos de canto do aluno (opcoes do tipo VOCAL).</summary>
        public List<DossieCursoCantoDto> CursosCanto { get; set; } = new();
    }

    /// <summary>Uma opcao de "Novo dossie": tipo de dossie + curso que o libera.</summary>
    public sealed class DossieOpcaoDto
    {
        public Guid DossieTipoId { get; set; }
        public string TipoCodigo { get; set; } = string.Empty;
        public string TipoNome { get; set; } = string.Empty;
        public string? TituloDocumento { get; set; }
        public Guid ProjetoId { get; set; }
        public string ProjetoNome { get; set; } = string.Empty;
        public string? ProjetoCategoria { get; set; }
        /// <summary>Id do dossie ja criado para esta opcao (aluno, curso, tipo); nulo = criar.</summary>
        public Guid? DossieId { get; set; }
    }

    public sealed class DossieCursoCantoDto
    {
        public Guid ProjetoId { get; set; }
        public string ProjetoNome { get; set; } = string.Empty;
        public string? Categoria { get; set; }
        /// <summary>Id do dossie ja criado para este par (aluno, curso); nulo = ainda nao criado.</summary>
        public Guid? DossieId { get; set; }
    }
}

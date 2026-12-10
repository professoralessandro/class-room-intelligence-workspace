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
    public sealed class ClasseRequestDto
    {
        [Required]
        public Guid ProjetoId { get; set; }

        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Ano { get; set; }

        [MaxLength(20)]
        public string? Semestre { get; set; }
    }

    public sealed class ClasseDto
    {
        public Guid Id { get; set; }
        public Guid ProjetoId { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Ano { get; set; }
        public string? Semestre { get; set; }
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

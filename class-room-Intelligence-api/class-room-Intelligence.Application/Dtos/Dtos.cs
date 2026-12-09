#region REFERENCES
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using System.ComponentModel.DataAnnotations;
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

        // NAO existe ProfessorId aqui de proposito (RN02). O dono vem do token;
        // um campo no DTO seria um IDOR esperando para acontecer.
    }

    public sealed class ProjetoDto
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Descricao { get; set; }
        public bool Ativo { get; set; }
        public int QuantidadeClasses { get; set; }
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

        /// <summary>Vazio = turma inteira (RN05). Usuario.Id (GUID) de cada aluno.</summary>
        public List<Guid> AlunosDestinatarios { get; set; } = new();

        public List<MaterialRequestDto> Materiais { get; set; } = new();
    }

    public sealed class AulaDto
    {
        public Guid Id { get; set; }
        public Guid ClasseId { get; set; }
        public string ClasseNome { get; set; } = string.Empty;
        public string Titulo { get; set; } = string.Empty;
        public string Conteudo { get; set; } = string.Empty;
        public DateTime DataAula { get; set; }
        public bool Ativo { get; set; }
        public bool ParaTurmaInteira { get; set; }
        public List<Guid> AlunosDestinatarios { get; set; } = new();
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
    }

    public sealed class EventoCalendarioDto
    {
        public Guid AulaId { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public DateTime DataAula { get; set; }
        public Guid ClasseId { get; set; }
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
        public List<ClasseDto> Classes { get; set; } = new();
        public List<AulaDto> Aulas { get; set; } = new();
        public List<ComentarioAlunoDto> Comentarios { get; set; } = new();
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

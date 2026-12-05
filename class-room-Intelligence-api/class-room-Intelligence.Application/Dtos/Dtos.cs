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
        public int Id { get; set; }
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
        public int ProjetoId { get; set; }

        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Ano { get; set; }

        [MaxLength(20)]
        public string? Semestre { get; set; }
    }

    public sealed class ClasseDto
    {
        public int Id { get; set; }
        public int ProjetoId { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string? Ano { get; set; }
        public string? Semestre { get; set; }
        public bool Ativo { get; set; }
        public int QuantidadeAlunos { get; set; }
    }

    public sealed class AlunoResumoDto
    {
        public int Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Telefone { get; set; }
        public string Situacao { get; set; } = string.Empty;
    }

    public sealed class MatriculaRequestDto
    {
        [Required]
        public int AlunoId { get; set; }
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
        public int Id { get; set; }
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
        public int ClasseId { get; set; }

        [Required, MaxLength(200)]
        public string Titulo { get; set; } = string.Empty;

        [Required]
        public string Conteudo { get; set; } = string.Empty;

        [Required]
        public DateTime DataAula { get; set; }

        /// <summary>Vazio = turma inteira (RN05).</summary>
        public List<int> AlunosDestinatarios { get; set; } = new();

        public List<MaterialRequestDto> Materiais { get; set; } = new();
    }

    public sealed class AulaDto
    {
        public int Id { get; set; }
        public int ClasseId { get; set; }
        public string ClasseNome { get; set; } = string.Empty;
        public string Titulo { get; set; } = string.Empty;
        public string Conteudo { get; set; } = string.Empty;
        public DateTime DataAula { get; set; }
        public bool Ativo { get; set; }
        public bool ParaTurmaInteira { get; set; }
        public List<int> AlunosDestinatarios { get; set; } = new();
        public List<MaterialDto> Materiais { get; set; } = new();
    }

    public sealed class EventoCalendarioDto
    {
        public int AulaId { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public DateTime DataAula { get; set; }
        public int ClasseId { get; set; }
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
        public int Id { get; set; }
        public int AutorId { get; set; }
        public string AutorNome { get; set; } = string.Empty;
        public string Texto { get; set; } = string.Empty;
        public VisibilidadeComentario Visibilidade { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public sealed class ComentarioAlunoDto
    {
        public int Id { get; set; }
        public int AlunoId { get; set; }
        public int AutorId { get; set; }
        public string AutorNome { get; set; } = string.Empty;
        public string Texto { get; set; } = string.Empty;
        public VisibilidadeComentario Visibilidade { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public sealed class AlunoDetalheDto
    {
        public int Id { get; set; }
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

#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>
    /// Turma dentro de um projeto (CRI-001 / CRI-014). Cada classe pertence a UM
    /// projeto, e o acesso e transitivo: so o professor dono do projeto a enxerga.
    ///
    /// Um MESMO curso pode ter N turmas (ex.: Curso de Teclado de 1 semestre ->
    /// Turma da Manha e Turma da Noite; ou Turma 1o Semestre e 2o Semestre).
    /// O <see cref="Turno"/> e um rotulo curto OPCIONAL ("Manha", "Noite")
    /// que ajuda a distinguir as turmas; o <see cref="Nome"/> e a chave unica
    /// dentro do curso.
    /// </summary>
    [Table("Classes", Schema = "ESCOLA")]
    public sealed class Classe : BaseEntity
    {
        [Required]
        public Guid ProjetoId { get; set; }

        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Ano { get; set; }

        [MaxLength(20)]
        public string? Semestre { get; set; }

        /// <summary>Rotulo do turno da turma (ex.: "Manha", "Tarde", "Noite"). Opcional.</summary>
        [MaxLength(30)]
        public string? Turno { get; set; }

        /// <summary>
        /// Quantidade MAXIMA de alunos da turma (CRI-015). NULO = ILIMITADA
        /// (a turma aceita qualquer numero de alunos). Quando preenchida, a
        /// matricula recusa (409) quem passaria do limite -- ver
        /// <see cref="ClasseService.MatricularAsync"/>.
        /// </summary>
        public int? QuantidadeMaximaAlunos { get; set; }

        public bool Ativo { get; set; } = true;

        public Projeto? Projeto { get; set; }
        public ICollection<Matricula> Matriculas { get; set; } = new List<Matricula>();
        public ICollection<Aula> Aulas { get; set; } = new List<Aula>();
    }

    /// <summary>
    /// Vinculo aluno x classe. A exclusao e LOGICA (Ativo=false): apagar a
    /// matricula apagaria o historico de aulas e comentarios do aluno, que e o
    /// proprio produto do sistema.
    /// </summary>
    [Table("Matriculas", Schema = "ESCOLA")]
    public sealed class Matricula : BaseEntity
    {
        [Required]
        public Guid ClasseId { get; set; }

        [Required]
        public Guid AlunoId { get; set; }

        public DateTime DataEntrada { get; set; } = DateTime.UtcNow;

        /// <summary>ATIVA | TRANCADA | CONCLUIDA | CANCELADA.</summary>
        [Required, MaxLength(20)]
        public string Situacao { get; set; } = "ATIVA";

        public bool Ativo { get; set; } = true;

        public Classe? Classe { get; set; }
    }
}

#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>
    /// Agrupador do trabalho de um professor (CRI-001).
    ///
    /// Um professor pode ter varios projetos; cada projeto tem classes. O
    /// ProfessorId vem SEMPRE do token (claim), nunca do corpo da requisicao --
    /// e a regra RN02, herdada do ISSUE-006 da Storage API, onde o dono do
    /// arquivo vinha do JSON e qualquer usuario carimbava dado no nome de outro.
    /// </summary>
    [Table("Projetos", Schema = "ESCOLA")]
    public sealed class Projeto : BaseEntity
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>
        /// Preco do curso em REAIS. Nulo = gratuito. Decimal(10,2): guardar como
        /// `double` arredondaria centavos (0.1 + 0.2 != 0.3), e preco e dinheiro.
        /// </summary>
        [Column(TypeName = "decimal(10,2)")]
        public decimal? Preco { get; set; }

        /// <summary>
        /// fileId da imagem de capa na Storage API (RN07). O binario nao passa por
        /// esta API: o professor envia para a Storage e aqui fica so o id.
        /// </summary>
        [MaxLength(100)]
        public string? ImagemCapaFileId { get; set; }

        /// <summary>
        /// Cor de destaque do card do curso, em hexadecimal (#RRGGBB). Nula = a
        /// tela usa a cor padrao. O servico valida o formato antes de gravar.
        /// </summary>
        [MaxLength(9)]
        public string? Cor { get; set; }

        /// <summary>Dono do projeto (Usuario.Id GUID). Preenchido do claim, jamais do DTO.</summary>
        public Guid ProfessorId { get; set; }

        public bool Ativo { get; set; } = true;

        public ICollection<Classe> Classes { get; set; } = new List<Classe>();

        /// <summary>
        /// Vinculos de aluno ao PROJETO (curso).
        ///
        /// A matricula em <see cref="Classe"/> diz em que turma o aluno estuda;
        /// este vinculo diz a qual curso ele pertence. Sao distintos de proposito:
        /// o ADMIN cadastra o aluno ja em um ou mais cursos, antes de existir
        /// turma, e quem da acesso e o projeto, nao a turma.
        /// </summary>
        public ICollection<AlunoProjeto> Alunos { get; set; } = new List<AlunoProjeto>();
    }

    /// <summary>
    /// Vinculo aluno (Usuario.Id) x projeto. Um aluno pode estar em UM OU MAIS
    /// projetos; o cadastro exige pelo menos um. A exclusao e LOGICA (Ativo=false),
    /// mesma regra da matricula (RN10): o vinculo faz parte do historico do aluno.
    /// </summary>
    [Table("AlunoProjetos", Schema = "ESCOLA")]
    public sealed class AlunoProjeto : BaseEntity
    {
        [Required]
        public Guid ProjetoId { get; set; }

        [Required]
        public Guid AlunoId { get; set; }

        public DateTime DataEntrada { get; set; } = DateTime.UtcNow;

        public bool Ativo { get; set; } = true;

        public Projeto? Projeto { get; set; }
    }
}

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

        /// <summary>Dono do projeto (Usuario.Id GUID). Preenchido do claim, jamais do DTO.</summary>
        public Guid ProfessorId { get; set; }

        public bool Ativo { get; set; } = true;

        public ICollection<Classe> Classes { get; set; } = new List<Classe>();
    }
}

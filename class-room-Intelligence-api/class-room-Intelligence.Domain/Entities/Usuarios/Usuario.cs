#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.Usuarios
{
    /// <summary>
    /// Usuario do sistema. O perfil decide o escopo de tudo (CRI-001):
    ///   ADMIN     -> acesso total;
    ///   PROFESSOR -> seus projetos/classes/alunos;
    ///   ALUNO     -> suas classes e aulas.
    ///
    /// A senha usa PBKDF2 do ASP.NET Identity (formato v3). Hash gerado por
    /// T-SQL nao valida -- foi o que o ISSUE-021 do balcao documentou. O seed
    /// grava 'PENDENTE_HASH_BOOTSTRAP' e o bootstrap em C# troca no start.
    /// </summary>
    [Table("Usuarios", Schema = "USUARIO")]
    public sealed class Usuario : BaseEntity
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string SenhaHash { get; set; } = string.Empty;

        /// <summary>ADMIN | PROFESSOR | ALUNO.</summary>
        [Required, MaxLength(20)]
        public string Perfil { get; set; } = "ALUNO";

        /// <summary>Telefone para o chat do WhatsApp (E.164 ou com DDI).</summary>
        [MaxLength(30)]
        public string? Telefone { get; set; }

        public bool Ativo { get; set; } = true;
    }
}

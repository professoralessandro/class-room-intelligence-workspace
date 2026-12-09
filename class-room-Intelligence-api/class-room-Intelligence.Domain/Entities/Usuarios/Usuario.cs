#region REFERENCES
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
    /// CHAVE = <see cref="Id"/> do tipo <c>Guid</c>, de proposito. A Storage API
    /// guarda dono de arquivo em <c>storagefiles.useraddedid</c> (uuid) e le esse
    /// identificador do claim <c>PrimarySid</c> do token. Um id inteiro obrigava
    /// a Storage a "derivar" um GUID do inteiro (e o indice UNIQUE em
    /// <c>useraddedid</c> limitava o usuario a UM arquivo). Com o Id GUID, o
    /// mesmo valor identifica o Usuario aqui e o dono do arquivo na Storage: um
    /// usuario pode gravar N arquivos sob o proprio id, sem traducao.
    ///
    /// Por isso esta entidade NAO herda <c>BaseEntity</c>: o <c>Id</c> dela e
    /// Guid e as chaves de RECURSO (material, comentario...) continuam int.
    ///
    /// A senha usa PBKDF2 do ASP.NET Identity (formato v3). Hash gerado por
    /// T-SQL nao valida -- foi o que o ISSUE-021 do balcao documentou. O seed
    /// grava 'PENDENTE_HASH_BOOTSTRAP' e o bootstrap em C# troca no start.
    /// </summary>
    [Table("Usuarios", Schema = "USUARIO")]
    public sealed class Usuario
    {
        public Guid Id { get; set; } = Guid.NewGuid();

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

        /// <summary>
        /// Id do arquivo de foto de perfil na Storage API (RN07). O binario nunca
        /// passa por esta API: o frontend envia para a Storage e grava aqui so o
        /// fileId. Nulo = sem foto; a tela cai para a inicial do nome.
        /// </summary>
        [MaxLength(100)]
        public string? FotoFileId { get; set; }

        public bool Ativo { get; set; } = true;

        [Column("DataCadastro")]
        public DateTime? CreatedAt { get; set; }
    }
}

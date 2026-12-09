#region REFERENCES
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Common.Base
{
    /// <summary>
    /// Base de todas as entidades (CRI-001): chave <c>Id</c> em <c>Guid</c> e
    /// <c>DataCadastro</c>.
    ///
    /// Todo o dominio usa GUID como chave, inclusive as PESSOAS (Usuario): o
    /// mesmo valor que identifica o usuario aqui e o dono dos arquivos na Storage
    /// (<c>storagefiles.useraddedid</c>), e ids de recurso nao vazam quantidade
    /// nem sequencia (um int 1..N). O GUID e gerado no C# (default de
    /// <see cref="Id"/>), nao pelo banco -- assim o valor ja existe antes do
    /// INSERT e o cliente recebe o id no mesmo request.
    ///
    /// CreatedAt e nullable porque o banco preenche no INSERT (DEFAULT
    /// GETUTCDATE()); preencher no C# faria o horario depender do fuso do
    /// processo.
    /// </summary>
    public abstract class BaseEntity
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Column("DataCadastro")]
        public DateTime? CreatedAt { get; set; }
    }
}

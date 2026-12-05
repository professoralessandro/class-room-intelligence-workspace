#region REFERENCES
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Common.Base
{
    /// <summary>
    /// Base de todas as entidades (CRI-001), igual ao padrao do
    /// balcao-Intelligence: Id inteiro auto-incremento e DataCadastro.
    ///
    /// CreatedAt e nullable porque o banco preenche no INSERT (DEFAULT
    /// GETUTCDATE()); preencher no C# faria o horario depender do fuso do
    /// processo.
    /// </summary>
    public abstract class BaseEntity
    {
        public int Id { get; set; }

        [Column("DataCadastro")]
        public DateTime? CreatedAt { get; set; }
    }
}

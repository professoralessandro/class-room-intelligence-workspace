#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>
    /// Registro de que o lembrete de e-mail de UMA aula foi entregue a UM aluno
    /// (CRI-007).
    ///
    /// Por que existe: o job roda todo dia e precisa ser IDEMPOTENTE. Sem esta
    /// linha, cada execucao (ou cada retry do Hangfire) enviaria o mesmo e-mail
    /// de novo; e um filtro por "data = amanha" sozinho nao distingue quem ja
    /// recebeu (o aluno que foi matriculado depois do envio tambem deve receber,
    /// e quem ja recebeu nao pode receber duas vezes).
    ///
    /// O indice unico (AulaId, AlunoId) e a garantia no BANCO: mesmo se dois
    /// workers rodarem juntos, o segundo INSERT falha e nao ha segundo e-mail.
    /// </summary>
    [Table("LembretesAulaEnviados", Schema = "ESCOLA")]
    public sealed class LembreteAulaEnviado : BaseEntity
    {
        [Required]
        public Guid AulaId { get; set; }

        [Required]
        public Guid AlunoId { get; set; }

        /// <summary>Destino usado (historico: o e-mail pode mudar depois).</summary>
        [Required, MaxLength(200)]
        public string Email { get; set; } = string.Empty;

        public DateTime EnviadoEm { get; set; } = DateTime.UtcNow;
    }
}

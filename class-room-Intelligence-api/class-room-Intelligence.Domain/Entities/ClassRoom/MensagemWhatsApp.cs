#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>
    /// Fila de saida das mensagens de WhatsApp (RN08) - padrao OUTBOX.
    ///
    /// Por que uma tabela e nao uma chamada HTTP no controller: o doc da feature
    /// exige fila com retry e DLQ, porque "uma mensagem perdida vira erro 500
    /// para o professor". Chamar a Evolution dentro da requisicao amarra o
    /// sucesso da conversa a disponibilidade de um servico externo.
    ///
    /// A gravação e a escrita de dominio acontecem na MESMA transacao; o envio
    /// fica para o <c>WhatsAppDispatcher</c>. Se a Evolution estiver fora, a
    /// mensagem fica PENDENTE e e reenviada -- nada se perde.
    ///
    /// Desvio consciente do doc: o balcao usa RabbitMQ (whatsapp.envio). Este
    /// projeto nao sobe broker (ver docker-compose.yml), entao a "fila" e a
    /// propria tabela. O contrato observavel -- enfileira, entrega, tenta de
    /// novo, registra falha -- e o mesmo.
    /// </summary>
    [Table("WhatsAppMensagens", Schema = "ESCOLA")]
    public sealed class MensagemWhatsApp : BaseEntity
    {
        [Required]
        public Guid AlunoId { get; set; }

        /// <summary>Destino em E.164 (ex.: 5511999998888).</summary>
        [Required, MaxLength(30)]
        public string Telefone { get; set; } = string.Empty;

        [Required, MaxLength(1000)]
        public string Texto { get; set; } = string.Empty;

        /// <summary>Quem iniciou a conversa (professor/ADMIN).</summary>
        [Required]
        public Guid AutorId { get; set; }

        /// <summary>PENDENTE | ENVIADA | FALHA.</summary>
        [Required, MaxLength(20)]
        public string Situacao { get; set; } = "PENDENTE";

        public int Tentativas { get; set; }

        [MaxLength(500)]
        public string? Erro { get; set; }

        public DateTime? EnviadaEm { get; set; }
    }
}

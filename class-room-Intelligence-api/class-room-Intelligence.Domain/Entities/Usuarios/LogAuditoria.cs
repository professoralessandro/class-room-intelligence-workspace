#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.Usuarios
{
    /// <summary>
    /// Trilha de auditoria de toda ESCRITA do sistema (RN09).
    ///
    /// Existe porque o produto e o HISTORICO escolar: sem saber quem publicou,
    /// editou ou desativou uma aula, uma reclamacao do aluno ("a aula mudou
    /// depois que eu li") nao tem resposta. O log de texto do Serilog serve
    /// para diagnostico; esta tabela serve para prestar contas, e por isso e
    /// consultavel pela API (somente ADMIN).
    ///
    /// Gravada pelo <c>AuditoriaMiddleware</c> depois da resposta, e nunca pelo
    /// service: se cada service gravasse a sua, a operacao que falhasse no meio
    /// deixaria registro de algo que nao aconteceu.
    /// </summary>
    [Table("LogAuditoria", Schema = "USUARIO")]
    public sealed class LogAuditoria : BaseEntity
    {
        /// <summary>Quem executou (Usuario.Id GUID). Nulo quando anonimo (401).</summary>
        public Guid? UsuarioId { get; set; }

        /// <summary>E-mail do autor no momento da acao (o nome pode mudar depois).</summary>
        [MaxLength(200)]
        public string? UsuarioEmail { get; set; }

        /// <summary>ADMIN | PROFESSOR | ALUNO | ANONIMO.</summary>
        [Required, MaxLength(20)]
        public string Perfil { get; set; } = "ANONIMO";

        /// <summary>Verbo HTTP: POST, PUT, DELETE (so escrita entra aqui).</summary>
        [Required, MaxLength(10)]
        public string Metodo { get; set; } = string.Empty;

        /// <summary>Caminho da requisicao, sem query string.</summary>
        [Required, MaxLength(300)]
        public string Caminho { get; set; } = string.Empty;

        /// <summary>Status HTTP devolvido. 2xx = escrita efetivada.</summary>
        public int StatusCode { get; set; }

        /// <summary>Recurso afetado, derivado da rota: "Aula", "Classe", "Matricula"...</summary>
        [MaxLength(60)]
        public string? Recurso { get; set; }

        /// <summary>Id do recurso quando a rota o informa (Guid).</summary>
        public Guid? RecursoId { get; set; }

        /// <summary>Mensagem de erro quando a escrita falhou (4xx/5xx).</summary>
        [MaxLength(500)]
        public string? Detalhe { get; set; }

        /// <summary>IP de origem (X-Forwarded-For quando atras do nginx).</summary>
        [MaxLength(60)]
        public string? Ip { get; set; }
    }
}

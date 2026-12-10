#region REFERENCES
using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Configuracao de SMTP (secao "Email"). Mesmo formato do
    /// chatbot-conversacional (Faturamento:Email), sem a dependencia de uma
    /// biblioteca de e-mail: <see cref="SmtpClient"/> do .NET cobre qualquer
    /// provedor (Host/Porta/SSL).
    ///
    /// <c>Ativo=false</c> (padrao) usa o <see cref="LogEmailSender"/>: o job
    /// exercita todo o caminho -- consulta, idempotencia, gravação -- mas NADA
    /// sai. E proposital que o log diga isso de forma explicita (WARNING): um
    /// "enviado" falso positivo e pior do que nao enviar.
    /// </summary>
    public sealed class EmailOptions
    {
        public const string Secao = "Email";

        public bool Ativo { get; set; }
        public string Host { get; set; } = string.Empty;
        public int Porta { get; set; } = 587;
        public bool UsarSsl { get; set; } = true;
        public string Usuario { get; set; } = string.Empty;
        public string Senha { get; set; } = string.Empty;

        /// <summary>Endereco que aparece como remetente.</summary>
        public string Remetente { get; set; } = "no-reply@classroom.local";
        public string RemetenteNome { get; set; } = "Class Room Intelligence";

        /// <summary>
        /// URL do frontend usada nos links do e-mail. Sem isso o e-mail teria um
        /// link quebrado; o padrao e a porta publicada do compose.
        /// </summary>
        public string UrlBase { get; set; } = "http://localhost:4210";
    }

    /// <summary>Contrato de envio usado pelo job (testavel com um fake).</summary>
    public interface IEmailSender
    {
        Task EnviarAsync(string destino, string assunto, string corpoHtml, CancellationToken cancellationToken = default);
    }

    /// <summary>Envio real por SMTP.</summary>
    public sealed class SmtpEmailSender : IEmailSender
    {
        private readonly EmailOptions _options;

        public SmtpEmailSender(IOptions<EmailOptions> options) => _options = options.Value;

        public async Task EnviarAsync(string destino, string assunto, string corpoHtml, CancellationToken cancellationToken = default)
        {
            using var mensagem = new MailMessage
            {
                From = new MailAddress(_options.Remetente, _options.RemetenteNome),
                Subject = assunto,
                Body = corpoHtml,
                IsBodyHtml = true
            };
            mensagem.To.Add(destino);

            using var cliente = new SmtpClient(_options.Host, _options.Porta)
            {
                EnableSsl = _options.UsarSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network
            };

            if (!string.IsNullOrWhiteSpace(_options.Usuario))
                cliente.Credentials = new NetworkCredential(_options.Usuario, _options.Senha);

            await cliente.SendMailAsync(mensagem, cancellationToken);
        }
    }

    /// <summary>
    /// Envio "de mentira" para o ambiente local: registra no log e devolve
    /// sucesso. O job continua marcando o lembrete como enviado (o registrado e
    /// a DECISAO de enviar), mas o log diz, em WARNING, que nada saiu do
    /// servidor -- ver o comentario em <see cref="EmailOptions"/>.
    /// </summary>
    public sealed class LogEmailSender : IEmailSender
    {
        private readonly ILogger<LogEmailSender> _logger;

        public LogEmailSender(ILogger<LogEmailSender> logger) => _logger = logger;

        public Task EnviarAsync(string destino, string assunto, string corpoHtml, CancellationToken cancellationToken = default)
        {
            _logger.LogWarning(
                "Email SIMULADO (Email:Ativo=false): NADA foi enviado para {Destino}. Assunto: {Assunto} | {Tamanho} caracteres. " +
                "Para envio real, defina EMAIL_ATIVO=true e Host/Porta/Usuario/Senha no .env.",
                destino, assunto, corpoHtml?.Length ?? 0);
            return Task.CompletedTask;
        }
    }
}

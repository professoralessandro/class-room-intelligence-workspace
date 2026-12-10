#region REFERENCES
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// E-mail de lembrete de aula (CRI-007).
    ///
    /// Reaproveita <see cref="IEmailSender"/>, o mesmo contrato do job: em
    /// desenvolvimento o <see cref="LogEmailSender"/> grava no log e nenhum teste
    /// precisa de SMTP.
    ///
    /// <b>Falha de e-mail nunca derruba o job.</b> Um SMTP fora nao pode impedir
    /// o proximo aluno de ser avisado; o erro vai para o log e o retorno false
    /// faz o job NAO marcar o lembrete como enviado -- na proxima execucao ele
    /// tenta de novo.
    /// </summary>
    public sealed class AulaEmailService
    {
        private readonly IEmailSender _email;
        private readonly EmailOptions _options;
        private readonly ILogger<AulaEmailService> _logger;

        public AulaEmailService(IEmailSender email, IOptions<EmailOptions> options, ILogger<AulaEmailService> logger)
        {
            _email = email;
            _options = options.Value;
            _logger = logger;
        }

        /// <summary>
        /// Aviso "sua aula e amanha". Devolve true so quando o envio saiu (ou foi
        /// simulado em dev); false quando nao havia destino ou o SMTP falhou.
        /// </summary>
        public async Task<bool> EnviarLembreteAulaAsync(
            string destino,
            string nomeAluno,
            string tituloAula,
            string curso,
            string turma,
            DateTime dataAula,
            decimal? cargaHoraria,
            IReadOnlyList<string> professores,
            string? resumo,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(destino))
            {
                _logger.LogWarning("Lembrete de aula nao enviado: aluno {Aluno} sem e-mail.", nomeAluno);
                return false;
            }

            var quando = dataAula.ToString("dd/MM/yyyy");
            var diaSemana = dataAula.ToString("dddd", new System.Globalization.CultureInfo("pt-BR"));

            var carga = cargaHoraria is > 0 ? $"<li><strong>Carga:</strong> {cargaHoraria:0.#}h</li>" : string.Empty;
            var quem = professores.Count > 0
                ? $"<li><strong>Professor(es):</strong> {Escapar(string.Join(", ", professores))}</li>"
                : string.Empty;
            var trecho = string.IsNullOrWhiteSpace(resumo)
                ? string.Empty
                : $"<p style=\"color:#475569\">{Escapar(resumo)}</p>";

            // O link abre a tela de Aulas ja com a aula em foco (?aulaId), a mesma
            // navegacao do calendario (CRI-006). URL base vem da config para o
            // e-mail funcionar fora de localhost.
            var link = $"{_options.UrlBase.TrimEnd('/')}/app/aulas";

            var corpo = $"""
                <div style="font-family:Arial,Helvetica,sans-serif;max-width:520px;margin:0 auto;color:#0f172a">
                  <h2 style="margin:0 0 .25rem">Sua aula e amanha</h2>
                  <p>Ola, {Escapar(nomeAluno)}!</p>
                  <p>A aula <strong>{Escapar(tituloAula)}</strong> acontece <strong>{diaSemana}, {quando}</strong>.</p>
                  {trecho}
                  <ul style="padding-left:1.1rem;line-height:1.6">
                    <li><strong>Curso:</strong> {Escapar(curso)}</li>
                    <li><strong>Turma:</strong> {Escapar(turma)}</li>
                    {quem}
                    {carga}
                  </ul>
                  <p><a href="{link}" style="display:inline-block;background:#4F46E5;color:#fff;padding:.6rem 1rem;border-radius:8px;text-decoration:none">Ver a aula</a></p>
                  <p style="color:#64748b;font-size:.85rem">Voce recebeu este e-mail porque esta matriculado nesta turma.</p>
                </div>
                """;

            try
            {
                await _email.EnviarAsync(destino, $"Lembrete: {tituloAula} e amanha", corpo, cancellationToken);
                _logger.LogInformation("Lembrete da aula {Aula} enviado para {Destino}.", tituloAula, destino);
                return true;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // E-mail e canal secundario: a aula continua existindo na tela.
                _logger.LogError(exception, "Falha ao enviar o lembrete da aula {Aula} para {Destino}.", tituloAula, destino);
                return false;
            }
        }

        /// <summary>
        /// Escapa texto livre (nome do aluno, titulo da aula). Sem isso, um
        /// `&lt;script&gt;` no titulo viajaria no HTML do e-mail.
        /// </summary>
        private static string Escapar(string? valor) =>
            System.Net.WebUtility.HtmlEncode(valor ?? string.Empty);
    }
}

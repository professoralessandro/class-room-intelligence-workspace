#region REFERENCES
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>Configuracao da Evolution API (WhatsApp).</summary>
    public sealed class WhatsAppOptions
    {
        public bool Enabled { get; set; }
        public string BaseUrl { get; set; } = string.Empty;
        public string ApiKey { get; set; } = string.Empty;
        public string InstanceName { get; set; } = string.Empty;

        /// <summary>Tentativas antes de marcar FALHA (a "DLQ" da outbox).</summary>
        public int MaxTentativas { get; set; } = 5;

        /// <summary>Intervalo entre varreduras da outbox.</summary>
        public int IntervaloSegundos { get; set; } = 15;
    }

    /// <summary>
    /// Consumidor da outbox do WhatsApp (RN08).
    ///
    /// Varre as mensagens PENDENTES, chama a Evolution e marca ENVIADA ou
    /// incrementa a tentativa. Passando de <see cref="WhatsAppOptions.MaxTentativas"/>,
    /// a linha vira FALHA e sai da varredura -- e a "DLQ" desta fila, onde o
    /// professor/ADMIN consegue ver o erro em vez de a mensagem desaparecer.
    ///
    /// Se <c>WhatsApp:Enabled</c> for falso (padrao), o loop nao faz nada e as
    /// mensagens ficam PENDENTES: e o comportamento correto num ambiente sem a
    /// Evolution, e o E2E consegue provar o enfileiramento sem depender dela.
    ///
    /// A outbox tambem evita o defeito classico de chamar HTTP dentro de um
    /// service com DbContext aberto: a transacao de dominio ja foi commitada
    /// quando o envio comeca.
    /// </summary>
    public sealed class WhatsAppDispatcher : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly WhatsAppOptions _options;
        private readonly ILogger<WhatsAppDispatcher> _logger;

        public WhatsAppDispatcher(IServiceScopeFactory scopes, WhatsAppOptions options, ILogger<WhatsAppDispatcher> logger)
        {
            _scopes = scopes;
            _options = options;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation(
                    "WhatsApp desabilitado (WhatsApp:Enabled=false). Mensagens ficam PENDENTES na outbox.");
                return;
            }

            _logger.LogInformation(
                "WhatsApp dispatcher ativo: {BaseUrl}, instancia '{Instancia}', ate {Max} tentativas.",
                _options.BaseUrl, _options.InstanceName, _options.MaxTentativas);

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, _options.IntervaloSegundos)));

            do
            {
                try
                {
                    await ProcessarLoteAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Uma falha de rede nao pode matar o dispatcher: o proximo
                    // tick tenta de novo.
                    _logger.LogError(ex, "Falha ao processar a outbox do WhatsApp.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task ProcessarLoteAsync(CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ClassRoomDbContext>();

            var pendentes = await db.WhatsAppMensagens
                .Where(m => m.Situacao == "PENDENTE" && m.Tentativas < _options.MaxTentativas)
                .OrderBy(m => m.Id)
                .Take(20)
                .ToListAsync(ct);

            if (pendentes.Count == 0) return;

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            if (!string.IsNullOrWhiteSpace(_options.ApiKey))
                http.DefaultRequestHeaders.Add("apikey", _options.ApiKey);

            foreach (var msg in pendentes)
            {
                try
                {
                    // Contrato da Evolution v2: POST /message/sendText/{instancia}.
                    var url = $"{_options.BaseUrl.TrimEnd('/')}/message/sendText/{Uri.EscapeDataString(_options.InstanceName)}";
                    var resposta = await http.PostAsJsonAsync(url, new
                    {
                        number = msg.Telefone,
                        text = msg.Texto
                    }, ct);

                    if (resposta.IsSuccessStatusCode)
                    {
                        msg.Situacao = "ENVIADA";
                        msg.EnviadaEm = DateTime.UtcNow;
                        msg.Erro = null;
                    }
                    else
                    {
                        msg.Tentativas++;
                        msg.Erro = $"HTTP {(int)resposta.StatusCode} da Evolution.";
                        if (msg.Tentativas >= _options.MaxTentativas) msg.Situacao = "FALHA";
                    }
                }
                catch (Exception ex)
                {
                    msg.Tentativas++;
                    msg.Erro = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                    if (msg.Tentativas >= _options.MaxTentativas) msg.Situacao = "FALHA";
                }
            }

            await db.SaveChangesAsync(ct);
        }
    }
}

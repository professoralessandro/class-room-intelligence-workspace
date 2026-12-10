#region REFERENCES
using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using Hangfire.Dashboard;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Middleware
{
    /// <summary>
    /// Configuracao do painel do Hangfire (secao "Hangfire:Dashboard").
    ///
    /// O painel executa acoes que mudam estado (disparar job, apagar recorrente),
    /// entao nao pode ficar anonimo na rede. Login HTTP Basic simples: e o painel
    /// de operacao, nao a area do aluno -- nao precisa do JWT do dominio, e o
    /// JWT travaria o painel (o dashboard nao le o token).
    /// </summary>
    public sealed class HangfireDashboardOptions
    {
        public const string SectionName = "Hangfire:Dashboard";

        public bool Enabled { get; set; } = true;
        public string Path { get; set; } = "/hangfire";
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        [JsonIgnore]
        public bool HasCredentials =>
            !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrWhiteSpace(Password);
    }

    /// <summary>
    /// Exige usuario/senha (HTTP Basic) para abrir o painel. Sem credenciais
    /// configuradas, NEGA (fail-closed): um painel aberto por acidente e pior do
    /// que um painel indisponivel.
    /// </summary>
    public sealed class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
    {
        private readonly HangfireDashboardOptions _options;
        public HangfireDashboardAuthFilter(HangfireDashboardOptions options) => _options = options;

        public bool Authorize(DashboardContext context)
        {
            if (!_options.HasCredentials) return false;

            // O HttpContext real (e nao o DashboardResponse) e quem troca
            // cabecalhos e status: o desafio Basic precisa chegar no navegador.
            var http = context.GetHttpContext();
            var cabecalho = http.Request.Headers["Authorization"].ToString();
            if (!cabecalho.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                http.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                http.Response.Headers["WWW-Authenticate"] = "Basic realm=\"Hangfire\"";
                return false;
            }

            var decodificado = Encoding.UTF8.GetString(Convert.FromBase64String(cabecalho[6..].Trim()));
            var separador = decodificado.IndexOf(':');
            if (separador < 0)
            {
                http.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                return false;
            }

            var usuario = decodificado[..separador];
            var senha = decodificado[(separador + 1)..];

            // Comparacao em tempo constante: nao vale expor a senha a timing.
            var ok = CryptographicEquals(usuario, _options.UserName) && CryptographicEquals(senha, _options.Password);
            if (!ok)
            {
                http.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                http.Response.Headers["WWW-Authenticate"] = "Basic realm=\"Hangfire\"";
            }
            return ok;
        }

        private static bool CryptographicEquals(string a, string b)
        {
            var ha = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(a ?? string.Empty));
            var hb = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(b ?? string.Empty));
            return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(ha, hb);
        }
    }
}

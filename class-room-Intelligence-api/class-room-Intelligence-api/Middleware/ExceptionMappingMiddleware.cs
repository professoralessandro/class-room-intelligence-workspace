#region REFERENCES
using Microsoft.AspNetCore.Mvc;
#endregion REFERENCES

namespace ClassRoomIntelligence.Api.Middleware
{
    /// <summary>
    /// Traduz excecao de dominio em status HTTP, num lugar so.
    ///
    /// Sem isto cada controller repetiria try/catch e escolheria um status
    /// diferente para o mesmo erro -- e o cliente passaria a depender do
    /// controller, nao do contrato. O mapeamento segue o FEATURE (secao 4.5):
    ///   400 ArgumentException        -> validacao
    ///   403 UnauthorizedAccessException -> escopo/perfil
    ///   404 KeyNotFoundException     -> inexistente
    ///   409 InvalidOperationException -> conflito de estado
    /// </summary>
    public sealed class ExceptionMappingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMappingMiddleware> _logger;

        public ExceptionMappingMiddleware(RequestDelegate next, ILogger<ExceptionMappingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext ctx)
        {
            try
            {
                await _next(ctx);
            }
            catch (Exception ex)
            {
                var status = ex switch
                {
                    ArgumentException => StatusCodes.Status400BadRequest,
                    UnauthorizedAccessException => StatusCodes.Status403Forbidden,
                    KeyNotFoundException => StatusCodes.Status404NotFound,
                    InvalidOperationException => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status500InternalServerError
                };

                // 5xx e erro de servidor: loga stack completo. 4xx e fluxo
                // esperado: loga so a mensagem, sem poluir o log de erro.
                if (status >= 500)
                    _logger.LogError(ex, "Erro nao tratado em {Path}", ctx.Request.Path);
                else
                    _logger.LogInformation("{Status} em {Path}: {Message}", status, ctx.Request.Path, ex.Message);

                if (ctx.Response.HasStarted) throw;

                ctx.Response.Clear();
                ctx.Response.StatusCode = status;
                ctx.Response.ContentType = "application/problem+json";

                var problema = new ProblemDetails
                {
                    Status = status,
                    Title = status switch
                    {
                        400 => "Dados invalidos",
                        403 => "Acesso negado",
                        404 => "Nao encontrado",
                        409 => "Conflito",
                        _ => "Erro interno"
                    },
                    // Em 5xx a mensagem generica evita vazar stack/caminho para o
                    // cliente -- foi o defeito do FEATURE-modelos-de-contrato 8.1,
                    // onde o ProblemDetails cru apareceu na tela do usuario.
                    Detail = status >= 500
                        ? "Ocorreu um erro ao processar a requisicao. Tente novamente."
                        : ex.Message,
                    Instance = ctx.Request.Path
                };

                await ctx.Response.WriteAsJsonAsync(problema);
            }
        }
    }
}

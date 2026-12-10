#region REFERENCES
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Job do Hangfire: "sua aula e amanha" (CRI-007).
    ///
    /// <para>
    /// Roda **todo dia as 09:00 (America/Sao_Paulo)** -- 09h e nao de madrugada:
    /// e-mail que chega as 3h e lido como spam. A cada execucao busca as aulas
    /// **que acontecem exatamente amanha** e avisa cada aluno destinatario.
    /// </para>
    ///
    /// <para>
    /// <b>"Exatamente amanha" e nao "nos proximos N dias":</b> um filtro por
    /// janela mandaria o mesmo e-mail varios dias seguidos. A igualdade de data
    /// faz o aviso ser unico por dia.
    /// </para>
    ///
    /// <para>
    /// <b>Idempotencia em DOIS niveis:</b> (1) a tabela
    /// <see cref="LembreteAulaEnviado"/> guarda (aula, aluno) ja avisados e o job
    /// nao envia de novo; (2) o indice unico no banco recusa a segunda linha --
    /// se dois workers rodarem juntos, so um e-mail sai. Um retry do Hangfire
    /// apos falha parcial continua de onde parou (quem ja recebeu nao recebe).
    /// </para>
    ///
    /// <para>
    /// <b>Quem recebe</b> e a mesma regra de destinatario do aluno logado
    /// (<see cref="DestinatariosDaAula"/>): matriculado na turma e (aula para a
    /// turma inteira OU destinada a ele). Aula ainda NAO estreada nao gera aviso
    /// -- o aluno nao conseguiria abrir o link.
    /// </para>
    /// </summary>
    public sealed class LembreteAulaJob
    {
        private const int MaxTentativas = 3;

        private readonly ClassRoomDbContext _db;
        private readonly AulaEmailService _email;
        private readonly ILogger<LembreteAulaJob> _logger;

        public LembreteAulaJob(ClassRoomDbContext db, AulaEmailService email, ILogger<LembreteAulaJob> logger)
        {
            _db = db;
            _email = email;
            _logger = logger;
        }

        /// <summary>Amanha (UTC, so a data): o job trabalha com datas, nao horas.</summary>
        public static DateTime Amanha(DateTime? hoje = null) =>
            (hoje ?? DateTime.UtcNow).Date.AddDays(1);

        /// <summary>
        /// Executa a varredura para uma data (default: amanha). O parametro serve
        /// para o painel do Hangfire ("Trigger now") e para os testes poderem
        /// apontar para um dia sem depender do relogio.
        /// </summary>
        [AutomaticRetry(Attempts = MaxTentativas, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
        public async Task ExecutarAsync(DateTime? dataAula = null)
        {
            var dia = (dataAula ?? Amanha()).Date;
            var hoje = DateTime.UtcNow.Date;

            // Aulas do dia que o aluno JA pode ver (estreia paga/local ja passou).
            // Aula inativa nunca entra: e historico, nao aviso.
            var aulas = await _db.Aulas.AsNoTracking()
                .Where(a => a.Ativo && a.DataAula == dia &&
                            (a.EstreiaImediata || (a.DataEstreia != null && a.DataEstreia <= hoje)))
                .Select(a => new
                {
                    a.Id,
                    a.Titulo,
                    a.Conteudo,
                    a.DataAula,
                    a.CargaHoraria,
                    ClasseId = a.Classe!.Id,
                    ClasseNome = a.Classe!.Nome,
                    ProjetoNome = a.Classe!.Projeto!.Nome
                })
                .ToListAsync()
                .ConfigureAwait(false);

            if (aulas.Count == 0)
            {
                _logger.LogInformation("Lembrete de aulas: nenhuma aula em {Dia:yyyy-MM-dd}.", dia);
                return;
            }

            var enviados = 0;
            foreach (var aula in aulas)
            {
                var professores = await _db.AulaProfessores.AsNoTracking()
                    .Where(ap => ap.AulaId == aula.Id)
                    .Join(_db.Usuarios.AsNoTracking(), ap => ap.ProfessorId, u => u.Id, (ap, u) => u.Nome)
                    .ToListAsync()
                    .ConfigureAwait(false);

                if (professores.Count == 0)
                {
                    // Aula sem autores: o e-mail cita a equipe do curso.
                    professores = await _db.Classes.AsNoTracking()
                        .Where(c => c.Id == aula.ClasseId)
                        .SelectMany(c => _db.Projetos.Where(p => p.Id == c.ProjetoId))
                        .Select(p => p.ProfessorId)
                        .Join(_db.Usuarios.AsNoTracking(), id => id, u => u.Id, (id, u) => u.Nome)
                        .ToListAsync()
                        .ConfigureAwait(false);
                }

                var jaAvisados = await _db.LembretesAulaEnviados.AsNoTracking()
                    .Where(l => l.AulaId == aula.Id)
                    .Select(l => l.AlunoId)
                    .ToListAsync()
                    .ConfigureAwait(false);
                var conjuntoJaAvisados = jaAvisados.ToHashSet();

                var destinatarios = await DestinatariosDaAula.AlunosQueRecebem(_db, aula.Id, hoje)
                    .Join(_db.Usuarios.AsNoTracking().Where(u => u.Ativo),
                          id => id, u => u.Id, (id, u) => new { u.Id, u.Nome, u.Email })
                    .ToListAsync()
                    .ConfigureAwait(false);

                var resumo = Resumo(aula.Conteudo);

                foreach (var aluno in destinatarios)
                {
                    if (conjuntoJaAvisados.Contains(aluno.Id)) continue;

                    var enviado = await _email.EnviarLembreteAulaAsync(
                        aluno.Email, aluno.Nome, aula.Titulo, aula.ProjetoNome, aula.ClasseNome,
                        aula.DataAula, aula.CargaHoraria, professores, resumo)
                        .ConfigureAwait(false);

                    // So registra quando o e-mail SAIU de fato. Registrar antes
                    // faria uma falha de SMTP silenciar o aviso para sempre.
                    if (!enviado) continue;

                    _db.LembretesAulaEnviados.Add(new LembreteAulaEnviado
                    {
                        AulaId = aula.Id,
                        AlunoId = aluno.Id,
                        Email = aluno.Email
                    });
                    enviados++;
                }
            }

            await _db.SaveChangesAsync().ConfigureAwait(false);

            _logger.LogInformation(
                "Lembrete de aulas de {Dia:yyyy-MM-dd}: {Aulas} aula(s), {Enviados} e-mail(s) para alunos.",
                dia, aulas.Count, enviados);
        }

        /// <summary>Primeiras linhas do conteudo, para o e-mail dar contexto.</summary>
        private static string? Resumo(string? conteudo)
        {
            if (string.IsNullOrWhiteSpace(conteudo)) return null;
            var texto = conteudo.Trim();
            return texto.Length <= 240 ? texto : texto[..240].TrimEnd() + "...";
        }
    }
}

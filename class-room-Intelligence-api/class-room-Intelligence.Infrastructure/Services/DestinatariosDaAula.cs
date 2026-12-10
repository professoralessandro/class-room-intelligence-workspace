#region REFERENCES
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Quem recebe os avisos de uma aula -- a MESMA regra de destinatario do
    /// aluno logado (<see cref="AulaService.Visiveis"/>): matriculado na turma
    /// E (aula para a turma inteira OU destinada a ele).
    ///
    /// Fica num lugar so porque o e-mail (CRI-007) e o WhatsApp (RN08) batem na
    /// mesma pergunta; duas copias da regra divergiriam e alguem receberia aviso
    /// de aula que nao pode ver.
    /// </summary>
    internal static class DestinatariosDaAula
    {
        /// <summary>
        /// Alunos ATIVOS que devem ver a aula. Inclui a regra de Estreia: uma aula
        /// que ainda nao estreou nao gera aviso (o aluno nao pode abri-la).
        /// </summary>
        public static IQueryable<Guid> AlunosQueRecebem(ClassRoomDbContext db, Guid aulaId, DateTime hoje)
        {
            var aula = db.Aulas.AsNoTracking().Where(a => a.Id == aulaId && a.Ativo);

            return db.Matriculas.AsNoTracking()
                .Where(m => m.Ativo &&
                            aula.Any(a => a.ClasseId == m.ClasseId &&
                                          (a.EstreiaImediata || (a.DataEstreia != null && a.DataEstreia <= hoje))) &&
                            aula.Any(a => !a.Destinatarios.Any() || a.Destinatarios.Any(d => d.AlunoId == m.AlunoId)))
                .Join(db.Usuarios.AsNoTracking().Where(u => u.Ativo && u.Perfil == "ALUNO"),
                      m => m.AlunoId, u => u.Id, (m, u) => u.Id)
                .Distinct();
        }
    }
}

#region REFERENCES
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#endregion REFERENCES

namespace ClassRoomIntelligence.Infrastructure.Services
{
    /// <summary>
    /// Semeadura idempotente do MODELO PADRAO da Ficha de Evolucao Vocal (CRI-012).
    ///
    /// O modelo (conjuntos, secoes e parametros) e apenas o ponto de partida:
    /// depois de semeado, tudo e editavel pelo gestor. A chave e o NOME -- rodar
    /// N vezes nao duplica nada e nao sobrescreve o que o gestor mudou.
    ///
    /// Fica em Infrastructure (e nao no Domain) porque o Domain nao conhece o
    /// DbContext -- a direcao das dependencias do projeto e Domain &lt;- Application
    /// &lt;- Infrastructure.
    /// </summary>
    public static class DossieVocalSeeder
    {
        public static async Task SemearAsync(ClassRoomDbContext db, CancellationToken ct = default)
        {
            var tipoVocal = await SemearTiposAsync(db, ct);
            await SemearConjuntosAsync(db, ct);
            await SemearSecoesAsync(db, tipoVocal.Id, ct);
        }

        /// <summary>
        /// Garante o TIPO VOCAL no catalogo (idempotente). Hoje e o unico tipo
        /// DISPONIVEL (tem formulario). Os demais tipos ainda nao existem: quem
        /// quiser cadastrar um (ex.: TECLADO) usa o CRUD de /tipos com
        /// Disponivel=false, ou promove para true quando o formulario existir.
        /// Devolve a entidade rastreada.
        /// </summary>
        public static async Task<DossieTipo> SemearTiposAsync(ClassRoomDbContext db, CancellationToken ct = default)
        {
            var vocal = await db.DossieTipos.FirstOrDefaultAsync(t => t.Codigo == DossieVocalModelo.CodigoVocal, ct);
            if (vocal is null)
            {
                vocal = new DossieTipo
                {
                    Codigo = DossieVocalModelo.CodigoVocal,
                    Nome = DossieVocalModelo.NomeVocal,
                    TituloDocumento = "Ficha de acompanhamento e evolucao vocal",
                    Descricao = "Acompanhamento e evolucao vocal do aluno (curso de canto).",
                    CategoriaCurso = DossieVocalModelo.CategoriaCanto,
                    Disponivel = true,
                    Ordem = 1,
                    Ativo = true
                };
                db.DossieTipos.Add(vocal);
                await db.SaveChangesAsync(ct);
            }
            else if (!vocal.Ativo || !vocal.Disponivel)
            {
                vocal.Ativo = true;
                vocal.Disponivel = true;
                await db.SaveChangesAsync(ct);
            }
            return vocal;
        }

        public static async Task SemearConjuntosAsync(ClassRoomDbContext db, CancellationToken ct = default)
        {
            var existentes = await db.DossieVocalConjuntos.ToListAsync(ct);
            var nomes = existentes.Select(c => c.Nome).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var ordem = existentes.Count == 0 ? 1 : existentes.Max(c => c.Ordem) + 1;
            var mudou = false;
            foreach (var nome in DossieVocalModelo.ConjuntosPadrao)
            {
                if (nomes.Contains(nome)) continue;
                db.DossieVocalConjuntos.Add(new DossieVocalConjunto { Nome = nome, Ordem = ordem++ });
                mudou = true;
            }
            if (mudou) await db.SaveChangesAsync(ct);
        }

        public static async Task SemearSecoesAsync(ClassRoomDbContext db, Guid dossieTipoId, CancellationToken ct = default)
        {
            // Secoes antigas (antes do tipo existir) ficam com o VOCAL: a
            // semeadura roda uma vez no start e so toca nas linhas sem tipo.
            var semTipo = await db.DossieVocalSecoes.Where(s => s.DossieTipoId == null).ToListAsync(ct);
            if (semTipo.Count > 0)
            {
                foreach (var s in semTipo) s.DossieTipoId = dossieTipoId;
                await db.SaveChangesAsync(ct);
            }

            var escala = await ObterOuCriarSecaoAsync(db, dossieTipoId, "2. Evolucao dos parametros vocais", "ESCALA",
                DossieVocalModelo.EscalaPedagogica, 2, ct);
            await SemearItensAsync(db, escala, DossieVocalModelo.ParametrosEscala, ct);

            var medidas = await ObterOuCriarSecaoAsync(db, dossieTipoId, "3. Extensao vocal e medidas de acompanhamento", "MEDIDAS",
                "Registre notas e oitavas na mesma convencao (ex.: Do4-Sol5), sem forcar a voz. " +
                "Esforco e fadiga: 0 = nenhum; 10 = maximo percebido.", 3, ct);
            foreach (var (nome, sugestoes) in DossieVocalModelo.Medidas)
                await SemearItemAsync(db, medidas, nome, sugestoes, null, ct);
            await db.SaveChangesAsync(ct);

            var registros = await ObterOuCriarSecaoAsync(db, dossieTipoId, "Evolucao da extensao por registro/coordenacao", "REGISTROS",
                "Anote a nota grave e a nota aguda de cada registro/coordenacao, com a respectiva oitava, " +
                "sem forcar a voz. Use N/A quando nao avaliado.", 4, ct);
            await SemearItensAsync(db, registros, DossieVocalModelo.Registros, ct);
        }

        private static async Task<DossieVocalSecao> ObterOuCriarSecaoAsync(
            ClassRoomDbContext db, Guid dossieTipoId, string nome, string tipo, string descricao, int ordem, CancellationToken ct)
        {
            var secao = await db.DossieVocalSecoes
                .FirstOrDefaultAsync(s => s.DossieTipoId == dossieTipoId && s.Nome == nome, ct);
            if (secao is null)
            {
                secao = new DossieVocalSecao
                {
                    DossieTipoId = dossieTipoId, Nome = nome, Tipo = tipo, Descricao = descricao, Ordem = ordem, Ativo = true
                };
                db.DossieVocalSecoes.Add(secao);
                await db.SaveChangesAsync(ct);
            }
            else if (!secao.Ativo)
            {
                secao.Ativo = true;
                await db.SaveChangesAsync(ct);
            }
            return secao;
        }

        private static async Task SemearItensAsync(
            ClassRoomDbContext db, DossieVocalSecao secao, IEnumerable<string> nomes, CancellationToken ct)
        {
            var ordem = 1;
            foreach (var nome in nomes)
                await SemearItemAsync(db, secao, nome, null, ordem++, ct);
            await db.SaveChangesAsync(ct);
        }

        private static async Task SemearItemAsync(
            ClassRoomDbContext db, DossieVocalSecao secao, string nome, string? sugestoes, int? ordem, CancellationToken ct)
        {
            var existe = await db.DossieVocalItens.AnyAsync(i => i.SecaoId == secao.Id && i.Nome == nome, ct);
            if (existe) return;

            var proxima = ordem ?? (await db.DossieVocalItens.CountAsync(i => i.SecaoId == secao.Id, ct) + 1);
            db.DossieVocalItens.Add(new DossieVocalItem
            {
                SecaoId = secao.Id, Nome = nome, SugestoesCsv = sugestoes, Ordem = proxima, Ativo = true
            });
        }
    }
}

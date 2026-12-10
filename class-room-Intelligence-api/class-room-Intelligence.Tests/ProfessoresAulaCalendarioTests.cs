#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Domain.Entities.Usuarios;
using ClassRoomIntelligence.Infrastructure.Persistence;
using ClassRoomIntelligence.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Historia "Professores por aula + calendario navegavel" (CRI-006):
    ///  - o curso tem um RESPONSAVEL (dono, salvo se o ADMIN apontar outro);
    ///  - a aula pode ter PROFESSORES diferentes, desde que da equipe do curso;
    ///  - os professores aparecem nos detalhes da aula e do curso;
    ///  - o calendario traz contexto e leva ate a aula.
    /// </summary>
    [Collection("Banco")]
    public sealed class ProfessoresAulaCalendarioTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public ProfessoresAulaCalendarioTests(BancoFixture banco) => _banco = banco;

        private static ProjetoRequestDto Curso(string nome) => new()
        {
            Nome = nome, Descricao = "Curso", Categoria = "matematica"
        };

        private static Usuario NovoProfessor(string nome) => new()
        {
            Nome = nome, Email = $"prof{Guid.NewGuid():N}@teste.local",
            Perfil = "PROFESSOR", SenhaHash = "x", Ativo = true
        };

        private static AulaRequestDto Aula(Guid classeId, string titulo, DateTime data, List<Guid>? professores = null) => new()
        {
            ClasseId = classeId, Titulo = titulo, Conteudo = "C",
            DataAula = data, EstreiaImediata = true,
            ProfessorIds = professores ?? new List<Guid>()
        };

        [Fact]
        public async Task Curso_sem_responsavel_apontado_tem_o_dono_como_responsavel()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var criado = await new ProjetoService(db).CriarAsync(Curso($"Curso {Guid.NewGuid():N}"), c.EscopoProfessor);

            var dono = Assert.Single(criado.Professores, p => p.Principal);
            Assert.True(dono.Responsavel);
            Assert.Equal(c.ProfessorId, criado.ResponsavelId);
        }

        [Fact]
        public async Task Admin_aponta_outro_da_equipe_como_responsavel_sem_transferir_do_dono()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var outro = NovoProfessor("Coordenadora");
            db.Usuarios.Add(outro);
            await db.SaveChangesAsync();

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.ProfessorIds = new List<Guid> { outro.Id };
            dto.ResponsavelId = outro.Id;

            var criado = await new ProjetoService(db).CriarAsync(dto, c.EscopoAdminComDono);

            Assert.Equal(outro.Id, criado.ResponsavelId);
            var resp = Assert.Single(criado.Professores, p => p.Responsavel);
            Assert.Equal(outro.Id, resp.Id);
            Assert.False(resp.Principal);                          // a propriedade segue com o dono
            Assert.Equal(c.ProfessorId, Assert.Single(criado.Professores, p => p.Principal).Id);
        }

        [Fact]
        public async Task Responsavel_co_atuante_aparece_uma_vez_so_na_equipe()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var outro = NovoProfessor("Responsavel Coautor");
            db.Usuarios.Add(outro);
            await db.SaveChangesAsync();

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.ProfessorIds = new List<Guid> { outro.Id };
            dto.ResponsavelId = outro.Id;
            var criado = await new ProjetoService(db).CriarAsync(dto, c.EscopoAdminComDono);

            // O defeito encontrado no navegador: coautor responsavel aparecia duas
            // vezes (responsavel + co-atuante) e o dono tambem virava responsavel.
            Assert.Equal(2, criado.Professores.Count);
            Assert.Equal(2, criado.Professores.Select(p => p.Id).Distinct().Count());
            Assert.Single(criado.Professores, p => p.Responsavel);
            Assert.Equal(outro.Id, criado.Professores.Single(p => p.Responsavel).Id);
            Assert.False(criado.Professores.Single(p => p.Principal).Responsavel);
        }

        [Fact]
        public async Task Responsavel_fora_da_equipe_e_recusado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var estranho = NovoProfessor("De Outro Curso");
            db.Usuarios.Add(estranho);
            await db.SaveChangesAsync();

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.ResponsavelId = estranho.Id;                        // nao esta na equipe

            await Assert.ThrowsAsync<ArgumentException>(
                () => new ProjetoService(db).CriarAsync(dto, c.EscopoAdminComDono));
        }

        [Fact]
        public async Task Aula_aceita_professores_diferentes_e_os_mostra_no_detalhe()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var outro = NovoProfessor("Professor de Robotica");
            db.Usuarios.Add(outro);
            await db.SaveChangesAsync();

            // Equipe do curso: dono + outro. Cada aula pode ter um recorte.
            var curso = Curso($"Curso {Guid.NewGuid():N}");
            curso.ProfessorIds = new List<Guid> { outro.Id };
            var projeto = await new ProjetoService(db).CriarAsync(curso, c.EscopoAdminComDono);

            // A aula precisa de uma TURMA DESSE curso (a do cenario e de outro).
            var classe = await new ClasseService(db).CriarAsync(new ClasseRequestDto
            {
                ProjetoId = projeto.Id, Nome = "Turma do curso", Ano = "2026", Semestre = "1"
            }, c.EscopoAdminComDono);

            var aulas = new AulaService(db);
            var soCoautor = await aulas.CriarAsync(
                Aula(classe.Id, "Aula com a coautora", DateTime.UtcNow.Date.AddDays(20), new List<Guid> { outro.Id }),
                c.EscopoAdminComDono);

            Assert.Single(soCoautor.Professores);
            Assert.Equal(outro.Id, soCoautor.Professores[0].Id);
            Assert.Equal("Professor de Robotica", soCoautor.Professores[0].Nome);

            // Aula sem professores declarados herda a equipe do curso (dono + coautor).
            var herda = await aulas.CriarAsync(
                Aula(classe.Id, "Aula da equipe", DateTime.UtcNow.Date.AddDays(21)),
                c.EscopoAdminComDono);
            Assert.Equal(2, herda.Professores.Count);
            Assert.True(herda.Professores[0].Principal);

            // Na LISTAGEM os professores vem junto (sem abrir a aula).
            var lista = await aulas.ListarAsync(classe.Id, null, null, c.EscopoAdminComDono);
            Assert.Contains(lista, a => a.Id == soCoautor.Id && a.Professores.Any(p => p.Id == outro.Id));
        }

        [Fact]
        public async Task Professor_fora_da_equipe_nao_pode_dar_a_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var estranho = NovoProfessor("Estranho");
            db.Usuarios.Add(estranho);
            await db.SaveChangesAsync();

            // Curso do cenario nao tem co-atuantes: apenas o dono e da equipe.
            await Assert.ThrowsAsync<ArgumentException>(() =>
                new AulaService(db).CriarAsync(
                    Aula(c.ClasseId, "Aula do estranho", DateTime.UtcNow.Date.AddDays(22), new List<Guid> { estranho.Id }),
                    c.EscopoProfessor));
        }

        [Fact]
        public async Task Aluno_nao_e_aceito_como_professor_da_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            await Assert.ThrowsAsync<ArgumentException>(() =>
                new AulaService(db).CriarAsync(
                    Aula(c.ClasseId, "Aula com aluno", DateTime.UtcNow.Date.AddDays(23), new List<Guid> { c.AlunoId }),
                    c.EscopoProfessor));
        }

        [Fact]
        public async Task Calendario_traz_contexto_da_aula_para_navegar()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var data = DateTime.UtcNow.Date.AddDays(14);
            var aula = await new AulaService(db).CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Aula no calendario", Conteudo = "C",
                DataAula = data, EstreiaImediata = true, CargaHoraria = 1.5m,
                Materiais = new List<MaterialRequestDto>
                {
                    new() { Tipo = TipoMaterial.Link, UrlExterna = "https://exemplo.com", Titulo = "Link" }
                }
            }, c.EscopoProfessor);

            var eventos = await new AulaService(db).CalendarioAsync(c.ClasseId, data.Year, data.Month, c.EscopoProfessor);
            var evento = eventos.Single(e => e.AulaId == aula.Id);

            Assert.Equal("Aula no calendario", evento.Titulo);
            Assert.Equal(c.ClasseId, evento.ClasseId);
            Assert.False(string.IsNullOrWhiteSpace(evento.ClasseNome));
            Assert.Equal(c.ProjetoId, evento.ProjetoId);
            Assert.False(string.IsNullOrWhiteSpace(evento.ProjetoNome));
            Assert.Equal(1.5m, evento.CargaHoraria);
            Assert.Equal(1, evento.QuantidadeMateriais);
            Assert.True(evento.ParaTurmaInteira);
            // Aula sem autores explicitos: mostra o responsavel/dono do curso.
            Assert.Contains("Professor Teste", evento.Professores);
        }
    }
}

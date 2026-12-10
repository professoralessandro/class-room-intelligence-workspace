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
    /// Historia "detalhes do curso" (CRI-004):
    ///  - resumo, categoria, carga horaria do curso e dos professores;
    ///  - um curso pode ter mais de um professor (dono + co-atuantes);
    ///  - o co-professor enxerga e edita o curso, mas so o ADMIN troca a equipe;
    ///  - a aula tem carga horaria propria e o curso soma as cargas informadas;
    ///  - o filtro por categoria e a lista de categorias da vitrine.
    /// </summary>
    [Collection("Banco")]
    public sealed class ProjetoDetalhesTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public ProjetoDetalhesTests(BancoFixture banco) => _banco = banco;

        private static ProjetoRequestDto Curso(string nome) => new()
        {
            Nome = nome,
            Descricao = "Curso completo de matematica",
            Resumo = "Algebra e geometria do basico ao ENEM.",
            Categoria = "matematica",
            CargaHoraria = 40.5m,
            Preco = 199.90m,
            Cor = "#4F46E5",
        };

        private static Usuario NovoProfessor(string nome) => new()
        {
            Nome = nome, Email = $"prof{Guid.NewGuid():N}@teste.local",
            Perfil = "PROFESSOR", SenhaHash = "x", Ativo = true
        };

        [Fact]
        public async Task Detalhes_do_curso_chegam_na_listagem()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            var criado = await service.CriarAsync(Curso($"Curso {Guid.NewGuid():N}"), c.EscopoProfessor);

            Assert.Equal("Algebra e geometria do basico ao ENEM.", criado.Resumo);
            Assert.Equal("Matematica", criado.Categoria);          // Title Case
            Assert.Equal(40.5m, criado.CargaHoraria);

            var lido = (await service.ListarAsync(c.EscopoProfessor)).Single(p => p.Id == criado.Id);
            Assert.Equal("Matematica", lido.Categoria);
            Assert.Equal(40.5m, lido.CargaHoraria);
            Assert.Equal("Algebra e geometria do basico ao ENEM.", lido.Resumo);
        }

        [Fact]
        public async Task Curso_mostra_o_dono_e_os_co_atuantes_uma_vez_cada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var outroProf = NovoProfessor("Professora Co-atuante");
            db.Usuarios.Add(outroProf);
            await db.SaveChangesAsync();

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            // O ADMIN cria o curso J"A com o dono definido: o ProfessorIds e so o
            // co-atuante (hoje o ADMIN cria sem dono e ele vira o dono).
            dto.ProfessorIds = new List<Guid> { outroProf.Id };

            var criado = await new ProjetoService(db).CriarAsync(dto, c.EscopoAdminComDono);

            // O dono (do token, RN02) vem PRIMEIRO e marcado; o ProfessorIds e
            // so co-atuante. O dono enviado de volta nao duplica (2, e nao 3).
            Assert.Equal(2, criado.Professores.Count);
            var dono = Assert.Single(criado.Professores, p => p.Principal);
            Assert.Equal(criado.Professores[0].Id, dono.Id);
            Assert.Equal(c.ProfessorId, dono.Id);
            Assert.Equal(outroProf.Id, criado.Professores[1].Id);
            Assert.Equal("Professora Co-atuante", criado.Professores[1].Nome);
        }

        [Fact]
        public async Task Co_professor_enxerga_e_edita_o_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var outroProf = NovoProfessor("Co-autor");
            db.Usuarios.Add(outroProf);
            await db.SaveChangesAsync();

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.ProfessorIds = new List<Guid> { outroProf.Id };
            // O ADMIN cria: o dono e o admin (todo ADMIN e professor) e o outro
            // professor vira co-atuante (RN02: nao ha como "emprestar" o dono
            // de outro no DTO).
            var criado = await new ProjetoService(db).CriarAsync(dto, c.EscopoAdmin);

            var escopoCoautor = new EscopoUsuario(outroProf.Id, "PROFESSOR", outroProf.Id, null);

            // RN18: ve o curso na vitrine...
            var lista = await new ProjetoService(db).ListarAsync(escopoCoautor);
            Assert.Contains(lista, p => p.Id == criado.Id);

            // ...e consegue editar.
            await using var db2 = _banco.NovoContexto();
            var edicao = Curso(criado.Nome);
            edicao.Resumo = "Resumo atualizado pelo co-professor";
            var atualizado = await new ProjetoService(db2).AtualizarAsync(criado.Id, edicao, escopoCoautor);
            Assert.Equal("Resumo atualizado pelo co-professor", atualizado.Resumo);
        }

        [Fact]
        public async Task So_o_admin_troca_os_professores_do_curso()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var outroProf = NovoProfessor("Intruso");
            db.Usuarios.Add(outroProf);
            await db.SaveChangesAsync();

            var criado = await new ProjetoService(db).CriarAsync(Curso($"Curso {Guid.NewGuid():N}"), c.EscopoAdminComDono);

            // RN19: o professor DONO edita o curso, mas nao a equipe.
            await using (var db2 = _banco.NovoContexto())
            {
                var tentativa = Curso(criado.Nome);
                tentativa.ProfessorIds = new List<Guid> { outroProf.Id };
                await new ProjetoService(db2).AtualizarAsync(criado.Id, tentativa, c.EscopoProfessor);
            }

            await using (var db3 = _banco.NovoContexto())
            {
                var lido = (await new ProjetoService(db3).ListarAsync(c.EscopoProfessor)).Single(p => p.Id == criado.Id);
                Assert.Single(lido.Professores);                       // so o dono
                Assert.True(lido.Professores[0].Principal);
            }

            // O ADMIN pode: a lista passa a ter o dono + o outro professor.
            await using (var db4 = _banco.NovoContexto())
            {
                var adminEdit = Curso(criado.Nome);
                adminEdit.ProfessorIds = new List<Guid> { outroProf.Id };
                await new ProjetoService(db4).AtualizarAsync(criado.Id, adminEdit, c.EscopoAdmin);
            }

            await using (var db5 = _banco.NovoContexto())
            {
                var lido = (await new ProjetoService(db5).ListarAsync(c.EscopoProfessor)).Single(p => p.Id == criado.Id);
                Assert.Equal(2, lido.Professores.Count);
                Assert.Contains(lido.Professores, p => p.Id == outroProf.Id);
            }
        }

        [Fact]
        public async Task Professor_inexistente_na_equipe_e_recusado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.ProfessorIds = new List<Guid> { Guid.NewGuid() };   // nunca existiu

            await Assert.ThrowsAsync<ArgumentException>(() => new ProjetoService(db).CriarAsync(dto, c.EscopoAdmin));
        }

        [Fact]
        public async Task Aluno_nao_e_aceito_como_professor()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.ProfessorIds = new List<Guid> { c.AlunoId };        // e ALUNO

            await Assert.ThrowsAsync<ArgumentException>(() => new ProjetoService(db).CriarAsync(dto, c.EscopoAdmin));
        }

        [Fact]
        public async Task Aula_tem_carga_horaria_e_o_curso_soma_as_cargas_informadas()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var aulas = new AulaService(db);

            // A aula do cenario comeca sem carga; esta recebe 1.5h.
            await aulas.AtualizarAsync(c.AulaId, new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Aula da turma", Conteudo = "Conteudo",
                DataAula = DateTime.UtcNow.Date.AddDays(1), CargaHoraria = 1.5m
            }, c.EscopoProfessor);

            // Segunda aula: 2h. A terceira fica SEM carga (nao pode somar como 0).
            await aulas.CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Aula 2", Conteudo = "Conteudo",
                DataAula = DateTime.UtcNow.Date.AddDays(3), CargaHoraria = 2m
            }, c.EscopoProfessor);
            await aulas.CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Aula 3", Conteudo = "Conteudo",
                DataAula = DateTime.UtcNow.Date.AddDays(4)
            }, c.EscopoProfessor);

            var lista = await aulas.ListarAsync(c.ClasseId, null, null, c.EscopoProfessor);
            Assert.Equal(1.5m, lista.Single(a => a.Id == c.AulaId).CargaHoraria);

            var projeto = (await new ProjetoService(db).ListarAsync(c.EscopoProfessor)).Single(p => p.Id == c.ProjetoId);
            // Cenario cria 2 aulas + 2 novas = 4; soma so as que informam carga.
            Assert.Equal(4, projeto.QuantidadeAulas);
            Assert.Equal(3.5m, projeto.CargaHorariaAulas);
        }

        [Fact]
        public async Task Carga_horaria_negativa_e_recusada()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);

            var dto = Curso($"Curso {Guid.NewGuid():N}");
            dto.CargaHoraria = -1m;
            await Assert.ThrowsAsync<ArgumentException>(() => new ProjetoService(db).CriarAsync(dto, c.EscopoProfessor));

            await Assert.ThrowsAsync<ArgumentException>(() => new AulaService(db).CriarAsync(new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Aula negativa", Conteudo = "C",
                DataAula = DateTime.UtcNow.Date.AddDays(9), CargaHoraria = -2m
            }, c.EscopoProfessor));
        }

        [Fact]
        public async Task Filtro_por_categoria_ignora_caixa_e_serie_a_lista_de_categorias()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ProjetoService(db);

            var matematica = Curso($"Mat {Guid.NewGuid():N}");
            matematica.Categoria = "Matematica";
            var informatica = Curso($"Info {Guid.NewGuid():N}");
            informatica.Categoria = "INFORMATICA";

            var cursoMat = await service.CriarAsync(matematica, c.EscopoProfessor);
            await service.CriarAsync(informatica, c.EscopoProfessor);

            // "matematica" (minusculo) tem que achar o curso gravado como "Matematica".
            var filtrado = await service.ListarAsync(c.EscopoProfessor, "matematica");
            Assert.Contains(filtrado, p => p.Id == cursoMat.Id);
            Assert.DoesNotContain(filtrado, p => p.Categoria == "Informatica");

            var categorias = await service.CategoriasAsync(c.EscopoProfessor);
            Assert.Contains("Matematica", categorias);
            Assert.Contains("Informatica", categorias);
            Assert.DoesNotContain(null!, categorias);

            // Sem filtro volta tudo (o do cenario nao tem categoria e nao entra
            // nas categorias, mas entra na lista).
            var todas = await service.ListarAsync(c.EscopoProfessor);
            Assert.Contains(todas, p => p.Id == c.ProjetoId && p.Categoria == null);
        }
    }
}

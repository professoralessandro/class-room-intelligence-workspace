#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Services;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Secao 7.1 do FEATURE: os casos de backend que garantem o escopo, a
    /// visibilidade do comentario privado e as validacoes de material/data.
    ///
    /// Roda contra o SQL Server do compose (ver BancoFixture).
    /// </summary>
    [Collection("Banco")]
    public sealed class AulaServiceTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public AulaServiceTests(BancoFixture banco) => _banco = banco;

        // ------------------------------------------------------------------
        // ESCOPO (RN01 / RN05)
        // ------------------------------------------------------------------

        [Fact]
        public async Task Professor_lista_somente_aulas_das_suas_classes()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var aulas = await service.ListarAsync(null, null, null, c.EscopoProfessor);

            Assert.Contains(aulas, a => a.Id == c.AulaId);
            Assert.DoesNotContain(aulas, a => a.ClasseId == c.OutraClasseId);
        }

        [Fact]
        public async Task Outro_professor_nao_ve_a_aula_do_professor_dono()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var aulas = await service.ListarAsync(null, null, null, c.EscopoOutroProfessor);

            Assert.DoesNotContain(aulas, a => a.Id == c.AulaId);
        }

        [Fact]
        public async Task Aluno_ve_aula_da_turma_e_nao_a_individual_de_outro_aluno()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var aulas = await service.ListarAsync(null, null, null, c.EscopoAluno);

            // RN05: AulaAluno vazio = turma inteira -> o aluno ve.
            Assert.Contains(aulas, a => a.Id == c.AulaId);
            // Destinada a outro aluno -> nao aparece.
            Assert.DoesNotContain(aulas, a => a.Id == c.AulaDeOutroAlunoId);
        }

        [Fact]
        public async Task Aluno_nao_acessa_aula_de_classe_em_que_nao_esta_matriculado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            // Aula de outra classe (nao matriculado) -> 404 (nao esta nas visiveis).
            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => service.ObterAsync(c.AulaDeOutroAlunoId, c.EscopoAluno));
        }

        // ------------------------------------------------------------------
        // COMENTARIOS (RN03 / RN04) e secao 4.2 (detalhe traz os visiveis)
        // ------------------------------------------------------------------

        [Fact]
        public async Task Detalhe_da_aula_para_aluno_nao_traz_comentario_privado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var aula = await service.ObterAsync(c.AulaId, c.EscopoAluno);

            Assert.NotEmpty(aula.Comentarios);
            Assert.DoesNotContain(aula.Comentarios, x => x.Visibilidade == VisibilidadeComentario.Privado);
            Assert.Contains(aula.Comentarios, x => x.Texto == "publico do professor");
        }

        [Fact]
        public async Task Detalhe_da_aula_para_professor_traz_comentario_privado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var aula = await service.ObterAsync(c.AulaId, c.EscopoProfessor);

            Assert.Contains(aula.Comentarios, x => x.Visibilidade == VisibilidadeComentario.Privado);
        }

        [Fact]
        public async Task Aluno_que_pede_privado_e_gravado_como_publico()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ComentarioService(db);

            // Regra nova: comentario de ALUNO e SEMPRE publico. O servidor ignora o
            // "Privado" pedido e grava Publico (nao vira 403, que esconderia do
            // aluno que o comentario dele saiu publico).
            var dto = new ComentarioRequestDto { Texto = "quero privado", Visibilidade = VisibilidadeComentario.Privado };

            var criado = await service.ComentarAulaAsync(c.AulaId, dto, c.EscopoAluno);

            Assert.Equal(VisibilidadeComentario.Publico, criado.Visibilidade);
        }

        [Fact]
        public async Task Comentario_privado_de_aluno_nao_vaza_na_listagem_do_aluno()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ComentarioService(db);

            // Mesmo que exista uma linha Privado de ALUNO (legado/defeito), a
            // listagem do aluno continua so com Publico -- filtro no servidor.
            db.AulaComentarios.Add(new ClassRoomIntelligence.Domain.Entities.ClassRoom.AulaComentario
            {
                AulaId = c.AulaId, AutorId = c.AlunoId, Texto = "legado privado",
                Visibilidade = VisibilidadeComentario.Privado, Ativo = true
            });
            await db.SaveChangesAsync();

            var lista = await service.ListarDaAulaAsync(c.AulaId, c.EscopoAluno);

            Assert.DoesNotContain(lista, x => x.Visibilidade == VisibilidadeComentario.Privado);
        }

        [Fact]
        public async Task Comentario_do_aluno_e_gravado_como_publico()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new ComentarioService(db);

            // Mesmo pedindo Publico, o servidor nao confia no corpo: força Publico.
            var criado = await service.ComentarAulaAsync(
                c.AulaId,
                new ComentarioRequestDto { Texto = "comentario do aluno", Visibilidade = VisibilidadeComentario.Publico },
                c.EscopoAluno);

            Assert.Equal(VisibilidadeComentario.Publico, criado.Visibilidade);
        }

        // ------------------------------------------------------------------
        // AUTORIZACAO DE ESCRITA (regressao do IDOR de escrita)
        // ------------------------------------------------------------------

        [Fact]
        public async Task Aluno_nao_pode_criar_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var dto = new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "invasao", Conteudo = "x",
                DataAula = DateTime.UtcNow.Date.AddDays(30)
            };

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.CriarAsync(dto, c.EscopoAluno));
        }

        [Fact]
        public async Task Aluno_nao_pode_desativar_aula()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.DesativarAsync(c.AulaId, c.EscopoAluno));

            // E a aula continua ativa no banco.
            await using var check = _banco.NovoContexto();
            var aula = await check.Aulas.FindAsync(c.AulaId);
            Assert.True(aula!.Ativo);
        }

        [Fact]
        public async Task Professor_de_outra_classe_nao_pode_criar_aula_na_classe_alheia()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var dto = new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "invasao", Conteudo = "x",
                DataAula = DateTime.UtcNow.Date.AddDays(31)
            };

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => service.CriarAsync(dto, c.EscopoOutroProfessor));
        }

        // ------------------------------------------------------------------
        // REGRAS DE CONTEUDO (RN06) e CONFLITO (409)
        // ------------------------------------------------------------------

        [Fact]
        public async Task Material_sem_conteudo_e_rejeitado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var dto = new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "sem material", Conteudo = "x",
                DataAula = DateTime.UtcNow.Date.AddDays(40),
                Materiais = new List<MaterialRequestDto> { new() { Tipo = TipoMaterial.Pdf, Titulo = "sem nada" } }
            };

            await Assert.ThrowsAsync<ArgumentException>(() => service.CriarAsync(dto, c.EscopoProfessor));
        }

        [Fact]
        public async Task Material_com_arquivo_e_url_ao_mesmo_tempo_e_rejeitado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var dto = new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "dois conteudos", Conteudo = "x",
                DataAula = DateTime.UtcNow.Date.AddDays(41),
                Materiais = new List<MaterialRequestDto>
                {
                    new() { Tipo = TipoMaterial.Link, ArquivoFileId = Guid.NewGuid(), UrlExterna = "https://x.test" }
                }
            };

            await Assert.ThrowsAsync<ArgumentException>(() => service.CriarAsync(dto, c.EscopoProfessor));
        }

        [Fact]
        public async Task Data_duplicada_na_mesma_classe_gera_conflito()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            // Aula do cenario esta em DataAula = hoje+1.
            var dto = new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "outra na mesma data", Conteudo = "x",
                DataAula = DateTime.UtcNow.Date.AddDays(1)
            };

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarAsync(dto, c.EscopoProfessor));
        }

        [Fact]
        public async Task Aula_valida_e_criada_com_materiais_e_para_a_turma()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var dto = new AulaRequestDto
            {
                ClasseId = c.ClasseId, Titulo = "Aula nova", Conteudo = "conteudo",
                DataAula = DateTime.UtcNow.Date.AddDays(50),
                Materiais = new List<MaterialRequestDto>
                {
                    new() { Tipo = TipoMaterial.Youtube, UrlExterna = "https://youtu.be/abc", Titulo = "Video" },
                    new() { Tipo = TipoMaterial.Pdf, ArquivoFileId = Guid.NewGuid(), Titulo = "Lista" }
                }
            };

            var criada = await service.CriarAsync(dto, c.EscopoProfessor);

            Assert.NotEqual(Guid.Empty, criada.Id);
            Assert.True(criada.ParaTurmaInteira);          // lista vazia = turma
            Assert.Equal(2, criada.Materiais.Count);
        }

        // ------------------------------------------------------------------
        // CALENDARIO (secao 4.2)
        // ------------------------------------------------------------------

        [Fact]
        public async Task Calendario_devolve_a_aula_no_mes_correto()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new AulaService(db);

            var data = DateTime.UtcNow.Date.AddDays(1);
            var eventos = await service.CalendarioAsync(c.ClasseId, data.Year, data.Month, c.EscopoProfessor);

            Assert.Contains(eventos, e => e.AulaId == c.AulaId);
        }
    }
}

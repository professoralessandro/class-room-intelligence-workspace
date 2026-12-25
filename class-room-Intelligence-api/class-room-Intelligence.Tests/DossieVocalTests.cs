#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Application.Interfaces;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
using ClassRoomIntelligence.Infrastructure.Persistence;
using ClassRoomIntelligence.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
#endregion REFERENCES

namespace ClassRoomIntelligence.Tests
{
    /// <summary>
    /// Dossie vocal (CRI-012).
    ///
    /// O que estes testes PROVAM (nao "o botao" -- a autoridade real e o servico):
    ///   RN80 -- o ALUNO nao le nem escreve a dossie (403 em tudo);
    ///   RN81 -- so curso de CANTO libera; aluno fora do curso nao tem dossie;
    ///   RN82 -- professor de outro curso nao abre a dossie;
    ///   RN83 -- conteudo DINAMICO: parametro novo, conjunto novo, secao nova e
    ///           grade celula-a-celula (upsert) -- tudo pelo modelo da Ficha;
    ///   RN84 -- remocao e logica e o historico fica.
    /// </summary>
    [Collection("Banco")]
    public sealed class DossieVocalTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public DossieVocalTests(BancoFixture banco) => _banco = banco;

        private sealed class CantoCenario
        {
            public required Cenario Base { get; init; }
            public required Guid ProjetoId { get; init; }
            public required Guid ProfessorDoCantoId { get; init; }
            public EscopoUsuario EscopoProfessor => new(ProfessorDoCantoId, "PROFESSOR", ProfessorDoCantoId, null);
            public EscopoUsuario EscopoProfessorDoCanto => EscopoProfessor;
            public EscopoUsuario EscopoAluno => Base.EscopoAluno;
            public EscopoUsuario EscopoOutroProfessor => Base.EscopoOutroProfessor;
            public EscopoUsuario EscopoAdmin => Base.EscopoAdmin;
            public Guid AlunoId => Base.AlunoId;
        }

        /// <summary>
        /// Cria um curso de CANTO do mesmo professor do cenario, com o aluno
        /// vinculado pelo vinculo de CURSO (AlunoProjetos) -- o jeito que o
        /// ADMIN cadastra antes de existir turma.
        /// </summary>
        private static async Task<CantoCenario> CriarCantoAsync(ClassRoomDbContext db)
        {
            var c = await Cenario.CriarAsync(db);
            var canto = new Projeto
            {
                Nome = $"Canto {Guid.NewGuid():N}",
                ProfessorId = c.ProfessorId,
                Categoria = "Canto",
                Ativo = true
            };
            db.Projetos.Add(canto);
            await db.SaveChangesAsync();
            db.AlunoProjetos.Add(new AlunoProjeto { ProjetoId = canto.Id, AlunoId = c.AlunoId, Ativo = true });
            await db.SaveChangesAsync();

            return new CantoCenario
            {
                Base = c,
                ProjetoId = canto.Id,
                ProfessorDoCantoId = c.ProfessorId
            };
        }

        /// <summary>Curso de TECLADO do mesmo professor, com o mesmo aluno vinculado.</summary>
        private static async Task<Guid> CriarTecladoAsync(ClassRoomDbContext db, CantoCenario cc)
        {
            var teclado = new Projeto
            {
                Nome = $"Teclado {Guid.NewGuid():N}",
                ProfessorId = cc.ProfessorDoCantoId,
                Categoria = "Teclado",
                Ativo = true
            };
            db.Projetos.Add(teclado);
            await db.SaveChangesAsync();
            db.AlunoProjetos.Add(new AlunoProjeto { ProjetoId = teclado.Id, AlunoId = cc.AlunoId, Ativo = true });
            await db.SaveChangesAsync();
            return teclado.Id;
        }

        // =====================================================================
        // CATALOGO DINAMICO (o formulario nunca e estatico)
        // =====================================================================

        [Fact]
        public async Task Catalogo_traz_o_modelo_da_ficha_com_secoes_parametros_e_conjuntos()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new DossieVocalService(db);

            var catalogo = await service.CatalogoAsync(c.EscopoProfessor);

            // Conjuntos = colunas da grade.
            Assert.Equal(new[] { "Inicial", "30 dias", "60 dias", "90 dias" },
                catalogo.Conjuntos.OrderBy(x => x.Ordem).Select(x => x.Nome).ToArray());

            var escala = catalogo.Secoes.Single(s => s.Tipo == "ESCALA");
            // O catalogo e COMPARTILHADO e o gestor pode adicionar parametros:
            // o teste prova o modelo padrao, nao uma contagem fechada.
            foreach (var nome in DossieVocalModelo.ParametrosEscala)
                Assert.Contains(escala.Itens, i => i.Nome == nome);
            Assert.Contains(escala.Itens, i => i.Nome == "Afinacao");
            Assert.Contains(escala.Itens, i => i.Nome == "Percepcao auditiva");

            var medidas = catalogo.Secoes.Single(s => s.Tipo == "MEDIDAS");
            var fonacao = medidas.Itens.Single(i => i.Nome == "Tempo maximo de fonacao (s)");
            // Autocomplete: sugestoes vem prontas para o select.
            Assert.Contains("30", fonacao.Sugestoes);

            var registros = catalogo.Secoes.Single(s => s.Tipo == "REGISTROS");
            Assert.Contains(registros.Itens, i => i.Nome == "Falsete");
        }

        [Fact]
        public async Task Semear_duas_vezes_nao_duplica_nada()
        {
            await using var db = _banco.NovoContexto();
            await Cenario.CriarAsync(db);
            await DossieVocalSeeder.SemearAsync(db);
            await DossieVocalSeeder.SemearAsync(db);

            Assert.Equal(4, await db.DossieVocalConjuntos.CountAsync());
            Assert.Equal(3, await db.DossieVocalSecoes.CountAsync());
        }

        [Fact]
        public async Task Gestor_adiciona_parametro_novo_e_ele_vira_linha_no_catalogo()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var catalogo = await service.CatalogoAsync(cc.EscopoProfessor);
            var escala = catalogo.Secoes.Single(s => s.Tipo == "ESCALA");

            var novo = await service.CriarItemAsync(new DossieItemRequestDto
            {
                SecaoId = escala.Id,
                Nome = "Vibrato controlado",
                Descricao = "Controle de vibrato em notas longas",
                Sugestoes = "1,2,3,4,5"
            }, cc.EscopoProfessor);

            var depois = await service.CatalogoAsync(cc.EscopoProfessor);
            var item = depois.Secoes.Single(s => s.Id == escala.Id).Itens.Single(i => i.Id == novo.Id);
            Assert.Equal("Vibrato controlado", item.Nome);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, item.Sugestoes.ToArray());
        }

        [Fact]
        public async Task Parametro_duplicado_na_mesma_secao_e_conflito()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new DossieVocalService(db);
            var escala = (await service.CatalogoAsync(c.EscopoProfessor)).Secoes.Single(s => s.Tipo == "ESCALA");

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CriarItemAsync(
                new DossieItemRequestDto { SecaoId = escala.Id, Nome = "Afinacao" }, c.EscopoProfessor));
        }

        [Fact]
        public async Task Gestor_adiciona_conjunto_e_conjunto_vira_coluna_sem_perder_a_grade()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);

            var novo = await service.CriarConjuntoAsync(
                new DossieConjuntoRequestDto { Nome = "120 dias" }, cc.EscopoProfessor);

            var catalogo = await service.CatalogoAsync(cc.EscopoProfessor);
            Assert.Contains(catalogo.Conjuntos, x => x.Id == novo.Id && x.Nome == "120 dias");
            Assert.Equal(5, catalogo.Conjuntos.Count);
        }

        [Fact]
        public async Task Conjunto_com_valores_na_grade_nao_pode_ser_removido()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var catalogo = await service.CatalogoAsync(cc.EscopoProfessor);
            var escala = catalogo.Secoes.Single(s => s.Tipo == "ESCALA");
            var afinacao = escala.Itens.Single(i => i.Nome == "Afinacao");
            var inicial = catalogo.Conjuntos.Single(x => x.Nome == "Inicial");

            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessor);
            await service.AtualizarAsync(dossie.Id, new DossieVocalRequestDto
            {
                Respostas = new List<DossieRespostaRequestDto>
                {
                    new() { SecaoId = escala.Id, ItemId = afinacao.Id, ConjuntoId = inicial.Id, Valor = "3" }
                }
            }, cc.EscopoProfessor);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RemoverConjuntoAsync(inicial.Id, cc.EscopoProfessor));
        }

        [Fact]
        public async Task Gestor_adiciona_secao_nova_ao_dossie()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new DossieVocalService(db);

            var nova = await service.CriarSecaoAsync(new DossieSecaoRequestDto
            {
                Nome = "7. Repertorio trabalhado",
                Descricao = "Musicas e dificuldades de repertorio",
                Tipo = "MEDIDAS"
            }, c.EscopoProfessor);

            var catalogo = await service.CatalogoAsync(c.EscopoProfessor);
            Assert.Contains(catalogo.Secoes, s => s.Id == nova.Id && s.Nome == "7. Repertorio trabalhado");
        }

        // =====================================================================
        // LIBERACAO POR CANTO (RN81) E PERMISSOES (RN80/RN82)
        // =====================================================================

        [Fact]
        public async Task Curso_que_nao_e_de_canto_nao_libera_o_dossie()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);       // projeto do cenario sem categoria Canto
            var service = new DossieVocalService(db);

            await Assert.ThrowsAsync<ArgumentException>(() => service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = c.AlunoId, ProjetoId = c.ProjetoId }, c.EscopoProfessor));

            var disp = await service.DisponibilidadeDoAlunoAsync(c.AlunoId, c.EscopoProfessor);
            Assert.False(disp.DossieLiberado);
            Assert.Empty(disp.CursosCanto);
        }

        [Fact]
        public async Task Aluno_em_curso_de_canto_tem_o_dossie_liberado()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);

            var disp = await service.DisponibilidadeDoAlunoAsync(cc.AlunoId, cc.EscopoProfessorDoCanto);

            Assert.True(disp.DossieLiberado);
            var curso = Assert.Single(disp.CursosCanto);
            Assert.Equal(cc.ProjetoId, curso.ProjetoId);
            Assert.Null(curso.DossieId);
        }

        [Fact]
        public async Task Aluno_criado_no_curso_de_canto_gera_dossie_com_o_nome_dele()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);

            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            Assert.Equal(cc.AlunoId, dossie.AlunoId);
            Assert.Equal(cc.ProjetoId, dossie.ProjetoId);
            Assert.Equal("Aluno Teste", dossie.Nome);
            Assert.Equal("Canto", dossie.ProjetoCategoria);

            var disp = await service.DisponibilidadeDoAlunoAsync(cc.AlunoId, cc.EscopoProfessorDoCanto);
            Assert.Equal(dossie.Id, disp.CursosCanto.Single().DossieId);
        }

        [Fact]
        public async Task Criar_duas_vezes_devolve_a_mesma_dossie()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);

            var a = await service.CriarAsync(new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);
            var b = await service.CriarAsync(new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            Assert.Equal(a.Id, b.Id);
            Assert.Equal(1, await db.DossieVocais.CountAsync(d => d.AlunoId == cc.AlunoId));
        }

        [Fact]
        public async Task Aluno_e_vinculado_ao_curso_mas_nao_esta_na_turma_ainda_assim_tem_dossie()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);

            // O AlunoProjetos (vinculo do curso) e suficiente: o ADMIN cadastra o
            // aluno no curso ANTES de existir turma.
            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            Assert.NotNull(dossie);
        }

        [Fact]
        public async Task Aluno_fora_do_curso_nao_tem_dossie()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);

            // OutroAluno nao tem vinculo com o curso de canto.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.Base.OutroAlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto));
        }

        [Fact]
        public async Task Aluno_nao_le_o_proprio_dossie()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            // RN80: documento pedagogico interno. O ALUNO e negado em TUDO.
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ObterAsync(dossie.Id, cc.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListarAsync(null, null, cc.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CatalogoAsync(cc.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.DisponibilidadeDoAlunoAsync(cc.AlunoId, cc.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AtualizarAsync(
                dossie.Id, new DossieVocalRequestDto { PrincipaisAvancos = "tentativa do aluno" }, cc.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CriarSecaoAsync(
                new DossieSecaoRequestDto { Nome = "secao do aluno" }, cc.EscopoAluno));
        }

        [Fact]
        public async Task Professor_de_outro_curso_nao_abre_a_dossie()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ObterAsync(dossie.Id, cc.EscopoOutroProfessor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AtualizarAsync(
                dossie.Id, new DossieVocalRequestDto { PrincipaisAvancos = "invasao" }, cc.EscopoOutroProfessor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RemoverAsync(dossie.Id, cc.EscopoOutroProfessor));
        }

        [Fact]
        public async Task Admin_opera_a_dossie_de_qualquer_curso_de_canto()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoAdmin);

            var lido = await service.ObterAsync(dossie.Id, cc.EscopoAdmin);
            Assert.Equal(dossie.Id, lido.Id);
            Assert.Equal(dossie.Id, lido.Id);
        }

        // =====================================================================
        // GRADE DINAMICA (celula a celula) E SESSAO (secao 6)
        // =====================================================================

        [Fact]
        public async Task Grade_grava_upsert_e_le_de_volta_as_celulas()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var catalogo = await service.CatalogoAsync(cc.EscopoProfessorDoCanto);
            var escala = catalogo.Secoes.Single(s => s.Tipo == "ESCALA");
            var afinacao = escala.Itens.Single(i => i.Nome == "Afinacao");
            var inicial = catalogo.Conjuntos.Single(x => x.Nome == "Inicial");
            var dias30 = catalogo.Conjuntos.Single(x => x.Nome == "30 dias");

            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            await service.AtualizarAsync(dossie.Id, new DossieVocalRequestDto
            {
                Respostas = new List<DossieRespostaRequestDto>
                {
                    new() { SecaoId = escala.Id, ItemId = afinacao.Id, ConjuntoId = inicial.Id, Valor = "2" },
                    new() { SecaoId = escala.Id, ItemId = afinacao.Id, ConjuntoId = dias30.Id, Valor = "3" }
                }
            }, cc.EscopoProfessorDoCanto);

            // A mesma celula de novo: ATUALIZA, nao duplica.
            await service.AtualizarAsync(dossie.Id, new DossieVocalRequestDto
            {
                Respostas = new List<DossieRespostaRequestDto>
                {
                    new() { SecaoId = escala.Id, ItemId = afinacao.Id, ConjuntoId = inicial.Id, Valor = "4" }
                }
            }, cc.EscopoProfessorDoCanto);

            var lido = await service.ObterAsync(dossie.Id, cc.EscopoProfessorDoCanto);
            var daInicial = lido.Respostas.Single(r => r.ItemNome == "Afinacao" && r.ConjuntoId == inicial.Id);
            Assert.Equal("4", daInicial.Valor);
            Assert.Equal(2, lido.Respostas.Count(r => r.ItemNome == "Afinacao"));
        }

        [Fact]
        public async Task Celula_com_parametro_nomeado_novo_semeia_o_item_na_secao()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var catalogo = await service.CatalogoAsync(cc.EscopoProfessorDoCanto);
            var escala = catalogo.Secoes.Single(s => s.Tipo == "ESCALA");
            var inicial = catalogo.Conjuntos.Single(x => x.Nome == "Inicial");

            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            await service.AtualizarAsync(dossie.Id, new DossieVocalRequestDto
            {
                Respostas = new List<DossieRespostaRequestDto>
                {
                    new() { SecaoId = escala.Id, ItemNome = "Vibrato livre", ConjuntoId = inicial.Id, Valor = "3" }
                }
            }, cc.EscopoProfessorDoCanto);

            var depois = await service.CatalogoAsync(cc.EscopoProfessorDoCanto);
            Assert.Contains(depois.Secoes.Single(s => s.Id == escala.Id).Itens, i => i.Nome == "Vibrato livre");
        }

        [Fact]
        public async Task Celula_com_valor_vazio_limpa_a_celula()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var catalogo = await service.CatalogoAsync(cc.EscopoProfessorDoCanto);
            var escala = catalogo.Secoes.Single(s => s.Tipo == "ESCALA");
            var afinacao = escala.Itens.Single(i => i.Nome == "Afinacao");
            var inicial = catalogo.Conjuntos.Single(x => x.Nome == "Inicial");
            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            await service.AtualizarAsync(dossie.Id, new DossieVocalRequestDto
            {
                Respostas = new List<DossieRespostaRequestDto>
                {
                    new() { SecaoId = escala.Id, ItemId = afinacao.Id, ConjuntoId = inicial.Id, Valor = "4" }
                }
            }, cc.EscopoProfessorDoCanto);
            await service.AtualizarAsync(dossie.Id, new DossieVocalRequestDto
            {
                Respostas = new List<DossieRespostaRequestDto>
                {
                    new() { SecaoId = escala.Id, ItemId = afinacao.Id, ConjuntoId = inicial.Id, Valor = "" }
                }
            }, cc.EscopoProfessorDoCanto);

            var lido = await service.ObterAsync(dossie.Id, cc.EscopoProfessorDoCanto);
            Assert.DoesNotContain(lido.Respostas, r => r.ItemNome == "Afinacao" && r.ConjuntoId == inicial.Id);
        }

        [Fact]
        public async Task Sessao_de_acompanhamento_entra_edita_e_sai_da_dossie()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            var s1 = await service.AdicionarSessaoAsync(dossie.Id, new DossieSessaoRequestDto
            {
                Data = new DateTime(2026, 12, 1),
                ObjetivoAula = "Aquecimento e apoio",
                ExerciciosAplicados = "Vocalizos 1-5",
                RespostaVocal = "Melhor apoio",
                Orientacoes = "Praticar 10 min/dia"
            }, cc.EscopoProfessorDoCanto);

            var s2 = await service.AdicionarSessaoAsync(dossie.Id, new DossieSessaoRequestDto
            {
                Data = new DateTime(2026, 12, 8), ObjetivoAula = "Ressonancia"
            }, cc.EscopoProfessorDoCanto);

            await service.AtualizarSessaoAsync(dossie.Id, s1.Id, new DossieSessaoRequestDto
            {
                Data = new DateTime(2026, 12, 1), ObjetivoAula = "Aquecimento (revisado)"
            }, cc.EscopoProfessorDoCanto);

            var lido = await service.ObterAsync(dossie.Id, cc.EscopoProfessorDoCanto);
            Assert.Equal(2, lido.Sessoes.Count);
            Assert.Equal("Aquecimento (revisado)", lido.Sessoes.Single(x => x.Id == s1.Id).ObjetivoAula);

            await service.RemoverSessaoAsync(dossie.Id, s2.Id, cc.EscopoProfessorDoCanto);
            lido = await service.ObterAsync(dossie.Id, cc.EscopoProfessorDoCanto);
            Assert.Single(lido.Sessoes);
        }

        [Fact]
        public async Task Exclusao_da_dossie_e_logica_e_mantem_o_historico()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);
            var dossie = await service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId }, cc.EscopoProfessorDoCanto);

            await service.RemoverAsync(dossie.Id, cc.EscopoProfessorDoCanto);

            await using var check = _banco.NovoContexto();
            var linha = await check.DossieVocais.FirstOrDefaultAsync(d => d.Id == dossie.Id);
            Assert.NotNull(linha);
            Assert.False(linha!.Ativo);                  // RN84/RN10: nao apaga

            await Assert.ThrowsAsync<KeyNotFoundException>(() => service.ObterAsync(dossie.Id, cc.EscopoProfessorDoCanto));
        }

        // =====================================================================
        // TIPOS DE DOSSIE (CRI-012) -- o menu "Dossie" e generico
        // =====================================================================

        [Fact]
        public async Task Tipos_trazem_o_vocal_disponivel_e_so_os_disponiveis_quando_filtrado()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new DossieVocalService(db);

            // Primeiro acesso semeia o VOCAL.
            var todos = await service.TiposAsync(false, c.EscopoProfessor);
            var vocal = todos.Single(t => t.Codigo == DossieVocalModelo.CodigoVocal);
            Assert.True(vocal.Disponivel);
            Assert.Equal("Canto", vocal.CategoriaCurso);

            // Tipo cadastrado SEM formulario proprio aparece na administracao,
            // mas NAO na escolha do "Novo dossie". Codigo unico: o banco e
            // compartilhado entre os testes da classe.
            var codigo = $"TECLADO_{Guid.NewGuid():N}";
            var tipo = await service.CriarTipoAsync(new DossieTipoRequestDto
            {
                Codigo = codigo, Nome = "Dossie de teclado", CategoriaCurso = "Teclado", Disponivel = false
            }, c.EscopoProfessor);

            var disponiveis = await service.TiposAsync(true, c.EscopoProfessor);
            Assert.Contains(disponiveis, t => t.Codigo == "VOCAL");
            Assert.DoesNotContain(disponiveis, t => t.Id == tipo.Id);
            Assert.Contains(await service.TiposAsync(false, c.EscopoProfessor), t => t.Id == tipo.Id);
        }

        [Fact]
        public async Task Aluno_com_um_curso_de_canto_tem_uma_unica_opcao_de_dossie()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var service = new DossieVocalService(db);

            var disp = await service.DisponibilidadeDoAlunoAsync(cc.AlunoId, cc.EscopoProfessorDoCanto);

            Assert.True(disp.DossieLiberado);
            var opcao = Assert.Single(disp.Opcoes);
            Assert.Equal("VOCAL", opcao.TipoCodigo);
            Assert.Equal("Dossie vocal", opcao.TipoNome);
            Assert.Equal(cc.ProjetoId, opcao.ProjetoId);
            Assert.Null(opcao.DossieId);
        }

        [Fact]
        public async Task Aluno_em_canto_e_teclado_nao_recebe_dossie_de_teclado_porque_o_tipo_nao_esta_disponivel()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var tecladoId = await CriarTecladoAsync(db, cc);
            var service = new DossieVocalService(db);

            var disp = await service.DisponibilidadeDoAlunoAsync(cc.AlunoId, cc.EscopoProfessorDoCanto);

            // So o VOCAL tem formulario hoje: o curso de teclado NAO rende opcao.
            var opcao = Assert.Single(disp.Opcoes);
            Assert.Equal(cc.ProjetoId, opcao.ProjetoId);
            Assert.DoesNotContain(disp.Opcoes, o => o.ProjetoId == tecladoId);

            // Cria-lo direto no teclado e recusado (RN81).
            await Assert.ThrowsAsync<ArgumentException>(() => service.CriarAsync(
                new DossieVocalCriarRequestDto { AlunoId = cc.AlunoId, ProjetoId = tecladoId }, cc.EscopoProfessorDoCanto));
        }

        [Fact]
        public async Task Tipo_habilitado_para_outra_categoria_libera_o_curso_e_aparece_como_opcao()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var tecladoId = await CriarTecladoAsync(db, cc);
            var service = new DossieVocalService(db);

            // O gestor cadastra o dossie de TECLADO e o marca como disponivel.
            var tipoTeclado = await service.CriarTipoAsync(new DossieTipoRequestDto
            {
                Codigo = $"TECLADO_{Guid.NewGuid():N}", Nome = "Dossie de teclado", CategoriaCurso = "Teclado", Disponivel = true
            }, cc.EscopoProfessorDoCanto);

            var disp = await service.DisponibilidadeDoAlunoAsync(cc.AlunoId, cc.EscopoProfessorDoCanto);

            // Dois cursos, dois tipos: o aluno pode escolher.
            Assert.Equal(2, disp.Opcoes.Count);
            Assert.Contains(disp.Opcoes, o => o.TipoCodigo == "VOCAL" && o.ProjetoId == cc.ProjetoId);
            Assert.Contains(disp.Opcoes, o => o.TipoCodigo == tipoTeclado.Codigo && o.ProjetoId == tecladoId);

            // E o tipo escolhido vale na criacao (o curso combina com a categoria).
            var dossie = await service.CriarAsync(new DossieVocalCriarRequestDto
            {
                AlunoId = cc.AlunoId, ProjetoId = tecladoId, DossieTipoId = tipoTeclado.Id
            }, cc.EscopoProfessorDoCanto);
            Assert.Equal(tipoTeclado.Codigo, dossie.TipoCodigo);
        }

        [Fact]
        public async Task Tipo_escolhido_que_nao_combina_com_o_curso_e_recusado()
        {
            await using var db = _banco.NovoContexto();
            var cc = await CriarCantoAsync(db);
            var tecladoId = await CriarTecladoAsync(db, cc);
            var service = new DossieVocalService(db);
            var tipoTeclado = await service.CriarTipoAsync(new DossieTipoRequestDto
            {
                Codigo = $"TECLADO_{Guid.NewGuid():N}", Nome = "Dossie de teclado", CategoriaCurso = "Teclado", Disponivel = true
            }, cc.EscopoProfessorDoCanto);

            // Aluno de canto tentando "dossie de teclado" no curso de canto.
            await Assert.ThrowsAsync<ArgumentException>(() => service.CriarAsync(new DossieVocalCriarRequestDto
            {
                AlunoId = cc.AlunoId, ProjetoId = cc.ProjetoId, DossieTipoId = tipoTeclado.Id
            }, cc.EscopoProfessorDoCanto));
        }

        [Fact]
        public async Task Tipo_sem_formulario_nao_tem_catalogo()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new DossieVocalService(db);
            var tipo = await service.CriarTipoAsync(new DossieTipoRequestDto
            {
                Codigo = $"FUTURO_{Guid.NewGuid():N}", Nome = "Dossie futuro", CategoriaCurso = "Futuro", Disponivel = false
            }, c.EscopoProfessor);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CatalogoAsync(c.EscopoProfessor, tipo.Id));
        }

        [Fact]
        public async Task Tipo_vocal_e_o_base_e_nao_pode_ser_removido()
        {
            await using var db = _banco.NovoContexto();
            var c = await Cenario.CriarAsync(db);
            var service = new DossieVocalService(db);
            var vocal = (await service.TiposAsync(false, c.EscopoProfessor)).Single(t => t.Codigo == "VOCAL");

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RemoverTipoAsync(vocal.Id, c.EscopoProfessor));
        }
    }
}

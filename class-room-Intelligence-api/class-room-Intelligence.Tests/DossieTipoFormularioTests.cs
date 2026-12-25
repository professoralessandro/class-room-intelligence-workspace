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
    /// CRI-013 -- criacao de TIPOS DE DOSSIE com sesoes e itens LIVRES.
    ///
    /// O que estes testes PROVAM:
    ///   - o gestor (ADMIN/PROFESSOR) cria um tipo novo com nome, codigo,
    ///     categoria de curso e o SEU formulario (secoes e itens com nomes
    ///     escolhidos por ele, ordem e sugestoes de autocomplete);
    ///   - o formulario do tipo novo e EXCLUSIVO do tipo: nao herda, nao
    ///     altera e nao some com o VOCAL nem com os dossies existentes;
    ///   - o tipo novo com formulario ja aparece no "+ Novo dossie" para o
    ///     aluno de curso da categoria certa;
    ///   - validacoes: codigo duplicado, secao sem nome/item, item duplicado,
    ///     VOCAL protegido (formulario dele nao e editado por esta tela);
    ///   - ALUNO nao cria tipo nem formulario (RN80).
    /// </summary>
    [Collection("Banco")]
    public sealed class DossieTipoFormularioTests : IClassFixture<BancoFixture>
    {
        private readonly BancoFixture _banco;
        public DossieTipoFormularioTests(BancoFixture banco) => _banco = banco;

        private static DossieTipoComFormularioRequestDto TipoTeclado(string codigo, bool disponivel = true) => new()
        {
            Codigo = codigo,
            Nome = "Dossie de teclado",
            TituloDocumento = "Ficha de acompanhamento de teclado",
            Descricao = "Acompanhamento do aluno de teclado",
            CategoriaCurso = "Teclado",
            Disponivel = disponivel,
            Secoes = new List<DossieFormularioSecaoRequestDto>
            {
                new()
                {
                    Nome = "1. Quem toca",
                    Descricao = "Dados do aluno",
                    Tipo = "MEDIDAS",
                    Itens = new List<DossieFormularioItemRequestDto>
                    {
                        new() { Nome = "Nome artistico" },
                        new() { Nome = "Tempo de estudo (meses)", Sugestoes = "1,3,6,12,24" }
                    }
                },
                new()
                {
                    Nome = "2. Evolucao tecnica",
                    Tipo = "ESCALA",
                    Itens = new List<DossieFormularioItemRequestDto>
                    {
                        new() { Nome = "Independencia das maos" },
                        new() { Nome = "Leitura de partitura" },
                        new() { Nome = "Ritmo e pulsacao" }
                    }
                }
            }
        };

        private static async Task<ClassRoomIntelligence.Tests.Cenario> CenarioAsync(ClassRoomDbContext db) =>
            await Cenario.CriarAsync(db);

        private static async Task<Guid> CriarCursoAsync(ClassRoomDbContext db, Cenario c, string categoria, Guid alunoId)
        {
            var p = new Projeto
            {
                Nome = $"{categoria} {Guid.NewGuid():N}", ProfessorId = c.ProfessorId, Categoria = categoria, Ativo = true
            };
            db.Projetos.Add(p);
            await db.SaveChangesAsync();
            db.AlunoProjetos.Add(new AlunoProjeto { ProjetoId = p.Id, AlunoId = alunoId, Ativo = true });
            await db.SaveChangesAsync();
            return p.Id;
        }

        // =====================================================================
        // CRIACAO DO TIPO COM FORMULARIO LIVRE
        // =====================================================================

        [Fact]
        public async Task Gestor_cria_tipo_novo_com_sessoes_e_itens_escolhidos_por_ele()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);

            var tipo = await service.CriarTipoComFormularioAsync(
                TipoTeclado($"TECLADO_{Guid.NewGuid():N}"), c.EscopoProfessor);

            Assert.True(tipo.Disponivel);
            Assert.Equal("Teclado", tipo.CategoriaCurso);
            Assert.Equal(2, tipo.QuantidadeSecoes);
            Assert.Equal(5, tipo.QuantidadeItens);

            var catalogo = await service.CatalogoAsync(c.EscopoProfessor, tipo.Id);
            Assert.Equal(2, catalogo.Secoes.Count);
            var quemToca = catalogo.Secoes.Single(s => s.Nome == "1. Quem toca");
            Assert.Equal("MEDIDAS", quemToca.Tipo);
            Assert.Contains(quemToca.Itens, i => i.Nome == "Nome artistico");
            Assert.Contains(quemToca.Itens, i => i.Nome == "Tempo de estudo (meses)" &&
                                                  i.Sugestoes.SequenceEqual(new[] { "1", "3", "6", "12", "24" }));
            var evolucao = catalogo.Secoes.Single(s => s.Nome == "2. Evolucao tecnica");
            Assert.Equal("ESCALA", evolucao.Tipo);
            Assert.Equal(3, evolucao.Itens.Count);
            // A ordem e a que o gestor digitou.
            Assert.Equal("Independencia das maos", evolucao.Itens[0].Nome);
            Assert.Equal("Ritmo e pulsacao", evolucao.Itens[^1].Nome);
        }

        [Fact]
        public async Task Tipo_com_formulario_aparece_no_novo_dossie_para_aluno_de_curso_da_categoria()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var tecladoId = await CriarCursoAsync(db, c, "Teclado", c.AlunoId);
            var service = new DossieVocalService(db);
            var tipo = await service.CriarTipoComFormularioAsync(TipoTeclado($"TECLADO_{Guid.NewGuid():N}"), c.EscopoProfessor);

            var disp = await service.DisponibilidadeDoAlunoAsync(c.AlunoId, c.EscopoProfessor);

            Assert.Contains(disp.Opcoes, o => o.DossieTipoId == tipo.Id && o.ProjetoId == tecladoId &&
                                              o.TipoNome == "Dossie de teclado");
            // Cria o dossie do tipo novo no curso de teclado (a categoria combina).
            var dossie = await service.CriarAsync(new DossieVocalCriarRequestDto
            {
                AlunoId = c.AlunoId, ProjetoId = tecladoId, DossieTipoId = tipo.Id
            }, c.EscopoProfessor);
            Assert.Equal(tipo.Codigo, dossie.TipoCodigo);
            Assert.Equal("Ficha de acompanhamento de teclado", dossie.TituloDocumento);
        }

        [Fact]
        public async Task Tipo_novo_nao_altera_o_catalogo_nem_o_dossie_do_VOCAL()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var cantoId = await CriarCursoAsync(db, c, "Canto", c.AlunoId);
            var service = new DossieVocalService(db);

            // Snapshot do VOCAL antes: catalogo + um dossie existente com valor.
            var catalogoAntes = await service.CatalogoAsync(c.EscopoProfessor);
            var secoesAntes = catalogoAntes.Secoes.Select(s => (s.Id, s.Nome, s.Itens.Count)).ToList();
            var vocal = (await service.TiposAsync(false, c.EscopoProfessor)).Single(t => t.Codigo == "VOCAL");
            var dossieVocal = await service.CriarAsync(new DossieVocalCriarRequestDto
            {
                AlunoId = c.AlunoId, ProjetoId = cantoId, DossieTipoId = vocal.Id
            }, c.EscopoProfessor);
            var escala = catalogoAntes.Secoes.Single(s => s.Tipo == "ESCALA");
            var afinacao = escala.Itens.Single(i => i.Nome == "Afinacao");
            var inicial = catalogoAntes.Conjuntos.Single(x => x.Nome == "Inicial");
            await service.AtualizarAsync(dossieVocal.Id, new DossieVocalRequestDto
            {
                PrincipaisAvancos = "Avanco antes do tipo novo",
                Respostas = new List<DossieRespostaRequestDto>
                {
                    new() { SecaoId = escala.Id, ItemId = afinacao.Id, ConjuntoId = inicial.Id, Valor = "3" }
                }
            }, c.EscopoProfessor);

            // Cria um tipo novo com o formulario totalmente diferente.
            await service.CriarTipoComFormularioAsync(TipoTeclado($"TECLADO_{Guid.NewGuid():N}"), c.EscopoProfessor);

            // O VOCAL nao mudou: mesmo catalogo, mesmo dossie, mesmo valor.
            var catalogoDepois = await service.CatalogoAsync(c.EscopoProfessor);
            Assert.Equal(secoesAntes, catalogoDepois.Secoes.Select(s => (s.Id, s.Nome, s.Itens.Count)).ToList());
            var dossieDepois = await service.ObterAsync(dossieVocal.Id, c.EscopoProfessor);
            Assert.Equal("Avanco antes do tipo novo", dossieDepois.PrincipaisAvancos);
            Assert.Contains(dossieDepois.Respostas, r => r.ItemNome == "Afinacao" && r.ConjuntoId == inicial.Id && r.Valor == "3");
            Assert.Equal(vocal.Id, (await service.TiposAsync(false, c.EscopoProfessor)).Single(t => t.Codigo == "VOCAL").Id);
        }

        [Fact]
        public async Task Tipo_sem_formulario_nao_fica_disponivel_no_novo_dossie()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);
            var semFormulario = TipoTeclado($"TECLADO_{Guid.NewGuid():N}");
            semFormulario.Secoes.Clear();

            var tipo = await service.CriarTipoComFormularioAsync(semFormulario, c.EscopoProfessor);

            Assert.False(tipo.Disponivel);
            var disponiveis = await service.TiposAsync(true, c.EscopoProfessor);
            Assert.DoesNotContain(disponiveis, t => t.Id == tipo.Id);
        }

        [Fact]
        public async Task Codigo_duplicado_e_conflito()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);
            var codigo = $"TECLADO_{Guid.NewGuid():N}";
            await service.CriarTipoComFormularioAsync(TipoTeclado(codigo), c.EscopoProfessor);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CriarTipoComFormularioAsync(TipoTeclado(codigo), c.EscopoProfessor));
        }

        [Fact]
        public async Task Sessao_sem_nome_ou_sem_item_e_recusada()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);

            var semNome = TipoTeclado($"TECLADO_{Guid.NewGuid():N}");
            semNome.Secoes[0].Nome = "   ";
            await Assert.ThrowsAsync<ArgumentException>(() =>
                service.CriarTipoComFormularioAsync(semNome, c.EscopoProfessor));

            var semItens = TipoTeclado($"TECLADO_{Guid.NewGuid():N}");
            semItens.Secoes[0].Itens.Clear();
            await Assert.ThrowsAsync<ArgumentException>(() =>
                service.CriarTipoComFormularioAsync(semItens, c.EscopoProfessor));

            // Nada foi gravado pela metade: o tipo invalido nao foi criado.
            Assert.DoesNotContain(await db.DossieTipos.Where(t => t.CategoriaCurso == "Teclado").ToListAsync(),
                t => t.Codigo == semItens.Codigo);
        }

        [Fact]
        public async Task Item_duplicado_na_mesma_sessao_e_recusado()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);
            var dto = TipoTeclado($"TECLADO_{Guid.NewGuid():N}");
            dto.Secoes[0].Itens.Add(new DossieFormularioItemRequestDto { Nome = "nome ARTISTICO" });

            await Assert.ThrowsAsync<ArgumentException>(() =>
                service.CriarTipoComFormularioAsync(dto, c.EscopoProfessor));
        }

        // =====================================================================
        // SALVAR O FORMULARIO DE UM TIPO EXISTENTE (SUBSTITUICAO LOGICA)
        // =====================================================================

        [Fact]
        public async Task Salvar_formulario_substitui_logicamente_as_sessoes_do_tipo()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);
            var tipo = await service.CriarTipoComFormularioAsync(TipoTeclado($"TECLADO_{Guid.NewGuid():N}"), c.EscopoProfessor);

            var catalogo = await service.SalvarFormularioTipoAsync(tipo.Id, new DossieFormularioRequestDto
            {
                Secoes = new List<DossieFormularioSecaoRequestDto>
                {
                    new()
                    {
                        Nome = "1. Novo cabecalho do teclado",
                        Tipo = "MEDIDAS",
                        Itens = new List<DossieFormularioItemRequestDto>
                        {
                            new() { Nome = "Nivel atual", Sugestoes = "Básico,Intermediário,Avançado" }
                        }
                    }
                }
            }, c.EscopoProfessor);

            Assert.Single(catalogo.Secoes);
            Assert.Equal("1. Novo cabecalho do teclado", catalogo.Secoes[0].Nome);
            Assert.Single(catalogo.Secoes[0].Itens);
            Assert.Equal(new[] { "Básico", "Intermediário", "Avançado" }, catalogo.Secoes[0].Itens[0].Sugestoes.ToArray());

            // As antigas foram desativadas, nao apagadas (historico fica).
            Assert.Contains(await db.DossieVocalSecoes.Where(s => s.DossieTipoId == tipo.Id).ToListAsync(), s => !s.Ativo);
        }

        [Fact]
        public async Task Erro_no_formulario_nao_desativa_as_sessoes_atuais_do_tipo()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);
            var tipo = await service.CriarTipoComFormularioAsync(TipoTeclado($"TECLADO_{Guid.NewGuid():N}"), c.EscopoProfessor);

            // Secao sem item: o formulario e validado ANTES de mexer no que existe.
            await Assert.ThrowsAsync<ArgumentException>(() => service.SalvarFormularioTipoAsync(tipo.Id,
                new DossieFormularioRequestDto
                {
                    Secoes = new List<DossieFormularioSecaoRequestDto>
                    {
                        new() { Nome = "1. Secao invalida", Itens = new List<DossieFormularioItemRequestDto>() }
                    }
                }, c.EscopoProfessor));

            var catalogo = await service.CatalogoAsync(c.EscopoProfessor, tipo.Id);
            Assert.Equal(2, catalogo.Secoes.Count);
        }

        [Fact]
        public async Task Formulario_do_VOCAL_nao_e_editado_por_esta_tela()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);
            var vocal = (await service.TiposAsync(false, c.EscopoProfessor)).Single(t => t.Codigo == "VOCAL");

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SalvarFormularioTipoAsync(
                vocal.Id, new DossieFormularioRequestDto(), c.EscopoProfessor));
        }

        // =====================================================================
        // PERMISSAO (RN80)
        // =====================================================================

        [Fact]
        public async Task Aluno_nao_cria_tipo_nem_formulario()
        {
            await using var db = _banco.NovoContexto();
            var c = await CenarioAsync(db);
            var service = new DossieVocalService(db);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.CriarTipoComFormularioAsync(TipoTeclado($"TECLADO_{Guid.NewGuid():N}"), c.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.SalvarFormularioTipoAsync(Guid.NewGuid(), new DossieFormularioRequestDto(), c.EscopoAluno));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.TiposAsync(false, c.EscopoAluno));
        }
    }
}

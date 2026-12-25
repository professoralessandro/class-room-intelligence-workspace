#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>
    /// DOSSIE VOCAL (CRI-012) -- o formulario de acompanhamento e evolucao vocal
    /// (Ficha de Evolucao Vocal) de UM aluno em UM curso de canto.
    ///
    /// Diferente das outras telas do dominio, AQUI QUASE NADA E FIXO:
    ///   * as SECOES e os PARAMETROS de cada secao vivem no banco
    ///     (<see cref="DossieVocalSecao"/>, <see cref="DossieVocalItem"/>) e podem
    ///     ser ADICIONADOS/REMOVIDOS pelo gestor;
    ///   * as COLUNAS de cada linha (ex.: Inicial, 30 dias, 60 dias, 90 dias) sao
    ///     os CONJUNTOS de parametros (<see cref="DossieVocalConjunto"/>);
    ///   * o VALOR de cada celula mora em <see cref="DossieVocalResposta"/>.
    ///
    /// O modelo do documento (Ficha de Evolucao Vocal) e carregado na PRIMEIRA
    /// leitura (semeadura idempotente), mas a dossie nao fica presa a ele: o
    /// gestor adiciona um parametro novo e ele vira opcao na dossie do aluno.
    ///
    /// REGRA DE OURO (RN80): dossie e documento PEDAGOGICO INTERNO. NUNCA e
    /// exibido ao ALUNO (o servico recusa o perfil) e nao e exposto nas rotas
    /// que o aluno usa.
    /// </summary>
    [Table("DossieVocais", Schema = "ESCOLA")]
    public sealed class DossieVocal : BaseEntity
    {
        [Required]
        public Guid AlunoId { get; set; }

        /// <summary>Curso (Projeto) que liberou a dossie.</summary>
        [Required]
        public Guid ProjetoId { get; set; }

        /// <summary>
        /// TIPO da dossie (<see cref="DossieTipo"/>). Nulo em linhas antigas =
        /// VOCAL (retrocompativel). O tipo e o que libera o curso certo: hoje so
        /// VOCAL -> categoria Canto, mas o formulario e generico (pode ganhar
        /// TECLADO, etc.).
        /// </summary>
        public Guid? DossieTipoId { get; set; }

        /// <summary>Nome do cantor (pre-preenchido do cadastro; editavel).</summary>
        [MaxLength(150)]
        public string? Nome { get; set; }

        [MaxLength(10)]
        public string? Idade { get; set; }

        public DateTime? DataAvaliacao { get; set; }

        [MaxLength(200)]
        public string? ExperienciaMusical { get; set; }

        [MaxLength(200)]
        public string? EstiloMusical { get; set; }

        [MaxLength(500)]
        public string? DificuldadeRelatada { get; set; }

        [MaxLength(500)]
        public string? ObjetivosVocais { get; set; }

        /// <summary>Classificacao vocal (hipotese pedagogica): Soprano, Tenor...</summary>
        [MaxLength(60)]
        public string? ClassificacaoVocal { get; set; }

        /// <summary>Preenchido quando a classificacao e "Outra".</summary>
        [MaxLength(100)]
        public string? ClassificacaoVocalOutra { get; set; }

        [MaxLength(500)]
        public string? TimbrePassagem { get; set; }

        /// <summary>Datas das reavaliacoes (30, 60 e 90 dias).</summary>
        public DateTime? Reavaliacao30 { get; set; }
        public DateTime? Reavaliacao60 { get; set; }
        public DateTime? Reavaliacao90 { get; set; }

        [MaxLength(100)]
        public string? PeriodoAcompanhamento { get; set; }

        // ---- sintese e planejamento ----
        [MaxLength(4000)]
        public string? PrincipaisAvancos { get; set; }

        [MaxLength(4000)]
        public string? PontosADesenvolver { get; set; }

        [MaxLength(4000)]
        public string? MetasProximoPeriodo { get; set; }

        [MaxLength(4000)]
        public string? ObservacoesAdicionais { get; set; }

        // ---- autoavaliacao (perguntas fixas de texto) ----
        [MaxLength(2000)]
        public string? AutoSenteFacilidade { get; set; }

        [MaxLength(2000)]
        public string? AutoReducaoEsforco { get; set; }

        [MaxLength(2000)]
        public string? AutoCansaco { get; set; }

        [MaxLength(2000)]
        public string? AutoNotasMaisConforto { get; set; }

        [MaxLength(2000)]
        public string? AutoSegurancaRepertorio { get; set; }

        /// <summary>Quem cadastrou a dossie (vem do token, RN02).</summary>
        public Guid CriadoPorId { get; set; }

        /// <summary>Ultima alteracao (cabecalho, grade ou sessao).</summary>
        public DateTime? UpdatedAt { get; set; }

        public bool Ativo { get; set; } = true;

        public Projeto? Projeto { get; set; }
        public DossieTipo? Tipo { get; set; }
        public ICollection<DossieVocalResposta> Respostas { get; set; } = new List<DossieVocalResposta>();
        public ICollection<DossieVocalSessao> Sessoes { get; set; } = new List<DossieVocalSessao>();
    }

    /// <summary>
    /// TIPO de dossie (CRI-012). O menu "Dossie" e GENERICO: hoje so existe o
    /// VOCAL (Ficha de Evolucao Vocal), mas o sistema e feito para ganhar outros
    /// (ex.: TECLADO). Um tipo diz QUAIS cursos o liberam (<see cref="CategoriaCurso"/>
    /// = categoria do curso) e quando ele ainda nao tem formulario proprio
    /// (<see cref="Disponivel"/> = false) ele e cadastrado mas NUNCA aparece na
    /// escolha do "Novo dossie".
    ///
    /// A linha e editavel (o gestor pode desativar/renomear); a semente do
    /// VOCAL e garantida no start (semeadura idempotente).
    /// </summary>
    [Table("DossieTipos", Schema = "ESCOLA")]
    public sealed class DossieTipo : BaseEntity
    {
        /// <summary>CODIGO estavel (ex.: VOCAL, TECLADO) -- chave de negocio.</summary>
        [Required, MaxLength(40)]
        public string Codigo { get; set; } = string.Empty;

        [Required, MaxLength(120)]
        public string Nome { get; set; } = string.Empty;

        /// <summary>Titulo do documento (ex.: "Ficha de acompanhamento e evolucao vocal").</summary>
        [MaxLength(200)]
        public string? TituloDocumento { get; set; }

        [MaxLength(300)]
        public string? Descricao { get; set; }

        /// <summary>Categoria do curso que libera este tipo (ex.: "Canto"; "Teclado").</summary>
        [Required, MaxLength(60)]
        public string CategoriaCurso { get; set; } = string.Empty;

        /// <summary>
        /// False = tipo cadastrado mas SEM formulario proprio ainda: nao aparece
        /// na escolha do "Novo dossie". Permite planejar os proximos tipos sem
        /// prometer um dossie que nao existe.
        /// </summary>
        public bool Disponivel { get; set; } = true;

        public int Ordem { get; set; }

        public bool Ativo { get; set; } = true;
    }

    /// <summary>
    /// Secaoda dossie (ex.: "2. Evolucao dos parametros vocais"). O modelo
    /// padrao e semeado, mas o gestor pode adicionar sessoes novas -- nada aqui
    /// e fixo no frontend.
    /// </summary>
    [Table("DossieVocalSecoes", Schema = "ESCOLA")]
    public sealed class DossieVocalSecao : BaseEntity
    {
        /// <summary>
        /// Tipo de dossie dono da secao. Nulo = VOCAL (linhas antigas); o
        /// seeder preenche o id do VOCAL nas linhas nulas. Cada tipo tem o SEU
        /// formulario: um tipo novo (ex.: TECLADO) nasce com secoes proprias e
        /// nao herda as secoes do vocal.
        /// </summary>
        public Guid? DossieTipoId { get; set; }

        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        /// <summary>Descricao/legenda da secao (ex.: a escala pedagogica).</summary>
        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>
        /// Tipo de secao:
        ///   ESCALA    -> grade de parametros x conjuntos (1..5 ou N/A);
        ///   MEDIDAS   -> grade de parametros x conjuntos (valor livre);
        ///   REGISTROS -> grade de registros x conjuntos (grave/aguda);
        ///   SESSOES   -> tabela de acompanhamento por aula.
        /// </summary>
        [Required, MaxLength(20)]
        public string Tipo { get; set; } = "ESCALA";

        public int Ordem { get; set; }

        /// <summary>Valores sugeridos do campo (autocomplete) do tipo de secao.</summary>
        [MaxLength(2000)]
        public string? SugestoesCsv { get; set; }

        public bool Ativo { get; set; } = true;

        public DossieTipo? DossieTipo { get; set; }
        public ICollection<DossieVocalItem> Itens { get; set; } = new List<DossieVocalItem>();
    }

    /// <summary>
    /// Parametro (linha) de uma secao. Semeados pelo modelo da ficha, mas
    /// ADICIONAVEIS pelo gestor -- o aluno podera escolher este parametro em
    /// qualquer conjunto da grade.
    /// </summary>
    [Table("DossieVocalItens", Schema = "ESCOLA")]
    public sealed class DossieVocalItem : BaseEntity
    {
        [Required]
        public Guid SecaoId { get; set; }

        [Required, MaxLength(200)]
        public string Nome { get; set; } = string.Empty;

        /// <summary>Explicacao/instrucao do parametro (ajuda na graduacao).</summary>
        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>Valores sugeridos do campo (autocomplete) deste parametro.</summary>
        [MaxLength(2000)]
        public string? SugestoesCsv { get; set; }

        public int Ordem { get; set; }

        public bool Ativo { get; set; } = true;

        public DossieVocalSecao? Secao { get; set; }
    }

    /// <summary>
    /// Conjunto de parametros = UMA COLUNA da grade (ex.: "Inicial", "30 dias",
    /// "60 dias", "90 dias"). O gestor pode adicionar um estudo novo (ex.:
    /// "Reavaliacao extra") e a grade ganha a coluna sozinha.
    /// </summary>
    [Table("DossieVocalConjuntos", Schema = "ESCOLA")]
    public sealed class DossieVocalConjunto : BaseEntity
    {
        [Required, MaxLength(80)]
        public string Nome { get; set; } = string.Empty;

        public int Ordem { get; set; }

        public bool Ativo { get; set; } = true;
    }

    /// <summary>
    /// VALOR de UMA celula da grade: conjunto x item, para um aluno.
    ///
    /// Indice unico (AlunoId, ConjuntoId, ItemId) + chave alternativa
    /// (AlunoId, ConjuntoId, ItemNome) -- o item NOMEADO permite gravar o
    /// parametro mesmo que ele tenha sido cadastrado depois, e o PAR de
    /// item/nome e resolvido pelo servico (semeia o item quando o nome e novo).
    /// </summary>
    [Table("DossieVocalRespostas", Schema = "ESCOLA")]
    public sealed class DossieVocalResposta : BaseEntity
    {
        [Required]
        public Guid AlunoId { get; set; }

        [Required]
        public Guid SecaoId { get; set; }

        public Guid? ItemId { get; set; }

        [Required, MaxLength(200)]
        public string ItemNome { get; set; } = string.Empty;

        [Required]
        public Guid ConjuntoId { get; set; }

        [MaxLength(500)]
        public string? Valor { get; set; }

        public DateTime? AtualizadoEm { get; set; }

        public Guid? AtualizadoPorId { get; set; }
    }

    /// <summary>
    /// Acompanhamento por sessao/aula (secao "6. Acompanhamento das sessoes").
    /// O gestor adiciona, edita e remove linhas livremente.
    /// </summary>
    [Table("DossieVocalSessoes", Schema = "ESCOLA")]
    public sealed class DossieVocalSessao : BaseEntity
    {
        [Required]
        public Guid DossieId { get; set; }

        public DateTime? Data { get; set; }

        [MaxLength(200)]
        public string? ObjetivoAula { get; set; }

        [MaxLength(500)]
        public string? ExerciciosAplicados { get; set; }

        [MaxLength(500)]
        public string? RespostaVocal { get; set; }

        [MaxLength(500)]
        public string? Orientacoes { get; set; }

        public int Ordem { get; set; }

        public DossieVocal? Dossie { get; set; }
    }

    /// <summary>
    /// Modelo PADRAO da Ficha de Evolucao Vocal (documento de origem). Fica no
    /// dominio para que a semeadura inicial e o fallback de leitura usem a
    /// MESMA fonte -- e para que o gestor possa "reverter ao padrao".
    /// </summary>
    public static class DossieVocalModelo
    {
        /// <summary>Codigo do dossie vocal (unico tipo disponivel hoje).</summary>
        public const string CodigoVocal = "VOCAL";
        public const string NomeVocal = "Dossie vocal";

        /// <summary>Categoria do curso que libera o dossie vocal.</summary>
        public const string CategoriaCanto = "Canto";

        public const string EscalaPedagogica =
            "Escala pedagogica: 1 = muita dificuldade; 2 = dificuldade moderada; 3 = em desenvolvimento; " +
            "4 = bom desempenho; 5 = desempenho consolidado. N/A = nao avaliado.";

        public static readonly IReadOnlyList<string> ClasificacoesVocaisPadrao = new[]
        {
            "Soprano", "Mezzo-soprano", "Contralto", "Contratenor",
            "Tenor", "Baritono", "Baixo", "A definir"
        };

        public static readonly IReadOnlyList<string> ConjuntosPadrao = new[]
        {
            "Inicial", "30 dias", "60 dias", "90 dias"
        };

        public static readonly IReadOnlyList<string> PerguntasAutoavaliacao = new[]
        {
            "Sente mais facilidade para cantar?",
            "Percebe reducao do esforco vocal?",
            "Apresenta cansaco apos cantar?",
            "Alcanca notas com maior conforto?",
            "Sente mais seguranca no repertorio?"
        };

        /// <summary>Grade 1..5 / N/A (secao "2. Evolucao dos parametros vocais").</summary>
        public static readonly string[] ParametrosEscala =
        {
            "Coordenacao pneumofonoarticulatoria",
            "Controle respiratorio",
            "Afinacao",
            "Estabilidade vocal",
            "Ressonancia",
            "Projecao vocal",
            "Articulacao e diccao",
            "Extensao vocal",
            "Flexibilidade vocal",
            "Agilidade vocal",
            "Transicao entre registros",
            "Controle de dinamica",
            "Resistencia vocal",
            "Expressividade musical",
            "Percepcao auditiva"
        };

        /// <summary>Medidas da secao "3. Extensao vocal e medidas de acompanhamento".</summary>
        public static readonly (string Nome, string? Sugestoes)[] Medidas =
        {
            ("Nota mais grave (nota e oitava)", "C2,C3,C4,D3,D4,E3,E4,G3,G4,A3,A4"),
            ("Nota mais aguda (nota e oitava)", "A4,C5,D5,E5,F5,G5,A5,C6"),
            ("Extensao vocal (da grave a aguda)", null),
            ("Extensao vocal (total de semitons)", "12,18,24,30,36"),
            ("Tessitura confortavel (notas e oitavas)", "C4-D5,C4-E5,D4-E5,A3-C5"),
            ("Tempo maximo de fonacao (s)", "10,15,20,25,30,40,45,60"),
            ("Esforco vocal percebido (0-10)", "0,1,2,3,4,5,6,7,8,9,10"),
            ("Fadiga vocal percebida (0-10)", "0,1,2,3,4,5,6,7,8,9,10")
        };

        /// <summary>Registros/coordenacoes da secao "3.1 Evolucao da extensao por registro".</summary>
        public static readonly string[] Registros =
        {
            "Voz de peito",
            "Voz de cabeca",
            "Voz mista",
            "Falsete",
            "Outro"
        };
    }
}


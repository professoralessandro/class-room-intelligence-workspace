#region REFERENCES
using ClassRoomIntelligence.Domain.Common.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
#endregion REFERENCES

namespace ClassRoomIntelligence.Domain.Entities.ClassRoom
{
    /// <summary>
    /// Agrupador do trabalho de um professor (CRI-001).
    ///
    /// Um professor pode ter varios projetos; cada projeto tem classes. O
    /// ProfessorId vem SEMPRE do token (claim), nunca do corpo da requisicao --
    /// e a regra RN02, herdada do ISSUE-006 da Storage API, onde o dono do
    /// arquivo vinha do JSON e qualquer usuario carimbava dado no nome de outro.
    /// </summary>
    [Table("Projetos", Schema = "ESCOLA")]
    public sealed class Projeto : BaseEntity
    {
        [Required, MaxLength(150)]
        public string Nome { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Descricao { get; set; }

        /// <summary>
        /// Preco do curso em REAIS. Nulo = gratuito. Decimal(10,2): guardar como
        /// `double` arredondaria centavos (0.1 + 0.2 != 0.3), e preco e dinheiro.
        /// </summary>
        [Column(TypeName = "decimal(10,2)")]
        public decimal? Preco { get; set; }

        /// <summary>
        /// fileId da imagem de capa na Storage API (RN07). O binario nao passa por
        /// esta API: o professor envia para a Storage e aqui fica so o id.
        /// </summary>
        [MaxLength(100)]
        public string? ImagemCapaFileId { get; set; }

        /// <summary>
        /// Cor de destaque do card do curso, em hexadecimal (#RRGGBB). Nula = a
        /// tela usa a cor padrao. O servico valida o formato antes de gravar.
        /// </summary>
        [MaxLength(9)]
        public string? Cor { get; set; }

        /// <summary>
        /// Resumo CURTO para o card e o topo do detalhe (2 a 3 linhas). A
        /// <see cref="Descricao"/> continua sendo o texto longo da oferta.
        /// </summary>
        [MaxLength(300)]
        public string? Resumo { get; set; }

        /// <summary>
        /// Categoria/filtro do catalogo ("Matematica", "Informatica"...).
        /// Texto livre e curto de proposito: categoria e um ROTULO de organizacao,
        /// nao uma entidade com ciclo de vida proprio -- criar tabela de categorias
        /// exigiria CRUD, permissao e seed para nada. Normalizada em Title Case.
        /// </summary>
        [MaxLength(60)]
        public string? Categoria { get; set; }

        /// <summary>
        /// Carga horaria declarada do curso, em HORAS (ex.: 40.5 = 40h30).
        /// Nula = nao informada. E a soma das cargas das aulas e apenas uma
        /// REFERENCIA: a aula pode ser remarcada e o curso continua com a sua carga.
        /// </summary>
        public decimal? CargaHoraria { get; set; }

        /// <summary>
        /// Inicio do curso (data, sem hora). Nula = a vitrine nao mostra o periodo.
        /// </summary>
        public DateTime? DataInicio { get; set; }

        /// <summary>
        /// Fim do curso (data, sem hora). Nula = curso sem data de termino
        /// (continuo). As duas datas sao uma JANELA da oferta: o dono gentilmente
        /// pode estender; o servico recusa o inverso (fim antes do inicio).
        /// </summary>
        public DateTime? DataFim { get; set; }

        /// <summary>Dono do projeto (Usuario.Id GUID). Preenchido do claim, jamais do DTO.</summary>
        public Guid ProfessorId { get; set; }

        /// <summary>
        /// Professor RESPONSAVEL pelo curso (Usuario.Id). Normalmente e o dono;
        /// o ADMIN pode apontar outra pessoa da equipe como responsavel sem
        /// transferir a propriedade. Nulo = o dono responde (retrocompativel).
        /// </summary>
        public Guid? ResponsavelProfessorId { get; set; }

        public bool Ativo { get; set; } = true;

        /// <summary>
        /// Professores do curso alem do DONO (<see cref="ProfessorId"/>). Um curso
        /// pode ser dado por mais de um professor; o dono NUNCA entra aqui (ele ja
        /// e o ProfessorId) e as linhas sao recriadas a cada edicao, como os
        /// materiais da aula (volume pequeno, diff nao paga).
        /// </summary>
        public ICollection<ProjetoProfessor> Professores { get; set; } = new List<ProjetoProfessor>();

        public ICollection<Classe> Classes { get; set; } = new List<Classe>();

        /// <summary>
        /// Vinculos de aluno ao PROJETO (curso).
        ///
        /// A matricula em <see cref="Classe"/> diz em que turma o aluno estuda;
        /// este vinculo diz a qual curso ele pertence. Sao distintos de proposito:
        /// o ADMIN cadastra o aluno ja em um ou mais cursos, antes de existir
        /// turma, e quem da acesso e o projeto, nao a turma.
        /// </summary>
        public ICollection<AlunoProjeto> Alunos { get; set; } = new List<AlunoProjeto>();
    }

    /// <summary>
    /// Vinculo aluno (Usuario.Id) x projeto. Um aluno pode estar em UM OU MAIS
    /// projetos; o cadastro exige pelo menos um. A exclusao e LOGICA (Ativo=false),
    /// mesma regra da matricula (RN10): o vinculo faz parte do historico do aluno.
    /// </summary>
    [Table("AlunoProjetos", Schema = "ESCOLA")]
    public sealed class AlunoProjeto : BaseEntity
    {
        [Required]
        public Guid ProjetoId { get; set; }

        [Required]
        public Guid AlunoId { get; set; }

        public DateTime DataEntrada { get; set; } = DateTime.UtcNow;

        public bool Ativo { get; set; } = true;

        public Projeto? Projeto { get; set; }
    }

    /// <summary>
    /// Vinculo projeto x professor CO-ATUANTE. O DONO do curso nao tem linha aqui
    /// (ele ja e <see cref="Projeto.ProfessorId"/>) -- se tivesse, a vitrine
    /// listaria o mesmo professor duas vezes.
    ///
    /// Consequencia de escopo (RN18): o co-professor ENXERGA e EDITA o curso
    /// (projetos/classes/aulas), mas continua proibido de trocar os professores
    /// (nao pode se auto-promover nem remover o dono).
    /// </summary>
    [Table("ProjetoProfessores", Schema = "ESCOLA")]
    public sealed class ProjetoProfessor : BaseEntity
    {
        [Required]
        public Guid ProjetoId { get; set; }

        [Required]
        public Guid ProfessorId { get; set; }

        public Projeto? Projeto { get; set; }
    }

    /// <summary>
    /// Professor de UMA aula. O curso tem a sua equipe (dono + co-atuantes); a
    /// aula pode ter um recorte DELA -- turma A com o professor X, turma B com o
    /// Y, convidado so numa aula. Invariante (no servico): todo professor da aula
    /// pertence a equipe do curso. Lista vazia = a aula segue a equipe do curso
    /// (aula antiga, sem autores explicitos).
    /// </summary>
    [Table("AulaProfessores", Schema = "ESCOLA")]
    public sealed class AulaProfessor : BaseEntity
    {
        [Required]
        public Guid AulaId { get; set; }

        [Required]
        public Guid ProfessorId { get; set; }

        public Aula? Aula { get; set; }
    }

    /// <summary>
    /// Tipos de curso CONHECIDOS para o select de categoria.
    ///
    /// Nao e uma tabela: categoria continua sendo rotulo no curso
    /// (<see cref="Projeto.Categoria"/>) e aceita texto livre, mas o formulario
    /// oferece esta lista para o professor nao inventar um rotulo novo a cada
    /// curso. Fixa no codigo de proposito -- eh um elenco editorial, muda junto
    /// com o deploy.
    /// </summary>
    public static class CategoriasConhecidas
    {
        public static readonly IReadOnlyList<string> Todas = new[]
        {
            "Matematica",
            "Portugues",
            "Ingles",
            "Informatica",
            "Robotica",
            "Programacao",
            "Redacao",
            "Fisica",
            "Quimica",
            "Biologia",
            "Historia",
            "Geografia",
            "Artes",
            "Musica",
            "Canto",
            "Educacao Financeira",
            "Preparacao para Provas"
        };
    }
}

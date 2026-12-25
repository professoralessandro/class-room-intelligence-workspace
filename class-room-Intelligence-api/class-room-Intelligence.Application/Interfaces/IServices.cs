#region REFERENCES
using ClassRoomIntelligence.Application.Dtos;
using ClassRoomIntelligence.Domain.Entities.ClassRoom;
#endregion REFERENCES

namespace ClassRoomIntelligence.Application.Interfaces
{
    /// <summary>
    /// Escopo do usuario autenticado, resolvido do TOKEN (nunca do corpo).
    ///
    /// E o equivalente ao TenantContext do balcao-Intelligence. A regra RN02
    /// existe por causa do ISSUE-006 da Storage API: o dono do dado vinha do
    /// JSON e qualquer usuario carimbava registro no nome de outro (IDOR).
    /// </summary>
    public sealed record EscopoUsuario(Guid UsuarioId, string Perfil, Guid? ProfessorId, Guid? AlunoId)
    {
        public bool EhAdmin => Perfil.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);
        public bool EhProfessor => Perfil.Equals("PROFESSOR", StringComparison.OrdinalIgnoreCase);
        public bool EhAluno => Perfil.Equals("ALUNO", StringComparison.OrdinalIgnoreCase);

        /// <summary>ADMIN e PROFESSOR leem comentarios privados (RN04).</summary>
        public bool PodeLerPrivado => EhAdmin || EhProfessor;
    }

    public interface IProjetoService
    {
        /// <summary>Cursos visiveis; <paramref name="categoria"/> nulo = todas.</summary>
        Task<IReadOnlyList<ProjetoDto>> ListarAsync(EscopoUsuario escopo, string? categoria = null, CancellationToken ct = default);
        Task<ProjetoDto> CriarAsync(ProjetoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task<ProjetoDto> AtualizarAsync(Guid id, ProjetoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Categorias distintas dos cursos visiveis (para o filtro da tela).</summary>
        Task<IReadOnlyList<string>> CategoriasAsync(EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>
        /// Tipos de curso CONHECIDOS para o select do formulario (fixos no
        /// dominio) mais as categorias ja usadas nos cursos visiveis, sem repetir.
        /// </summary>
        Task<IReadOnlyList<string>> CategoriasConhecidasAsync(EscopoUsuario escopo, CancellationToken ct = default);
    }

    public interface IClasseService
    {
        Task<IReadOnlyList<ClasseDto>> ListarAsync(Guid projetoId, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>
        /// Todas as TURMAS visiveis ao gestor (de todos os cursos dele), com o
        /// nome do curso. E a lista da tela "Turmas" (CRI-014).
        /// </summary>
        Task<IReadOnlyList<ClasseDto>> ListarTodasAsync(EscopoUsuario escopo, CancellationToken ct = default);

        Task<ClasseDto> CriarAsync(ClasseRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Edita nome/ano/semestre/turno de uma turma. O curso nao muda.</summary>
        Task<ClasseDto> AtualizarAsync(Guid classeId, ClasseRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Desativa a turma (logico) somente se ela nao tiver matriculas ativas.</summary>
        Task DesativarAsync(Guid classeId, EscopoUsuario escopo, CancellationToken ct = default);

        Task<IReadOnlyList<AlunoResumoDto>> ListarAlunosAsync(Guid classeId, EscopoUsuario escopo, CancellationToken ct = default);
        Task MatricularAsync(Guid classeId, Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default);
        Task DesmatricularAsync(Guid classeId, Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>
        /// Alunos elegiveis para esta turma: alunos vinculados ao CURSO da turma
        /// (vinculo de curso ou matricula em turma do curso) com o campo
        /// <c>OutraTurma</c> preenchido quando ja estao ativos em outra turma do
        /// mesmo curso (RN100: nao se repetem no curso).
        /// </summary>
        Task<IReadOnlyList<AlunoElegivelDto>> AlunosElegiveisAsync(Guid classeId, EscopoUsuario escopo, CancellationToken ct = default);
    }

    public interface IAulaService
    {
        Task<IReadOnlyList<AulaDto>> ListarAsync(Guid? classeId, DateTime? de, DateTime? ate, EscopoUsuario escopo, CancellationToken ct = default);
        Task<AulaDto> ObterAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);
        Task<AulaDto> CriarAsync(AulaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task<AulaDto> AtualizarAsync(Guid id, AulaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task DesativarAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);
        Task<IReadOnlyList<EventoCalendarioDto>> CalendarioAsync(Guid classeId, int ano, int mes, EscopoUsuario escopo, CancellationToken ct = default);
    }

    /// <summary>
    /// Progresso do ALUNO na aula (RN11): concluir e, depois de concluida, votar
    /// com 1..5 estrelas. So o ALUNO destinatario da aula pode operar; o preciso
    /// escopo vem do token.
    /// </summary>
    public interface IAulaProgressoService
    {
        Task<ProgressoAulaDto> ObterAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default);
        Task<ProgressoAulaDto> ConcluirAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default);
        Task<ProgressoAulaDto> AvaliarAsync(Guid aulaId, AvaliarAulaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
    }

    /// <summary>
    /// Formulario (prova/questionario) da aula. O professor cadastra junto com a
    /// aula; o ALUNO destinatario responde; o professor LANCA A NOTA (opcional).
    /// O gabarito nunca vai para o aluno -- so o proprio resultado.
    /// </summary>
    public interface IFormularioAulaService
    {
        /// <summary>Resposta do aluno logado (nula se ainda nao respondeu).</summary>
        Task<RespostaFormularioDto?> ObterMinhaRespostaAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Aluno responde (reenviar sobrescreve a resposta, nunca a nota).</summary>
        Task<RespostaFormularioDto> ResponderAsync(Guid aulaId, ResponderFormularioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Gestor: formulario + respostas de todos + pendentes.</summary>
        Task<AulaFormularioDetalheDto> PainelAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Gestor lanca (ou remove, com nota nula) a nota de UM aluno.</summary>
        Task<RespostaFormularioPainelDto> LancarNotaAsync(Guid aulaId, Guid alunoId, LancarNotaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
    }

    public interface IComentarioService
    {
        Task<IReadOnlyList<ComentarioDto>> ListarDaAulaAsync(Guid aulaId, EscopoUsuario escopo, CancellationToken ct = default);
        Task<ComentarioDto> ComentarAulaAsync(Guid aulaId, ComentarioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task RemoverAsync(Guid comentarioId, EscopoUsuario escopo, CancellationToken ct = default);
    }

    public interface IAlunoService
    {
        Task<IReadOnlyList<AlunoResumoDto>> ListarAsync(Guid? classeId, EscopoUsuario escopo, CancellationToken ct = default);
        Task<AlunoDetalheDto> ObterAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default);
        Task<IReadOnlyList<ComentarioAlunoDto>> ListarComentariosAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default);
        Task<ComentarioAlunoDto> ComentarAsync(Guid alunoId, ComentarioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
    }

    /// <summary>
    /// Inicio de conversa por WhatsApp (RN08). A mensagem vai para a outbox
    /// (<c>MensagemWhatsApp</c>); o envio e do dispatcher em background.
    /// </summary>
    public interface IConversaService
    {
        Task<ConversaResponseDto> IniciarAsync(Guid alunoId, ConversaRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
    }

    /// <summary>
    /// Cadastro e edicao de usuarios (ADMIN). O ALUNO exige ao menos um projeto
    /// (curso); foto de perfil e so o fileId da Storage API (RN07).
    /// </summary>
    public interface IUsuarioService
    {
        Task<IReadOnlyList<UsuarioDto>> ListarAsync(string? perfil, CancellationToken ct = default);
        Task<UsuarioDto> CriarAsync(UsuarioRequestDto dto, CancellationToken ct = default);
        Task<UsuarioDto> AtualizarAsync(Guid id, UsuarioRequestDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// O proprio usuario: le e edita o seu perfil (nome e foto). O id vem
    /// SEMPRE do token (RN02) -- nao ha id no corpo nem na rota.
    /// </summary>
    public interface IPerfilService
    {
        Task<MeuPerfilDto> ObterAsync(EscopoUsuario escopo, CancellationToken ct = default);
        Task<MeuPerfilDto> AtualizarAsync(MeuPerfilRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
    }

    /// <summary>
    /// Consulta da trilha de auditoria (RN09). Somente leitura; a GRAVACAO e
    /// feita pelo <c>AuditoriaMiddleware</c>, no pipeline.
    /// </summary>
    public interface IAuditoriaService
    {
        Task<IReadOnlyList<AuditoriaDto>> ListarAsync(
            string? recurso, Guid? usuarioId, DateTime? de, DateTime? ate, int limite, EscopoUsuario escopo, CancellationToken ct = default);
    }

    /// <summary>
    /// Dashboard (CRI-010). O escopo decide o formato: PROFESSOR/ADMIN recebem
    /// o painel dos SEUS cursos; ADMIN recebe tambem o painel da escola inteira.
    /// Tudo e agregado em SQL (sem carregar as entidades na memoria).
    /// </summary>
    public interface IDashboardService
    {
        Task<DashboardDto> ObterAsync(EscopoUsuario escopo, CancellationToken ct = default);
    }
}

namespace ClassRoomIntelligence.Application.Interfaces
{
    /// <summary>
    /// Dossie vocal (CRI-012): formulario de acompanhamento e evolucao vocal de
    /// um aluno em um curso de CANTO. Conteudo DINAMICO (secoes, parametros e
    /// conjuntos editaveis) e documento PEDAGOGICO INTERNO -- o ALUNO nunca o ve.
    /// </summary>
    public interface IDossieVocalService
    {
        // ---- tipos de dossie (o menu "Dossie" e generico) ----

        /// <summary>Tipos ATIVOS; <paramref name="somenteDisponiveis"/> = so os que tem formulario.</summary>
        Task<IReadOnlyList<DossieTipoDto>> TiposAsync(bool somenteDisponiveis, EscopoUsuario escopo, CancellationToken ct = default);
        Task<DossieTipoDto> CriarTipoAsync(DossieTipoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task<DossieTipoDto> AtualizarTipoAsync(Guid id, DossieTipoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task RemoverTipoAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);

        // ---- criacao/edicao do FORMULARIO de um tipo (CRI-013) ----

        /// <summary>
        /// Cria um TIPO ja com o formulario: secoes e itens livres. Tipo novo
        /// nasce com secoes PROPIAS -- nao toca no VOCAL nem nos dossies
        /// existentes. Salvo quando <see cref="DossieTipoComFormularioRequestDto.Disponivel"/>.
        /// </summary>
        Task<DossieTipoDto> CriarTipoComFormularioAsync(DossieTipoComFormularioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>
        /// Substitui o FORMULARIO (secoes e itens) de um tipo existente. O tipo
        /// VOCAL e protegido (o formulario dele e editado na propria dossie).
        /// Dossies ativos do tipo nao sao alterados: os valores sao celulas por
        /// (secao, item, conjunto) e as respostas ja gravadas nunca sao apagadas aqui.
        /// </summary>
        Task<DossieCatalogoDto> SalvarFormularioTipoAsync(Guid id, DossieFormularioRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        // ---- catalogo (secoes, parametros e conjuntos da grade) ----

        /// <summary>
        /// Catalogo do formulario. <paramref name="dossieTipoId"/> nulo = tipo
        /// VOCAL; <paramref name="categoriaCurso"/> nulo = o tipo informado.
        /// </summary>
        Task<DossieCatalogoDto> CatalogoAsync(EscopoUsuario escopo, Guid? dossieTipoId = null, string? categoriaCurso = null, CancellationToken ct = default);

        Task<DossieSecaoDto> CriarSecaoAsync(DossieSecaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task<DossieSecaoDto> AtualizarSecaoAsync(Guid id, DossieSecaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task RemoverSecaoAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);

        Task<DossieItemDto> CriarItemAsync(DossieItemRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task<DossieItemDto> AtualizarItemAsync(Guid id, DossieItemRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task RemoverItemAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);

        Task<DossieConjuntoDto> CriarConjuntoAsync(DossieConjuntoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task<DossieConjuntoDto> AtualizarConjuntoAsync(Guid id, DossieConjuntoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task RemoverConjuntoAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);

        // ---- dossies do aluno ----

        /// <summary>Lista os dossies visiveis ao gestor (opcionalmente filtrado por curso/aluno).</summary>
        Task<IReadOnlyList<DossieResumoDto>> ListarAsync(Guid? projetoId, Guid? alunoId, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Cursos de CANTO do aluno (onde a dossie e liberada) e se ja existe dossie.</summary>
        Task<DossieAlunoDisponibilidadeDto> DisponibilidadeDoAlunoAsync(Guid alunoId, EscopoUsuario escopo, CancellationToken ct = default);

        Task<DossieVocalDto> ObterAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Cria a dossie do aluno num curso de canto (RN81: so canto libera).</summary>
        Task<DossieVocalDto> CriarAsync(DossieVocalCriarRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Salva cabecalho + grade (upsert das celulas).</summary>
        Task<DossieVocalDto> AtualizarAsync(Guid id, DossieVocalRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);

        /// <summary>Exclusao LOGICA da dossie (RN10).</summary>
        Task RemoverAsync(Guid id, EscopoUsuario escopo, CancellationToken ct = default);

        // ---- sessoes (secao 6) ----

        Task<DossieSessaoDto> AdicionarSessaoAsync(Guid dossieId, DossieSessaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task<DossieSessaoDto> AtualizarSessaoAsync(Guid dossieId, Guid sessaoId, DossieSessaoRequestDto dto, EscopoUsuario escopo, CancellationToken ct = default);
        Task RemoverSessaoAsync(Guid dossieId, Guid sessaoId, EscopoUsuario escopo, CancellationToken ct = default);
    }
}

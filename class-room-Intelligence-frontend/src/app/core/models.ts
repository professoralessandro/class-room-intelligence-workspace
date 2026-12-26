// ============================================================================
// Modelos do dominio (espelham os DTOs de class-room-Intelligence.Application)
// ============================================================================

export type Perfil = 'ADMIN' | 'PROFESSOR' | 'ALUNO';

export type TipoMaterial = 'Imagem' | 'Pdf' | 'Video' | 'Youtube' | 'Link';
export type Visibilidade = 'Publico' | 'Privado';

// Usuario.Id e GUID no backend -> chega como STRING no JSON (ex.: "6f3a...-...").
// Os ids de RECURSO (projeto, classe, aula, matricula, material) continuam number.
export type Guid = string;

export interface LoginResponse {
  token: string;
  nome: string;
  perfil: Perfil;
  usuarioId: Guid;
  professorId: Guid | null;
  alunoId: Guid | null;
}

export interface Projeto {
  id: Guid;
  nome: string;
  descricao?: string | null;
  /** Preco do curso em reais (null/0 = gratuito). */
  preco?: number | null;
  /** fileId da imagem de capa na Storage API. */
  imagemCapaFileId?: string | null;
  /** Cor do card em #RRGGBB. */
  cor?: string | null;
  ativo: boolean;
  quantidadeClasses: number;
  /** Avaliacao do curso (media das notas das aulas) e quantas avaliacoes. */
  mediaAvaliacao: number;
  quantidadeAvaliacoes: number;
  /** Resumo curto do curso (card e topo do detalhe). */
  resumo?: string | null;
  /** Categoria/filtro do catalogo ("Matematica", "Informatica"...). */
  categoria?: string | null;
  /** Carga horaria declarada do curso, em horas. */
  cargaHoraria?: number | null;
  /** Inicio e fim do curso (YYYY-MM-DD; nulos = periodo nao informado). */
  dataInicio?: string | null;
  dataFim?: string | null;
  /** Dono primeiro (principal=true), depois os co-atuantes por nome. */
  professores: ProfessorResumo[];
  /** Curso da turma (contexto do calendario/lista). */
  projetoId?: Guid;
  projetoNome?: string;
  projetoCor?: string | null;
  /** Professor responsavel pelo curso (= dono quando nao apontado). */
  responsavelId?: Guid | null;
  /** Aulas ativas do curso e a soma das cargas informadas nelas. */
  quantidadeAulas: number;
  cargaHorariaAulas: number;
}

/** Professor de um curso, como aparece na vitrine/detalhe. */
export interface ProfessorResumo {
  id: Guid;
  nome: string;
  email?: string | null;
  fotoFileId?: string | null;
  /** true quando e o dono do curso. */
  principal: boolean;
  /** true quando responde pelo curso hoje (nao necessariamente o dono). */
  responsavel: boolean;
}

/** Corpo de criacao/edicao de curso. */
export interface ProjetoPayload {
  nome: string;
  descricao?: string;
  resumo?: string | null;
  categoria?: string | null;
  cargaHoraria?: number | null;
  dataInicio?: string | null;
  dataFim?: string | null;
  /** Professor responsavel (null/default = o dono). */
  responsavelId?: Guid | null;
  preco?: number | null;
  imagemCapaFileId?: string | null;
  cor?: string | null;
  /** Co-atuantes ALEM do dono. So o ADMIN troca esta lista. */
  professorIds?: Guid[];
}

export interface Classe {
  id: Guid;
  projetoId: Guid;
  nome: string;
  ano?: string | null;
  semestre?: string | null;
  /** Turno da turma (ex.: "Manha", "Tarde", "Noite"). Opcional (CRI-014). */
  turno?: string | null;
  /** Quantidade maxima de alunos; nulo = ILIMITADA (CRI-015). */
  quantidadeMaximaAlunos?: number | null;
  /** True quando a turma aceita qualquer numero de alunos (limite nulo). */
  ilimitada?: boolean;
  /** Vagas que ainda existem; nulo = ilimitada. */
  vagasDisponiveis?: number | null;
  ativo: boolean;
  quantidadeAlunos: number;
  /** Nome do curso (o backend preenche nas listagens de turmas). */
  projetoNome?: string;
}

/** Corpo de criacao/edicao de turma (CRI-014 / CRI-015). */
export interface ClassePayload {
  projetoId: Guid;
  nome: string;
  ano?: string | null;
  semestre?: string | null;
  turno?: string | null;
  /** Quantidade maxima de alunos; nulo = ILIMITADA. */
  quantidadeMaximaAlunos?: number | null;
}

export interface AlunoResumo {
  id: Guid;
  nome: string;
  email: string;
  telefone?: string | null;
  situacao: string;
  /** fileId da foto de perfil na Storage API (nulo = sem foto). */
  fotoFileId?: string | null;
}

/**
 * Aluno elegivel para matricula numa turma (CRI-014). `outraTurma` e o nome da
 * turma do MESMO CURSO em que ele ja esta ativo (nulo = livre); `nestaTurma` =
 * ja matriculado nesta turma.
 */
export interface AlunoElegivel {
  id: Guid;
  nome: string;
  email: string;
  telefone?: string | null;
  fotoFileId?: string | null;
  outraTurma?: string | null;
  nestaTurma: boolean;
}

export interface Material {
  id?: Guid;
  tipo: TipoMaterial;
  arquivoFileId?: string | null;
  urlExterna?: string | null;
  titulo?: string | null;
  descricao?: string | null;
  ordem?: number;
  /** Reproducao de VIDEO decidida pelo servidor (CRI-009). */
  video?: VideoReproducao | null;
}

/** Como tocar o video: iframe do YouTube, arquivo (player) ou link externo. */
export type VideoFonte = 'Youtube' | 'Arquivo' | 'Link' | 'Desconhecido';

export interface VideoReproducao {
  fonte: VideoFonte;
  /** Preenchido quando fonte = Youtube (nome do backend: VideoYoutubeId). */
  videoYoutubeId?: string | null;
  /** Preenchido quando fonte = Link (pagina externa). */
  url?: string | null;
}

export interface ProgressoAula {
  concluida: boolean;
  concluidaEm?: string | null;
  nota?: number | null;
  avaliadaEm?: string | null;
  podeAvaliar: boolean;
}

export interface Aula {
  id: Guid;
  classeId: Guid;
  classeNome: string;
  /** Curso da turma (contexto do calendario/lista). */
  projetoId?: Guid;
  projetoNome?: string;
  projetoCor?: string | null;
  titulo: string;
  conteudo: string;
  dataAula: string;
  /** Carga da aula em horas (nula = nao informada). */
  cargaHoraria?: number | null;
  /** true = estreia na hora; false = so a partir de dataEstreia. */
  estreiaImediata: boolean;
  /** Data de estreia (YYYY-MM-DD) quando estreiaImediata = false. */
  dataEstreia?: string | null;
  /** Professores que dao a aula (vazio = equipe do curso). */
  professores: ProfessorResumo[];
  ativo: boolean;
  paraTurmaInteira: boolean;
  alunosDestinatarios: Guid[];
  materiais: Material[];
  /** Progresso do aluno logado (nulo para professor/ADMIN). */
  progresso?: ProgressoAula | null;
  /** Media das notas (1..5) e quantos avaliaram. */
  mediaNotas: number;
  quantidadeAvaliacoes: number;
  /** Formulario (prova/questionario) da aula; null = aula sem formulario. */
  formulario?: FormularioAula | null;
}

// =============================================================================
// FORMULARIO DA AULA (prova/questionario) + NOTA OPCIONAL
// =============================================================================
export type TipoPergunta = 'Texto' | 'Textarea' | 'Numerico' | 'Radio';

/** Pergunta como o professor a CADASTRA (junto com a aula). */
export interface PerguntaFormularioPayload {
  enunciado: string;
  tipo: TipoPergunta;
  /** Gabarito do tipo Numerico (opcional). */
  respostaEsperada?: string | null;
  /** Opcoes do Radio; exatamente uma com `correta = true`. */
  opcoes: { texto: string; correta: boolean }[];
}

/** Bloco do formulario no corpo de criar/editar aula (null/ausente = sem formulario). */
export interface FormularioAulaPayload {
  notaMaxima?: number | null;
  perguntas: PerguntaFormularioPayload[];
}

export interface OpcaoFormulario {
  id: Guid;
  texto: string;
  /** So chega para quem pode corrigir (professor/ADMIN). */
  correta: boolean;
}

export interface PerguntaFormulario {
  id: Guid;
  enunciado: string;
  tipo: TipoPergunta;
  ordem: number;
  /** Gabarito do Numerico; so para quem pode corrigir. */
  respostaEsperada?: string | null;
  opcoes: OpcaoFormulario[];
}

export interface RespostaItem {
  perguntaId: Guid;
  valorTexto?: string | null;
  valorNumero?: number | null;
  opcaoId?: Guid | null;
  /** null = correcao manual (Texto/Textarea) ou pergunta sem gabarito. */
  respondidaCorretamente?: boolean | null;
}

export interface RespostaFormulario {
  alunoId: Guid;
  alunoNome: string;
  respondidaEm?: string | null;
  /** Nota lancada pelo professor (opcional). */
  nota?: number | null;
  lancadaEm?: string | null;
  itens: RespostaItem[];
}

/** Formulario como o aluno o ve (sem gabarito) e responde. */
export interface FormularioAula {
  id: Guid;
  notaMaxima?: number | null;
  ativo: boolean;
  perguntas: PerguntaFormulario[];
  minhaResposta?: RespostaFormulario | null;
}

/** Linha da tela de correcao (so professor/ADMIN). */
export interface RespostaFormularioPainel extends RespostaFormulario {
  acertos: number;
  totalCorrigiveis: number;
}

/** GET /api/aulas/{id}/formulario: gabarito, respostas e quem falta responder. */
export interface FormularioAulaPainel {
  aulaId: Guid;
  aulaTitulo: string;
  formulario?: FormularioAula | null;
  respostas: RespostaFormularioPainel[];
  pendentes: AlunoResumo[];
}

/** Resposta enviada pelo aluno (uma entrada por pergunta). */
export interface RespostaItemPayload {
  perguntaId: Guid;
  valorTexto?: string | null;
  valorNumero?: number | null;
  opcaoId?: Guid | null;
}

export interface EventoCalendario {
  aulaId: Guid;
  titulo: string;
  dataAula: string;
  classeId: Guid;
  /** Contexto para o calendario sem abrir a aula. */
  classeNome: string;
  projetoId: Guid;
  projetoNome: string;
  projetoCor?: string | null;
  cargaHoraria?: number | null;
  quantidadeMateriais: number;
  professores: string[];
  paraTurmaInteira: boolean;
}

export interface Comentario {
  id: Guid;
  autorId: Guid;
  autorNome: string;
  texto: string;
  visibilidade: Visibilidade;
  createdAt?: string | null;
}

export interface ComentarioAluno extends Comentario {
  alunoId: Guid;
}

export interface AlunoDetalhe {
  id: Guid;
  nome: string;
  email: string;
  telefone?: string | null;
  fotoFileId?: string | null;
  classes: Classe[];
  aulas: Aula[];
  comentarios: ComentarioAluno[];
}

/** Perfil do proprio usuario (GET/PUT /api/perfil). */
export interface MeuPerfil {
  id: Guid;
  nome: string;
  email: string;
  perfil: Perfil;
  telefone?: string | null;
  fotoFileId?: string | null;
}

export interface UsuarioProjetoResumo {
  id: Guid;
  nome: string;
}

export interface UsuarioCriado {
  id: Guid;
  nome: string;
  email: string;
  perfil: Perfil;
  telefone?: string | null;
  /** fileId da foto na Storage API (nulo = sem foto). */
  fotoFileId?: string | null;
  ativo: boolean;
  /** Projetos (cursos) do ALUNO. */
  projetos: UsuarioProjetoResumo[];
}

/** Corpo de criacao/edicao de usuario (ADMIN). */
export interface UsuarioPayload {
  nome: string;
  email: string;
  /** Obrigatoria na criacao; vazia na edicao mantem a senha atual. */
  senha?: string;
  perfil: Perfil;
  telefone?: string;
  fotoFileId?: string | null;
  projetoIds: Guid[];
}

// =============================================================================
// DASHBOARD (CRI-010)
// =============================================================================
export interface Dashboard {
  perfil: string;
  geradoEm: string;
  /** Bloco dos meus cursos (professor/ADMIN com vinculo). */
  professor?: DashboardProfessor | null;
  /** Escola inteira -- so ADMIN. */
  escola?: DashboardEscola | null;
}

export interface Contagem {
  rotulo: string;
  quantidade: number;
}

export interface Conclusao {
  concluidas: number;
  total: number;
  percentual: number;
}

export interface CursoPainel {
  id: Guid;
  nome: string;
  categoria?: string | null;
  ativo: boolean;
  responsavelNome?: string | null;
  quantidadeTurmas: number;
  quantidadeAlunos: number;
  quantidadeAulas: number;
  aulasProximas: number;
  aulasSemEngajamento: number;
  mediaAvaliacao: number;
  quantidadeAvaliacoes: number;
  conclusao: Conclusao;
}

export interface AlunoPainel {
  id: Guid;
  nome: string;
  email: string;
  telefone?: string | null;
  aulasDisponiveis: number;
  concluidas: number;
  emAtraso: number;
  percentualConclusao: number;
  mediaNotas: number;
  avaliacoes: number;
  semProgresso: boolean;
}

export type PrioridadeDecisao = 'ALTA' | 'MEDIA' | 'BAIXA';

export interface Decisao {
  prioridade: PrioridadeDecisao;
  titulo: string;
  detalhe: string;
  rota: string;
  acao: string;
}

export interface AulaPainel {
  id: Guid;
  titulo: string;
  cursoNome: string;
  classeNome: string;
  dataAula: string;
  concluidas: number;
  destinatarios: number;
}

export interface DashboardProfessor {
  quantidadeCursos: number;
  turmas: number;
  alunos: number;
  aulas: number;
  aulasProximas: number;
  aulasHoje: number;
  aulasSemEngajamento: number;
  aulasSemConclusao: number;
  mediaAvaliacao: number;
  quantidadeAvaliacoes: number;
  conclusao: Conclusao;
  alunosSemProgresso: number;
  decisoes: Decisao[];
  cursos: CursoPainel[];
  alunosEmRisco: AlunoPainel[];
  proximasAulas: AulaPainel[];
  situacaoDasAulas: Contagem[];
}

export interface AuditoriaResumo {
  id: Guid;
  data?: string | null;
  usuarioEmail?: string | null;
  perfil: string;
  metodo: string;
  caminho: string;
  statusCode: number;
  recurso?: string | null;
}

export interface DashboardEscola {
  professores: number;
  alunos: number;
  quantidadeCursos: number;
  turmas: number;
  aulas: number;
  usuariosAtivos: number;
  usuariosInativos: number;
  alunosSemCurso: number;
  alunosSemTelefone: number;
  aulasProximas: number;
  aulasHoje: number;
  aulasSemEngajamento: number;
  mediaAvaliacao: number;
  conclusao: Conclusao;
  cursosPorCategoria: Contagem[];
  alunosPorCurso: Contagem[];
  aulasPorProfessor: Contagem[];
  decisoes: Decisao[];
  escritasHoje: number;
  ultimasEscritas: AuditoriaResumo[];
}

// =============================================================================
// DOSSIE (CRI-012) -- menu generico "Dossie"; hoje o tipo VOCAL e o unico
// disponivel. Tipos futuros (TECLADO...) sao cadastrados no backend e testem
// a mesma estrutura de opcoes (tipo de dossie x curso do aluno).
// =============================================================================

/** Tipo de dossie (VOCAL, TECLADO...). Governa o FORMULARIO e a lista de opcoes. */
export interface DossieTipo {
  id: Guid;
  codigo: string;
  nome: string;
  tituloDocumento?: string | null;
  descricao?: string | null;
  /** Categoria de curso que libera este tipo (VOCAL -> "Canto"). */
  categoriaCurso: string;
  /** False = cadastrado, mas ainda sem formulario proprio (nao e escolhido). */
  disponivel: boolean;
  ordem: number;
  ativo: boolean;
  /** Quantas sessoes (secoes) e itens o formulario do tipo tem hoje (CRI-013). */
  quantidadeSecoes?: number;
  quantidadeItens?: number;
}

/** Item LIVRE do formulario de um tipo (CRI-013): nome, instrucao e sugestoes. */
export interface DossieFormularioItemPayload {
  nome: string;
  descricao?: string | null;
  sugestoes?: string | null;
}

/**
 * Uma SESSAO do formulario de um tipo (CRI-013). O nome e a exposicao sao
 * escolhidos pelo gestor. `tipo`: ESCALA (1..5/N/A) | MEDIDAS (valor livre) |
 * REGISTROS (grave/aguda).
 */
export interface DossieFormularioSecaoPayload {
  nome: string;
  descricao?: string | null;
  tipo: 'ESCALA' | 'MEDIDAS' | 'REGISTROS';
  itens: DossieFormularioItemPayload[];
}

/** Corpo do POST de tipo COMPLETO (dados + formulario). */
export interface DossieTipoComFormularioPayload {
  codigo: string;
  nome: string;
  tituloDocumento?: string | null;
  descricao?: string | null;
  categoriaCurso: string;
  disponivel: boolean;
  ordem?: number | null;
  secoes: DossieFormularioSecaoPayload[];
}

/** Uma opcao de "Novo dossie": tipo de dossie x curso do aluno. */
export interface DossieOpcao {
  dossieTipoId: Guid;
  tipoCodigo: string;
  tipoNome: string;
  tituloDocumento?: string | null;
  projetoId: Guid;
  projetoNome: string;
  projetoCategoria?: string | null;
  dossieId?: Guid | null;
}

/** Conjunto de parametros = UMA COLUNA da grade (ex.: Inicial, 30 dias...). */
export interface DossieConjunto {
  id: Guid;
  nome: string;
  ordem: number;
}

export interface DossieItem {
  id: Guid;
  secaoId: Guid;
  nome: string;
  descricao?: string | null;
  /** Sugestoes do autocomplete (vazio = texto livre). */
  sugestoes: string[];
  ordem: number;
}

/** ESCALA (1..5/N/A) | MEDIDAS (valor livre) | REGISTROS (grave/aguda) | SESSOES. */
export type DossieTipoSecao = 'ESCALA' | 'MEDIDAS' | 'REGISTROS' | 'SESSOES';

export interface DossieSecao {
  id: Guid;
  nome: string;
  descricao?: string | null;
  tipo: DossieTipoSecao;
  ordem: number;
  itens: DossieItem[];
}

export interface DossieCatalogo {
  dossieTipoId?: Guid | null;
  tipoCodigo?: string | null;
  tipoNome?: string | null;
  conjuntos: DossieConjunto[];
  secoes: DossieSecao[];
  classificacoesVocais: string[];
  perguntasAutoavaliacao: string[];
  escalaPedagogica: string;
}

export interface DossieResposta {
  secaoId: Guid;
  itemId?: Guid | null;
  itemNome: string;
  conjuntoId: Guid;
  valor?: string | null;
}

export interface DossieRespostaPayload {
  secaoId: Guid;
  itemId?: Guid | null;
  itemNome?: string | null;
  conjuntoId: Guid;
  valor?: string | null;
}

export interface DossieSessao {
  id: Guid;
  data?: string | null;
  objetivoAula?: string | null;
  exerciciosAplicados?: string | null;
  respostaVocal?: string | null;
  orientacoes?: string | null;
  ordem: number;
}

export interface DossieSessaoPayload {
  data?: string | null;
  objetivoAula?: string | null;
  exerciciosAplicados?: string | null;
  respostaVocal?: string | null;
  orientacoes?: string | null;
}

export interface DossieVocal {
  id: Guid;
  alunoId: Guid;
  alunoNome: string;
  alunoEmail: string;
  projetoId: Guid;
  projetoNome: string;
  projetoCategoria?: string | null;
  dossieTipoId?: Guid | null;
  tipoCodigo: string;
  tipoNome: string;
  tituloDocumento?: string | null;
  podeEditar: boolean;
  nome?: string | null;
  idade?: string | null;
  dataAvaliacao?: string | null;
  experienciaMusical?: string | null;
  estiloMusical?: string | null;
  dificuldadeRelatada?: string | null;
  objetivosVocais?: string | null;
  classificacaoVocal?: string | null;
  classificacaoVocalOutra?: string | null;
  timbrePassagem?: string | null;
  reavaliacao30?: string | null;
  reavaliacao60?: string | null;
  reavaliacao90?: string | null;
  autoSenteFacilidade?: string | null;
  autoReducaoEsforco?: string | null;
  autoCansaco?: string | null;
  autoNotasMaisConforto?: string | null;
  autoSegurancaRepertorio?: string | null;
  principaisAvancos?: string | null;
  pontosADesenvolver?: string | null;
  metasProximoPeriodo?: string | null;
  observacoesAdicionais?: string | null;
  periodoAcompanhamento?: string | null;
  respostas: DossieResposta[];
  sessoes: DossieSessao[];
  createdAt?: string | null;
  atualizadoEm?: string | null;
}

/** Corpo do PUT: cabecalho + grade inteira (upsert das celulas). */
export interface DossieVocalPayload {
  nome?: string | null;
  idade?: string | null;
  dataAvaliacao?: string | null;
  experienciaMusical?: string | null;
  estiloMusical?: string | null;
  dificuldadeRelatada?: string | null;
  objetivosVocais?: string | null;
  classificacaoVocal?: string | null;
  classificacaoVocalOutra?: string | null;
  timbrePassagem?: string | null;
  reavaliacao30?: string | null;
  reavaliacao60?: string | null;
  reavaliacao90?: string | null;
  autoSenteFacilidade?: string | null;
  autoReducaoEsforco?: string | null;
  autoCansaco?: string | null;
  autoNotasMaisConforto?: string | null;
  autoSegurancaRepertorio?: string | null;
  principaisAvancos?: string | null;
  pontosADesenvolver?: string | null;
  metasProximoPeriodo?: string | null;
  observacoesAdicionais?: string | null;
  periodoAcompanhamento?: string | null;
  respostas: DossieRespostaPayload[];
}

export interface DossieResumo {
  id: Guid;
  alunoId: Guid;
  alunoNome: string;
  projetoId: Guid;
  projetoNome: string;
  dossieTipoId?: Guid | null;
  tipoCodigo: string;
  tipoNome: string;
  dataAvaliacao?: string | null;
  classificacaoVocal?: string | null;
  atualizadoEm?: string | null;
  quantidadeSessoes: number;
}

export interface DossieCursoCanto {
  projetoId: Guid;
  projetoNome: string;
  categoria?: string | null;
  /** Id do dossie ja criado para este (aluno, curso); nulo = ainda nao criado. */
  dossieId?: Guid | null;
}

/** Situacao do aluno: opcoes (tipo de dossie x curso) liberadas e se ja ha dossie. */
export interface DossieAlunoDisponibilidade {
  alunoId: Guid;
  alunoNome: string;
  dossieLiberado: boolean;
  /** Opcoes liberadas: cada curso do aluno x tipo de dossie da categoria dele. */
  opcoes: DossieOpcao[];
  /** Compatibilidade: cursos de canto (opcoes do tipo VOCAL). */
  cursosCanto: DossieCursoCanto[];
}

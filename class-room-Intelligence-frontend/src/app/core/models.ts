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
  ativo: boolean;
  quantidadeAlunos: number;
  /** Carimbado no cliente: o DTO do backend nao traz o nome do projeto. */
  projetoNome?: string;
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

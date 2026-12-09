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
  id: number;
  nome: string;
  descricao?: string | null;
  ativo: boolean;
  quantidadeClasses: number;
}

export interface Classe {
  id: number;
  projetoId: number;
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
}

export interface Material {
  id?: number;
  tipo: TipoMaterial;
  arquivoFileId?: string | null;
  urlExterna?: string | null;
  titulo?: string | null;
  descricao?: string | null;
  ordem?: number;
}

export interface Aula {
  id: number;
  classeId: number;
  classeNome: string;
  titulo: string;
  conteudo: string;
  dataAula: string;
  ativo: boolean;
  paraTurmaInteira: boolean;
  alunosDestinatarios: Guid[];
  materiais: Material[];
}

export interface EventoCalendario {
  aulaId: number;
  titulo: string;
  dataAula: string;
  classeId: number;
}

export interface Comentario {
  id: number;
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
  classes: Classe[];
  aulas: Aula[];
  comentarios: ComentarioAluno[];
}

export interface UsuarioCriado {
  id: Guid;
  nome: string;
  email: string;
  perfil: Perfil;
  telefone?: string | null;
  ativo: boolean;
}

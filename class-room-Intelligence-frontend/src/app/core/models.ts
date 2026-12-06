// ============================================================================
// Modelos do dominio (espelham os DTOs de class-room-Intelligence.Application)
// ============================================================================

export type Perfil = 'ADMIN' | 'PROFESSOR' | 'ALUNO';

export type TipoMaterial = 'Imagem' | 'Pdf' | 'Video' | 'Youtube' | 'Link';
export type Visibilidade = 'Publico' | 'Privado';

export interface LoginResponse {
  token: string;
  nome: string;
  perfil: Perfil;
  usuarioId: number;
  professorId: number | null;
  alunoId: number | null;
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
  id: number;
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
  alunosDestinatarios: number[];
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
  autorId: number;
  autorNome: string;
  texto: string;
  visibilidade: Visibilidade;
  createdAt?: string | null;
}

export interface ComentarioAluno extends Comentario {
  alunoId: number;
}

export interface AlunoDetalhe {
  id: number;
  nome: string;
  email: string;
  telefone?: string | null;
  classes: Classe[];
  aulas: Aula[];
  comentarios: ComentarioAluno[];
}

export interface UsuarioCriado {
  id: number;
  nome: string;
  email: string;
  perfil: Perfil;
  telefone?: string | null;
  ativo: boolean;
}

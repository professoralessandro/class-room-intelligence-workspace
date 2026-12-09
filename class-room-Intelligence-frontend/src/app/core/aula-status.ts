import { Guid, ProgressoAula } from './models';

/** Dados minimos para decidir se uma aula ja deveria ter sido concluida. */
export interface AulaComStatus {
  dataAula: string;
  progresso?: ProgressoAula | null;
}

/** Situacao de uma aula para o aluno dono do progresso. */
export type StatusAula = 'concluida' | 'atraso' | 'pendente';

/**
 * Datas do backend sao `DateTime` sem fuso (DataAula e gravada como meia-noite).
 * Comparar com `new Date(iso)` local mantem o dia correto em qualquer fuso;
 * comparar a DATA inteira (e nao a hora) evita marcar como atraso a aula de hoje.
 */
export function chaveData(iso: string): number {
  const d = new Date(iso);
  return new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
}

/** Hoje (local) em ms, zerado na meia-noite. */
export function hojeChave(): number {
  const h = new Date();
  return new Date(h.getFullYear(), h.getMonth(), h.getDate()).getTime();
}

/**
 * Regra unica de status (usada na tela de Alunos e no drawers):
 *   concluida -> o aluno marcou como concluida;
 *   atraso    -> nao concluiu e a data da aula ja passou;
 *   pendente  -> nao concluiu e a aula ainda nao venceu (hoje ou futura).
 */
export function statusDaAula(aula: AulaComStatus, hoje = hojeChave()): StatusAula {
  if (aula.progresso?.concluida) return 'concluida';
  return chaveData(aula.dataAula) < hoje ? 'atraso' : 'pendente';
}

export function rotuloStatus(status: StatusAula): string {
  return status === 'concluida' ? 'Concluida' : status === 'atraso' ? 'Em atraso' : 'Pendente';
}

/** URL publica da foto na Storage API, ou null quando o usuario nao tem foto. */
export function urlFoto(
  storage: { publicFileUrl(fileId: string): string },
  fotoFileId?: string | null,
): string | null {
  return fotoFileId ? storage.publicFileUrl(fotoFileId) : null;
}

/** Atalho usado em templates: a foto existe? (Guid nao vazio). */
export function temFoto(fotoFileId?: string | null): boolean {
  return !!fotoFileId;
}

export type { Guid };

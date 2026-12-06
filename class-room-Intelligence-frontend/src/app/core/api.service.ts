import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { environment } from '../../environments/environment';
import {
  AlunoDetalhe,
  AlunoResumo,
  Aula,
  Classe,
  Comentario,
  ComentarioAluno,
  EventoCalendario,
  Material,
  Perfil,
  Projeto,
  UsuarioCriado,
  Visibilidade,
} from './models';

const base = environment.apiUrl;

/** Cliente HTTP do dominio. Um metodo por endpoint do backend. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  // ---------------- Projetos ----------------
  listarProjetos() {
    return this.http.get<Projeto[]>(`${base}/projetos`);
  }
  criarProjeto(nome: string, descricao?: string) {
    return this.http.post<Projeto>(`${base}/projetos`, { nome, descricao });
  }

  // ---------------- Classes ----------------
  listarClasses(projetoId: number) {
    return this.http.get<Classe[]>(`${base}/classes`, { params: new HttpParams().set('projetoId', projetoId) });
  }
  criarClasse(projetoId: number, nome: string, ano?: string, semestre?: string) {
    return this.http.post<Classe>(`${base}/classes`, { projetoId, nome, ano, semestre });
  }
  listarAlunosDaClasse(classeId: number) {
    return this.http.get<AlunoResumo[]>(`${base}/classes/${classeId}/alunos`);
  }
  matricular(classeId: number, alunoId: number) {
    return this.http.post<void>(`${base}/classes/${classeId}/matriculas`, { alunoId });
  }
  desmatricular(classeId: number, alunoId: number) {
    return this.http.delete<void>(`${base}/classes/${classeId}/matriculas/${alunoId}`);
  }

  // ---------------- Aulas ----------------
  listarAulas(filtro: { classeId?: number; de?: string; ate?: string } = {}) {
    let p = new HttpParams();
    if (filtro.classeId) p = p.set('classeId', filtro.classeId);
    if (filtro.de) p = p.set('de', filtro.de);
    if (filtro.ate) p = p.set('ate', filtro.ate);
    return this.http.get<Aula[]>(`${base}/aulas`, { params: p });
  }
  obterAula(id: number) {
    return this.http.get<Aula>(`${base}/aulas/${id}`);
  }
  criarAula(payload: {
    classeId: number;
    titulo: string;
    conteudo: string;
    dataAula: string;
    alunosDestinatarios: number[];
    materiais: Material[];
  }) {
    return this.http.post<Aula>(`${base}/aulas`, payload);
  }
  desativarAula(id: number) {
    return this.http.delete<void>(`${base}/aulas/${id}`);
  }
  calendario(classeId: number, ano: number, mes: number) {
    const p = new HttpParams().set('classeId', classeId).set('ano', ano).set('mes', mes);
    return this.http.get<EventoCalendario[]>(`${base}/aulas/calendario`, { params: p });
  }

  // ---------------- Comentarios ----------------
  listarComentarios(aulaId: number) {
    return this.http.get<Comentario[]>(`${base}/aulas/${aulaId}/comentarios`);
  }
  comentar(aulaId: number, texto: string, visibilidade: Visibilidade) {
    return this.http.post<Comentario>(`${base}/aulas/${aulaId}/comentarios`, { texto, visibilidade });
  }

  // ---------------- Alunos ----------------
  listarAlunos(classeId?: number) {
    let p = new HttpParams();
    if (classeId) p = p.set('classeId', classeId);
    return this.http.get<AlunoResumo[]>(`${base}/alunos`, { params: p });
  }
  obterAluno(id: number) {
    return this.http.get<AlunoDetalhe>(`${base}/alunos/${id}`);
  }
  listarComentariosDoAluno(id: number) {
    return this.http.get<ComentarioAluno[]>(`${base}/alunos/${id}/comentarios`);
  }
  comentarSobreAluno(id: number, texto: string, visibilidade: Visibilidade) {
    return this.http.post<ComentarioAluno>(`${base}/alunos/${id}/comentarios`, { texto, visibilidade });
  }

  // ---------------- Usuarios (ADMIN) ----------------
  listarUsuarios(perfil?: Perfil) {
    let p = new HttpParams();
    if (perfil) p = p.set('perfil', perfil);
    return this.http.get<UsuarioCriado[]>(`${base}/usuarios`, { params: p });
  }
  criarUsuario(payload: { nome: string; email: string; senha: string; perfil: Perfil; telefone?: string }) {
    return this.http.post<UsuarioCriado>(`${base}/usuarios`, payload);
  }
}

import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { environment } from '../../environments/environment';
import {
  AlunoDetalhe,
  AlunoElegivel,
  AlunoResumo,
  Dashboard,
  DossieAlunoDisponibilidade,
  DossieCatalogo,
  DossieConjunto,
  DossieItem,
  DossieRespostaPayload,
  DossieResumo,
  DossieSecao,
  DossieSessao,
  DossieSessaoPayload,
  DossieTipo,
  DossieFormularioSecaoPayload,
  DossieTipoComFormularioPayload,
  DossieVocal,
  DossieVocalPayload,
  FormularioAulaPainel,
  FormularioAulaPayload,
  Guid,
  Aula,
  Classe,
  ClassePayload,
  Comentario,
  ComentarioAluno,
  ProgressoAula,
  EventoCalendario,
  Material,
  MeuPerfil,
  Perfil,
  Projeto,
  ProjetoPayload,
  RespostaFormulario,
  RespostaFormularioPainel,
  RespostaItemPayload,
  UsuarioCriado,
  UsuarioPayload,
  Visibilidade,
} from './models';

const base = environment.apiUrl;

/** Corpo de criacao/edicao de aula (o mesmo nos dois: o PUT substitui o conjunto). */
export interface AulaPayload {
  classeId: Guid;
  titulo: string;
  conteudo: string;
  dataAula: string;
  cargaHoraria?: number | null;
  /** Estreia: imediata ou numa data (exatamente uma das duas). */
  estreiaImediata: boolean;
  dataEstreia?: string | null;
  /** Professores da aula (ids da equipe do curso). Vazio = equipe do curso. */
  professorIds?: Guid[];
  alunosDestinatarios: Guid[];
  materiais: Material[];
  /** Formulario (prova/questionario) da aula; null/ausente = sem formulario. */
  formulario?: FormularioAulaPayload | null;
}

/** Cliente HTTP do dominio. Um metodo por endpoint do backend. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  // ---------------- Projetos ----------------
  /** Vitrine. `categoria` filtra o catalogo (comparacao sem caixa). */
  listarProjetos(categoria?: string | null) {
    let p = new HttpParams();
    if (categoria) p = p.set('categoria', categoria);
    return this.http.get<Projeto[]>(`${base}/projetos`, { params: p });
  }
  /** Valores para o filtro da vitrine (ex.: Matematica, Informatica). */
  listarCategorias() {
    return this.http.get<string[]>(`${base}/projetos/categorias`);
  }
  /** Opcoes do select do formulario: tipos conhecidos + categorias ja usadas. */
  listarCategoriasConhecidas() {
    return this.http.get<string[]>(`${base}/projetos/categorias-conhecidas`);
  }

  // ---------------- Dashboard ----------------
  /** Painel do usuario logado: professor (seus cursos) e ADMIN (escola inteira). */
  obterDashboard() {
    return this.http.get<Dashboard>(`${base}/dashboard`);
  }
  criarProjeto(payload: ProjetoPayload) {
    return this.http.post<Projeto>(`${base}/projetos`, payload);
  }
  atualizarProjeto(id: Guid, payload: ProjetoPayload) {
    return this.http.put<Projeto>(`${base}/projetos/${id}`, payload);
  }

  // ---------------- Classes (turmas) ----------------
  listarClasses(projetoId: Guid) {
    return this.http.get<Classe[]>(`${base}/classes`, { params: new HttpParams().set('projetoId', projetoId) });
  }
  /** CRI-014: todas as turmas dos cursos visiveis (tela "Turmas"). */
  listarTodasClasses() {
    return this.http.get<Classe[]>(`${base}/classes/todas`);
  }
  criarClasse(projetoId: Guid, nome: string, ano?: string, semestre?: string) {
    return this.http.post<Classe>(`${base}/classes`, { projetoId, nome, ano, semestre });
  }
  /** CRI-014: cria turma com turno/ano/semestre completos. */
  criarClasseCompleta(payload: ClassePayload) {
    return this.http.post<Classe>(`${base}/classes`, payload);
  }
  /** CRI-014: edita nome/ano/semestre/turno (o curso nao muda). */
  atualizarClasse(id: Guid, payload: ClassePayload) {
    return this.http.put<Classe>(`${base}/classes/${id}`, payload);
  }
  /** CRI-014: desativa a turma (logico); exige que nao haja alunos ativos. */
  desativarClasse(id: Guid) {
    return this.http.delete<void>(`${base}/classes/${id}`);
  }
  listarAlunosDaClasse(classeId: Guid) {
    return this.http.get<AlunoResumo[]>(`${base}/classes/${classeId}/alunos`);
  }
  /** CRI-014: alunos do curso da turma, com `outraTurma`/`nestaTurma` (RN100). */
  listarAlunosElegiveis(classeId: Guid) {
    return this.http.get<AlunoElegivel[]>(`${base}/classes/${classeId}/alunos-elegiveis`);
  }
  matricular(classeId: Guid, alunoId: Guid) {
    return this.http.post<void>(`${base}/classes/${classeId}/matriculas`, { alunoId });
  }
  desmatricular(classeId: Guid, alunoId: Guid) {
    return this.http.delete<void>(`${base}/classes/${classeId}/matriculas/${alunoId}`);
  }

  // ---------------- Aulas ----------------
  listarAulas(filtro: { classeId?: Guid; de?: string; ate?: string } = {}) {
    let p = new HttpParams();
    if (filtro.classeId) p = p.set('classeId', filtro.classeId);
    if (filtro.de) p = p.set('de', filtro.de);
    if (filtro.ate) p = p.set('ate', filtro.ate);
    return this.http.get<Aula[]>(`${base}/aulas`, { params: p });
  }
  obterAula(id: Guid) {
    return this.http.get<Aula>(`${base}/aulas/${id}`);
  }
  criarAula(payload: AulaPayload) {
    return this.http.post<Aula>(`${base}/aulas`, payload);
  }
  /**
   * Edita a aula (CRI-011). Mesmo corpo do criar: o servidor substitui
   * materiais e professores. A autoridade e dele -- professor so nas classes
   * dele, ADMIN em qualquer uma (403/404 caso contrario).
   */
  atualizarAula(id: Guid, payload: AulaPayload) {
    return this.http.put<Aula>(`${base}/aulas/${id}`, payload);
  }
  desativarAula(id: Guid) {
    return this.http.delete<void>(`${base}/aulas/${id}`);
  }
  calendario(classeId: Guid, ano: number, mes: number) {
    const p = new HttpParams().set('classeId', classeId).set('ano', ano).set('mes', mes);
    return this.http.get<EventoCalendario[]>(`${base}/aulas/calendario`, { params: p });
  }

  // ---------------- Comentarios ----------------
  listarComentarios(aulaId: Guid) {
    return this.http.get<Comentario[]>(`${base}/aulas/${aulaId}/comentarios`);
  }
  comentar(aulaId: Guid, texto: string, visibilidade: Visibilidade) {
    return this.http.post<Comentario>(`${base}/aulas/${aulaId}/comentarios`, { texto, visibilidade });
  }

  // ---------------- Progresso da aula (RN11) ----------------
  obterProgresso(aulaId: Guid) {
    return this.http.get<ProgressoAula>(`${base}/aulas/${aulaId}/progresso`);
  }
  concluirAula(aulaId: Guid) {
    return this.http.post<ProgressoAula>(`${base}/aulas/${aulaId}/concluir`, {});
  }
  avaliarAula(aulaId: Guid, nota: number) {
    return this.http.put<ProgressoAula>(`${base}/aulas/${aulaId}/avaliar`, { nota });
  }

  // ---------------- Formulario da aula (prova/questionario) ----------------
  obterMinhaResposta(aulaId: Guid) {
    return this.http.get<RespostaFormulario | null>(`${base}/aulas/${aulaId}/formulario/resposta`);
  }
  responderFormulario(aulaId: Guid, itens: RespostaItemPayload[]) {
    return this.http.post<RespostaFormulario>(`${base}/aulas/${aulaId}/formulario/resposta`, { itens });
  }
  /** Gestor: gabarito, respostas de todos e quem falta responder. */
  obterPainelFormulario(aulaId: Guid) {
    return this.http.get<FormularioAulaPainel>(`${base}/aulas/${aulaId}/formulario`);
  }
  /** Nota do aluno; null remove a nota (lancamento opcional). */
  lancarNotaFormulario(aulaId: Guid, alunoId: Guid, nota: number | null) {
    return this.http.put<RespostaFormularioPainel>(`${base}/aulas/${aulaId}/formulario/notas/${alunoId}`, { nota });
  }

  // ---------------- Alunos ----------------
  listarAlunos(classeId?: Guid) {
    let p = new HttpParams();
    if (classeId) p = p.set('classeId', classeId);
    return this.http.get<AlunoResumo[]>(`${base}/alunos`, { params: p });
  }
  obterAluno(id: Guid) {
    return this.http.get<AlunoDetalhe>(`${base}/alunos/${id}`);
  }
  listarComentariosDoAluno(id: Guid) {
    return this.http.get<ComentarioAluno[]>(`${base}/alunos/${id}/comentarios`);
  }
  comentarSobreAluno(id: Guid, texto: string, visibilidade: Visibilidade) {
    return this.http.post<ComentarioAluno>(`${base}/alunos/${id}/comentarios`, { texto, visibilidade });
  }

  // ---------------- Usuarios (ADMIN) ----------------
  listarUsuarios(perfil?: Perfil) {
    let p = new HttpParams();
    if (perfil) p = p.set('perfil', perfil);
    return this.http.get<UsuarioCriado[]>(`${base}/usuarios`, { params: p });
  }
  criarUsuario(payload: UsuarioPayload) {
    return this.http.post<UsuarioCriado>(`${base}/usuarios`, payload);
  }
  atualizarUsuario(id: Guid, payload: UsuarioPayload) {
    return this.http.put<UsuarioCriado>(`${base}/usuarios/${id}`, payload);
  }

  // ---------------- Dossie (CRI-012) ----------------
  // Area do gestor (ADMIN/PROFESSOR). O ALUNO nunca acessa: o servidor -> 403.
  /** Tipos de dossie ativos; `somenteDisponiveis` = so os que tem formulario. */
  listarTiposDossie(somenteDisponiveis = false) {
    return this.http.get<DossieTipo[]>(`${base}/dossies-vocais/tipos`, {
      params: new HttpParams().set('somenteDisponiveis', somenteDisponiveis),
    });
  }
  /** CRI-013: cria o tipo JA com o formulario (sessoes e itens livres). */
  criarTipoDossieComFormulario(payload: DossieTipoComFormularioPayload) {
    return this.http.post<DossieTipo>(`${base}/dossies-vocais/tipos/com-formulario`, payload);
  }
  /** CRI-013: substitui (logicamente) o formulario de um tipo existente. */
  salvarFormularioDossieTipo(id: Guid, secoes: DossieFormularioSecaoPayload[]) {
    return this.http.put<DossieCatalogo>(`${base}/dossies-vocais/tipos/${id}/formulario`, { secoes });
  }
  /** Catalogo dinamico do tipo de dossie: secoes, parametros e conjuntos (colunas). */
  obterCatalogoDossie(dossieTipoId?: Guid | null) {
    let p = new HttpParams();
    if (dossieTipoId) p = p.set('dossieTipoId', dossieTipoId);
    return this.http.get<DossieCatalogo>(`${base}/dossies-vocais/catalogo`, { params: p });
  }
  criarSecaoDossie(payload: { nome: string; descricao?: string | null; tipo?: string; ordem?: number | null }) {
    return this.http.post<DossieSecao>(`${base}/dossies-vocais/catalogo/secoes`, payload);
  }
  atualizarSecaoDossie(id: Guid, payload: { nome: string; descricao?: string | null; tipo?: string; ordem?: number | null }) {
    return this.http.put<DossieSecao>(`${base}/dossies-vocais/catalogo/secoes/${id}`, payload);
  }
  removerSecaoDossie(id: Guid) {
    return this.http.delete<void>(`${base}/dossies-vocais/catalogo/secoes/${id}`);
  }
  criarItemDossie(payload: { secaoId: Guid; nome: string; descricao?: string | null; sugestoes?: string | null; ordem?: number | null }) {
    return this.http.post<DossieItem>(`${base}/dossies-vocais/catalogo/itens`, payload);
  }
  atualizarItemDossie(id: Guid, payload: { secaoId: Guid; nome: string; descricao?: string | null; sugestoes?: string | null; ordem?: number | null }) {
    return this.http.put<DossieItem>(`${base}/dossies-vocais/catalogo/itens/${id}`, payload);
  }
  removerItemDossie(id: Guid) {
    return this.http.delete<void>(`${base}/dossies-vocais/catalogo/itens/${id}`);
  }
  criarConjuntoDossie(payload: { nome: string; ordem?: number | null }) {
    return this.http.post<DossieConjunto>(`${base}/dossies-vocais/catalogo/conjuntos`, payload);
  }
  atualizarConjuntoDossie(id: Guid, payload: { nome: string; ordem?: number | null }) {
    return this.http.put<DossieConjunto>(`${base}/dossies-vocais/catalogo/conjuntos/${id}`, payload);
  }
  removerConjuntoDossie(id: Guid) {
    return this.http.delete<void>(`${base}/dossies-vocais/catalogo/conjuntos/${id}`);
  }
  /** Dossies visiveis ao gestor (opcionalmente filtrados por curso/aluno). */
  listarDossies(filtro: { projetoId?: Guid; alunoId?: Guid } = {}) {
    let p = new HttpParams();
    if (filtro.projetoId) p = p.set('projetoId', filtro.projetoId);
    if (filtro.alunoId) p = p.set('alunoId', filtro.alunoId);
    return this.http.get<DossieResumo[]>(`${base}/dossies-vocais`, { params: p });
  }
  /** Onde o dossie esta liberado para o aluno (cursos de canto) e o que ja existe. */
  obterDossieDoAluno(alunoId: Guid) {
    return this.http.get<DossieAlunoDisponibilidade>(`${base}/dossies-vocais/aluno/${alunoId}`);
  }
  obterDossie(id: Guid) {
    return this.http.get<DossieVocal>(`${base}/dossies-vocais/${id}`);
  }
  criarDossie(alunoId: Guid, projetoId: Guid, dossieTipoId?: Guid | null) {
    return this.http.post<DossieVocal>(`${base}/dossies-vocais`, { alunoId, projetoId, dossieTipoId: dossieTipoId ?? null });
  }
  atualizarDossie(id: Guid, payload: DossieVocalPayload) {
    return this.http.put<DossieVocal>(`${base}/dossies-vocais/${id}`, payload);
  }
  removerDossie(id: Guid) {
    return this.http.delete<void>(`${base}/dossies-vocais/${id}`);
  }
  adicionarSessaoDossie(dossieId: Guid, payload: DossieSessaoPayload) {
    return this.http.post<DossieSessao>(`${base}/dossies-vocais/${dossieId}/sessoes`, payload);
  }
  atualizarSessaoDossie(dossieId: Guid, sessaoId: Guid, payload: DossieSessaoPayload) {
    return this.http.put<DossieSessao>(`${base}/dossies-vocais/${dossieId}/sessoes/${sessaoId}`, payload);
  }
  removerSessaoDossie(dossieId: Guid, sessaoId: Guid) {
    return this.http.delete<void>(`${base}/dossies-vocais/${dossieId}/sessoes/${sessaoId}`);
  }

  // ---------------- Perfil do proprio usuario ----------------
  obterMeuPerfil() {
    return this.http.get<MeuPerfil>(`${base}/perfil`);
  }
  atualizarMeuPerfil(payload: { nome: string; fotoFileId?: string | null }) {
    return this.http.put<MeuPerfil>(`${base}/perfil`, payload);
  }
}

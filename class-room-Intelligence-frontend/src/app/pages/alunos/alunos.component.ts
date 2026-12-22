import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { Aula, AlunoDetalhe, AlunoResumo, ComentarioAluno, DossieAlunoDisponibilidade, Guid, Visibilidade } from '../../core/models';
import { rotuloStatus, statusDaAula, urlFoto } from '../../core/aula-status';
import { StorageFilesService } from '../../core/storage-files.service';

/**
 * Alunos.
 *
 * Area do professor: quem sao os alunos, em que turmas estao e o historico de
 * observacoes. O comentario privado e a regra sensivel (RN03/RN04) -- o
 * servidor filtra, aqui so exibimos o que veio.
 *
 * Experiencia do usuario (esta historia):
 *  - a FOTO do aluno (subida pelo proprio aluno ou pelo ADMIN) e carregada no
 *    card e na ficha, caindo para a inicial somente quando nao ha foto;
 *  - em "Aulas visiveis" cada aula mostra CONCLUIDA, EM ATRASO ou PENDENTE, e
 *    hoje/atrasada vêm primeiro na lista -- e o que o professor precisa ver.
 */
@Component({
  selector: 'app-alunos',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <h1>Alunos</h1>
          <p class="muted">Quem esta nas suas turmas e o historico de cada um.</p>
        </div>
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok" role="status">{{ aviso() }}</div> }

      <div class="card filtros">
        <div class="field" style="margin:0">
          <label for="busca">Buscar</label>
          <input id="busca" class="input" [ngModel]="busca()" (ngModelChange)="busca.set($event)"
                 placeholder="Nome ou e-mail" />
        </div>
        <div class="field" style="margin:0">
          <label for="turma-filtro">Turma</label>
          <select id="turma-filtro" class="select" [ngModel]="classeFiltro()" (ngModelChange)="filtrarPorTurma($event)">
            <option [ngValue]="null">Todas as turmas</option>
            @for (c of classes(); track c.id) { <option [ngValue]="c.id">{{ c.nome }}</option> }
          </select>
        </div>
      </div>

      @if (carregando()) {
        <div class="grid">
          <div class="skeleton" style="height:96px"></div>
          <div class="skeleton" style="height:96px"></div>
          <div class="skeleton" style="height:96px"></div>
        </div>
      } @else if (filtrados().length === 0) {
        <div class="vazio">
          <strong>Nenhum aluno</strong>
          Matricule alunos nas turmas para eles aparecerem aqui.
        </div>
      } @else {
        <div class="grid">
          @for (a of filtrados(); track a.id) {
            <article class="card card-hover aluno" (click)="abrir(a)">
              <div class="row">
                @if (fotoDoAluno(a); as foto) {
                  <img class="avatar-foto" [src]="foto" [alt]="'Foto de ' + a.nome" loading="lazy"
                       (error)="fotoFalhou(a.fotoFileId)" />
                } @else {
                  <span class="avatar">{{ inicial(a.nome) }}</span>
                }
                <div class="grow">
                  <h3>{{ a.nome }}</h3>
                  <span class="muted small">{{ a.email }}</span>
                </div>
              </div>
              <div class="rodape">
                <span class="badge badge-neutral">{{ a.situacao }}</span>
                <span class="muted small">Ver ficha →</span>
              </div>
            </article>
          }
        </div>
      }
    </div>

    @if (detalhe(); as d) {
      <div class="overlay" (click)="fechar()"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-aluno">
        <div class="between">
          <div class="row">
            @if (fotoDoAluno(d); as foto) {
              <img class="avatar-foto avatar-lg" [src]="foto" [alt]="'Foto de ' + d.nome"
                   (error)="fotoFalhou(d.fotoFileId)" />
            } @else {
              <span class="avatar avatar-lg">{{ inicial(d.nome) }}</span>
            }
            <div>
              <h2 id="titulo-aluno">{{ d.nome }}</h2>
              <span class="muted small">{{ d.email }}</span>
            </div>
          </div>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fechar()" aria-label="Fechar">✕</button>
        </div>

        <div class="secoes">
          <section>
            <div class="between">
              <h4 style="margin:0">Dossie vocal</h4>
              @if (dossieAluno(); as disp) {
                @if (disp.dossieLiberado) {
                  <span class="badge badge-ok">Liberado · curso de canto</span>
                } @else {
                  <span class="badge badge-neutral">Somente cursos de canto</span>
                }
              }
            </div>
            @if (dossieAluno(); as disp) {
              @if (disp.dossieLiberado) {
                @if (disp.cursosCanto[0].dossieId; as dossieId) {
                  <button class="btn btn-primary btn-sm" type="button" (click)="abrirDossieDoAluno(dossieId)">
                    Abrir dossie vocal
                  </button>
                } @else {
                  <button class="btn btn-primary btn-sm" type="button" (click)="abrirDossieDoAluno(d.id)">
                    Criar dossie vocal
                  </button>
                }
                <p class="muted small" style="margin:.4rem 0 0">
                  Curso(s) de canto: {{ nomesCursosCanto(disp) }}. Documento interno: o aluno nao visualiza.
                </p>
              } @else {
                <p class="muted small" style="margin:.4rem 0 0">
                  O dossie vocal e liberado para alunos vinculados a um curso de canto (categoria Canto).
                </p>
              }
            }
          </section>

          <section>
            <h4>Turmas</h4>
            @if (d.classes.length === 0) {
              <p class="muted small">Sem turmas.</p>
            } @else {
              <div class="chips">
                @for (c of d.classes; track c.id) {
                  <span class="badge badge-brand">{{ c.nome }}</span>
                }
              </div>
            }
          </section>

          <section>
            <div class="between">
              <h4 style="margin:0">Aulas visiveis ({{ d.aulas.length }})</h4>
              @if (resumoAulas(d.aulas); as r) {
                <span class="muted small">
                  {{ r.concluidas }} concluida(s) · {{ r.atrasadas }} em atraso
                </span>
              }
            </div>
            @if (d.aulas.length === 0) {
              <p class="muted small">Nenhuma aula.</p>
            } @else {
              <ul class="mini-lista">
                @for (a of aulasOrdenadas(d.aulas); track a.id) {
                  <li [class.concluida]="status(a) === 'concluida'"
                      [class.atraso]="status(a) === 'atraso'">
                    <span class="status-dot" aria-hidden="true">{{ iconeStatus(a) }}</span>
                    <div class="grow">
                      <strong class="small">{{ a.titulo }}</strong>
                      <span class="muted small aula-data">{{ dataCurta(a.dataAula) }}</span>
                    </div>
                    <span class="badge" [class.badge-ok]="status(a) === 'concluida'"
                          [class.badge-danger]="status(a) === 'atraso'"
                          [class.badge-neutral]="status(a) === 'pendente'">
                      {{ rotulo(a) }}
                    </span>
                    @if (a.progresso?.nota) {
                      <span class="nota small" [attr.aria-label]="a.progresso!.nota + ' estrelas'">{{ estrelas(a) }}</span>
                    }
                  </li>
                }
              </ul>
            }
          </section>

          <section>
            <h4>Observacoes</h4>
            @if (d.comentarios.length === 0) {
              <p class="muted small">Nenhuma observacao.</p>
            } @else {
              <ul class="comentarios">
                @for (c of d.comentarios; track c.id) {
                  <li [class.privado]="c.visibilidade === 'Privado'">
                    <div class="between">
                      <strong class="small">{{ c.autorNome }}</strong>
                      @if (c.visibilidade === 'Privado') { <span class="badge badge-danger">Privado</span> }
                    </div>
                    <p class="small">{{ c.texto }}</p>
                  </li>
                }
              </ul>
            }

            <form class="novo-comentario" (ngSubmit)="comentar(d)">
              <textarea class="textarea" [(ngModel)]="textoComentario" name="texto"
                        placeholder="Escreva uma observacao sobre o aluno..." aria-label="Nova observacao"></textarea>
              <div class="row">
                <select class="select" [(ngModel)]="visibilidade" name="visibilidade" aria-label="Visibilidade">
                  <option value="Publico">Publico</option>
                  <option value="Privado">Privado (so professores)</option>
                </select>
                <button class="btn btn-primary btn-sm" type="submit" [disabled]="comentando() || !textoComentario.trim()">
                  {{ comentando() ? 'Enviando...' : 'Adicionar' }}
                </button>
              </div>
            </form>
          </section>
        </div>
      </aside>
    }
  `,
  styles: [`
    .filtros { display: grid; grid-template-columns: 2fr 1fr; gap: 1rem; }
    .aluno { display: flex; flex-direction: column; gap: .85rem; cursor: pointer; }
    .aluno .rodape { display: flex; align-items: center; justify-content: space-between; }
    .avatar {
      width: 42px; height: 42px; border-radius: var(--r-full); display: grid; place-items: center;
      background: var(--brand-soft); color: var(--brand); font-weight: 800; flex: 0 0 auto;
    }
    .avatar-lg { width: 52px; height: 52px; font-size: 1.1rem; }
    .avatar-foto {
      width: 42px; height: 42px; border-radius: var(--r-full); object-fit: cover;
      flex: 0 0 auto; border: 1px solid var(--line); background: var(--canvas);
    }

    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .drawer {
      position: fixed; top: 0; right: 0; height: 100vh; width: min(520px, 100%);
      background: var(--surface); z-index: 50; padding: 1.5rem; overflow-y: auto;
      box-shadow: var(--shadow-lg); animation: entrar .18s ease;
    }
    @keyframes entrar { from { transform: translateX(24px); opacity: 0 } to { transform: none; opacity: 1 } }

    .secoes { display: flex; flex-direction: column; gap: 1.4rem; margin-top: 1.5rem; }
    .secoes h4 { font-size: .8rem; text-transform: uppercase; letter-spacing: .05em; color: var(--ink-3); margin-bottom: .5rem; }
    .chips { display: flex; flex-wrap: wrap; gap: .4rem; }
    .mini-lista, .comentarios { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .4rem; }
    .mini-lista li {
      display: flex; align-items: center; gap: .55rem; padding: .5rem .65rem;
      background: var(--canvas); border-radius: var(--r-sm); font-size: .87rem;
      border-left: 3px solid transparent;
    }
    .mini-lista li.concluida { border-left-color: var(--ok); background: var(--ok-soft); }
    .mini-lista li.atraso { border-left-color: var(--danger); background: var(--danger-soft); }
    .status-dot { font-size: .8rem; flex: 0 0 auto; }
    .aula-data { display: block; }
    .nota { color: #f59e0b; letter-spacing: .04em; flex: 0 0 auto; }
    .comentarios li { padding: .6rem .75rem; border-radius: var(--r-md); background: var(--canvas); }
    .comentarios li.privado { background: var(--danger-soft); border: 1px solid var(--danger-line); }
    .novo-comentario { display: flex; flex-direction: column; gap: .5rem; margin-top: .75rem; }
    .novo-comentario .textarea { min-height: 64px; }

    @media (max-width: 640px) { .filtros { grid-template-columns: 1fr; } }
  `],
})
export class AlunosComponent {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  readonly storage = inject(StorageFilesService);

  readonly alunos = signal<AlunoResumo[]>([]);
  readonly classes = signal<{ id: Guid; nome: string }[]>([]);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly dossieAluno = signal<DossieAlunoDisponibilidade | null>(null);

  readonly busca = signal('');
  readonly classeFiltro = signal<Guid | null>(null);
  readonly detalhe = signal<AlunoDetalhe | null>(null);
  readonly comentando = signal(false);

  textoComentario = '';
  visibilidade: Visibilidade = 'Publico';

  readonly filtrados = computed(() => {
    const termo = this.busca().trim().toLowerCase();
    if (!termo) return this.alunos();
    return this.alunos().filter(
      (a) => a.nome.toLowerCase().includes(termo) || a.email.toLowerCase().includes(termo),
    );
  });

  constructor() {
    this.carregarTurmas();
    this.carregarAlunos();
  }

  carregarTurmas(): void {
    this.api.listarProjetos().subscribe({
      next: (projetos) => {
        const acumulado: { id: Guid; nome: string }[] = [];
        projetos.forEach((p) =>
          this.api.listarClasses(p.id).subscribe({
            next: (cs) => {
              acumulado.push(...cs.map((c) => ({ id: c.id, nome: c.nome })));
              this.classes.set([...acumulado].sort((a, b) => a.nome.localeCompare(b.nome)));
            },
            error: () => {},
          }),
        );
      },
      error: () => {},
    });
  }

  carregarAlunos(): void {
    this.carregando.set(true);
    this.api.listarAlunos(this.classeFiltro() ?? undefined).subscribe({
      next: (a) => { this.alunos.set(a); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  filtrarPorTurma(id: Guid | null): void {
    this.classeFiltro.set(id);
    this.carregarAlunos();
  }

  abrir(a: AlunoResumo): void {
    this.erro.set(null);
    this.aviso.set(null);
    this.textoComentario = '';
    this.visibilidade = 'Publico';
    this.dossieAluno.set(null);
    this.api.obterAluno(a.id).subscribe({
      next: (d) => this.detalhe.set(d),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
    // O dossie so e liberado se o aluno estiver em curso de canto (a autoridade
    // e o servidor; aqui e so para decidir o botao).
    this.api.obterDossieDoAluno(a.id).subscribe({
      next: (disp) => this.dossieAluno.set(disp),
      error: () => this.dossieAluno.set(null),
    });
  }

  /** Vai para a tela de dossies; se ja existe, abre direto, senao abre o modal de criacao. */
  abrirDossieDoAluno(alvo: Guid): void {
    this.detalhe.set(null);
    this.router.navigate(['/app/dossies'], { queryParams: { abrir: alvo } });
  }

  nomesCursosCanto(disp: DossieAlunoDisponibilidade): string {
    return disp.cursosCanto.map((c) => c.projetoNome).join(', ');
  }

  fechar(): void { this.detalhe.set(null); }

  comentar(d: AlunoDetalhe): void {
    const texto = this.textoComentario.trim();
    if (!texto) return;
    this.comentando.set(true);
    this.api.comentarSobreAluno(d.id, texto, this.visibilidade).subscribe({
      next: (c: ComentarioAluno) => {
        this.comentando.set(false);
        this.detalhe.update((atual) =>
          atual ? { ...atual, comentarios: [...atual.comentarios, c] } : atual,
        );
        this.textoComentario = '';
        this.visibilidade = 'Publico';
        this.aviso.set('Observacao registrada.');
      },
      error: (e) => { this.comentando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  inicial(nome: string): string { return (nome || '?').charAt(0).toUpperCase(); }
  dataCurta(iso: string): string {
    return new Date(iso).toLocaleDateString('pt-BR', { day: '2-digit', month: 'short' });
  }

  // ---------------- Foto do aluno ----------------

  /**
   * fileIds cuja imagem falhou ao carregar (Storage fora do ar, arquivo
   * removido). Guardamos para nao insistir no mesmo 404 e cair na inicial --
   * um circulo quebrado e pior que a letra do nome.
   */
  private readonly fotosComErro = signal<ReadonlySet<string>>(new Set());

  /** URL publica da foto, ou null (a tela entao mostra a inicial). */
  fotoDoAluno(a: AlunoResumo | AlunoDetalhe): string | null {
    if (!a.fotoFileId || this.fotosComErro().has(a.fotoFileId)) return null;
    return urlFoto(this.storage, a.fotoFileId);
  }

  fotoFalhou(fotoFileId?: string | null): void {
    if (!fotoFileId) return;
    this.fotosComErro.update((atual) => new Set(atual).add(fotoFileId));
  }

  // ---------------- Status das aulas (esta historia) ----------------

  status(a: Aula) { return statusDaAula(a); }
  rotulo(a: Aula): string { return rotuloStatus(this.status(a)); }

  iconeStatus(a: Aula): string {
    return this.status(a) === 'concluida' ? '●' : this.status(a) === 'atraso' ? '▲' : '○';
  }

  /** Estrelas da nota (1..5), quando o aluno avaliou. */
  estrelas(a: Aula): string {
    const nota = a.progresso?.nota ?? 0;
    return '★'.repeat(nota) + '☆'.repeat(Math.max(0, 5 - nota));
  }

  /**
   * Ordem de leitura do professor: EM ATRASO primeiro, depois as que ainda nao
   * vencem, e as concluidas por ultimo. Dentro de cada grupo, a mais recente
   * primeiro. Sem isso, concluidas e atrasadas se misturam por data e o sinal
   * some.
   */
  aulasOrdenadas(aulas: Aula[]): Aula[] {
    const peso = { atraso: 0, pendente: 1, concluida: 2 } as const;
    return [...aulas].sort((a, b) => {
      const d = peso[this.status(a)] - peso[this.status(b)];
      return d !== 0 ? d : new Date(b.dataAula).getTime() - new Date(a.dataAula).getTime();
    });
  }

  /** Contagem exibida ao lado do titulo da secao. */
  resumoAulas(aulas: Aula[]): { concluidas: number; atrasadas: number; pendentes: number } {
    return {
      concluidas: aulas.filter((a) => this.status(a) === 'concluida').length,
      atrasadas: aulas.filter((a) => this.status(a) === 'atraso').length,
      pendentes: aulas.filter((a) => this.status(a) === 'pendente').length,
    };
  }
}

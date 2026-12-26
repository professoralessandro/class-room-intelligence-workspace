import { Component, computed, inject, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { AuthService } from '../../core/auth.service';
import { AlunoElegivel, AlunoResumo, Classe, ClassePayload, Guid, Projeto } from '../../core/models';

/**
 * TURMAS (CRI-014).
 *
 * Painel dentro da rota /app/aulas para ADMIN e PROFESSOR administrar as
 * TURMAS dos cursos. Um mesmo CURSO pode ter N turmas (ex.: Teclado de 1
 * semestre: Turma da Manha e Turma da Noite; ou 1o/2o semestre), cada uma com
 * nome unico dentro do curso e, opcionalmente, turno/ano/semestre.
 *
 * Regra sensivel: o aluno NAO SE REPETE NO MESMO CURSO (RN100) -- ele pode
 * estar ativo em apenas UMA turma de cada curso (pode estar em cursos
 * diferentes). A tela mostra os alunos do curso com o aviso de qual turma o
 * bloqueia; o servidor tambem recusa (409).
 */
@Component({
  selector: 'app-turmas',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fechar.emit()">← Voltar para Aulas</button>
          <h1 style="margin:.4rem 0 0">Turmas</h1>
          <p class="muted">Cada curso pode ter varias turmas (turnos e semestres diferentes). Um aluno nao pode estar em duas turmas do mesmo curso.</p>
        </div>
        <button class="btn btn-primary" type="button" (click)="abrirNova()">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
          Nova turma
        </button>
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok" role="status">{{ aviso() }}</div> }

      @if (carregando()) {
        <div class="grid"><div class="skeleton" style="height:100px"></div><div class="skeleton" style="height:100px"></div></div>
      } @else if (turmas().length === 0) {
        <div class="vazio">
          <strong>Nenhuma turma</strong>
          Clique em <b>Nova turma</b> e escolha o curso.
        </div>
      } @else {
        @for (g of grupos(); track g.projetoId) {
          <section class="grupo-curso">
            <div class="between">
              <div>
                <h2 style="margin:0;font-size:1.05rem">{{ g.projetoNome }}</h2>
                <span class="muted small">{{ g.turmas.length }} turma(s)</span>
              </div>
              <button class="btn btn-ghost btn-sm" type="button" (click)="abrirNova(g.projetoId)">+ Turma neste curso</button>
            </div>
            <div class="grid">
              @for (t of g.turmas; track t.id) {
                <article class="card turma-card">
                  <div class="between">
                    <div>
                      <h3 style="margin:0">{{ t.nome }}</h3>
                      <span class="muted small">
                        @if (t.turno) { Turno: {{ t.turno }} · }
                        @if (t.ano) { {{ t.ano }} }@if (t.semestre) { · {{ t.semestre }}o semestre }
                      </span>
                    </div>
                    <div class="col-direita">
                      <span class="badge badge-brand">{{ t.quantidadeAlunos }} aluno(s)</span>
                      <span class="muted small">
                        @if (t.ilimitada || t.quantidadeMaximaAlunos == null) {
                          Vagas ilimitadas
                        } @else {
                          Limite: {{ t.quantidadeMaximaAlunos }} · {{ t.vagasDisponiveis }} vaga(s)
                        }
                      </span>
                    </div>
                  </div>
                  <div class="row wrap" style="margin-top:.6rem">
                    <button class="btn btn-ghost btn-sm" type="button" (click)="abrirAlunos(t)">Alunos</button>
                    <button class="btn btn-ghost btn-sm" type="button" (click)="abrirEdicao(t)">Editar</button>
                    <button class="btn btn-danger btn-sm" type="button" (click)="desativar(t)"
                            [disabled]="t.quantidadeAlunos > 0"
                            [attr.title]="t.quantidadeAlunos > 0 ? 'Remova os alunos antes de desativar' : null">
                      Desativar
                    </button>
                  </div>
                </article>
              }
            </div>
          </section>
        }
      }

      <!-- ALUNOS DA TURMA -->
      @if (turmaAlunos(); as t) {
        <div class="overlay" (click)="fecharAlunos()"></div>
        <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-alunos-turma">
          <div class="between">
            <div>
              <h2 id="titulo-alunos-turma" style="margin:0">Alunos · {{ t.nome }}</h2>
              <span class="muted small">{{ t.projetoNome }}</span>
            </div>
            <button class="btn btn-ghost btn-sm" type="button" (click)="fecharAlunos()" aria-label="Fechar">✕</button>
          </div>

          <h4 class="sec-titulo">Matriculados ({{ alunos().length }})</h4>
          @if (alunos().length === 0) {
            <p class="muted small">Nenhum aluno nesta turma.</p>
          } @else {
            <ul class="lista">
              @for (a of alunos(); track a.id) {
                <li>
                  <span class="grow">{{ a.nome }} <small class="muted">{{ a.email }}</small></span>
                  <button class="btn btn-ghost btn-sm" type="button" (click)="desmatricular(a)"
                          [disabled]="processando()">Remover</button>
                </li>
              }
            </ul>
          }

          <h4 class="sec-titulo">Matricular aluno do curso</h4>
          <p class="muted small">
            O aluno aparece vinculado ao curso. Se ja estiver em outra turma deste curso, precisa ser removido de la antes.
          </p>
          @if (turmaLotada()) {
            <div class="alert alert-erro" role="status">
              <span>Turma lotada ({{ alunos().length }} de {{ t.quantidadeMaximaAlunos }} alunos). Aumente o limite em <b>Editar</b> ou remova um aluno para abrir vaga.</span>
            </div>
          }
          @if (elegiveis().length === 0) {
            <p class="muted small">Nenhum aluno vinculado a este curso.</p>
          } @else {
            <div class="lista-elegiveis">
              @for (a of elegiveis(); track a.id) {
                <div class="elegivel" [class.bloqueado]="!!a.outraTurma || a.nestaTurma || turmaLotada()">
                  <span class="grow">
                    <strong class="small">{{ a.nome }}</strong>
                    <small class="muted" style="display:block">{{ a.email }}</small>
                    @if (a.nestaTurma) { <small class="badge badge-ok">nesta turma</small> }
                    @else if (a.outraTurma) { <small class="badge badge-danger">ja esta em: {{ a.outraTurma }}</small> }
                  </span>
                  <button class="btn btn-primary btn-sm" type="button" (click)="matricular(a)"
                          [disabled]="!!a.outraTurma || a.nestaTurma || turmaLotada() || processando()">
                    Matricular
                  </button>
                </div>
              }
            </div>
          }
        </aside>
      }

      <!-- NOVA / EDITAR TURMA -->
      @if (formAberto()) {
        <div class="overlay" (click)="fecharForm()"></div>
        <aside class="drawer drawer-estreito" role="dialog" aria-modal="true" aria-labelledby="titulo-form-turma">
          <div class="between">
            <h2 id="titulo-form-turma" style="margin:0">{{ editandoId() ? 'Editar turma' : 'Nova turma' }}</h2>
            <button class="btn btn-ghost btn-sm" type="button" (click)="fecharForm()" aria-label="Fechar">✕</button>
          </div>

          @if (erroForm()) { <div class="alert alert-erro" role="alert">{{ erroForm() }}</div> }

          <label class="campo">
            <span>Curso *</span>
            <select class="select" [ngModel]="projetoId()" (ngModelChange)="projetoId.set($event)"
                    [disabled]="!!editandoId()">
              <option [ngValue]="null">Selecione o curso...</option>
              @for (p of projetos(); track p.id) { <option [ngValue]="p.id">{{ p.nome }}</option> }
            </select>
            @if (editandoId()) { <small class="muted">O curso da turma nao muda na edicao.</small> }
          </label>

          <label class="campo">
            <span>Nome da turma *</span>
            <input class="input" [ngModel]="nome()" (ngModelChange)="nome.set($event)"
                   placeholder="Ex.: Turma da Manha" maxlength="150" />
          </label>
          <div class="row wrap">
            <label class="campo grow">
              <span>Turno (opcional)</span>
              <input class="input" list="turnos-sugeridos" [ngModel]="turno()" (ngModelChange)="turno.set($event)"
                     placeholder="Manha / Tarde / Noite" maxlength="30" />
              <datalist id="turnos-sugeridos">
                <option value="Manha"></option><option value="Tarde"></option><option value="Noite"></option>
              </datalist>
            </label>
            <label class="campo" style="max-width:130px">
              <span>Ano</span>
              <input class="input" [ngModel]="ano()" (ngModelChange)="ano.set($event)" placeholder="2026" maxlength="20" />
            </label>
            <label class="campo" style="max-width:130px">
              <span>Semestre</span>
              <input class="input" [ngModel]="semestre()" (ngModelChange)="semestre.set($event)" placeholder="1" maxlength="20" />
            </label>
          </div>

          <!-- CRI-015: quantidade maxima de alunos (vacia = ILIMITADA) -->
          <div class="campo-limite">
            <label class="opcao-check">
              <input type="checkbox" [ngModel]="ilimitada()" (ngModelChange)="marcarIlimitada($event)" />
              Turma ilimitada (sem numero maximo de alunos)
            </label>
            @if (!ilimitada()) {
              <label class="campo" style="max-width:220px;margin-top:.35rem">
                <span>Quantidade maxima de alunos *</span>
                <input class="input" type="number" min="1" step="1"
                       [ngModel]="limiteAlunos()" (ngModelChange)="limiteAlunos.set($event)"
                       placeholder="Ex.: 20" aria-label="Quantidade maxima de alunos" />
                @if (editandoId()) {
                  <small class="muted">Nao pode ser menor que os alunos ja matriculados.</small>
                }
              </label>
            }
          </div>

          <div class="row" style="justify-content:flex-end;margin-top:1rem">
            <button class="btn btn-ghost btn-sm" type="button" (click)="fecharForm()">Cancelar</button>
            <button class="btn btn-primary btn-sm" type="button" (click)="salvar()" [disabled]="salvando()">
              {{ salvando() ? 'Salvando...' : (editandoId() ? 'Salvar turma' : 'Criar turma') }}
            </button>
          </div>
        </aside>
      }
    </div>
  `,
  styles: [`
    .grupo-curso { display: flex; flex-direction: column; gap: .5rem; margin-bottom: 1.25rem; }
    .turma-card { display: flex; flex-direction: column; gap: .35rem; }
    .col-direita { display: flex; flex-direction: column; align-items: flex-end; gap: .2rem; text-align: right; }
    .campo-limite { margin: .2rem 0 .5rem; }
    .opcao-check { display: inline-flex; align-items: center; gap: .45rem; font-size: .84rem; cursor: pointer; }
    .sec-titulo { font-size: .78rem; text-transform: uppercase; letter-spacing: .05em; color: var(--ink-3); margin: 1rem 0 .4rem; }
    .campo { display: flex; flex-direction: column; gap: .25rem; margin-bottom: .55rem; }
    .campo > span { font-size: .74rem; font-weight: 600; color: var(--ink-2); }
    .campo.grow { flex: 1 1 160px; }

    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .drawer {
      position: fixed; top: 0; right: 0; height: 100vh; width: min(560px, 100%);
      background: var(--surface); z-index: 50; padding: 1.5rem; overflow-y: auto;
      box-shadow: var(--shadow-lg); display: flex; flex-direction: column; gap: .35rem;
      animation: entrar .18s ease;
    }
    .drawer-estreito { width: min(460px, 100%); }
    @keyframes entrar { from { transform: translateX(24px); opacity: 0 } to { transform: none; opacity: 1 } }

    .lista { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .35rem; }
    .lista li { display: flex; align-items: center; gap: .5rem; padding: .5rem .6rem; background: var(--canvas); border-radius: var(--r-sm); font-size: .87rem; }
    .lista-elegiveis { display: flex; flex-direction: column; gap: .35rem; }
    .elegivel {
      display: flex; align-items: center; gap: .5rem; padding: .5rem .6rem;
      border: 1px solid var(--line); border-radius: var(--r-sm);
    }
    .elegivel.bloqueado { background: var(--canvas); opacity: .85; }
    .elegivel .grow { display: flex; flex-direction: column; gap: .1rem; }
  `],
})
export class TurmasComponent {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly fechar = output<void>();
  /** A lista de turmas mudou (a tela de Aulas recarrega os filtros). */
  readonly atualizado = output<void>();

  readonly turmas = signal<Classe[]>([]);
  readonly projetos = signal<Projeto[]>([]);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);
  readonly processando = signal(false);

  /** Turmas agrupadas por curso, na ordem do nome do curso. */
  readonly grupos = computed(() => {
    const mapa = new Map<Guid, { projetoId: Guid; projetoNome: string; turmas: Classe[] }>();
    for (const t of this.turmas()) {
      const pid = t.projetoId;
      if (!mapa.has(pid)) mapa.set(pid, { projetoId: pid, projetoNome: t.projetoNome ?? 'Curso', turmas: [] });
      mapa.get(pid)!.turmas.push(t);
    }
    return [...mapa.values()].sort((a, b) => a.projetoNome.localeCompare(b.projetoNome));
  });

  // drawer de alunos
  readonly turmaAlunos = signal<Classe | null>(null);
  readonly alunos = signal<AlunoResumo[]>([]);
  readonly elegiveis = signal<AlunoElegivel[]>([]);

  // formulario
  readonly formAberto = signal(false);
  readonly editandoId = signal<Guid | null>(null);
  readonly salvando = signal(false);
  readonly erroForm = signal<string | null>(null);
  readonly projetoId = signal<Guid | null>(null);
  readonly nome = signal('');
  readonly turno = signal('');
  readonly ano = signal('');
  readonly semestre = signal('');
  // CRI-015: ilimitada (checkbox) OU quantidade maxima de alunos (numero >= 1).
  readonly ilimitada = signal(true);
  readonly limiteAlunos = signal<number | null>(null);

  /** Turma do drawer de alunos ja atingiu o limite (RN109). */
  readonly turmaLotada = computed(() => {
    const t = this.turmaAlunos();
    if (!t || t.ilimitada || t.quantidadeMaximaAlunos == null) return false;
    return t.quantidadeMaximaAlunos > 0 && this.alunos().length >= t.quantidadeMaximaAlunos;
  });

  constructor() {
    this.carregar();
    this.api.listarProjetos().subscribe({
      next: (p) => this.projetos.set(p),
      error: () => { /* a lista de cursos alimenta o select do form; sem ela o form avisa ao salvar */ },
    });
  }

  carregar(): void {
    this.carregando.set(true);
    this.api.listarTodasClasses().subscribe({
      next: (t) => { this.turmas.set(t); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  // ---------------- formulario nova/editar ----------------

  abrirNova(projetoId?: Guid): void {
    this.editandoId.set(null);
    this.erroForm.set(null);
    this.projetoId.set(projetoId ?? null);
    this.nome.set('');
    this.turno.set('');
    this.ano.set(String(new Date().getFullYear()));
    this.semestre.set('');
    // Padrao de turma nova: ILIMITADA (o gestor pode marcar um limite).
    this.ilimitada.set(true);
    this.limiteAlunos.set(null);
    this.formAberto.set(true);
  }

  abrirEdicao(t: Classe): void {
    this.editandoId.set(t.id);
    this.erroForm.set(null);
    this.projetoId.set(t.projetoId);
    this.nome.set(t.nome);
    this.turno.set(t.turno ?? '');
    this.ano.set(t.ano ?? '');
    this.semestre.set(t.semestre ?? '');
    const ilimitada = t.ilimitada || t.quantidadeMaximaAlunos == null;
    this.ilimitada.set(ilimitada);
    this.limiteAlunos.set(ilimitada ? null : (t.quantidadeMaximaAlunos ?? null));
    this.formAberto.set(true);
  }

  marcarIlimitada(marcada: boolean): void {
    this.ilimitada.set(marcada);
    if (marcada) this.limiteAlunos.set(null);
  }

  fecharForm(): void {
    this.formAberto.set(false);
  }

  salvar(): void {
    const projetoId = this.projetoId();
    const nome = this.nome().trim();
    if (!projetoId) { this.erroForm.set('Escolha o curso da turma.'); return; }
    if (!nome) { this.erroForm.set('Informe o nome da turma.'); return; }

    // CRI-015: limite nulo = ilimitada; preenchido precisa ser >= 1.
    let limite: number | null = null;
    if (!this.ilimitada()) {
      const v = this.limiteAlunos();
      if (v == null || !Number.isFinite(Number(v)) || Number(v) < 1) {
        this.erroForm.set('Informe a quantidade maxima de alunos (>= 1) ou marque "Turma ilimitada".');
        return;
      }
      limite = Math.trunc(Number(v));
    }

    const payload: ClassePayload = {
      projetoId,
      nome,
      turno: this.turno().trim() || null,
      ano: this.ano().trim() || null,
      semestre: this.semestre().trim() || null,
      quantidadeMaximaAlunos: limite,
    };

    this.salvando.set(true);
    this.erroForm.set(null);
    const id = this.editandoId();
    const req$ = id ? this.api.atualizarClasse(id, payload) : this.api.criarClasseCompleta(payload);
    req$.subscribe({
      next: () => {
        this.salvando.set(false);
        this.formAberto.set(false);
        this.aviso.set(id ? 'Turma atualizada.' : 'Turma criada.');
        this.carregar();
        this.atualizado.emit();
      },
      error: (e) => { this.salvando.set(false); this.erroForm.set(mensagemErro(e)); },
    });
  }

  desativar(t: Classe): void {
    if (t.quantidadeAlunos > 0) return;
    this.processando.set(true);
    this.api.desativarClasse(t.id).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Turma desativada.');
        this.carregar();
        this.atualizado.emit();
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  // ---------------- alunos da turma ----------------

  abrirAlunos(t: Classe): void {
    this.turmaAlunos.set(t);
    this.carregarAlunos(t.id);
  }

  fecharAlunos(): void {
    this.turmaAlunos.set(null);
  }

  private carregarAlunos(classeId: Guid): void {
    this.api.listarAlunosDaClasse(classeId).subscribe({
      next: (a) => {
        this.alunos.set(a);
        // Mantem a turma do drawer sincronizada (quantidade/limite atuais).
        const atual = this.turmaAlunos();
        if (atual && atual.id === classeId) {
          this.turmaAlunos.set({ ...atual, quantidadeAlunos: a.length });
        }
      },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
    this.api.listarAlunosElegiveis(classeId).subscribe({
      next: (e) => this.elegiveis.set(e),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  matricular(a: AlunoElegivel): void {
    const t = this.turmaAlunos();
    if (!t || a.outraTurma || a.nestaTurma || this.turmaLotada()) return;
    this.processando.set(true);
    this.api.matricular(t.id, a.id).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Aluno matriculado.');
        this.carregarAlunos(t.id);
        this.carregar();
        this.atualizado.emit();
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  desmatricular(a: AlunoResumo): void {
    const t = this.turmaAlunos();
    if (!t) return;
    this.processando.set(true);
    this.api.desmatricular(t.id, a.id).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Matricula removida.');
        this.carregarAlunos(t.id);
        this.carregar();
        this.atualizado.emit();
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }
}

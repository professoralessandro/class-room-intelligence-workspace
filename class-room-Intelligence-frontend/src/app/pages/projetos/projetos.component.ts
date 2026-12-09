import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { AlunoResumo, Classe, Guid, Projeto, UsuarioCriado } from '../../core/models';

/**
 * Projetos.
 *
 * Estrutura do dominio: Projeto -> Classe (turma) -> Matriculas.
 * A tela mostra a lista, abre o painel de turmas e, dentro da turma, permite
 * criar, matricular e desmatricular -- as tres acoes que o backend oferece.
 */
@Component({
  selector: 'app-projetos',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <h1>Projetos</h1>
          <p class="muted">Cada projeto agrupa as turmas que voce leciona.</p>
        </div>
        @if (auth.podeGerenciar()) {
          <button class="btn btn-accent" type="button" (click)="abrir()">+ Novo projeto</button>
        }
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok" role="status">{{ aviso() }}</div> }

      @if (carregando()) {
        <div class="grid">
          <div class="skeleton" style="height:132px"></div>
          <div class="skeleton" style="height:132px"></div>
        </div>
      } @else if (projetos().length === 0) {
        <div class="vazio">
          <strong>Nenhum projeto ainda</strong>
          Crie o primeiro: nele ficam as turmas e as aulas.
        </div>
      } @else {
        <div class="grid">
          @for (p of projetos(); track p.id) {
            <article class="card card-hover projeto" [class.selecionado]="projetoSelecionado()?.id === p.id"
                     (click)="selecionar(p)">
              <div class="between">
                <span class="badge badge-brand">Projeto</span>
                <span class="contagem">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/></svg>
                  {{ p.quantidadeClasses }} turma(s)
                </span>
              </div>
              <h3>{{ p.nome }}</h3>
              <p class="small">{{ p.descricao || 'Sem descricao.' }}</p>
              <div class="rodape">
                <span class="muted small">Ver turmas →</span>
              </div>
            </article>
          }
        </div>
      }

      @if (projetoSelecionado(); as p) {
        <section class="card painel">
          <div class="between">
            <div>
              <h2>Turmas de {{ p.nome }}</h2>
              <p class="muted small">Clique numa turma para gerenciar os alunos.</p>
            </div>
            <div class="row">
              @if (auth.podeGerenciar()) {
                <button class="btn btn-primary btn-sm" type="button" (click)="abrirTurma(p)">
                  + Nova turma
                </button>
              }
              <button class="btn btn-ghost btn-sm" type="button" (click)="fecharSelecao()">Fechar</button>
            </div>
          </div>

          @if (carregandoTurmas()) {
            <div class="skeleton" style="height:80px;margin-top:1rem"></div>
          } @else if (turmas().length === 0) {
            <div class="vazio" style="margin-top:1rem"><strong>Sem turmas</strong>Ainda nao ha turma neste projeto.</div>
          } @else {
            <div class="grid" style="margin-top:1rem">
              @for (c of turmas(); track c.id) {
                <div class="card card-hover turma" [class.ativa]="turmaSelecionada()?.id === c.id" (click)="abrirTurmaDetalhe(c)">
                  <div class="between">
                    <h3>{{ c.nome }}</h3>
                    <span class="badge badge-neutral">{{ c.quantidadeAlunos }} aluno(s)</span>
                  </div>
                  <p class="small muted">
                    @if (c.ano || c.semestre) { {{ c.ano }} · {{ c.semestre }} semestre } @else { Sem periodo definido }
                  </p>
                  <span class="small link">Gerenciar alunos →</span>
                </div>
              }
            </div>
          }

          @if (turmaSelecionada(); as c) {
            <div class="matriculas">
              <div class="between">
                <h3>Alunos de {{ c.nome }}</h3>
                <span class="muted small">{{ alunos().length }} matriculado(s)</span>
              </div>

              @if (alunos().length === 0) {
                <p class="muted small">Nenhum aluno matriculado.</p>
              } @else {
                <ul class="lista-alunos">
                  @for (a of alunos(); track a.id) {
                    <li>
                      <span class="avatar sm">{{ a.nome.charAt(0) }}</span>
                      <div class="grow">
                        <strong class="small">{{ a.nome }}</strong>
                        <div class="muted small">{{ a.email }}</div>
                      </div>
                      <span class="badge badge-ok">{{ a.situacao }}</span>
                      @if (auth.podeGerenciar()) {
                        <button class="btn btn-danger btn-sm" type="button" (click)="desmatricular(c.id, a.id)"
                                [disabled]="processando()">Remover</button>
                      }
                    </li>
                  }
                </ul>
              }

              @if (auth.podeGerenciar()) {
                <form class="matricular" (submit)="matricular(c.id, $event)">
                  <select class="select grow" [value]="alunoParaMatricular()"
                          (change)="alunoParaMatricular.set(valorGuid($event))" aria-label="Aluno">
                    <option value="">Selecione um aluno...</option>
                    @for (u of alunosDisponiveis(); track u.id) {
                      <option [value]="u.id">{{ u.nome }} ({{ u.email }})</option>
                    }
                  </select>
                  <button class="btn btn-primary" type="submit" [disabled]="!alunoParaMatricular() || processando()">
                    Matricular
                  </button>
                </form>
                @if (alunosDisponiveis().length === 0) {
                  <p class="hint">
                    @if (auth.ehAdmin()) {
                      Nenhum aluno livre. Cadastre alunos em <strong>Usuarios</strong>.
                    } @else {
                      A lista de alunos para matricula e mantida pelo administrador.
                    }
                  </p>
                }
              }
            </div>
          }
        </section>
      }
    </div>

    @if (drawer()) {
      <div class="overlay" (click)="fechar()"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-drawer">
        <div class="between">
          <h2 id="titulo-drawer">Novo projeto</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fechar()" aria-label="Fechar">✕</button>
        </div>

        <form [formGroup]="form" (ngSubmit)="salvar()" novalidate style="margin-top:1.25rem">
          @if (erroForm()) { <div class="alert alert-erro" role="alert">{{ erroForm() }}</div> }

          <div class="field">
            <label for="nome">Nome do projeto</label>
            <input id="nome" class="input" formControlName="nome" placeholder="Ex.: Reforco de Matematica" />
            @if (form.controls.nome.touched && form.controls.nome.invalid) {
              <span class="erro-campo">Informe um nome (2 a 150 caracteres).</span>
            }
          </div>

          <div class="field">
            <label for="desc">Descricao</label>
            <textarea id="desc" class="textarea" formControlName="descricao"
                      placeholder="O que este projeto cobre"></textarea>
          </div>

          <button class="btn btn-primary btn-block" type="submit" [disabled]="salvando()">
            {{ salvando() ? 'Salvando...' : 'Criar projeto' }}
          </button>
        </form>
      </aside>
    }

    @if (drawerTurma()) {
      <div class="overlay" (click)="fecharTurma()"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-turma">
        <div class="between">
          <h2 id="titulo-turma">Nova turma</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fecharTurma()" aria-label="Fechar">✕</button>
        </div>

        <form [formGroup]="formTurma" (ngSubmit)="salvarTurma()" novalidate style="margin-top:1.25rem">
          @if (erroFormTurma()) { <div class="alert alert-erro" role="alert">{{ erroFormTurma() }}</div> }

          <div class="field">
            <label for="nome-turma">Nome da turma</label>
            <input id="nome-turma" class="input" formControlName="nome" placeholder="Ex.: Turma A - Manha" />
          </div>
          <div class="row">
            <div class="field grow">
              <label for="ano">Ano</label>
              <input id="ano" class="input" formControlName="ano" placeholder="2026" />
            </div>
            <div class="field grow">
              <label for="semestre">Semestre</label>
              <input id="semestre" class="input" formControlName="semestre" placeholder="1" />
            </div>
          </div>

          <button class="btn btn-primary btn-block" type="submit" [disabled]="salvandoTurma()">
            {{ salvandoTurma() ? 'Salvando...' : 'Criar turma' }}
          </button>
        </form>
      </aside>
    }
  `,
  styles: [`
    .projeto { display: flex; flex-direction: column; gap: .5rem; cursor: pointer; }
    .projeto.selecionado, .turma.ativa { border-color: var(--brand); box-shadow: 0 0 0 3px var(--brand-soft); }
    .projeto .rodape { display: flex; align-items: center; justify-content: space-between; margin-top: auto; padding-top: .75rem; }
    .contagem { display: inline-flex; align-items: center; gap: .3rem; font-size: .78rem; color: var(--ink-3); font-weight: 600; }

    .turma { cursor: pointer; display: flex; flex-direction: column; gap: .4rem; }
    .turma h3 { font-size: .98rem; }
    .link { color: var(--brand); font-weight: 600; }

    .matriculas { margin-top: 1.25rem; padding-top: 1.25rem; border-top: 1px dashed var(--line); display: flex; flex-direction: column; gap: .75rem; }
    .lista-alunos { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .4rem; }
    .lista-alunos li { display: flex; align-items: center; gap: .7rem; padding: .55rem .75rem; border: 1px solid var(--line); border-radius: var(--r-md); background: #fcfdff; }
    .avatar { width: 30px; height: 30px; border-radius: var(--r-full); display: grid; place-items: center; background: var(--accent-soft); color: #c2410c; font-weight: 700; font-size: .78rem; flex: 0 0 auto; }
    .matricular { display: flex; gap: .6rem; }

    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .drawer {
      position: fixed; top: 0; right: 0; height: 100vh; width: min(440px, 100%);
      background: var(--surface); z-index: 50; padding: 1.5rem;
      box-shadow: var(--shadow-lg); overflow-y: auto;
      animation: entrar .18s ease;
    }
    @keyframes entrar { from { transform: translateX(24px); opacity: 0 } to { transform: none; opacity: 1 } }

    @media (max-width: 640px) { .matricular { flex-direction: column; } }
  `],
})
export class ProjetosComponent {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  readonly auth = inject(AuthService);

  readonly projetos = signal<Projeto[]>([]);
  readonly turmas = signal<Classe[]>([]);
  readonly alunos = signal<AlunoResumo[]>([]);
  readonly alunosDisponiveis = signal<UsuarioCriado[]>([]);
  readonly carregando = signal(true);
  readonly carregandoTurmas = signal(false);
  readonly processando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly drawer = signal(false);
  readonly salvando = signal(false);
  readonly erroForm = signal<string | null>(null);
  readonly projetoSelecionado = signal<Projeto | null>(null);
  readonly turmaSelecionada = signal<Classe | null>(null);
  readonly selecionado = this.projetoSelecionado;

  readonly drawerTurma = signal(false);
  readonly salvandoTurma = signal(false);
  readonly erroFormTurma = signal<string | null>(null);
  // Aluno e PESSOA (id GUID); o <select> guarda o GUID como string.
  readonly alunoParaMatricular = signal<Guid | null>(null);

  readonly form = this.fb.nonNullable.group({
    nome: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(150)]],
    descricao: ['', [Validators.maxLength(1000)]],
  });

  readonly formTurma = this.fb.nonNullable.group({
    nome: ['', [Validators.required, Validators.maxLength(150)]],
    ano: ['', [Validators.maxLength(20)]],
    semestre: ['', [Validators.maxLength(20)]],
  });

  constructor() { this.carregar(); }

  carregar(): void {
    this.carregando.set(true);
    this.api.listarProjetos().subscribe({
      next: (p) => { this.projetos.set(p); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  abrir(): void { this.form.reset({ nome: '', descricao: '' }); this.erroForm.set(null); this.drawer.set(true); }
  fechar(): void { this.drawer.set(false); }

  salvar(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.salvando.set(true);
    const { nome, descricao } = this.form.getRawValue();
    this.api.criarProjeto(nome.trim(), descricao?.trim() || undefined).subscribe({
      next: () => {
        this.salvando.set(false);
        this.fechar();
        this.aviso.set('Projeto criado.');
        this.carregar();
      },
      error: (e) => { this.salvando.set(false); this.erroForm.set(mensagemErro(e)); },
    });
  }

  selecionar(p: Projeto): void {
    if (this.projetoSelecionado()?.id === p.id) { this.fecharSelecao(); return; }
    this.projetoSelecionado.set(p);
    this.turmaSelecionada.set(null);
    this.carregarTurmas(p.id);
  }

  fecharSelecao(): void {
    this.projetoSelecionado.set(null);
    this.turmaSelecionada.set(null);
    this.turmas.set([]);
  }

  carregarTurmas(projetoId: number): void {
    this.carregandoTurmas.set(true);
    this.api.listarClasses(projetoId).subscribe({
      next: (c) => { this.turmas.set(c); this.carregandoTurmas.set(false); },
      error: (e) => { this.carregandoTurmas.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  abrirTurma(p: Projeto): void {
    this.formTurma.reset({ nome: '', ano: String(new Date().getFullYear()), semestre: '1' });
    this.erroFormTurma.set(null);
    this.drawerTurma.set(true);
  }
  fecharTurma(): void { this.drawerTurma.set(false); }

  salvarTurma(): void {
    const projeto = this.projetoSelecionado();
    if (!projeto || this.formTurma.invalid) { this.formTurma.markAllAsTouched(); return; }
    this.salvandoTurma.set(true);
    const v = this.formTurma.getRawValue();
    this.api.criarClasse(projeto.id, v.nome.trim(), v.ano?.trim() || undefined, v.semestre?.trim() || undefined).subscribe({
      next: () => {
        this.salvandoTurma.set(false);
        this.fecharTurma();
        this.aviso.set('Turma criada.');
        this.carregarTurmas(projeto.id);
        this.carregar();
      },
      error: (e) => { this.salvandoTurma.set(false); this.erroFormTurma.set(mensagemErro(e)); },
    });
  }

  abrirTurmaDetalhe(c: Classe): void {
    if (this.turmaSelecionada()?.id === c.id) { this.turmaSelecionada.set(null); return; }
    this.turmaSelecionada.set(c);
    this.alunoParaMatricular.set(null);
    this.carregarAlunos(c.id);
  }

  carregarAlunos(classeId: number): void {
    this.api.listarAlunosDaClasse(classeId).subscribe({
      next: (a) => this.alunos.set(a),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
    if (this.auth.ehAdmin()) {
      this.api.listarUsuarios('ALUNO').subscribe({
        next: (us) => {
          const matriculados = new Set(this.alunos().map((a) => a.id));
          this.alunosDisponiveis.set(us.filter((u) => !matriculados.has(u.id)));
        },
        error: () => { },
      });
    }
  }

  matricular(classeId: number, ev: Event): void {
    ev.preventDefault();
    const alunoId = this.alunoParaMatricular();
    if (!alunoId) return;
    this.processando.set(true);
    this.api.matricular(classeId, alunoId).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Aluno matriculado.');
        this.carregarAlunos(classeId);
        this.carregarTurmas(this.projetoSelecionado()!.id);
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  desmatricular(classeId: number, alunoId: Guid): void {
    this.processando.set(true);
    this.api.desmatricular(classeId, alunoId).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Matricula cancelada.');
        this.carregarAlunos(classeId);
        this.carregarTurmas(this.projetoSelecionado()!.id);
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  valorGuid(ev: Event): Guid | null {
    const v = (ev.target as HTMLSelectElement).value;
    return v ? v : null;
  }
}

import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { Perfil, UsuarioCriado } from '../../core/models';

/**
 * Usuarios (ADMIN).
 *
 * Nao existe auto-cadastro de proposito: quem define quem e aluno de quem e a
 * escola. Esta tela e o unico caminho para criar PROFESSOR/ALUNO -- e so o
 * ADMIN accessa (403 no servidor para os demais).
 */
@Component({
  selector: 'app-usuarios',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <h1>Usuarios</h1>
          <p class="muted">Cadastre professores e alunos da plataforma.</p>
        </div>
        <button class="btn btn-accent" type="button" (click)="abrir()">+ Novo usuario</button>
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok" role="status">{{ aviso() }}</div> }

      <div class="card filtros">
        <div class="field" style="margin:0">
          <label for="busca">Buscar</label>
          <input id="busca" class="input" [value]="busca()" (input)="busca.set(valor($event))"
                 placeholder="Nome ou e-mail" />
        </div>
        <div class="field" style="margin:0">
          <label for="perfil-filtro">Perfil</label>
          <select id="perfil-filtro" class="select" [value]="perfilFiltro()" (change)="trocarPerfil(valor($event))">
            <option value="">Todos</option>
            <option value="PROFESSOR">Professores</option>
            <option value="ALUNO">Alunos</option>
            <option value="ADMIN">Administradores</option>
          </select>
        </div>
      </div>

      @if (carregando()) {
        <div class="skeleton" style="height:260px"></div>
      } @else if (filtrados().length === 0) {
        <div class="vazio"><strong>Nenhum usuario</strong>Ajuste o filtro ou cadastre o primeiro.</div>
      } @else {
        <div class="card tabela-card">
          <table class="tabela">
            <thead>
              <tr>
                <th>Nome</th>
                <th>E-mail</th>
                <th>Perfil</th>
                <th>Telefone</th>
              </tr>
            </thead>
            <tbody>
              @for (u of filtrados(); track u.id) {
                <tr>
                  <td>
                    <div class="row">
                      <span class="avatar" [class.professor]="u.perfil === 'PROFESSOR'">{{ inicial(u.nome) }}</span>
                      <strong>{{ u.nome }}</strong>
                    </div>
                  </td>
                  <td class="muted">{{ u.email }}</td>
                  <td>
                    <span class="badge" [class.badge-brand]="u.perfil === 'PROFESSOR'"
                          [class.badge-accent]="u.perfil === 'ALUNO'"
                          [class.badge-neutral]="u.perfil === 'ADMIN'">{{ u.perfil }}</span>
                  </td>
                  <td class="muted">{{ u.telefone || '—' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    </div>

    @if (drawer()) {
      <div class="overlay" (click)="fechar()"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-usuario">
        <div class="between">
          <h2 id="titulo-usuario">Novo usuario</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fechar()" aria-label="Fechar">✕</button>
        </div>

        <form [formGroup]="form" (ngSubmit)="salvar()" novalidate style="margin-top:1.25rem">
          @if (erroForm()) { <div class="alert alert-erro" role="alert">{{ erroForm() }}</div> }

          <div class="field">
            <label for="nome">Nome</label>
            <input id="nome" class="input" formControlName="nome" placeholder="Nome completo" />
            @if (form.controls.nome.touched && form.controls.nome.invalid) {
              <span class="erro-campo">Informe o nome.</span>
            }
          </div>

          <div class="field">
            <label for="email">E-mail</label>
            <input id="email" class="input" type="email" formControlName="email" placeholder="pessoa@escola.com" />
            @if (form.controls.email.touched && form.controls.email.invalid) {
              <span class="erro-campo">Informe um e-mail valido.</span>
            }
          </div>

          <div class="field">
            <label for="senha">Senha inicial</label>
            <input id="senha" class="input" type="password" formControlName="senha" placeholder="Minimo 8 caracteres" />
            @if (form.controls.senha.touched && form.controls.senha.invalid) {
              <span class="erro-campo">Minimo 8 caracteres.</span>
            }
          </div>

          <div class="field">
            <label for="perfil">Perfil</label>
            <select id="perfil" class="select" formControlName="perfil">
              <option value="PROFESSOR">Professor</option>
              <option value="ALUNO">Aluno</option>
            </select>
          </div>

          <div class="field">
            <label for="telefone">Telefone (opcional)</label>
            <input id="telefone" class="input" formControlName="telefone" placeholder="+55 11 99999-0000" />
          </div>

          <button class="btn btn-primary btn-block" type="submit" [disabled]="salvando()">
            {{ salvando() ? 'Salvando...' : 'Criar usuario' }}
          </button>
        </form>
      </aside>
    }
  `,
  styles: [`
    .filtros { display: grid; grid-template-columns: 2fr 1fr; gap: 1rem; }
    .tabela-card { padding: 0; overflow-x: auto; }
    .tabela { width: 100%; border-collapse: collapse; font-size: .9rem; }
    .tabela th {
      text-align: left; font-size: .74rem; text-transform: uppercase; letter-spacing: .05em;
      color: var(--ink-3); padding: .8rem 1rem; border-bottom: 1px solid var(--line); background: var(--canvas);
    }
    .tabela td { padding: .7rem 1rem; border-bottom: 1px solid var(--line); }
    .tabela tr:last-child td { border-bottom: 0; }
    .avatar {
      width: 30px; height: 30px; border-radius: var(--r-full); display: grid; place-items: center;
      background: var(--accent-soft); color: #c2410c; font-weight: 700; font-size: .76rem; flex: 0 0 auto;
    }
    .avatar.professor { background: var(--brand-soft); color: var(--brand); }

    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .drawer {
      position: fixed; top: 0; right: 0; height: 100vh; width: min(440px, 100%);
      background: var(--surface); z-index: 50; padding: 1.5rem; overflow-y: auto;
      box-shadow: var(--shadow-lg); animation: entrar .18s ease;
    }
    @keyframes entrar { from { transform: translateX(24px); opacity: 0 } to { transform: none; opacity: 1 } }

    @media (max-width: 640px) { .filtros { grid-template-columns: 1fr; } }
  `],
})
export class UsuariosComponent {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);

  readonly usuarios = signal<UsuarioCriado[]>([]);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly busca = signal('');
  readonly perfilFiltro = signal<Perfil | ''>('');

  readonly drawer = signal(false);
  readonly salvando = signal(false);
  readonly erroForm = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    nome: ['', [Validators.required, Validators.maxLength(150)]],
    email: ['', [Validators.required, Validators.email]],
    senha: ['', [Validators.required, Validators.minLength(8)]],
    perfil: ['ALUNO' as 'PROFESSOR' | 'ALUNO', [Validators.required]],
    telefone: ['', [Validators.maxLength(30)]],
  });

  readonly filtrados = computed(() => {
    const termo = this.busca().trim().toLowerCase();
    return this.usuarios().filter(
      (u) =>
        (!termo || u.nome.toLowerCase().includes(termo) || u.email.toLowerCase().includes(termo)) &&
        (!this.perfilFiltro() || u.perfil === this.perfilFiltro()),
    );
  });

  constructor() { this.carregar(); }

  carregar(): void {
    this.carregando.set(true);
    this.api.listarUsuarios(this.perfilFiltro() || undefined).subscribe({
      next: (u) => { this.usuarios.set(u); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  trocarPerfil(v: string): void {
    this.perfilFiltro.set(v as Perfil | '');
    this.carregar();
  }

  abrir(): void {
    this.form.reset({ nome: '', email: '', senha: '', perfil: 'ALUNO', telefone: '' });
    this.erroForm.set(null);
    this.drawer.set(true);
  }
  fechar(): void { this.drawer.set(false); }

  salvar(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.salvando.set(true);
    this.erroForm.set(null);
    const v = this.form.getRawValue();
    this.api
      .criarUsuario({
        nome: v.nome.trim(),
        email: v.email.trim(),
        senha: v.senha,
        perfil: v.perfil,
        telefone: v.telefone.trim() || undefined,
      })
      .subscribe({
        next: () => {
          this.salvando.set(false);
          this.fechar();
          this.aviso.set(`Usuario ${v.nome} criado.`);
          this.carregar();
        },
        error: (e) => { this.salvando.set(false); this.erroForm.set(mensagemErro(e)); },
      });
  }

  valor(ev: Event): string { return (ev.target as HTMLInputElement | HTMLSelectElement).value; }
  inicial(nome: string): string { return (nome || '?').charAt(0).toUpperCase(); }
}

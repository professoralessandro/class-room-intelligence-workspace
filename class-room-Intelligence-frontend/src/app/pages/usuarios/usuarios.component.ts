import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { Guid, Perfil, Projeto, UsuarioCriado, UsuarioPayload } from '../../core/models';
import { StorageFilesService } from '../../core/storage-files.service';

/** Aluno sem projeto nao tem escopo na plataforma (regra da historia). */
function exigirProjetoParaAluno(grupo: import('@angular/forms').AbstractControl) {
  const perfil = grupo.get('perfil')?.value;
  const projetos = grupo.get('projetoIds')?.value as Guid[] | null;
  if (perfil === 'ALUNO' && (!projetos || projetos.length === 0)) {
    return { projetoObrigatorio: true };
  }
  return null;
}

/**
 * Usuarios (ADMIN).
 *
 * Nao existe auto-cadastro de proposito: quem define quem e aluno de quem e a
 * escola. Esta tela e o unico caminho para criar PROFESSOR/ALUNO -- e so o
 * ADMIN accessa (403 no servidor para os demais).
 *
 * Melhorias desta tela:
 *  - foto de perfil do aluno (upload para a Storage API; guardamos so o fileId);
 *  - ALUNO vinculado a UM OU MAIS projetos (cursos), exigido no cadastro;
 *  - edicao do cadastro pelo grid, disponivel ao ADMIN.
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
                <th>Projetos</th>
                <th>Telefone</th>
                @if (auth.ehAdmin()) { <th class="acoes-col">Acoes</th> }
              </tr>
            </thead>
            <tbody>
              @for (u of filtrados(); track u.id) {
                <tr>
                  <td>
                    <div class="row">
                      @if (fotoUrl(u); as foto) {
                        <img class="avatar-foto" [src]="foto" [alt]="'Foto de ' + u.nome" />
                      } @else {
                        <span class="avatar" [class.professor]="u.perfil === 'PROFESSOR'">{{ inicial(u.nome) }}</span>
                      }
                      <strong>{{ u.nome }}</strong>
                    </div>
                  </td>
                  <td class="muted">{{ u.email }}</td>
                  <td>
                    <span class="badge" [class.badge-brand]="u.perfil === 'PROFESSOR'"
                          [class.badge-accent]="u.perfil === 'ALUNO'"
                          [class.badge-neutral]="u.perfil === 'ADMIN'">{{ u.perfil }}</span>
                  </td>
                  <td>
                    @if (u.projetos.length === 0) {
                      <span class="muted small">—</span>
                    } @else {
                      <div class="chips">
                        @for (p of u.projetos; track p.id) {
                          <span class="badge badge-neutral">{{ p.nome }}</span>
                        }
                      </div>
                    }
                  </td>
                  <td class="muted">{{ u.telefone || '—' }}</td>
                  @if (auth.ehAdmin() && u.perfil !== 'ADMIN') {
                    <td class="acoes-col">
                      <button class="btn btn-ghost btn-sm" type="button" (click)="editar(u)">Editar</button>
                    </td>
                  } @else if (auth.ehAdmin()) {
                    <td class="acoes-col muted">—</td>
                  }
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
          <h2 id="titulo-usuario">{{ editandoId() ? 'Editar usuario' : 'Novo usuario' }}</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fechar()" aria-label="Fechar">✕</button>
        </div>

        <form [formGroup]="form" (ngSubmit)="salvar()" novalidate style="margin-top:1.25rem">
          @if (erroForm()) { <div class="alert alert-erro" role="alert">{{ erroForm() }}</div> }

          <!-- Foto de perfil: upload para a Storage API; guardamos so o fileId. -->
          <div class="field">
            <label for="foto">Foto de perfil</label>
            <div class="foto-campo">
              @if (fotoPreview()) {
                <img class="foto-preview" [src]="fotoPreview()!" alt="Pre-visualizacao da foto" />
              } @else {
                <span class="avatar avatar-lg">{{ inicial(form.controls.nome.value) }}</span>
              }
              <div class="foto-acoes">
                <input id="foto" class="input" type="file" accept="image/*" (change)="enviarFoto($event)"
                       [disabled]="enviandoFoto()" />
                @if (enviandoFoto()) { <span class="hint">Enviando para a Storage API...</span> }
                @if (fotoFileId()) {
                  <button class="btn btn-ghost btn-sm" type="button" (click)="removerFoto()">Remover foto</button>
                }
              </div>
            </div>
          </div>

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
            <label for="senha">{{ editandoId() ? 'Nova senha (opcional)' : 'Senha inicial' }}</label>
            <input id="senha" class="input" type="password" formControlName="senha"
                   [placeholder]="editandoId() ? 'Deixe em branco para manter' : 'Minimo 8 caracteres'" />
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

          <!-- ALUNO: um ou mais projetos (cursos). Obrigatorio ao menos um. -->
          @if (form.controls.perfil.value === 'ALUNO') {
            <div class="field">
              <label>Projetos do aluno</label>
              @if (projetos().length === 0) {
                <span class="hint">Nenhum projeto cadastrado. Crie um projeto antes de cadastrar o aluno.</span>
              } @else {
                <div class="check-lista">
                  @for (p of projetos(); track p.id) {
                    <label class="check">
                      <input type="checkbox" [checked]="projetoSelecionado(p.id)" (change)="alternarProjeto(p.id)" />
                      {{ p.nome }}
                    </label>
                  }
                </div>
              }
              @if (form.touched && form.errors?.['projetoObrigatorio']) {
                <span class="erro-campo">Selecione ao menos um projeto para o aluno.</span>
              }
            </div>
          }

          <div class="field">
            <label for="telefone">Telefone (opcional)</label>
            <input id="telefone" class="input" formControlName="telefone" placeholder="+55 11 99999-0000" />
          </div>

          <button class="btn btn-primary btn-block" type="submit" [disabled]="salvando() || enviandoFoto()">
            {{ salvando() ? 'Salvando...' : editandoId() ? 'Salvar alteracoes' : 'Criar usuario' }}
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
    .tabela td { padding: .7rem 1rem; border-bottom: 1px solid var(--line); vertical-align: middle; }
    .tabela tr:last-child td { border-bottom: 0; }
    .acoes-col { text-align: right; white-space: nowrap; }
    .chips { display: flex; flex-wrap: wrap; gap: .3rem; }
    .avatar {
      width: 30px; height: 30px; border-radius: var(--r-full); display: grid; place-items: center;
      background: var(--accent-soft); color: #c2410c; font-weight: 700; font-size: .76rem; flex: 0 0 auto;
    }
    .avatar.professor { background: var(--brand-soft); color: var(--brand); }
    .avatar-lg { width: 56px; height: 56px; font-size: 1.15rem; }
    .avatar-foto {
      width: 30px; height: 30px; border-radius: var(--r-full); object-fit: cover;
      flex: 0 0 auto; border: 1px solid var(--line);
    }

    .foto-campo { display: flex; align-items: center; gap: .9rem; }
    .foto-preview { width: 56px; height: 56px; border-radius: var(--r-full); object-fit: cover; border: 1px solid var(--line); }
    .foto-acoes { display: flex; flex-direction: column; gap: .35rem; flex: 1 1 auto; }

    .check-lista {
      display: flex; flex-direction: column; gap: .3rem; max-height: 180px; overflow-y: auto;
      padding: .5rem; border: 1px solid var(--line); border-radius: var(--r-md);
    }
    .check { display: flex; align-items: center; gap: .5rem; font-size: .88rem; }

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
  private readonly storage = inject(StorageFilesService);
  readonly auth = inject(AuthService);

  readonly usuarios = signal<UsuarioCriado[]>([]);
  readonly projetos = signal<Projeto[]>([]);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly busca = signal('');
  readonly perfilFiltro = signal<Perfil | ''>('');

  readonly drawer = signal(false);
  readonly editandoId = signal<Guid | null>(null);
  readonly salvando = signal(false);
  readonly erroForm = signal<string | null>(null);

  readonly enviandoFoto = signal(false);
  /** fileId da foto na Storage (vai no payload). */
  readonly fotoFileId = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group(
    {
      nome: ['', [Validators.required, Validators.maxLength(150)]],
      email: ['', [Validators.required, Validators.email]],
      senha: ['', [Validators.minLength(8)]],
      perfil: ['ALUNO' as 'PROFESSOR' | 'ALUNO', [Validators.required]],
      telefone: ['', [Validators.maxLength(30)]],
      projetoIds: [[] as Guid[]],
    },
    { validators: exigirProjetoParaAluno },
  );

  readonly filtrados = computed(() => {
    const termo = this.busca().trim().toLowerCase();
    return this.usuarios().filter(
      (u) =>
        (!termo || u.nome.toLowerCase().includes(termo) || u.email.toLowerCase().includes(termo)) &&
        (!this.perfilFiltro() || u.perfil === this.perfilFiltro()),
    );
  });

  /** URL publica da foto (ou null, caindo para a inicial). */
  readonly fotoPreview = computed(() => {
    const id = this.fotoFileId();
    return id ? this.storage.publicFileUrl(id) : null;
  });

  constructor() {
    this.carregar();
    this.carregarProjetos();
  }

  carregar(): void {
    this.carregando.set(true);
    this.api.listarUsuarios(this.perfilFiltro() || undefined).subscribe({
      next: (u) => { this.usuarios.set(u); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  carregarProjetos(): void {
    this.api.listarProjetos().subscribe({
      next: (p) => this.projetos.set(p),
      error: () => { /* sem projetos o form de aluno avisa */ },
    });
  }

  trocarPerfil(v: string): void {
    this.perfilFiltro.set(v as Perfil | '');
    this.carregar();
  }

  abrir(): void {
    this.editandoId.set(null);
    this.fotoFileId.set(null);
    this.form.reset({ nome: '', email: '', senha: '', perfil: 'ALUNO', telefone: '', projetoIds: [] });
    // Senha e obrigatoria so na CRIACAO; na edicao vazia mantem a atual.
    this.form.controls.senha.setValidators([Validators.required, Validators.minLength(8)]);
    this.form.controls.senha.updateValueAndValidity();
    this.erroForm.set(null);
    this.drawer.set(true);
  }

  editar(u: UsuarioCriado): void {
    this.editandoId.set(u.id);
    this.fotoFileId.set(u.fotoFileId ?? null);
    this.form.reset({
      nome: u.nome,
      email: u.email,
      senha: '',
      perfil: u.perfil === 'PROFESSOR' ? 'PROFESSOR' : 'ALUNO',
      telefone: u.telefone ?? '',
      projetoIds: u.projetos.map((p) => p.id),
    });
    this.form.controls.senha.setValidators([Validators.minLength(8)]);
    this.form.controls.senha.updateValueAndValidity();
    this.erroForm.set(null);
    this.drawer.set(true);
  }

  fechar(): void { this.drawer.set(false); }

  /** Upload da foto para a Storage API; guarda so o fileId (RN07). */
  enviarFoto(ev: Event): void {
    const input = ev.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;

    if (!file.type.startsWith('image/')) {
      this.erroForm.set('Selecione um arquivo de imagem.');
      input.value = '';
      return;
    }
    // Mesmo limite da Storage API (5 MB); falhar aqui evita um 413 generico.
    if (file.size > 5 * 1024 * 1024) {
      this.erroForm.set('Imagem acima de 5 MB.');
      input.value = '';
      return;
    }

    this.enviandoFoto.set(true);
    this.erroForm.set(null);
    this.storage.uploadFile(file, file.name, 'Foto de perfil').subscribe({
      next: (ref) => { this.enviandoFoto.set(false); this.fotoFileId.set(ref.id); input.value = ''; },
      error: (e) => { this.enviandoFoto.set(false); this.erroForm.set(`Falha no upload: ${mensagemErro(e)}`); input.value = ''; },
    });
  }

  removerFoto(): void { this.fotoFileId.set(null); }

  projetoSelecionado(id: Guid): boolean {
    return this.form.controls.projetoIds.value.includes(id);
  }

  alternarProjeto(id: Guid): void {
    const atuais = this.form.controls.projetoIds.value;
    const proximos = atuais.includes(id) ? atuais.filter((x) => x !== id) : [...atuais, id];
    this.form.controls.projetoIds.setValue(proximos);
    this.form.updateValueAndValidity();
  }

  salvar(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.salvando.set(true);
    this.erroForm.set(null);

    const v = this.form.getRawValue();
    const payload: UsuarioPayload = {
      nome: v.nome.trim(),
      email: v.email.trim(),
      perfil: v.perfil,
      telefone: v.telefone.trim() || undefined,
      fotoFileId: this.fotoFileId(),
      // Professor nao tem projeto proprio: a lista so vale para ALUNO.
      projetoIds: v.perfil === 'ALUNO' ? v.projetoIds : [],
    };
    if (v.senha) payload.senha = v.senha;

    const id = this.editandoId();
    const req$ = id ? this.api.atualizarUsuario(id, payload) : this.api.criarUsuario(payload);

    req$.subscribe({
      next: () => {
        this.salvando.set(false);
        this.fechar();
        this.aviso.set(id ? `Usuario ${payload.nome} atualizado.` : `Usuario ${payload.nome} criado.`);
        this.carregar();
      },
      error: (e) => { this.salvando.set(false); this.erroForm.set(mensagemErro(e)); },
    });
  }

  valor(ev: Event): string { return (ev.target as HTMLInputElement | HTMLSelectElement).value; }
  inicial(nome: string): string { return (nome || '?').charAt(0).toUpperCase(); }

  /** URL publica da foto de um usuario do grid (null -> inicial). */
  fotoUrl(u: UsuarioCriado): string | null {
    return u.fotoFileId ? this.storage.publicFileUrl(u.fotoFileId) : null;
  }
}

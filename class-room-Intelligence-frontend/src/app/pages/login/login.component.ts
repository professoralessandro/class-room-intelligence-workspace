import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/auth.interceptor';

/**
 * Login.
 *
 * Layout em duas colunas (ilustracao/beneficios + formulario), padrao das
 * plataformas de ensino: a esquerda explica o valor, a direita faz a acao.
 * No mobile a coluna de texto sai e o formulario ocupa a tela.
 */
@Component({
  selector: 'app-login',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <div class="tela">
      <section class="lado-marca">
        <div class="marca-topo">
          <span class="logo">CR</span>
          <span>Class Room Intelligence</span>
        </div>
        <h1>Ensinar melhor<br />comeca com a aula certa.</h1>
        <p class="sub">
          Organize projetos, publique aulas semanais com materiais e acompanhe
          cada aluno — no seu tempo.
        </p>
        <ul class="beneficios">
          <li>
            <span class="b-ico">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5L20 7"/></svg>
            </span>
            Aulas para a turma ou para um aluno
          </li>
          <li>
            <span class="b-ico">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5L20 7"/></svg>
            </span>
            Materiais: video, PDF, imagens e links
          </li>
          <li>
            <span class="b-ico">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5L20 7"/></svg>
            </span>
            Calendario e comentarios em um so lugar
          </li>
        </ul>
        <div class="selo">Feito para o professor que ensina uma turma por vez.</div>
      </section>

      <section class="lado-form">
        <form class="cartao" [formGroup]="form" (ngSubmit)="entrar()" novalidate>
          <div class="marca-mobile">
            <span class="logo">CR</span>
            <strong>Class Room Intelligence</strong>
          </div>
          <h2>Entrar na plataforma</h2>
          <p class="muted small">Use o e-mail e a senha da sua conta escolar.</p>

          @if (erro()) {
            <div class="alert alert-erro" role="alert">{{ erro() }}</div>
          }

          <div class="field">
            <label for="email">E-mail</label>
            <input id="email" class="input" type="email" formControlName="email"
                   autocomplete="username" placeholder="voce@escola.com"
                   [attr.aria-invalid]="form.controls.email.invalid && form.controls.email.touched" />
            @if (form.controls.email.touched && form.controls.email.invalid) {
              <span class="erro-campo">Informe um e-mail valido.</span>
            }
          </div>

          <div class="field">
            <label for="senha">Senha</label>
            <div class="senha-wrap">
              <input id="senha" class="input" [type]="mostrarSenha() ? 'text' : 'password'" formControlName="senha"
                     autocomplete="current-password" placeholder="Sua senha"
                     [attr.aria-invalid]="form.controls.senha.invalid && form.controls.senha.touched" />
              <button type="button" class="ver-senha" (click)="mostrarSenha.set(!mostrarSenha())"
                      [attr.aria-label]="mostrarSenha() ? 'Ocultar senha' : 'Mostrar senha'">
                {{ mostrarSenha() ? 'Ocultar' : 'Ver' }}
              </button>
            </div>
            @if (form.controls.senha.touched && form.controls.senha.invalid) {
              <span class="erro-campo">Informe a senha.</span>
            }
          </div>

          <button class="btn btn-primary btn-block btn-lg" type="submit" [disabled]="carregando()">
            {{ carregando() ? 'Entrando...' : 'Entrar' }}
          </button>

          <p class="rodape small muted">
            Nao tem acesso? Peça ao administrador da escola para cadastrar sua conta.
          </p>
        </form>
      </section>
    </div>
  `,
  styles: [`
    .tela { display: grid; grid-template-columns: 1.05fr 1fr; min-height: 100vh; }

    .lado-marca {
      background: radial-gradient(120% 120% at 0% 0%, #6366f1 0%, #4f46e5 45%, #312e81 100%);
      color: #fff; padding: 3.5rem; display: flex; flex-direction: column; justify-content: center;
      position: relative; overflow: hidden;
    }
    .lado-marca::before {
      content: ''; position: absolute; width: 520px; height: 520px; border-radius: 50%;
      background: rgba(249, 115, 22, .16); right: -180px; bottom: -190px;
    }
    .lado-marca::after {
      content: ''; position: absolute; width: 260px; height: 260px; border-radius: 50%;
      background: rgba(255, 255, 255, .06); left: -90px; top: -90px;
    }
    .lado-marca > * { position: relative; z-index: 1; }

    .marca-topo { display: flex; align-items: center; gap: .7rem; font-weight: 700; font-size: .95rem; margin-bottom: 2.75rem; }
    .logo {
      width: 40px; height: 40px; border-radius: 12px; display: grid; place-items: center;
      background: rgba(255,255,255,.16); border: 1px solid rgba(255,255,255,.25);
      font-weight: 800; font-size: .9rem;
    }
    .lado-marca h1 { font-size: clamp(1.9rem, 3.2vw, 2.9rem); line-height: 1.12; letter-spacing: -.025em; font-weight: 800; }
    .sub { color: rgba(255,255,255,.82); margin-top: 1.1rem; max-width: 36ch; font-size: 1.02rem; }
    .beneficios { list-style: none; padding: 0; margin: 2.2rem 0 0; display: flex; flex-direction: column; gap: .8rem; }
    .beneficios li { display: flex; align-items: center; gap: .7rem; color: rgba(255,255,255,.94); font-size: .95rem; }
    .b-ico {
      width: 24px; height: 24px; border-radius: 50%; display: grid; place-items: center;
      background: rgba(255,255,255,.18); flex: 0 0 auto;
    }
    .b-ico svg { width: 13px; height: 13px; }
    .selo {
      margin-top: 2.5rem; font-size: .8rem; color: rgba(255,255,255,.65);
      border-left: 2px solid rgba(249,115,22,.8); padding-left: .8rem;
    }

    .lado-form { display: grid; place-items: center; padding: 2rem 1.25rem; background: var(--canvas); }
    .cartao {
      width: 100%; max-width: 400px; background: var(--surface);
      border: 1px solid var(--line); border-radius: var(--r-lg);
      box-shadow: var(--shadow-md); padding: 2.25rem;
      display: flex; flex-direction: column;
    }
    .marca-mobile { display: none; align-items: center; gap: .6rem; margin-bottom: 1.5rem; font-size: .9rem; }
    .marca-mobile .logo { background: var(--brand); border-color: transparent; color: #fff; }
    .cartao h2 { margin-bottom: .35rem; font-size: 1.4rem; }
    .cartao .alert { margin: 1rem 0; }
    .cartao .field:first-of-type { margin-top: 1.4rem; }
    .cartao .btn { margin-top: .5rem; }
    .rodape { margin-top: 1.1rem; text-align: center; line-height: 1.5; }

    .senha-wrap { position: relative; }
    .senha-wrap .input { padding-right: 4.5rem; }
    .ver-senha {
      position: absolute; right: .5rem; top: 50%; transform: translateY(-50%);
      border: 0; background: none; color: var(--brand); font: inherit; font-size: .78rem;
      font-weight: 700; cursor: pointer; padding: .25rem .4rem; border-radius: 6px;
    }
    .ver-senha:hover { background: var(--brand-soft); }

    @media (max-width: 880px) {
      .tela { grid-template-columns: 1fr; }
      .lado-marca { display: none; }
      .lado-form { min-height: 100vh; padding: 1.25rem; }
      .cartao { padding: 1.75rem; box-shadow: none; border: 0; background: transparent; }
      .marca-mobile { display: flex; }
    }
  `],
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly mostrarSenha = signal(false);

  readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    senha: ['', [Validators.required]],
  });

  entrar(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { email, senha } = this.form.getRawValue();
    this.carregando.set(true);
    this.erro.set(null);

    this.auth.login(email.trim(), senha).subscribe({
      next: () => {
        this.carregando.set(false);
        void this.router.navigateByUrl('/app/inicio');
      },
      error: (e) => {
        this.carregando.set(false);
        // 401 nao e "erro do sistema": e credencial errada. Mensagem propria
        // evita o generico que faz o usuario tentar de novo sem entender.
        this.erro.set((e as { status?: number })?.status === 401
          ? 'E-mail ou senha incorretos.'
          : mensagemErro(e));
      },
    });
  }
}

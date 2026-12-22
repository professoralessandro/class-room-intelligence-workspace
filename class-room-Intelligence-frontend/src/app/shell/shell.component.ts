import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { PerfilFotoService } from '../core/perfil-foto.service';
import { PreferenciaTema, TemaService } from '../core/tema.service';

/**
 * Shell da area logada: sidebar fixa + conteudo.
 *
 * A navegacao e filtrada por perfil AQUI (cosmetico) e no servidor (autoridade).
 * Esconder o link nao e seguranca: o backend responde 403 de qualquer forma.
 * Esconder serve para o usuario nao clicar no que nao pode usar.
 */
@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="shell">
      @if (menuAberto()) {
        <div class="scrim" (click)="fechar()" aria-hidden="true"></div>
      }
      <aside class="sidebar" [class.aberta]="menuAberto()">
        <div class="marca">
          <span class="logo">CR</span>
          <div>
            <strong>Class Room</strong>
            <small>Intelligence</small>
          </div>
        </div>

        <nav class="nav" aria-label="Navegacao principal">
          <a routerLink="/app/inicio" routerLinkActive="ativo" (click)="fechar()">
            <span class="ico" aria-hidden="true">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="m3 10 9-7 9 7v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/><path d="M9 21v-7h6v7"/></svg>
            </span> Inicio
          </a>
          @if (auth.podeVerPrivado()) {
            <a routerLink="/app/dashboard" routerLinkActive="ativo" (click)="fechar()">
              <span class="ico" aria-hidden="true">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M3 3v18h18"/><rect x="7" y="11" width="3" height="6"/><rect x="12" y="7" width="3" height="10"/><rect x="17" y="13" width="3" height="4"/></svg>
              </span> Dashboard
            </a>
          }
          <a routerLink="/app/projetos" routerLinkActive="ativo" (click)="fechar()">
            <span class="ico" aria-hidden="true">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M4 7h16"/><path d="M4 12h16"/><path d="M4 17h10"/></svg>
            </span> Projetos
          </a>
          <a routerLink="/app/aulas" routerLinkActive="ativo" (click)="fechar()">
            <span class="ico" aria-hidden="true">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M3 5.5A1.5 1.5 0 0 1 4.5 4H10a2 2 0 0 1 2 2v14a1.5 1.5 0 0 0-1.5-1.5H4.5A1.5 1.5 0 0 1 3 17z"/><path d="M21 5.5A1.5 1.5 0 0 0 19.5 4H14a2 2 0 0 0-2 2v14a1.5 1.5 0 0 1 1.5-1.5h6A1.5 1.5 0 0 0 21 17z"/></svg>
            </span> Aulas
          </a>
          <a routerLink="/app/calendario" routerLinkActive="ativo" (click)="fechar()">
            <span class="ico" aria-hidden="true">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="8" width="18" height="13" rx="2"/><path d="M3 8V6a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2"/><path d="M8 2v4M16 2v4M3 13h18"/></svg>
            </span> Calendario
          </a>
          @if (auth.podeVerPrivado()) {
            <a routerLink="/app/alunos" routerLinkActive="ativo" (click)="fechar()">
              <span class="ico" aria-hidden="true">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>
              </span> Alunos
            </a>
          }
          @if (auth.podeVerPrivado()) {
            <a routerLink="/app/dossies" routerLinkActive="ativo" (click)="fechar()">
              <span class="ico" aria-hidden="true">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v18"/><path d="M5 7h14"/><path d="M7 7c0 3 2 5 5 5s5-2 5-5"/><path d="M8 21h8"/></svg>
              </span> Dossie vocal
            </a>
          }
          @if (auth.ehAdmin()) {
            <a routerLink="/app/usuarios" routerLinkActive="ativo" (click)="fechar()">
              <span class="ico" aria-hidden="true">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/></svg>
              </span> Usuarios
            </a>
          }
        </nav>

        <div class="rodape">
          <div class="perfil">
            @if (perfilFoto.fotoUrl(); as foto) {
              <img class="avatar-foto" [src]="foto" [alt]="'Foto de ' + auth.nome()" />
            } @else {
              <span class="avatar" aria-hidden="true">{{ inicial() }}</span>
            }
            <div class="perfil-txt">
              <strong>{{ auth.nome() }}</strong>
              <small>{{ auth.rotuloPerfil() }}</small>
            </div>
          </div>
          <button class="btn btn-ghost btn-sm btn-block" type="button" (click)="auth.sair()">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><path d="m16 17 5-5-5-5"/><path d="M21 12H9"/></svg>
            Sair
          </button>
        </div>
      </aside>

      <div class="conteudo">
        <header class="topo">
          <button class="btn btn-ghost btn-sm menu-btn" type="button"
                  [attr.aria-expanded]="menuAberto()" aria-label="Abrir menu" (click)="alternar()">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M4 6h16M4 12h16M4 18h16"/></svg>
          </button>
          <span class="topo-titulo">Area do {{ auth.rotuloPerfil().toLowerCase() }}</span>
          <span class="grow"></span>

          <!-- Tema (CRI-008): um botao, tres opcoes. O icone mostra o que esta
               valendo; o menu deixa voltar a seguir o sistema. -->
          <div class="tema">
            <button class="btn btn-ghost btn-sm" type="button" (click)="menuTema.set(!menuTema())"
                    [attr.aria-expanded]="menuTema()" aria-haspopup="menu"
                    [attr.aria-label]="tema.ehEscuro() ? 'Tema escuro ativo. Mudar tema' : 'Tema claro ativo. Mudar tema'">
              @if (tema.ehEscuro()) {
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z"/></svg>
              } @else {
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="4.2"/><path d="M12 2v2.2M12 19.8V22M4.2 4.2l1.6 1.6M18.2 18.2l1.6 1.6M2 12h2.2M19.8 12H22M4.2 19.8l1.6-1.6M18.2 5.8l1.6-1.6"/></svg>
              }
              <span class="tema-rotulo">{{ tema.ehEscuro() ? 'Escuro' : 'Claro' }}</span>
            </button>

            @if (menuTema()) {
              <div class="tema-menu" role="menu" aria-label="Escolher tema">
                <button type="button" role="menuitemradio" [attr.aria-checked]="tema.preferencia() === 'claro'"
                        (click)="escolherTema('claro')">
                  <span class="tema-ico" aria-hidden="true">☼</span> Claro
                  @if (tema.preferencia() === 'claro') { <span class="tema-check" aria-hidden="true">✓</span> }
                </button>
                <button type="button" role="menuitemradio" [attr.aria-checked]="tema.preferencia() === 'escuro'"
                        (click)="escolherTema('escuro')">
                  <span class="tema-ico" aria-hidden="true">☾</span> Escuro
                  @if (tema.preferencia() === 'escuro') { <span class="tema-check" aria-hidden="true">✓</span> }
                </button>
                <button type="button" role="menuitemradio" [attr.aria-checked]="tema.preferencia() === 'sistema'"
                        (click)="escolherTema('sistema')">
                  <span class="tema-ico" aria-hidden="true">◐</span> Sistema (automatico)
                  @if (tema.preferencia() === 'sistema') { <span class="tema-check" aria-hidden="true">✓</span> }
                </button>
              </div>
            }
          </div>

          <span class="topo-data">{{ hoje }}</span>
        </header>

        <main class="pagina">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
  styles: [`
    .shell { display: flex; min-height: 100vh; }

    .sidebar {
      width: var(--sidebar); flex: 0 0 var(--sidebar);
      background: var(--surface); border-right: 1px solid var(--line);
      display: flex; flex-direction: column; padding: 1rem;
      position: sticky; top: 0; height: 100vh;
    }
    .marca { display: flex; align-items: center; gap: .65rem; padding: .35rem .25rem 1.15rem; }
    .logo {
      width: 38px; height: 38px; border-radius: var(--r-md); display: grid; place-items: center;
      background: linear-gradient(135deg, var(--brand), #7c6cf5); color: #fff;
      font-weight: 800; font-size: .9rem; letter-spacing: -.02em;
      box-shadow: 0 4px 12px rgba(79, 70, 229, .35);
    }
    .marca strong { display: block; font-size: .95rem; line-height: 1.1; }
    .marca small { color: var(--ink-3); font-size: .74rem; }

    .nav { display: flex; flex-direction: column; gap: .2rem; flex: 1; }
    .nav a {
      display: flex; align-items: center; gap: .65rem;
      padding: .58rem .7rem; border-radius: var(--r-md);
      color: var(--ink-2); font-size: .9rem; font-weight: 500;
      text-decoration: none; transition: background .14s, color .14s; position: relative;
    }
    .nav a:hover { background: var(--canvas); color: var(--ink); text-decoration: none; }
    .nav a.ativo { background: var(--brand-soft); color: var(--brand); font-weight: 600; }
    .nav a.ativo::before {
      content: ''; position: absolute; left: -1rem; top: 20%; bottom: 20%; width: 3px;
      border-radius: 0 3px 3px 0; background: var(--brand);
    }
    .ico { display: inline-flex; width: 18px; height: 18px; opacity: .85; }
    .ico svg { width: 18px; height: 18px; }

    .rodape { border-top: 1px solid var(--line); padding-top: .8rem; display: flex; flex-direction: column; gap: .6rem; }
    .perfil { display: flex; align-items: center; gap: .6rem; }
    .avatar {
      width: 34px; height: 34px; border-radius: var(--r-full); display: grid; place-items: center;
      background: var(--accent-soft); color: #c2410c; font-weight: 700; font-size: .85rem;
    }
    .avatar-foto {
      width: 34px; height: 34px; border-radius: var(--r-full); object-fit: cover;
      border: 1px solid var(--line); flex: 0 0 auto;
    }
    .perfil-txt strong { display: block; font-size: .85rem; line-height: 1.2; }
    .perfil-txt small { color: var(--ink-3); font-size: .74rem; }

    .conteudo { flex: 1; min-width: 0; display: flex; flex-direction: column; }
    .topo {
      height: 56px; display: flex; align-items: center; gap: .75rem;
      padding: 0 1.5rem; background: color-mix(in srgb, var(--surface) 88%, transparent);
      backdrop-filter: saturate(1.4) blur(8px);
      border-bottom: 1px solid var(--line);
      position: sticky; top: 0; z-index: 10;
    }
    .topo-titulo { font-size: .85rem; color: var(--ink-3); font-weight: 600; }
    .topo-data { font-size: .8rem; color: var(--ink-3); }
    .menu-btn { display: none; }

    /* Seletor de tema: botao + menu pequeno. Fecha ao escolher. */
    .tema { position: relative; display: inline-flex; }
    .tema-menu {
      position: absolute; right: 0; top: calc(100% + .4rem); z-index: 20;
      min-width: 210px; padding: .35rem; display: flex; flex-direction: column; gap: .1rem;
      background: var(--surface); border: 1px solid var(--line); border-radius: var(--r-md);
      box-shadow: var(--shadow-lg);
    }
    .tema-menu button {
      display: flex; align-items: center; gap: .55rem; width: 100%;
      padding: .5rem .6rem; border: 0; border-radius: var(--r-sm); background: transparent;
      color: var(--ink-2); font: inherit; font-size: .86rem; text-align: left; cursor: pointer;
    }
    .tema-menu button:hover { background: var(--canvas); color: var(--ink); }
    .tema-menu button[aria-checked='true'] { color: var(--brand); font-weight: 600; }
    .tema-ico { width: 1.1rem; text-align: center; }
    .tema-check { margin-left: auto; color: var(--brand); font-weight: 800; }

    .pagina { padding: 1.75rem 1.5rem 3rem; max-width: 1180px; width: 100%; margin: 0 auto; }

    .scrim { display: none; }

    @media (max-width: 880px) {
      .sidebar {
        position: fixed; z-index: 30; left: 0; top: 0;
        transform: translateX(-100%); transition: transform .2s ease;
        box-shadow: var(--shadow-lg);
      }
      .sidebar.aberta { transform: translateX(0); }
      .scrim { display: block; position: fixed; inset: 0; background: rgba(15, 23, 42, .35); z-index: 25; }
      .menu-btn { display: inline-flex; }
      .pagina { padding: 1rem 1rem 2.5rem; }
      .topo-data { display: none; }
      .tema-rotulo { display: none; }   /* so o icone no celular */
    }
  `],
})
export class ShellComponent {
  readonly auth = inject(AuthService);
  readonly perfilFoto = inject(PerfilFotoService);
  readonly tema = inject(TemaService);
  readonly menuAberto = signal(false);
  readonly menuTema = signal(false);

  constructor() {
    this.perfilFoto.carregar();

    // Fecha o menu de tema com Esc ou clique fora -- o mesmo padrao do menu
    // lateral. Sem isto o menu ficaria aberto por cima do conteudo.
    document.addEventListener('click', (e) => {
      const alvo = e.target as HTMLElement;
      if (!alvo.closest('.tema')) this.menuTema.set(false);
    });
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') this.menuTema.set(false);
    });
  }

  escolherTema(preferencia: PreferenciaTema): void {
    this.tema.definir(preferencia);
    this.menuTema.set(false);
  }

  readonly inicial = computed(() => (this.auth.nome() || '?').charAt(0).toUpperCase());
  readonly hoje = new Date().toLocaleDateString('pt-BR', {
    weekday: 'long',
    day: '2-digit',
    month: 'long',
  });

  alternar(): void { this.menuAberto.update((v) => !v); }
  fechar(): void { this.menuAberto.set(false); }
}

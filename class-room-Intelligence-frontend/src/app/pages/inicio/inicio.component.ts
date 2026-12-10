import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { Aula, Projeto } from '../../core/models';

/**
 * Inicio.
 *
 * Nao e um dashboard de metricas por metricas: mostra o que o professor precisa
 * DECIDIR ao entrar -- a proxima aula e o que esta sem classe. Cada numero leva
 * para a tela onde a acao acontece.
 */
@Component({
  selector: 'app-inicio',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="stack">
      <header class="cabecalho">
        <div>
          <p class="eyebrow">{{ saudacao() }} · {{ dataExtenso }}</p>
          <h1>Ola, {{ primeiroNome() }}</h1>
          <p class="muted">Aqui esta o que importa hoje.</p>
        </div>
        @if (auth.podeGerenciar()) {
          <a class="btn btn-accent btn-lg" routerLink="/app/aulas">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
            Nova aula
          </a>
        }
      </header>

      @if (erro()) {
        <div class="alert alert-erro" role="alert">{{ erro() }}</div>
      }

      <section class="metricas">
        <a class="card metrica" routerLink="/app/projetos">
          <span class="m-ico brand">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M4 7h16M4 12h16M4 17h10"/></svg>
          </span>
          <div>
            <span class="rotulo">Projetos</span>
            <strong class="valor">{{ projetos().length }}</strong>
          </div>
          <span class="seta">→</span>
        </a>
        <a class="card metrica" routerLink="/app/aulas">
          <span class="m-ico ok">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M3 5.5A1.5 1.5 0 0 1 4.5 4H10a2 2 0 0 1 2 2v14a1.5 1.5 0 0 0-1.5-1.5H4.5A1.5 1.5 0 0 1 3 17z"/><path d="M21 5.5A1.5 1.5 0 0 0 19.5 4H14a2 2 0 0 0-2 2v14a1.5 1.5 0 0 1 1.5-1.5h6A1.5 1.5 0 0 0 21 17z"/></svg>
          </span>
          <div>
            <span class="rotulo">Aulas publicadas</span>
            <strong class="valor">{{ aulas().length }}</strong>
          </div>
          <span class="seta">→</span>
        </a>
        <a class="card metrica" routerLink="/app/calendario">
          <span class="m-ico accent">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="8" width="18" height="13" rx="2"/><path d="M3 8V6a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2"/><path d="M8 2v4M16 2v4"/></svg>
          </span>
          <div>
            <span class="rotulo">Proximas</span>
            <strong class="valor">{{ proximas().length }}</strong>
          </div>
          <span class="seta">→</span>
        </a>
      </section>

      @if (proximas().length) {
        <section class="destaque card">
          <div class="destaque-data">
            <span class="dia">{{ dia(proximas()[0].dataAula) }}</span>
            <span class="mes">{{ mes(proximas()[0].dataAula) }}</span>
          </div>
          <div class="grow">
            <span class="eyebrow">Proxima aula</span>
            <h2>{{ proximas()[0].titulo }}</h2>
            <p class="muted small">{{ proximas()[0].classeNome }} · {{ dataLonga(proximas()[0].dataAula) }}</p>
          </div>
          <a class="btn btn-primary" routerLink="/app/aulas">Ver aula</a>
        </section>
      }

      <section class="card">
        <div class="between">
          <h2>Proximas aulas</h2>
          <a class="small" routerLink="/app/calendario">Ver calendario</a>
        </div>

        @if (carregando()) {
          <div class="stack" style="margin-top:1rem">
            <div class="skeleton" style="height:64px"></div>
            <div class="skeleton" style="height:64px"></div>
          </div>
        } @else if (proximas().length === 0) {
          <div class="vazio" style="margin-top:1rem">
            <strong>Nenhuma aula agendada</strong>
            @if (auth.podeGerenciar()) {
              Publique a primeira aula para a turma ver.
            } @else {
              Fique de olho: as aulas da sua turma aparecem aqui.
            }
          </div>
        } @else if (!auth.podeGerenciar()) {
          <div class="stack" style="margin-top:1rem">
            <p class="muted small text-auto">Voce ainda nao tem aulas. Fique de olho: o professor publica aqui.</p>
            @if (ultimas().length) {
              <span class="eyebrow">Ja publicadas</span>
              <ul class="lista-aulas">
                @for (a of ultimas(); track a.id) {
                  <li>
                    <div class="data">
                      <span class="dia">{{ dia(a.dataAula) }}</span>
                      <span class="mes">{{ mes(a.dataAula) }}</span>
                    </div>
                    <div class="grow">
                      <strong>{{ a.titulo }}</strong>
                      <span class="muted small">{{ a.classeNome }}</span>
                    </div>
                  </li>
                }
              </ul>
            }
          </div>
        } @else {
          <ul class="lista-aulas">
            @for (a of proximas(); track a.id) {
              <li>
                <div class="data">
                  <span class="dia">{{ dia(a.dataAula) }}</span>
                  <span class="mes">{{ mes(a.dataAula) }}</span>
                </div>
                <div class="grow">
                  <strong>{{ a.titulo }}</strong>
                  <span class="muted small">{{ a.classeNome }}</span>
                </div>
                <span class="badge" [class.badge-brand]="a.paraTurmaInteira" [class.badge-accent]="!a.paraTurmaInteira">
                  {{ a.paraTurmaInteira ? 'Turma' : 'Individual' }}
                </span>
              </li>
            }
          </ul>
        }
      </section>
    </div>
  `,
  styles: [`
    .cabecalho { display: flex; align-items: flex-start; justify-content: space-between; gap: 1rem; flex-wrap: wrap; }
  .text-auto { text-align: left; }
    .eyebrow { font-size: .76rem; font-weight: 700; text-transform: uppercase; letter-spacing: .06em; color: var(--brand); }

    .metricas { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 1rem; }
    .metrica {
      display: flex; align-items: center; gap: .9rem; text-decoration: none; color: inherit;
      transition: box-shadow .18s, transform .18s, border-color .18s;
    }
    .metrica:hover { text-decoration: none; box-shadow: var(--shadow-md); transform: translateY(-2px); border-color: #d6d9e4; }
    .m-ico {
      width: 44px; height: 44px; border-radius: var(--r-md); display: grid; place-items: center; flex: 0 0 auto;
    }
    .m-ico svg { width: 20px; height: 20px; }
    .m-ico.brand { background: var(--brand-soft); color: var(--brand); }
    .m-ico.ok { background: var(--ok-soft); color: var(--ok); }
    .m-ico.accent { background: var(--accent-soft); color: #c2410c; }
    .rotulo { font-size: .76rem; text-transform: uppercase; letter-spacing: .04em; color: var(--ink-3); font-weight: 700; }
    .valor { display: block; font-size: 1.9rem; font-weight: 800; letter-spacing: -.02em; line-height: 1.1; }
    .seta { margin-left: auto; color: var(--ink-3); font-size: 1.1rem; }

    .destaque {
      display: flex; align-items: center; gap: 1.25rem;
      background: linear-gradient(120deg, var(--brand-soft), var(--surface) 70%); border-color: var(--brand-line);
    }
    .destaque h2 { font-size: 1.2rem; }
    .destaque-data {
      width: 58px; height: 58px; border-radius: var(--r-md); display: flex; flex-direction: column;
      align-items: center; justify-content: center; background: var(--brand); color: #fff; flex: 0 0 auto;
      box-shadow: 0 6px 16px rgba(79,70,229,.3);
    }
    .destaque-data .dia { font-weight: 800; font-size: 1.3rem; line-height: 1; }
    .destaque-data .mes { font-size: .7rem; text-transform: uppercase; font-weight: 700; opacity: .85; }

    .lista-aulas { list-style: none; margin: 1rem 0 0; padding: 0; display: flex; flex-direction: column; gap: .5rem; }
    .lista-aulas li {
      display: flex; align-items: center; gap: .9rem;
      padding: .75rem; border: 1px solid var(--line); border-radius: var(--r-md);
      background: var(--soft-bg);
    }
    .lista-aulas li strong { display: block; }
    .data {
      display: flex; flex-direction: column; align-items: center; justify-content: center;
      width: 48px; height: 48px; border-radius: var(--r-md); background: var(--brand-soft); color: var(--brand);
      flex: 0 0 auto;
    }
    .dia { font-weight: 800; font-size: 1.05rem; line-height: 1; }
    .mes { font-size: .68rem; text-transform: uppercase; font-weight: 700; }

    @media (max-width: 640px) {
      .destaque { flex-wrap: wrap; }
      .destaque .btn { width: 100%; }
    }
  `],
})
export class InicioComponent {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly projetos = signal<Projeto[]>([]);
  readonly aulas = signal<Aula[]>([]);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);

  readonly primeiroNome = computed(() => (this.auth.nome() || 'Professor').split(' ')[0]);
  readonly dataExtenso = new Date().toLocaleDateString('pt-BR', { day: '2-digit', month: 'long' });
  readonly saudacao = computed(() => {
    const h = new Date().getHours();
    return h < 12 ? 'Bom dia' : h < 18 ? 'Boa tarde' : 'Boa noite';
  });

  /** Aulas de hoje em diante, ordenadas. */
  readonly proximas = computed(() => {
    const hoje = new Date(); hoje.setHours(0, 0, 0, 0);
    return this.aulas()
      .filter((a) => new Date(a.dataAula) >= hoje)
      .sort((a, b) => +new Date(a.dataAula) - +new Date(b.dataAula))
      .slice(0, 6);
  });

  /** Para quem nao tem proxima: as ultimas publicadas, para nao cair num vazio. */
  readonly ultimas = computed(() =>
    [...this.aulas()].sort((a, b) => +new Date(b.dataAula) - +new Date(a.dataAula)).slice(0, 4),
  );

  constructor() {
    // forkJoin: uma falha nao derruba o outro bloco (catchError devolve lista vazia).
    forkJoin({
      projetos: this.api.listarProjetos().pipe(catchError(() => of(null))),
      aulas: this.api.listarAulas().pipe(catchError(() => of(null))),
    }).subscribe(({ projetos, aulas }) => {
      if (projetos) this.projetos.set(projetos);
      if (aulas) this.aulas.set(aulas);
      if (!projetos || !aulas) this.erro.set('Alguns dados nao carregaram. Tente novamente.');
      this.carregando.set(false);
    });
  }

  dia(iso: string): string { return String(new Date(iso).getDate()).padStart(2, '0'); }
  mes(iso: string): string {
    return ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'][new Date(iso).getMonth()];
  }
  dataLonga(iso: string): string {
    return new Date(iso).toLocaleDateString('pt-BR', { weekday: 'long', day: '2-digit', month: 'long' });
  }
}

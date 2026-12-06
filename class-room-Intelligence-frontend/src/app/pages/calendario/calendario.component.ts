import { Component, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { Aula } from '../../core/models';

/**
 * Calendario.
 *
 * Grade mensal sem dependencia externa: 7 colunas, dias do mes, aulas
 * agrupadas por dia. Evita biblioteca de calendario so para desenhar a grade.
 */
@Component({
  selector: 'app-calendario',
  standalone: true,
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <h1>Calendario</h1>
          <p class="muted">Todas as aulas publicadas, por dia.</p>
        </div>
        <div class="controles">
          <button class="btn btn-ghost btn-sm" type="button" (click)="hoje()">Hoje</button>
          <button class="btn btn-ghost btn-sm" type="button" (click)="mover(-1)" aria-label="Mes anterior">←</button>
          <strong class="mes-atual">{{ nomeMes() }}</strong>
          <button class="btn btn-ghost btn-sm" type="button" (click)="mover(1)" aria-label="Proximo mes">→</button>
        </div>
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }

      <div class="card calendario">
        <div class="semana">
          @for (d of diasSemana; track d) { <span class="cabecalho-dia">{{ d }}</span> }
        </div>
        <div class="grade">
          @for (celula of celulas(); track $index) {
            <div class="celula" [class.fora]="!celula.doMes" [class.hoje]="celula.hoje"
                 [class.selecionada]="celula.dia === diaSelecionado() && celula.doMes"
                 (click)="celula.dia && celula.doMes && selecionarDia(celula.dia)">
              @if (celula.dia) {
                <span class="numero">{{ celula.dia }}</span>
                @for (a of celula.aulas.slice(0, 3); track a.id) {
                  <span class="evento" [title]="a.titulo + ' — ' + a.classeNome">{{ a.titulo }}</span>
                }
                @if (celula.aulas.length > 3) {
                  <span class="mais">+{{ celula.aulas.length - 3 }}</span>
                }
              }
            </div>
          }
        </div>
      </div>

      <div class="duas-colunas">
        @if (aulasDoDia().length) {
          <section class="card">
            <div class="between">
              <h2>Aulas do dia {{ diaSelecionado() }}</h2>
              <button class="btn btn-ghost btn-sm" type="button" (click)="diaSelecionado.set(null)">Limpar</button>
            </div>
            <ul class="lista">
              @for (a of aulasDoDia(); track a.id) {
                <li>
                  <div class="grow">
                    <strong>{{ a.titulo }}</strong>
                    <div class="muted small">{{ a.classeNome }}</div>
                  </div>
                  <span class="badge" [class.badge-brand]="a.paraTurmaInteira" [class.badge-accent]="!a.paraTurmaInteira">
                    {{ a.paraTurmaInteira ? 'Turma' : 'Individual' }}
                  </span>
                </li>
              }
            </ul>
          </section>
        }

        @if (proximas().length) {
          <section class="card">
            <h2>Proximas</h2>
            <ul class="lista">
              @for (a of proximas(); track a.id) {
                <li class="between">
                  <div>
                    <strong>{{ a.titulo }}</strong>
                    <div class="muted small">{{ a.classeNome }}</div>
                  </div>
                  <span class="badge badge-brand">{{ dataCurta(a.dataAula) }}</span>
                </li>
              }
            </ul>
          </section>
        }
      </div>
    </div>
  `,
  styles: [`
    .controles { display: flex; align-items: center; gap: .4rem; }
    .mes-atual { min-width: 150px; text-align: center; font-size: .95rem; }
    .calendario { padding: 0; overflow: hidden; }
    .semana { display: grid; grid-template-columns: repeat(7, 1fr); background: var(--canvas); border-bottom: 1px solid var(--line); }
    .cabecalho-dia { padding: .6rem; text-align: center; font-size: .74rem; font-weight: 700; text-transform: uppercase; color: var(--ink-3); letter-spacing: .04em; }
    .grade { display: grid; grid-template-columns: repeat(7, 1fr); grid-auto-rows: minmax(96px, auto); }
    .celula {
      border-right: 1px solid var(--line); border-bottom: 1px solid var(--line);
      padding: .35rem; display: flex; flex-direction: column; gap: .2rem;
      cursor: pointer; transition: background .12s;
    }
    .celula:hover { background: #f8faff; }
    .celula:nth-child(7n) { border-right: 0; }
    .celula.fora { background: #fafbfd; cursor: default; }
    .celula.hoje { background: var(--brand-soft); }
    .celula.selecionada { box-shadow: inset 0 0 0 2px var(--brand); }
    .numero { font-size: .76rem; font-weight: 700; color: var(--ink-2); }
    .celula.hoje .numero { color: var(--brand); }
    .evento {
      font-size: .68rem; padding: .15rem .3rem; border-radius: 4px;
      background: #eef2ff; color: #3730a3; white-space: nowrap;
      overflow: hidden; text-overflow: ellipsis;
    }
    .mais { font-size: .66rem; color: var(--ink-3); font-weight: 700; }
    .duas-colunas { display: grid; grid-template-columns: repeat(auto-fit, minmax(300px, 1fr)); gap: 1rem; }
    .lista { list-style: none; margin: .75rem 0 0; padding: 0; display: flex; flex-direction: column; gap: .5rem; }
    .lista li { padding: .6rem .75rem; border: 1px solid var(--line); border-radius: var(--r-md); display: flex; align-items: center; gap: .75rem; }
  `],
})
export class CalendarioComponent {
  private readonly api = inject(ApiService);

  readonly diasSemana = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sab'];
  readonly aulas = signal<Aula[]>([]);
  readonly erro = signal<string | null>(null);
  readonly referencia = signal(new Date());
  readonly diaSelecionado = signal<number | null>(null);

  readonly nomeMes = computed(() => {
    const rotulo = this.referencia().toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' });
    // capitalize CSS viraria "Dezembro De 2026" -- capitaliza so a primeira letra.
    return rotulo.charAt(0).toUpperCase() + rotulo.slice(1);
  });

  readonly proximas = computed(() => {
    const hoje = new Date(); hoje.setHours(0, 0, 0, 0);
    return this.aulas()
      .filter((a) => new Date(a.dataAula) >= hoje)
      .sort((a, b) => +new Date(a.dataAula) - +new Date(b.dataAula))
      .slice(0, 4);
  });

  readonly aulasDoDia = computed(() => {
    const dia = this.diaSelecionado();
    if (!dia) return [];
    const ref = this.referencia();
    return this.aulas().filter((a) => {
      const d = new Date(a.dataAula);
      return d.getDate() === dia && d.getMonth() === ref.getMonth() && d.getFullYear() === ref.getFullYear();
    });
  });

  /** Grade do mes: celulas vazias no inicio para alinhar o dia da semana. */
  readonly celulas = computed(() => {
    const ref = this.referencia();
    const ano = ref.getFullYear();
    const mes = ref.getMonth();
    const primeiro = new Date(ano, mes, 1);
    const ultimoDia = new Date(ano, mes + 1, 0).getDate();
    const hoje = new Date();

    const porDia = new Map<number, Aula[]>();
    for (const a of this.aulas()) {
      const d = new Date(a.dataAula);
      if (d.getFullYear() === ano && d.getMonth() === mes) {
        const lista = porDia.get(d.getDate()) ?? [];
        lista.push(a);
        porDia.set(d.getDate(), lista);
      }
    }

    const celulas: { dia: number | null; doMes: boolean; hoje: boolean; aulas: Aula[] }[] = [];
    for (let i = 0; i < primeiro.getDay(); i++) celulas.push({ dia: null, doMes: false, hoje: false, aulas: [] });
    for (let d = 1; d <= ultimoDia; d++) {
      celulas.push({
        dia: d,
        doMes: true,
        hoje: hoje.getDate() === d && hoje.getMonth() === mes && hoje.getFullYear() === ano,
        aulas: porDia.get(d) ?? [],
      });
    }
    return celulas;
  });

  constructor() {
    this.api.listarAulas().subscribe({
      next: (a) => this.aulas.set(a),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  mover(delta: number): void {
    const r = this.referencia();
    this.referencia.set(new Date(r.getFullYear(), r.getMonth() + delta, 1));
    this.diaSelecionado.set(null);
  }

  hoje(): void {
    this.referencia.set(new Date());
    this.diaSelecionado.set(null);
  }

  selecionarDia(dia: number): void {
    this.diaSelecionado.set(this.diaSelecionado() === dia ? null : dia);
  }

  dataCurta(iso: string): string {
    return new Date(iso).toLocaleDateString('pt-BR', { day: '2-digit', month: 'short' });
  }
}

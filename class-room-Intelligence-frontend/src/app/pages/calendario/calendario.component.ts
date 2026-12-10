import { Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Router } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { EventoCalendario } from '../../core/models';

const DIAS_SEMANA = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sab'];

/**
 * Calendario.
 *
 * Grade mensal sem dependencia externa: 7 colunas, dias do mes, aulas
 * agrupadas por dia. Evita biblioteca de calendario so para desenhar a grade.
 */
@Component({
  selector: 'app-calendario',
  standalone: true,
  imports: [DecimalPipe],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <h1>Calendario</h1>
          <p class="muted">Todas as aulas publicadas, por dia. Clique numa aula para abri-la.</p>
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
                @for (a of celula.aulas.slice(0, 3); track a.aulaId) {
                  <button class="evento" type="button"
                          [style.border-left-color]="corDoEvento(a)"
                          [title]="a.titulo + ' — ' + a.classeNome + ' · ' + a.projetoNome"
                          (click)="$event.stopPropagation(); abrirAula(a)">{{ a.titulo }}</button>
                }
                @if (celula.aulas.length > 3) {
                  <button class="mais" type="button" (click)="$event.stopPropagation(); selecionarDia(celula.dia!)">
                    +{{ celula.aulas.length - 3 }} mais
                  </button>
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
              @for (a of aulasDoDia(); track a.aulaId) {
                <li class="evento-linha" (click)="abrirAula(a)">
                  <div class="grow">
                    <strong>{{ a.titulo }}</strong>
                    <div class="muted small">{{ a.projetoNome }} · {{ a.classeNome }}</div>
                    <div class="muted small">
                      @if (a.professores.length) { Prof.: {{ a.professores.join(', ') }} }
                      @if (a.cargaHoraria) { · {{ a.cargaHoraria | number:'1.0-1' }}h }
                      · {{ a.quantidadeMateriais }} material(is)
                    </div>
                  </div>
                  <span class="badge" [class.badge-brand]="a.paraTurmaInteira" [class.badge-accent]="!a.paraTurmaInteira">
                    {{ a.paraTurmaInteira ? 'Turma' : 'Individual' }}
                  </span>
                  <span class="small link">Abrir aula →</span>
                </li>
              }
            </ul>
          </section>
        }

        @if (proximas().length) {
          <section class="card">
            <h2>Proximas</h2>
            <ul class="lista">
              @for (a of proximas(); track a.aulaId) {
                <li class="evento-linha" (click)="abrirAula(a)">
                  <div class="grow">
                    <strong>{{ a.titulo }}</strong>
                    <div class="muted small">{{ a.projetoNome }} · {{ a.classeNome }}</div>
                    <div class="muted small">{{ dataCurta(a.dataAula) }}@if (a.cargaHoraria) { · {{ a.cargaHoraria | number:'1.0-1' }}h }@if (a.professores.length) { · Prof.: {{ a.professores.join(', ') }} }</div>
                  </div>
                  <span class="badge badge-brand">{{ dataCurta(a.dataAula) }}</span>
                  <span class="small link">Abrir →</span>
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
    .celula:hover { background: var(--hover-bg); }
    .celula:nth-child(7n) { border-right: 0; }
    .celula.fora { background: var(--empty-bg); cursor: default; }
    .celula.hoje { background: var(--brand-soft); }
    .celula.selecionada { box-shadow: inset 0 0 0 2px var(--brand); }
    .numero { font-size: .76rem; font-weight: 700; color: var(--ink-2); }
    .celula.hoje .numero { color: var(--brand); }
    .evento {
      font-size: .68rem; padding: .12rem .3rem; border-radius: 4px;
      background: var(--brand-soft); color: var(--brand); border: 0; border-left: 3px solid var(--brand);
      font-family: inherit; text-align: left; white-space: nowrap; cursor: pointer;
      overflow: hidden; text-overflow: ellipsis;
    }
    .evento:hover { background: color-mix(in srgb, var(--brand-soft) 60%, var(--surface)); }
    .mais { font-size: .66rem; color: var(--brand); font-weight: 700; background: none; border: 0; cursor: pointer; padding: 0; text-align: left; }
    .duas-colunas { display: grid; grid-template-columns: repeat(auto-fit, minmax(300px, 1fr)); gap: 1rem; }
    .lista { list-style: none; margin: .75rem 0 0; padding: 0; display: flex; flex-direction: column; gap: .5rem; }
    .lista li { padding: .6rem .75rem; border: 1px solid var(--line); border-radius: var(--r-md); display: flex; align-items: center; gap: .75rem; }
    .evento-linha { cursor: pointer; }
    .evento-linha:hover { border-color: var(--brand); background: var(--hover-bg); }
    .link { color: var(--brand); font-weight: 600; white-space: nowrap; }
  `],
})
export class CalendarioComponent {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  readonly diasSemana = DIAS_SEMANA;
  /** Eventos do mes corrente (com contexto de curso, professores e materiais). */
  readonly aulas = signal<EventoCalendario[]>([]);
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

    const porDia = new Map<number, EventoCalendario[]>();
    for (const a of this.aulas()) {
      const d = new Date(a.dataAula);
      if (d.getFullYear() === ano && d.getMonth() === mes) {
        const lista = porDia.get(d.getDate()) ?? [];
        lista.push(a);
        porDia.set(d.getDate(), lista);
      }
    }

    const celulas: { dia: number | null; doMes: boolean; hoje: boolean; aulas: EventoCalendario[] }[] = [];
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
    this.carregar();
  }

  /**
   * Carrega as aulas do mes corrente. A listagem ja traz o contexto (curso,
   * professores, materiais); o mes e filtrado no servidor pelo parametro de/ate.
   */
  carregar(): void {
    this.erro.set(null);
    const ref = this.referencia();
    const de = new Date(ref.getFullYear(), ref.getMonth(), 1).toISOString().slice(0, 10);
    const ate = new Date(ref.getFullYear(), ref.getMonth() + 1, 0).toISOString().slice(0, 10);
    this.api.listarAulas({ de, ate }).subscribe({
      next: (a) => this.aulas.set(a.map((x) => ({
        aulaId: x.id, titulo: x.titulo, dataAula: x.dataAula, classeId: x.classeId,
        classeNome: x.classeNome, projetoId: x.projetoId ?? '', projetoNome: x.projetoNome ?? '',
        projetoCor: x.projetoCor ?? null,
        cargaHoraria: x.cargaHoraria, quantidadeMateriais: x.materiais?.length ?? 0,
        professores: (x.professores ?? []).map((p) => p.nome), paraTurmaInteira: x.paraTurmaInteira,
      }))),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  mover(delta: number): void {
    const r = this.referencia();
    this.referencia.set(new Date(r.getFullYear(), r.getMonth() + delta, 1));
    this.diaSelecionado.set(null);
    this.carregar();
  }

  hoje(): void {
    this.referencia.set(new Date());
    this.diaSelecionado.set(null);
    this.carregar();
  }

  /** Cor do evento = cor do curso (o mesmo codigo visual da vitrine). */
  corDoEvento(a: EventoCalendario): string {
    if (a.projetoCor) return a.projetoCor;
    const semente = a.projetoNome || a.titulo;
    let hash = 0;
    for (const ch of semente) hash = (hash * 31 + ch.charCodeAt(0)) >>> 0;
    return ['#4F46E5', '#0EA5E9', '#059669', '#F97316', '#DB2777', '#7C3AED', '#0891B2', '#65A30D'][hash % 8];
  }

  /** Navega ate a tela de Aulas com a aula aberta (?aulaId&classeId). */
  abrirAula(a: EventoCalendario): void {
    this.router.navigate(['/app/aulas'], {
      queryParams: { aulaId: a.aulaId, classeId: a.classeId },
    });
  }

  selecionarDia(dia: number): void {
    this.diaSelecionado.set(this.diaSelecionado() === dia ? null : dia);
  }

  dataCurta(iso: string): string {
    return new Date(iso).toLocaleDateString('pt-BR', { day: '2-digit', month: 'short' });
  }
}

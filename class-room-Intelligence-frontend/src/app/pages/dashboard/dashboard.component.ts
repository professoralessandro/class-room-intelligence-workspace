import { Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { Dashboard, Decisao } from '../../core/models';

/**
 * Dashboard (CRI-010).
 *
 * Tres perguntas, nesta ordem: "preciso agir agora?" (decisoes), "onde estou
 * perdendo aluno?" (cursos e alunos em risco) e "o que vem por ai?" (proximas
 * aulas). Todo numero e CALCULADO pelo servidor no escopo do usuario -- nada e
 * contado no cliente a partir de listas, que foi o defeito do antigo Inicio.
 *
 * ADMIN convive com dois blocos na mesma tela: os SEUS cursos em destaque e a
 * ESCOLA inteira logo abaixo. Separar as abas evita ler um numero achando que
 * ele e da escola quando e de um professor.
 */
@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [DecimalPipe, RouterLink],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <p class="eyebrow">{{ escopoRotulo() }}</p>
          <h1>Dashboard</h1>
          <p class="muted">O que decidir hoje, com numeros do servidor.</p>
        </div>
        <button class="btn btn-ghost btn-sm" type="button" (click)="carregar()" [disabled]="carregando()">
          {{ carregando() ? 'Atualizando...' : '↻ Atualizar' }}
        </button>
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }

      @if (carregando() && !dados()) {
        <div class="grid">
          <div class="skeleton" style="height:96px"></div>
          <div class="skeleton" style="height:96px"></div>
          <div class="skeleton" style="height:96px"></div>
        </div>
      } @else if (dados(); as d) {

        <!-- ================= DECISOES (o topo da tela e o que fazer) ========= -->
        @if (decisoes().length) {
          <section class="decisoes">
            @for (x of decisoes(); track x.titulo) {
              <article class="card decisao" [class.alta]="x.prioridade === 'ALTA'"
                       [class.media]="x.prioridade === 'MEDIA'">
                <span class="prio" [class]="'prio-' + x.prioridade.toLowerCase()">{{ x.prioridade }}</span>
                <div class="grow">
                  <strong>{{ x.titulo }}</strong>
                  <p class="muted small">{{ x.detalhe }}</p>
                </div>
                <a class="btn btn-ghost btn-sm" [routerLink]="x.rota">{{ x.acao }} →</a>
              </article>
            }
          </section>
        }

        <!-- ================= MEUS CURSOS (professor e admin) ================= -->
        @if (d.professor; as p) {
          <section class="stack">
            <div class="between">
              <div>
                <h2>{{ ehAdmin() ? 'Meus cursos (como professor)' : 'Meus cursos e alunos' }}</h2>
                <p class="muted small">
                  Numeros apenas dos cursos em que voce e dono ou co-atuante -- nao da escola inteira.
                </p>
              </div>
              <span class="muted small">Atualizado {{ hora(d.geradoEm) }}</span>
            </div>

            <div class="kpis">
              <a class="card kpi" routerLink="/app/projetos"><span class="r">Cursos</span><strong>{{ p.quantidadeCursos }}</strong></a>
              <a class="card kpi" routerLink="/app/projetos"><span class="r">Turmas</span><strong>{{ p.turmas }}</strong></a>
              <a class="card kpi" routerLink="/app/alunos"><span class="r">Alunos</span><strong>{{ p.alunos }}</strong></a>
              <a class="card kpi" routerLink="/app/aulas"><span class="r">Aulas</span><strong>{{ p.aulas }}</strong></a>
              <a class="card kpi" routerLink="/app/aulas"><span class="r">Aulas hoje</span><strong>{{ p.aulasHoje }}</strong></a>
              <a class="card kpi" routerLink="/app/calendario"><span class="r">Proximas</span><strong>{{ p.aulasProximas }}</strong></a>
            </div>

            <div class="kpis destaque">
              <div class="card kpi txt"><span class="r">Conclusao das aulas</span>
                <strong>{{ p.conclusao.total > 0 ? ((p.conclusao.concluidas/p.conclusao.total*100) | number:'1.0-1') + '%' : '—' }}</strong>
                <span class="muted small">
                  @if (p.conclusao.total > 0) { {{ p.conclusao.concluidas }} de {{ p.conclusao.total }} aulas com conclusao }
                  @else { Nenhuma aula passada ainda }
                </span>
              </div>
              <div class="card kpi txt"><span class="r">Avaliacao media</span>
                <strong>{{ p.mediaAvaliacao | number:'1.1-1' }} <span class="estrela">★</span></strong>
                <span class="muted small">{{ p.quantidadeAvaliacoes }} avaliacao(oes)</span>
              </div>
              <div class="card kpi txt"><span class="r">Aulas sem consumo</span>
                <strong>{{ p.aulasSemEngajamento }}</strong>
                <span class="muted small">passadas sem conclusao nem comentario</span>
              </div>
              <div class="card kpi txt"><span class="r">Alunos sem progresso</span>
                <strong>{{ p.alunosSemProgresso }}</strong>
                <span class="muted small">com aulas disponiveis e nenhuma concluida</span>
              </div>
            </div>

            <div class="duas-colunas">
              <section class="card">
                <div class="between"><h3>Cursos em risco</h3><a class="small" routerLink="/app/projetos">Ver todos</a></div>
                @if (p.cursos.length === 0) {
                  <p class="muted small">Nenhum curso ainda.</p>
                } @else {
                  <ul class="ranking">
                    @for (c of p.cursos; track c.id) {
                      <li>
                        <div class="grow">
                          <strong class="small">{{ c.nome }}</strong>
                          <span class="muted small">{{ c.quantidadeAlunos }} aluno(s) · {{ c.quantidadeTurmas }} turma(s) · {{ c.quantidadeAulas }} aula(s)</span>
                          <div class="barra" [style.--p]="c.conclusao.percentual + '%'"><span></span></div>
                        </div>
                        <div class="numeros">
                          <span class="badge" [class.badge-danger]="c.aulasSemEngajamento > 0" [class.badge-ok]="c.aulasSemEngajamento === 0">
                            {{ c.aulasSemEngajamento }} sem consumo
                          </span>
                          <span class="muted small">
                            @if (c.conclusao.total > 0) { {{ c.conclusao.percentual | number:'1.0-0' }}% concluido }
                            @else { Sem progresso ainda }
                          </span>
                        </div>
                      </li>
                    }
                  </ul>
                }
              </section>

              <section class="card">
                <div class="between"><h3>Alunos em risco</h3><a class="small" routerLink="/app/alunos">Ver alunos</a></div>
                @if (p.alunosEmRisco.length === 0) {
                  <p class="muted small">Nenhum aluno com pendencia.</p>
                } @else {
                  <ul class="ranking">
                    @for (a of p.alunosEmRisco; track a.id) {
                      <li>
                        <span class="avatar">{{ a.nome.charAt(0) }}</span>
                        <div class="grow">
                          <strong class="small">{{ a.nome }}</strong>
                          <span class="muted small">{{ a.email }}</span>
                          <span class="muted small">{{ a.concluidas }}/{{ a.aulasDisponiveis }} concluidas · {{ a.emAtraso }} em atraso</span>
                          <div class="barra" [style.--p]="a.percentualConclusao + '%'"><span></span></div>
                        </div>
                        @if (a.semProgresso) { <span class="badge badge-danger">Sem progresso</span> }
                        @else if (a.percentualConclusao < 50) { <span class="badge badge-warn">Abaixo de 50%</span> }
                        @else { <span class="badge badge-ok">{{ a.percentualConclusao | number:'1.0-0' }}%</span> }
                      </li>
                    }
                  </ul>
                }
              </section>
            </div>

            <div class="duas-colunas">
              <section class="card">
                <h3>Situacao das aulas passadas</h3>
                @if (totalSituacao(p.situacaoDasAulas) === 0) {
                  <p class="muted small">Ainda nao ha aula passada.</p>
                } @else {
                  <ul class="barras">
                    @for (s of p.situacaoDasAulas; track s.rotulo) {
                      <li>
                        <span class="rotulo">{{ s.rotulo }}</span>
                        <div class="barra" [style.--p]="pct(s.quantidade, totalSituacao(p.situacaoDasAulas)) + '%'"><span></span></div>
                        <strong>{{ s.quantidade }}</strong>
                      </li>
                    }
                  </ul>
                }
              </section>

              <section class="card">
                <div class="between"><h3>Proximas aulas</h3><a class="small" routerLink="/app/calendario">Calendario</a></div>
                @if (p.proximasAulas.length === 0) {
                  <p class="muted small">Nenhuma aula agendada.</p>
                } @else {
                  <ul class="lista">
                    @for (a of p.proximasAulas; track a.id) {
                      <li>
                        <span class="data"><strong>{{ dia(a.dataAula) }}</strong><small>{{ mes(a.dataAula) }}</small></span>
                        <div class="grow">
                          <strong class="small">{{ a.titulo }}</strong>
                          <span class="muted small">{{ a.cursoNome }} · {{ a.classeNome }}</span>
                        </div>
                      </li>
                    }
                  </ul>
                }
              </section>
            </div>
          </section>
        } @else {
          <div class="vazio">Voce ainda nao tem cursos para exibir no painel.</div>
        }

        <!-- ================= ESCOLA (so ADMIN) =============================== -->
        @if (d.escola; as e) {
          <section class="stack escola">
            <div class="between">
              <div>
                <h2>Visao da escola</h2>
                <p class="muted small">Todos os professores, alunos e cursos da plataforma.</p>
              </div>
            </div>

            <div class="kpis">
              <div class="card kpi"><span class="r">Professores</span><strong>{{ e.professores }}</strong></div>
              <div class="card kpi"><span class="r">Alunos</span><strong>{{ e.alunos }}</strong></div>
              <div class="card kpi"><span class="r">Cursos</span><strong>{{ e.quantidadeCursos }}</strong></div>
              <div class="card kpi"><span class="r">Turmas</span><strong>{{ e.turmas }}</strong></div>
              <div class="card kpi"><span class="r">Aulas</span><strong>{{ e.aulas }}</strong></div>
            </div>

            <div class="kpis destaque">
              <div class="card kpi txt"><span class="r">Conclusao geral</span>
                <strong>{{ e.conclusao.total > 0 ? ((e.conclusao.concluidas/e.conclusao.total*100) | number:'1.0-1') + '%' : '—' }}</strong>
                <span class="muted small">
                  @if (e.conclusao.total > 0) { {{ e.conclusao.concluidas }} de {{ e.conclusao.total }} aulas com conclusao }
                  @else { Nenhuma aula passada ainda }
                </span>
              </div>
              <div class="card kpi txt"><span class="r">Avaliacao media</span>
                <strong>{{ e.mediaAvaliacao | number:'1.1-1' }} <span class="estrela">★</span></strong>
                <span class="muted small">na escola inteira</span>
              </div>
              <div class="card kpi txt"><span class="r">Usuarios ativos</span>
                <strong>{{ e.usuariosAtivos }}</strong>
                <span class="muted small">{{ e.usuariosInativos }} inativo(s)</span>
              </div>
              <div class="card kpi txt"><span class="r">Alunos sem curso</span>
                <strong>{{ e.alunosSemCurso }}</strong>
                <span class="muted small">{{ e.alunosSemTelefone }} sem telefone</span>
              </div>
              <div class="card kpi txt"><span class="r">Escritas hoje</span>
                <strong>{{ e.escritasHoje }}</strong>
                <span class="muted small">na trilha de auditoria</span>
              </div>
            </div>

            <div class="duas-colunas">
              <section class="card">
                <h3>Cursos por categoria</h3>
                @if (e.cursosPorCategoria.length === 0) {
                  <p class="muted small">Nenhum curso cadastrado ainda.</p>
                } @else {
                  <ul class="barras">
                    @for (x of e.cursosPorCategoria; track x.rotulo) {
                      <li>
                        <span class="rotulo">{{ x.rotulo }}</span>
                        <div class="barra" [style.--p]="pct(x.quantidade, maxContagem(e.cursosPorCategoria)) + '%'"><span></span></div>
                        <strong>{{ x.quantidade }}</strong>
                      </li>
                    }
                  </ul>
                }
              </section>
              <section class="card">
                <h3>Alunos por curso</h3>
                @if (e.alunosPorCurso.length === 0) {
                  <p class="muted small">Nenhum curso cadastrado ainda.</p>
                } @else {
                  <ul class="barras">
                    @for (x of e.alunosPorCurso; track x.rotulo) {
                      <li>
                        <span class="rotulo">{{ x.rotulo }}</span>
                        <div class="barra" [style.--p]="pct(x.quantidade, maxContagem(e.alunosPorCurso)) + '%'"><span></span></div>
                        <strong>{{ x.quantidade }}</strong>
                      </li>
                    }
                  </ul>
                }
              </section>
            </div>

            <div class="duas-colunas">
              <section class="card">
                <h3>Aulas por professor</h3>
                @if (e.aulasPorProfessor.length === 0) {
                  <p class="muted small">Nenhuma aula publicada ainda -- o ranking aparece quando houver conteudo.</p>
                } @else {
                  <ul class="barras">
                    @for (x of e.aulasPorProfessor; track x.rotulo) {
                      <li>
                        <span class="rotulo">{{ x.rotulo }}</span>
                        <div class="barra" [style.--p]="pct(x.quantidade, maxContagem(e.aulasPorProfessor)) + '%'"><span></span></div>
                        <strong>{{ x.quantidade }}</strong>
                      </li>
                    }
                  </ul>
                }
              </section>
              <section class="card">
                <div class="between"><h3>Ultimas escritas</h3><a class="small" routerLink="/app/usuarios">Usuarios</a></div>
                @if (e.ultimasEscritas.length === 0) {
                  <p class="muted small">Nenhuma escrita registrada.</p>
                } @else {
                  <ul class="lista">
                    @for (l of e.ultimasEscritas; track l.id) {
                      <li>
                        <span class="badge badge-neutral">{{ l.metodo }}</span>
                        <div class="grow">
                          <strong class="small">{{ l.recurso || l.caminho }}</strong>
                          <span class="muted small">{{ l.usuarioEmail || 'anonimo' }} · {{ l.statusCode }}</span>
                        </div>
                        <span class="muted small">{{ hora(l.data) }}</span>
                      </li>
                    }
                  </ul>
                }
              </section>
            </div>
          </section>
        }
      }
    </div>
  `,
  styles: [`
    .eyebrow { font-size: .76rem; font-weight: 700; text-transform: uppercase; letter-spacing: .06em; color: var(--brand); }

    .decisoes { display: flex; flex-direction: column; gap: .6rem; }
    .decisao { display: flex; align-items: center; gap: .9rem; border-left: 4px solid var(--line); }
    .decisao.alta { border-left-color: var(--danger); background: color-mix(in srgb, var(--danger-soft) 45%, var(--surface)); }
    .decisao.media { border-left-color: var(--warn); background: color-mix(in srgb, var(--warn-soft) 35%, var(--surface)); }
    .prio { font-size: .66rem; font-weight: 800; padding: .2rem .45rem; border-radius: var(--r-full); letter-spacing: .04em; }
    .prio-alta { background: var(--danger); color: #fff; }
    .prio-media { background: var(--warn); color: #fff; }
    .prio-baixa { background: var(--neutral-bg); color: var(--ink-2); }

    .kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: .75rem; }
    /* "Meus" (escopo do professor) x "Escola": um divisor e o rotulo da secao
       deixam claro que os mesmos nomes de KPI medem conjuntos DIFERENTES. */
    .escola { border-top: 2px solid var(--line); padding-top: 1.25rem; margin-top: .25rem; }
    .escola h2 { color: var(--brand); }
    .kpi { display: flex; flex-direction: column; gap: .15rem; text-decoration: none; color: inherit; padding: 1rem 1.1rem; }
    .kpi .r { font-size: .72rem; text-transform: uppercase; letter-spacing: .05em; color: var(--ink-3); font-weight: 700; }
    .kpi strong { font-size: 1.7rem; font-weight: 800; letter-spacing: -.02em; line-height: 1.1; }
    .kpi.txt .r { color: var(--brand); }
    .estrela { color: #f59e0b; font-size: 1.1rem; }
    .destaque .kpi.txt { border-color: var(--brand-line); }
    a.kpi:hover { text-decoration: none; box-shadow: var(--shadow-md); transform: translateY(-2px); border-color: var(--card-hover-border); }

    .duas-colunas { display: grid; grid-template-columns: repeat(auto-fit, minmax(320px, 1fr)); gap: 1rem; }
    /* Cards lado a lado crescem juntos; o de "Situacao" cansa de ficar com
       metade vazia quando o outro tem 6 linhas. Alinha ao topo. */
    .duas-colunas > .card { align-self: start; }
    .ranking { list-style: none; margin: .75rem 0 0; padding: 0; display: flex; flex-direction: column; gap: .5rem; }
    .ranking li { display: flex; align-items: center; gap: .65rem; padding: .55rem .65rem; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--soft-bg); }
    .ranking li .grow { display: flex; flex-direction: column; gap: .2rem; min-width: 0; }
    /* Uma linha em cada: o nome de curso longo e o aluno estavam se colando
       ("Aula com VideosCurso") quando os spans ficavam na mesma linha. */
    .ranking li .grow > strong,
    .ranking li .grow > span { display: block; overflow: hidden; text-overflow: ellipsis; }
    .numeros { display: flex; flex-direction: column; align-items: flex-end; gap: .2rem; }
    .avatar { width: 30px; height: 30px; border-radius: var(--r-full); display: grid; place-items: center; background: var(--accent-soft); color: var(--accent-ink); font-weight: 700; font-size: .78rem; flex: 0 0 auto; }

    .barra { height: 6px; border-radius: var(--r-full); background: var(--neutral-bg); overflow: hidden; }
    .barra span { display: block; height: 100%; width: var(--p, 0%); background: var(--brand); }
    .barras { list-style: none; margin: .75rem 0 0; padding: 0; display: flex; flex-direction: column; gap: .5rem; }
    .barras li { display: grid; grid-template-columns: minmax(90px, 38%) 1fr 2.5rem; align-items: center; gap: .6rem; }
    .barras .rotulo { font-size: .8rem; color: var(--ink-2); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .barras strong { text-align: right; font-size: .85rem; }

    .lista { list-style: none; margin: .75rem 0 0; padding: 0; display: flex; flex-direction: column; gap: .45rem; }
    .lista li { display: flex; align-items: center; gap: .6rem; padding: .5rem .65rem; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--soft-bg); }
    /* Uma linha em cada: sem isto o titulo da aula e "Curso · Turma" ficam na
       mesma linha e se colam ("Aula com VideosCurso Video 934352"). O mesmo
       cuidado da lista de ranking. */
    .lista .grow { display: flex; flex-direction: column; min-width: 0; }
    .lista .grow > strong,
    .lista .grow > span { display: block; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .lista .grow > span { margin-top: .1rem; }
    .data { display: flex; flex-direction: column; align-items: center; width: 42px; flex: 0 0 auto; color: var(--brand); }
    .data strong { font-size: 1rem; line-height: 1; }
    .data small { font-size: .62rem; text-transform: uppercase; font-weight: 700; }

    @media (max-width: 640px) {
      .decisao { flex-wrap: wrap; }
      .barras li { grid-template-columns: minmax(70px, 40%) 1fr 2rem; }
    }
  `],
})
export class DashboardComponent {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly dados = signal<Dashboard | null>(null);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);

  readonly ehAdmin = computed(() => this.auth.ehAdmin());
  readonly escopoRotulo = computed(() => this.ehAdmin()
    ? 'ADMIN · escola inteira'
    : 'PROFESSOR · seus cursos');

  /** Decisoes do bloco mais relevante para o perfil: escola (ADMIN) ou professor. */
  readonly decisoes = computed<Decisao[]>(() => {
    const d = this.dados();
    if (!d) return [];
    const admin = d.escola?.decisoes ?? [];
    const prof = d.professor?.decisoes ?? [];
    // ADMIN: a escola manda (ele decide sobre contas e cursos); professor vem depois.
    return this.ehAdmin() ? [...admin, ...prof] : prof;
  });

  constructor() { this.carregar(); }

  carregar(): void {
    this.carregando.set(true);
    this.erro.set(null);
    this.api.obterDashboard().subscribe({
      next: (d) => { this.dados.set(d); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  totalSituacao(lista: { quantidade: number }[]): number {
    return lista.reduce((soma, x) => soma + x.quantidade, 0);
  }

  maxContagem(lista: { quantidade: number }[]): number {
    return Math.max(1, ...lista.map((x) => x.quantidade));
  }

  /** Percentual de uma barra; 0..100, sem divisao por zero. */
  pct(valor: number, total: number): number {
    if (!total) return 0;
    return Math.max(0, Math.min(100, Math.round((valor / total) * 100)));
  }

  hora(iso: string | null | undefined): string {
    return iso ? new Date(iso).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' }) : '';
  }

  dia(iso: string): string { return String(new Date(iso).getDate()).padStart(2, '0'); }
  mes(iso: string): string {
    return ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'][new Date(iso).getMonth()];
  }
}

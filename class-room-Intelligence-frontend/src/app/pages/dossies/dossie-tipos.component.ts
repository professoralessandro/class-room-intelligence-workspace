import { Component, computed, inject, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { mensagemErro } from '../../core/auth.interceptor';
import {
  DossieFormularioSecaoPayload,
  DossieTipo,
  DossieTipoComFormularioPayload,
  Guid,
} from '../../core/models';

/** Item em edicao no construtor do formulario. */
interface ItemForm {
  nome: string;
  descricao: string;
  sugestoes: string;
}

/** Sessao (secao) em edicao no construtor do formulario. */
interface SecaoForm {
  nome: string;
  descricao: string;
  tipo: 'ESCALA' | 'MEDIDAS' | 'REGISTROS';
  itens: ItemForm[];
}

/**
 * TIPOS DE DOSSIE (CRI-013).
 *
 * Tela de gestao dos TIPOS de dossie dentro da rota /app/dossies. Somente
 * ADMIN e PROFESSOR (o servidor responde 403 para ALUNO; a rota ja usa
 * professorGuard).
 *
 * O gestor tem LIBERDADE TOTAL no formulario do tipo: nomeia as SESSOES, o
 * que cada sessao expoe (ESCALA / MEDIDAS / REGISTROS) e os ITENS (nomes,
 * instrucoes e sugestoes de autocomplete). O formulario do tipo VOCAL e
 * protegido: ele e editado na propria dossie -- esta tela NAO altera dossies
 * existentes nem o VOCAL.
 */
@Component({
  selector: 'app-dossie-tipos',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fechar.emit()">← Voltar para Dossies</button>
          <h1 style="margin:.4rem 0 0">Tipos de dossie</h1>
          <p class="muted">Crie novos tipos de dossie e defina as sessoes e os itens de cada um. Os dossies ja existentes nao sao alterados.</p>
        </div>
        <button class="btn btn-primary" type="button" (click)="abrirNovo()">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
          Novo tipo de dossie
        </button>
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok" role="status">{{ aviso() }}</div> }

      <!-- LISTA DE TIPOS -->
      @if (carregando()) {
        <div class="grid">
          <div class="skeleton" style="height:110px"></div>
          <div class="skeleton" style="height:110px"></div>
        </div>
      } @else {
        <div class="grid">
          @for (t of tipos(); track t.id) {
            <article class="card tipo-card">
              <div class="between">
                <div>
                  <h3 style="margin:0">{{ t.nome }}</h3>
                  <span class="muted small">Codigo: {{ t.codigo }} · Categoria do curso: {{ t.categoriaCurso }}</span>
                </div>
                <div class="row wrap">
                  @if (t.codigo === 'VOCAL') {
                    <span class="badge badge-brand">Tipo base</span>
                  } @else if (t.disponivel) {
                    <span class="badge badge-ok">Disponivel</span>
                  } @else {
                    <span class="badge badge-neutral">Sem formulario</span>
                  }
                </div>
              </div>
              @if (t.descricao) { <p class="muted small" style="margin:.35rem 0 0">{{ t.descricao }}</p> }
              <div class="row wrap small muted" style="gap:1rem;margin-top:.5rem">
                <span>{{ t.quantidadeSecoes ?? 0 }} sessao(oes)</span>
                <span>{{ t.quantidadeItens ?? 0 }} item(ns)</span>
                @if (t.tituloDocumento) { <span>Documento: {{ t.tituloDocumento }}</span> }
              </div>
              <div class="row wrap" style="margin-top:.75rem">
                @if (t.codigo === 'VOCAL') {
                  <span class="muted small">O formulario do tipo VOCAL e editado na propria dossie do aluno.</span>
                } @else {
                  <button class="btn btn-ghost btn-sm" type="button" (click)="abrirEdicao(t)">Editar formulario</button>
                }
              </div>
            </article>
          }
        </div>
      }

      <!-- CONSTRUTOR (NOVO / EDITAR) -->
      @if (construtorAberto()) {
        <div class="overlay" (click)="fecharConstrutor()"></div>
        <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-construtor">
          <div class="between">
            <h2 id="titulo-construtor" style="margin:0">{{ editandoId() ? 'Editar formulario do tipo' : 'Novo tipo de dossie' }}</h2>
            <button class="btn btn-ghost btn-sm" type="button" (click)="fecharConstrutor()" aria-label="Fechar">✕</button>
          </div>
          <p class="muted small">
            @if (editandoId()) {
              O formulario atual sera substituido pelo que voce montar aqui. Os dossies ja preenchidos nao sao apagados.
            } @else {
              Defina o tipo e monte as sessoes: os nomes das sessoes e dos itens sao livres.
            }
          </p>

          @if (erroConstrutor()) { <div class="alert alert-erro" role="alert">{{ erroConstrutor() }}</div> }

          <!-- DADOS DO TIPO -->
          <div class="row wrap">
            <label class="campo grow">
              <span>Nome do tipo *</span>
              <input class="input" [ngModel]="nome()" (ngModelChange)="mudarNome($event)"
                     placeholder="Ex.: Dossie de teclado" maxlength="120" />
            </label>
            <label class="campo" style="max-width:190px">
              <span>Codigo *</span>
              <input class="input" [ngModel]="codigo()" (ngModelChange)="codigo.set($event)"
                     [disabled]="!!editandoId()" placeholder="Ex.: TECLADO" maxlength="40" />
            </label>
          </div>
          <div class="row wrap">
            <label class="campo grow">
              <span>Categoria do curso que libera este tipo *</span>
              @if (categorias().length > 0) {
                <select class="select" [ngModel]="categoria()" (ngModelChange)="mudarCategoria($event)">
                  <option value="">Selecione...</option>
                  @for (cat of categorias(); track cat) { <option [value]="cat">{{ cat }}</option> }
                  <option value="__outra">Outra (digitar)...</option>
                </select>
                @if (categoria() === '__outra') {
                  <input class="input" style="margin-top:.35rem" [ngModel]="categoriaOutra()" (ngModelChange)="categoriaOutra.set($event)"
                         placeholder="Ex.: Teclado" maxlength="60" aria-label="Outra categoria de curso" />
                }
              } @else {
                <input class="input" [ngModel]="categoriaOutra()" (ngModelChange)="categoriaOutra.set($event)"
                       placeholder="Ex.: Teclado" maxlength="60" />
              }
            </label>
            <label class="campo grow">
              <span>Titulo do documento</span>
              <input class="input" [ngModel]="tituloDocumento()" (ngModelChange)="tituloDocumento.set($event)"
                     placeholder="Ex.: Ficha de acompanhamento de teclado" maxlength="200" />
            </label>
          </div>
          <label class="campo">
            <span>Descricao (opcional)</span>
            <input class="input" [ngModel]="descricao()" (ngModelChange)="descricao.set($event)" maxlength="300"
                   placeholder="Para quem serve este tipo de dossie" />
          </label>
          <label class="opcao-check">
            <input type="checkbox" [ngModel]="disponivel()" (ngModelChange)="disponivel.set($event)" />
            Disponibilizar no "+ Novo dossie" assim que salvar (precisa de ao menos uma sessao com item)
          </label>

          <hr class="divisor" />
          <div class="between">
            <h3 style="margin:0">Sessoes do dossie</h3>
            <button class="btn btn-ghost btn-sm" type="button" (click)="adicionarSecao()">+ Adicionar sessao</button>
          </div>
          @if (secoes().length === 0) {
            <div class="vazio" style="padding:1rem">
              <strong>Nenhuma sessao</strong>
              Clique em <b>Adicionar sessao</b> e escolha o nome e o que ela expoe.
            </div>
          }

          @for (s of secoes(); track s; let si = $index) {
            <section class="secao-bloco">
              <div class="between">
                <strong>Sessao {{ si + 1 }}</strong>
                <div class="row">
                  <button class="btn btn-ghost btn-sm" type="button" (click)="moverSecao(si, -1)" [disabled]="si === 0" aria-label="Mover sessao para cima">↑</button>
                  <button class="btn btn-ghost btn-sm" type="button" (click)="moverSecao(si, 1)" [disabled]="si === secoes().length - 1" aria-label="Mover sessao para baixo">↓</button>
                  <button class="btn btn-ghost btn-sm" type="button" (click)="removerSecao(si)" aria-label="Remover sessao">✕</button>
                </div>
              </div>
              <div class="row wrap">
                <label class="campo grow">
                  <span>Nome da sessao *</span>
                  <input class="input" [ngModel]="s.nome" (ngModelChange)="editarSecao(si, 'nome', $event)"
                         placeholder="Ex.: 1. Identificacao do aluno" maxlength="150" />
                </label>
                <label class="campo" style="max-width:240px">
                  <span>O que a sessao expoe</span>
                  <select class="select" [ngModel]="s.tipo" (ngModelChange)="editarSecaoTipo(si, $event)">
                    <option value="MEDIDAS">Campos de texto livre</option>
                    <option value="ESCALA">Escala 1 a 5 / N/A</option>
                    <option value="REGISTROS">Registros (grave/aguda)</option>
                  </select>
                </label>
              </div>
              <label class="campo">
                <span>Instrucao da sessao (opcional)</span>
                <input class="input" [ngModel]="s.descricao" (ngModelChange)="editarSecao(si, 'descricao', $event)"
                       placeholder="Texto de apoio que aparece abaixo do titulo" maxlength="1000" />
              </label>

              <div class="itens-cabecalho between">
                <span class="muted small">Itens da sessao ({{ s.itens.length }})</span>
                <button class="btn btn-ghost btn-sm" type="button" (click)="adicionarItem(si)">+ Adicionar item</button>
              </div>
              @for (it of s.itens; track it; let ii = $index) {
                <div class="item-linha">
                  <div class="row wrap">
                    <input class="input grow" [ngModel]="it.nome" (ngModelChange)="editarItem(si, ii, 'nome', $event)"
                           placeholder="Nome do item (ex.: Independencia das maos)" [attr.aria-label]="'Nome do item ' + (ii + 1) + ' da sessao ' + (si + 1)" maxlength="200" />
                    <button class="btn btn-ghost btn-sm" type="button" (click)="moverItem(si, ii, -1)" [disabled]="ii === 0" aria-label="Mover item para cima">↑</button>
                    <button class="btn btn-ghost btn-sm" type="button" (click)="moverItem(si, ii, 1)" [disabled]="ii === s.itens.length - 1" aria-label="Mover item para baixo">↓</button>
                    <button class="btn btn-ghost btn-sm" type="button" (click)="removerItem(si, ii)" aria-label="Remover item">✕</button>
                  </div>
                  <div class="row wrap" style="margin-top:.3rem">
                    <input class="input grow" [ngModel]="it.sugestoes" (ngModelChange)="editarItem(si, ii, 'sugestoes', $event)"
                           placeholder="Sugestoes do autocomplete, separadas por virgula (opcional)" aria-label="Sugestoes do autocomplete" maxlength="2000" />
                    <input class="input grow" [ngModel]="it.descricao" (ngModelChange)="editarItem(si, ii, 'descricao', $event)"
                           placeholder="Instrucao do item (opcional)" aria-label="Instrucao do item" maxlength="1000" />
                  </div>
                </div>
              }
              @if (s.itens.length === 0) {
                <p class="muted small">Esta sessao precisa de ao menos um item.</p>
              }
            </section>
          }

          <div class="row" style="justify-content:flex-end;margin-top:1rem">
            <button class="btn btn-ghost btn-sm" type="button" (click)="fecharConstrutor()">Cancelar</button>
            <button class="btn btn-primary btn-sm" type="button" (click)="salvar()" [disabled]="salvando()">
              {{ salvando() ? 'Salvando...' : (editandoId() ? 'Salvar formulario' : 'Criar tipo de dossie') }}
            </button>
          </div>
        </aside>
      }
    </div>
  `,
  styles: [`
    .tipo-card { display: flex; flex-direction: column; gap: .35rem; }
    .divisor { border: 0; border-top: 1px solid var(--line); margin: .8rem 0; }
    .campo { display: flex; flex-direction: column; gap: .25rem; margin-bottom: .55rem; }
    .campo > span { font-size: .74rem; font-weight: 600; color: var(--ink-2); }
    .campo.grow { flex: 1 1 220px; }
    .opcao-check { display: inline-flex; align-items: center; gap: .45rem; font-size: .84rem; margin: .2rem 0 .4rem; cursor: pointer; }

    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .drawer {
      position: fixed; top: 0; right: 0; height: 100vh; width: min(760px, 100%);
      background: var(--surface); z-index: 50; padding: 1.5rem; overflow-y: auto;
      box-shadow: var(--shadow-lg); display: flex; flex-direction: column; gap: .3rem;
      animation: entrar .18s ease;
    }
    @keyframes entrar { from { transform: translateX(24px); opacity: 0 } to { transform: none; opacity: 1 } }

    .secao-bloco {
      border: 1px solid var(--line); border-radius: var(--r-md); padding: .7rem .8rem;
      margin: .55rem 0; background: var(--canvas);
    }
    .itens-cabecalho { margin: .5rem 0 .35rem; }
    .item-linha { background: var(--surface); border: 1px dashed var(--line); border-radius: var(--r-sm); padding: .45rem; margin-bottom: .4rem; }
    .item-linha .input { font-size: .82rem; padding: .35rem .5rem; }

    @media (max-width: 640px) { .drawer { padding: 1rem; } }
  `],
})
export class DossieTiposComponent {
  private readonly api = inject(ApiService);

  /** Fecha a tela de tipos e volta para a lista de dossies. */
  readonly fechar = output<void>();
  /** Avisa que um tipo foi criado/alterado (a lista de dossies pode recarregar). */
  readonly atualizado = output<void>();

  readonly tipos = signal<DossieTipo[]>([]);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly categorias = signal<string[]>([]);

  // construtor
  readonly construtorAberto = signal(false);
  readonly editandoId = signal<Guid | null>(null);
  readonly salvando = signal(false);
  readonly erroConstrutor = signal<string | null>(null);

  readonly nome = signal('');
  readonly codigo = signal('');
  readonly categoria = signal('');
  readonly categoriaOutra = signal('');
  readonly tituloDocumento = signal('');
  readonly descricao = signal('');
  readonly disponivel = signal(true);
  readonly secoes = signal<SecaoForm[]>([]);

  readonly categoriaFinal = computed(() => {
    const c = this.categoria();
    return c === '__outra' ? this.categoriaOutra().trim() : c.trim();
  });

  constructor() {
    this.carregar();
    this.api.listarCategoriasConhecidas().subscribe({
      next: (c) => this.categorias.set(c),
      error: () => { /* sem lista o select cai para o texto livre */ },
    });
  }

  carregar(): void {
    this.carregando.set(true);
    this.api.listarTiposDossie(false).subscribe({
      next: (t) => { this.tipos.set(t); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  // ---------------- construtor: dados do tipo ----------------

  abrirNovo(): void {
    this.editandoId.set(null);
    this.erroConstrutor.set(null);
    this.nome.set('');
    this.codigo.set('');
    this.categoria.set('');
    this.categoriaOutra.set('');
    this.tituloDocumento.set('');
    this.descricao.set('');
    this.disponivel.set(true);
    this.secoes.set([this.novaSecaoVazia()]);
    this.construtorAberto.set(true);
  }

  /** Edita o formulario de um tipo existente (o VOCAL nao passa por aqui). */
  abrirEdicao(t: DossieTipo): void {
    this.editandoId.set(t.id);
    this.erroConstrutor.set(null);
    this.nome.set(t.nome);
    this.codigo.set(t.codigo);
    const conhecida = this.categorias().includes(t.categoriaCurso);
    this.categoria.set(conhecida ? t.categoriaCurso : (this.categorias().length > 0 ? '__outra' : ''));
    this.categoriaOutra.set(conhecida ? '' : t.categoriaCurso);
    this.tituloDocumento.set(t.tituloDocumento ?? '');
    this.descricao.set(t.descricao ?? '');
    this.disponivel.set(t.disponivel);
    this.secoes.set([]);
    this.construtorAberto.set(true);

    this.api.obterCatalogoDossie(t.id).subscribe({
      next: (cat) => {
        this.secoes.set(cat.secoes.map((s) => ({
          nome: s.nome,
          descricao: s.descricao ?? '',
          tipo: (s.tipo === 'ESCALA' || s.tipo === 'REGISTROS' ? s.tipo : 'MEDIDAS') as SecaoForm['tipo'],
          itens: s.itens.map((i) => ({
            nome: i.nome,
            descricao: i.descricao ?? '',
            sugestoes: (i.sugestoes ?? []).join(', '),
          })),
        })));
      },
      error: (e) => this.erroConstrutor.set(mensagemErro(e)),
    });
  }

  fecharConstrutor(): void {
    this.construtorAberto.set(false);
  }

  mudarNome(valor: string): void {
    this.nome.set(valor);
    // No tipo NOVO o codigo acompanha o nome ate o gestor editar o codigo.
    if (!this.editandoId()) this.codigo.set(this.codigoDe(valor));
  }

  mudarCategoria(valor: string): void {
    this.categoria.set(valor);
    if (valor !== '__outra') this.categoriaOutra.set('');
  }

  private codigoDe(nome: string): string {
    return (nome || '')
      .normalize('NFD').replace(/[\u0300-\u036f]/g, '')
      .toUpperCase().replace(/[^A-Z0-9]+/g, '_').replace(/^_+|_+$/g, '')
      .slice(0, 40);
  }

  // ---------------- construtor: sessoes e itens ----------------

  private novaSecaoVazia(): SecaoForm {
    return { nome: '', descricao: '', tipo: 'MEDIDAS', itens: [this.novoItemVazio()] };
  }

  private novoItemVazio(): ItemForm {
    return { nome: '', descricao: '', sugestoes: '' };
  }

  adicionarSecao(): void {
    this.secoes.update((l) => [...l, this.novaSecaoVazia()]);
  }

  removerSecao(i: number): void {
    this.secoes.update((l) => l.filter((_, idx) => idx !== i));
  }

  moverSecao(i: number, delta: number): void {
    this.secoes.update((l) => {
      const j = i + delta;
      if (j < 0 || j >= l.length) return l;
      const copia = [...l];
      [copia[i], copia[j]] = [copia[j], copia[i]];
      return copia;
    });
  }

  editarSecao(i: number, campo: 'nome' | 'descricao', valor: string): void {
    this.secoes.update((l) => l.map((s, idx) => (idx === i ? { ...s, [campo]: valor } : s)));
  }

  editarSecaoTipo(i: number, tipo: SecaoForm['tipo']): void {
    this.secoes.update((l) => l.map((s, idx) => (idx === i ? { ...s, tipo } : s)));
  }

  adicionarItem(si: number): void {
    this.secoes.update((l) => l.map((s, idx) => (idx === si ? { ...s, itens: [...s.itens, this.novoItemVazio()] } : s)));
  }

  removerItem(si: number, ii: number): void {
    this.secoes.update((l) => l.map((s, idx) =>
      idx === si ? { ...s, itens: s.itens.filter((_, j) => j !== ii) } : s));
  }

  moverItem(si: number, ii: number, delta: number): void {
    this.secoes.update((l) => l.map((s, idx) => {
      if (idx !== si) return s;
      const j = ii + delta;
      if (j < 0 || j >= s.itens.length) return s;
      const itens = [...s.itens];
      [itens[ii], itens[j]] = [itens[j], itens[ii]];
      return { ...s, itens };
    }));
  }

  editarItem(si: number, ii: number, campo: keyof ItemForm, valor: string): void {
    this.secoes.update((l) => l.map((s, idx) => {
      if (idx !== si) return s;
      return { ...s, itens: s.itens.map((it, j) => (j === ii ? { ...it, [campo]: valor } : it)) };
    }));
  }

  // ---------------- salvar ----------------

  private validar(): string | null {
    if (!this.nome().trim()) return 'Informe o nome do tipo de dossie.';
    if (!this.codigo().trim()) return 'Informe o codigo do tipo de dossie.';
    if (!this.categoriaFinal()) return 'Escolha a categoria do curso que libera este tipo.';
    if (this.secoes().length === 0) return 'Adicione ao menos uma sessao ao dossie.';
    for (let i = 0; i < this.secoes().length; i++) {
      const s = this.secoes()[i];
      if (!s.nome.trim()) return `A sessao ${i + 1} precisa de um nome.`;
      if (s.itens.length === 0) return `A sessao "${s.nome}" precisa de ao menos um item.`;
      if (s.itens.some((it) => !it.nome.trim())) return `Ha um item sem nome na sessao "${s.nome}".`;
    }
    return null;
  }

  salvar(): void {
    const problema = this.validar();
    if (problema) { this.erroConstrutor.set(problema); return; }

    const secoesPayload: DossieFormularioSecaoPayload[] = this.secoes().map((s) => ({
      nome: s.nome.trim(),
      descricao: s.descricao.trim() || null,
      tipo: s.tipo,
      itens: s.itens.map((it) => ({
        nome: it.nome.trim(),
        descricao: it.descricao.trim() || null,
        sugestoes: it.sugestoes.trim() || null,
      })),
    }));

    this.salvando.set(true);
    this.erroConstrutor.set(null);

    const id = this.editandoId();
    if (id) {
      this.api.salvarFormularioDossieTipo(id, secoesPayload).subscribe({
        next: () => this.concluir('Formulario do tipo atualizado.'),
        error: (e) => { this.salvando.set(false); this.erroConstrutor.set(mensagemErro(e)); },
      });
      return;
    }

    const payload: DossieTipoComFormularioPayload = {
      codigo: this.codigo().trim(),
      nome: this.nome().trim(),
      tituloDocumento: this.tituloDocumento().trim() || null,
      descricao: this.descricao().trim() || null,
      categoriaCurso: this.categoriaFinal(),
      disponivel: this.disponivel(),
      secoes: secoesPayload,
    };
    this.api.criarTipoDossieComFormulario(payload).subscribe({
      next: (t) => this.concluir(`Tipo "${t.nome}" criado com ${t.quantidadeSecoes ?? 0} sessao(oes).`),
      error: (e) => { this.salvando.set(false); this.erroConstrutor.set(mensagemErro(e)); },
    });
  }

  private concluir(mensagem: string): void {
    this.salvando.set(false);
    this.construtorAberto.set(false);
    this.aviso.set(mensagem);
    this.carregar();
    this.atualizado.emit();
  }
}

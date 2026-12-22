import { Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';

/**
 * Campo de texto com AUTOCOMPLETE (combobox ARIA).
 *
 * Usado em TODO campo do dossie que ja tem uma lista de sugestoes: o usuario
 * pode PESQUISAR (digitando) e escolher na lista, ou digitar um valor novo
 * (texto livre). A lista e filtrada sem caixa exata/accent-insensitive: o
 * filtro suporta o tema do usuario nao saber a grafia exata.
 *
 * Acessibilidade (combobox):
 *   role="combobox", aria-expanded, aria-controls, aria-activedescendant,
 *   lista com role="listbox"/"option", setas ↑ ↓, Enter escolhe, Esc fecha.
 *
 * Controles:
 *   [valor]    signal de entrada (texto atual)
 *   (valorChange) notifica a cada digitacao/escolha
 *   [opcoes]   sugestoes (pode ser vazio -> campo vira texto livre)
 *   [placeholder], [ariaLabel], [id]
 */
@Component({
  selector: 'app-autocomplete-input',
  standalone: true,
  template: `
    <div class="ac">
      <input
        #caixa
        class="input ac-input"
        type="text"
        [value]="valor()"
        (input)="aoDigitar($event)"
        (focus)="abrir()"
        (blur)="aoSair()"
        (keydown)="tecla($event)"
        [attr.placeholder]="placeholder()"
        [attr.aria-label]="ariaLabel() || null"
        [attr.id]="id() || null"
        role="combobox"
        aria-autocomplete="list"
        aria-haspopup="listbox"
        [attr.aria-expanded]="aberto()"
        [attr.aria-controls]="listaId()"
        [attr.aria-activedescendant]="ativo() >= 0 ? listaId() + '-' + ativo() : null"
        autocomplete="off"
        spellcheck="false"
      />
      @if (aberto() && filtradas().length > 0) {
        <ul class="ac-lista" role="listbox" [id]="listaId()" [attr.aria-label]="ariaLabel() || 'Sugestoes'">
          @for (opcao of filtradas(); track opcao; let i = $index) {
            <li
              role="option"
              [id]="listaId() + '-' + i"
              [attr.aria-selected]="i === ativo()"
              [class.ativo]="i === ativo()"
              (mousedown)="escolher($event, opcao)"
            >{{ opcao }}</li>
          }
        </ul>
      }
    </div>
  `,
  styles: [`
    .ac { position: relative; }
    .ac-input { padding-right: .75rem; }
    .ac-lista {
      position: absolute; z-index: 60; left: 0; right: 0; top: calc(100% + .25rem);
      margin: 0; padding: .25rem; list-style: none; max-height: 220px; overflow-y: auto;
      background: var(--surface); border: 1px solid var(--line); border-radius: var(--r-md);
      box-shadow: var(--shadow-lg);
    }
    .ac-lista li {
      padding: .4rem .55rem; border-radius: var(--r-sm); font-size: .86rem; cursor: pointer;
      color: var(--ink-2);
    }
    .ac-lista li:hover, .ac-lista li.ativo { background: var(--brand-soft); color: var(--brand); }
  `],
})
export class AutocompleteInputComponent {
  private readonly host = inject(ElementRef<HTMLElement>);

  readonly valor = input<string>('');
  readonly opcoes = input<string[]>([]);
  readonly placeholder = input<string>('');
  readonly ariaLabel = input<string>('');
  readonly id = input<string>('');
  readonly valorChange = output<string>();

  readonly aberto = signal(false);
  readonly ativo = signal(-1);

  private readonly sequencia = Math.random().toString(36).slice(2, 8);
  readonly listaId = computed(() => `ac-${this.sequencia}-lista`);

  /** Sugestoes que contem o texto digitado (sem caixa/acentos). */
  readonly filtradas = computed(() => {
    const termo = this.normalizar(this.valor() || '');
    const todas = this.opcoes() || [];
    if (!termo) return todas;
    return todas.filter((o) => this.normalizar(o).includes(termo));
  });

  private normalizar(v: string): string {
    return (v || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();
  }

  abrir(): void {
    if ((this.opcoes() || []).length > 0) this.aberto.set(true);
  }

  aoDigitar(e: Event): void {
    const texto = (e.target as HTMLInputElement).value;
    this.valorChange.emit(texto);
    this.ativo.set(-1);
    this.aberto.set(true);
  }

  escolher(e: Event, opcao: string): void {
    e.preventDefault();          // nao tira o foco do input antes de confirmar
    this.valorChange.emit(opcao);
    this.aberto.set(false);
    this.ativo.set(-1);
  }

  aoSair(): void {
    // Fecha com pequeno atraso: o mousedown da opcao precisa chegar antes.
    setTimeout(() => this.aberto.set(false), 120);
  }

  tecla(e: KeyboardEvent): void {
    const lista = this.filtradas();
    if (e.key === 'ArrowDown') {
      if (!this.aberto()) this.aberto.set(true);
      if (lista.length > 0) { e.preventDefault(); this.ativo.update((i) => (i + 1) % lista.length); }
    } else if (e.key === 'ArrowUp') {
      if (lista.length > 0) { e.preventDefault(); this.ativo.update((i) => (i <= 0 ? lista.length - 1 : i - 1)); }
    } else if (e.key === 'Enter') {
      if (this.aberto() && this.ativo() >= 0 && lista[this.ativo()] !== undefined) {
        e.preventDefault();
        this.valorChange.emit(lista[this.ativo()]);
        this.aberto.set(false);
        this.ativo.set(-1);
      }
    } else if (e.key === 'Escape') {
      this.aberto.set(false);
      this.ativo.set(-1);
    }
  }
}

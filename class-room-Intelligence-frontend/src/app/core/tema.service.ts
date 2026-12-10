import { DOCUMENT } from '@angular/common';
import { Injectable, computed, effect, inject, signal } from '@angular/core';

/** O que o usuario escolheu. 'sistema' segue o tema do SO/navegador. */
export type PreferenciaTema = 'claro' | 'escuro' | 'sistema';
/** O que esta valendo agora (nunca 'sistema'). */
export type TemaAplicado = 'light' | 'dark';

const CHAVE = 'cri.tema';

/**
 * Tema claro/escuro (CRI-008).
 *
 * Tres estados: claro, escuro e "sistema". O "sistema" nao e um tema -- e uma
 * REGRA ("siga o aparelho"), que precisa reagir quando o SO troca de tema as
 * 18h. Por isso o service escuta `prefers-color-scheme` em vez de decidir uma
 * unica vez no boot.
 *
 * A aplicacao do tema e um unico atributo (`html[data-theme]`); TODO o visual
 * mora nos tokens do styles.css. Componente nenhum sabe que o tema existe.
 *
 * O index.html tem o mesmo calculo em script inline: ele roda ANTES do Angular
 * e evita o flash branco. Se a regra mudar aqui, mude la tambem.
 */
@Injectable({ providedIn: 'root' })
export class TemaService {
  private readonly doc = inject(DOCUMENT);

  /** Preferencia salva (ou 'sistema' quando nunca escolheu). */
  readonly preferencia = signal<PreferenciaTema>(this.lerPreferencia());

  /** Se o aparelho esta no escuro agora (reage a mudanca do SO). */
  private readonly sistemaEscuro = signal(this.mediaQuery?.matches ?? false);

  /** O tema efetivamente pintado na tela. */
  readonly aplicado = computed<TemaAplicado>(() => {
    const escolha = this.preferencia();
    if (escolha === 'sistema') return this.sistemaEscuro() ? 'dark' : 'light';
    return escolha === 'escuro' ? 'dark' : 'light';
  });

  readonly ehEscuro = computed(() => this.aplicado() === 'dark');

  constructor() {
    // Reage ao SO. `addEventListener` com bind no signal: quando o usuario troca
    // para o escuro no Windows as 18h, a tela acompanha sem recarregar.
    this.mediaQuery?.addEventListener('change', (e) => this.sistemaEscuro.set(e.matches));

    // Um efeito so escreve no DOM e no storage: qualquer caminho que mude a
    // preferencia (botao, outro service) fica consistente.
    effect(() => {
      const aplicado = this.aplicado();
      this.doc.documentElement.dataset['theme'] = aplicado;

      // Atualiza a barra do navegador (mobile) com a cor do topo do tema.
      const meta = this.doc.querySelector('meta[name="theme-color"]');
      if (meta) meta.setAttribute('content', aplicado === 'dark' ? '#0e1117' : '#4f46e5');
    });

    effect(() => {
      try {
        localStorage.setItem(CHAVE, this.preferencia());
      } catch {
        /* modo privado / storage cheio: o tema vale so nesta sessao */
      }
    });
  }

  /** Alterna claro <-> escuro (saindo de 'sistema' fixa a escolha do usuario). */
  alternar(): void {
    this.preferencia.set(this.ehEscuro() ? 'claro' : 'escuro');
  }

  /** Escolha explicita, inclusive voltar a seguir o sistema. */
  definir(preferencia: PreferenciaTema): void {
    this.preferencia.set(preferencia);
  }

  private get mediaQuery(): MediaQueryList | null {
    const win = this.doc.defaultView;
    return win?.matchMedia ? win.matchMedia('(prefers-color-scheme: dark)') : null;
  }

  private lerPreferencia(): PreferenciaTema {
    try {
      const salvo = localStorage.getItem(CHAVE);
      return salvo === 'claro' || salvo === 'escuro' ? salvo : 'sistema';
    } catch {
      return 'sistema';
    }
  }
}

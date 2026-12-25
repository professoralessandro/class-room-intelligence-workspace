import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { AuthService } from '../../core/auth.service';
import {
  DossieAlunoDisponibilidade,
  DossieCatalogo,
  DossieItem,
  DossieOpcao,
  DossieRespostaPayload,
  DossieResumo,
  DossieSecao,
  DossieSessao,
  DossieTipo,
  DossieTipoSecao,
  DossieVocal,
  DossieVocalPayload,
  Guid,
} from '../../core/models';
import { AutocompleteInputComponent } from '../../shared/autocomplete-input.component';
import { DossieTiposComponent } from './dossie-tipos.component';

/** Tipo de conjunto de uma secao: escala 1..5/N/A, valor livre ou registro (grave/aguda). */
type Modo = 'escala' | 'medidas' | 'registros';

/**
 * DOSSIE VOCAL (CRI-012).
 *
 * Area do gestor (ADMIN/PROFESSOR) para o formulario de acompanhamento e
 * evolucao vocal do aluno de CANTO. O visual segue a Ficha de Evolucao Vocal,
 * mas o CONTEUDO E DINAMICO:
 *
 *  - o CATALOGO (secoes, parametros e conjuntos/colunas) vem da API e pode ser
 *    editado na tela (adicionar/remover parametro, conjunto e secao);
 *  - TODOS os campos com lista de sugestoes usam AUTOCOMPLETE (combobox): o
 *    usuario pesquisa, escolhe ou digita um valor novo;
 *  - a GRADE e celula-a-celula (linha = parametro, coluna = conjunto);
 *  - o documento NAO e do aluno: a rota e do gestor e o servidor -> 403 para ALUNO.
 *
 * O botao "Baixar PDF" usa a impressao do navegador (Salvar como PDF), sem
 * dependencia externa: o layout de impressao (tela) ja sai limpo em A4.
 */
@Component({
  selector: 'app-dossies',
  standalone: true,
  imports: [FormsModule, AutocompleteInputComponent, DossieTiposComponent],
  template: `
    <div class="stack dossie-pagina">
      @if (!verTipos()) {
      <header class="between no-print">
        <div>
          <h1>Dossie</h1>
          <p class="muted">Formularios de acompanhamento do aluno. Documento interno: o aluno nao visualiza.</p>
        </div>
        <div class="row wrap">
          <button class="btn btn-ghost" type="button" (click)="abrirTipos()">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 6h16M4 12h16M4 18h10"/><circle cx="19" cy="18" r="2"/></svg>
            Tipos de dossie
          </button>
          <button class="btn btn-primary" type="button" (click)="abrirNovo()">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
            Novo dossie
          </button>
        </div>
      </header>
      }

      @if (verTipos()) {
        <app-dossie-tipos (fechar)="fecharTipos()" (atualizado)="aoAtualizarTipos()" />
      } @else {
      @if (erro()) { <div class="alert alert-erro no-print" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok no-print" role="status">{{ aviso() }}</div> }

      <!-- LISTAGEM -->
      @if (!dossie()) {
        @if (carregando()) {
          <div class="grid">
            <div class="skeleton" style="height:92px"></div>
            <div class="skeleton" style="height:92px"></div>
          </div>
        } @else if (dossies().length === 0) {
          <div class="vazio">
            <strong>Nenhum dossie</strong>
            Clique em <b>Novo dossie</b> e escolha um aluno. As opcoes de dossie aparecem conforme os cursos dele.
          </div>
        } @else {
          <div class="grid">
            @for (d of dossies(); track d.id) {
              <article class="card card-hover dossie-card" (click)="abrir(d.id)" tabindex="0"
                       (keydown.enter)="abrir(d.id)" role="button">
                <div class="between">
                  <div>
                    <h3>{{ d.alunoNome }}</h3>
                    <span class="muted small">{{ d.projetoNome }}</span>
                  </div>
                  <span class="badge badge-brand">{{ d.tipoNome || 'Dossie' }}</span>
                </div>
                <div class="row wrap small muted dossie-meta">
                  @if (d.classificacaoVocal) { <span>Classificacao: {{ d.classificacaoVocal }}</span> }
                  <span>{{ d.quantidadeSessoes }} sessao(oes)</span>
                  @if (d.atualizadoEm) { <span>Atualizado em {{ dataCurta(d.atualizadoEm) }}</span> }
                </div>
              </article>
            }
          </div>
        }
      }

      <!-- DOSSIE ABERTO -->
      @if (dossie(); as d) {
        @if (catalogo(); as cat) {
          <div class="between dossie-acoes no-print">
            <button class="btn btn-ghost btn-sm" type="button" (click)="fechar()">← Voltar</button>
            <div class="row wrap">
              <button class="btn btn-ghost btn-sm" type="button" (click)="editorAberto.set(!editorAberto())">
                ⚙ Editar formulario (secoes, parametros e colunas)
              </button>
              <button class="btn btn-ghost btn-sm" type="button" (click)="imprimir()">
                <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 9V2h12v7"/><path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2"/><rect x="6" y="14" width="12" height="8"/></svg>
                Baixar PDF
              </button>
              <button class="btn btn-primary btn-sm" type="button" (click)="salvar()" [disabled]="salvando()">
                {{ salvando() ? 'Salvando...' : 'Salvar dossie' }}
              </button>
            </div>
          </div>

          @if (editorAberto()) {
            <section class="card editor no-print" aria-label="Editar formulario do dossie">
              <div class="between">
                <h2 style="margin:0">Editar formulario</h2>
                <span class="muted small">O que voce alterar aqui vale para todos os dossies.</span>
              </div>

              <!-- COLUNAS (CONJUNTOS) -->
              <h4 class="editor-titulo">Colunas da grade (conjuntos de parametros)</h4>
              <div class="chips">
                @for (c of cat.conjuntos; track c.id) {
                  <span class="chip-edit">
                    {{ c.nome }}
                    <button type="button" class="chip-x" (click)="removerConjunto(c.id)" aria-label="Remover coluna {{ c.nome }}">✕</button>
                  </span>
                }
              </div>
              <form class="row" (ngSubmit)="adicionarConjunto()">
                <input class="input" style="max-width:260px" name="novoConjunto" [(ngModel)]="novoConjunto"
                       placeholder="Nova coluna (ex.: 120 dias)" aria-label="Nova coluna da grade" />
                <button class="btn btn-ghost btn-sm" type="submit" [disabled]="!novoConjunto.trim()">Adicionar coluna</button>
              </form>

              <!-- SECOES E PARAMETROS -->
              <h4 class="editor-titulo">Secoes e parametros</h4>
              @for (s of cat.secoes; track s.id) {
                <div class="secao-edit">
                  <div class="between">
                    <strong>{{ s.nome }}</strong>
                    <button class="btn btn-ghost btn-sm" type="button" (click)="removerSecao(s)">Remover secao</button>
                  </div>
                  <div class="chips" style="margin:.4rem 0">
                    @for (i of s.itens; track i.id) {
                      <span class="chip-edit">
                        {{ i.nome }}
                        <button type="button" class="chip-x" (click)="removerItem(i)" aria-label="Remover parametro {{ i.nome }}">✕</button>
                      </span>
                    }
                  </div>
                  <form class="row" (ngSubmit)="adicionarItem(s)">
                    <input class="input" style="max-width:260px" name="novoItem" [ngModel]="novoParametro()" (ngModelChange)="novoParametro.set($event)"
                           placeholder="Novo parametro (ex.: Vibrato controlado)" [attr.aria-label]="'Novo parametro em ' + s.nome" />
                    <input class="input" style="max-width:260px" name="sugestoes" [ngModel]="novasSugestoes()" (ngModelChange)="novasSugestoes.set($event)"
                           placeholder="Sugestoes (separadas por virgula)" [attr.aria-label]="'Sugestoes do autocomplete de ' + s.nome" />
                    <button class="btn btn-ghost btn-sm" type="submit" [disabled]="!novoParametro().trim()">Adicionar parametro</button>
                  </form>
                </div>
              }
              <form class="row wrap" (ngSubmit)="adicionarSecao()">
                <input class="input" style="max-width:260px" name="novaSecao" [ngModel]="novaSecao()" (ngModelChange)="novaSecao.set($event)"
                       placeholder="Nova secao (ex.: 7. Repertorio)" aria-label="Nova secao" />
                <select class="select" style="max-width:220px" name="tipoSecao" [ngModel]="tipoSecao()" (ngModelChange)="tipoSecao.set($event)" aria-label="Tipo da secao">
                  <option value="MEDIDAS">Grade de valores (texto)</option>
                  <option value="ESCALA">Escala 1 a 5 / N/A</option>
                  <option value="REGISTROS">Registros (grave/aguda)</option>
                </select>
                <button class="btn btn-ghost btn-sm" type="submit" [disabled]="!novaSecao().trim()">Adicionar secao</button>
              </form>
            </section>
          }

          <!-- DOCUMENTO (IMPRESSAO) -->
          <article class="doc">
            <header class="doc-topo">
              <h2 class="doc-titulo">{{ d.tituloDocumento || 'Ficha de acompanhamento' }}</h2>
              <p class="doc-sub">Class Room Intelligence · {{ d.projetoNome }}</p>
              <p class="muted small">{{ d.alunoNome }} · {{ d.alunoEmail }}</p>
            </header>

            <!-- 1. IDENTIFICACAO -->
            <section class="doc-secao">
              <h3>1. Identificacao do cantor</h3>
              <div class="campos-grade">
                <label class="campo">
                  <span>Nome</span>
                  <input class="input" [ngModel]="cab().nome" (ngModelChange)="atualizarCab('nome', $event)" />
                </label>
                <label class="campo campo-curto">
                  <span>Idade</span>
                  <input class="input" [ngModel]="cab().idade" (ngModelChange)="atualizarCab('idade', $event)" maxlength="10" />
                </label>
                <label class="campo">
                  <span>Data da avaliacao</span>
                  <input class="input" type="date" [ngModel]="cab().dataAvaliacao" (ngModelChange)="atualizarCab('dataAvaliacao', $event)" />
                </label>
                <label class="campo">
                  <span>Experiencia musical</span>
                  <app-autocomplete-input [valor]="cab().experienciaMusical || ''" (valorChange)="atualizarCab('experienciaMusical', $event)"
                    [opcoes]="sugestoesExperiencia" ariaLabel="Experiencia musical" placeholder="Ex.: Coral por 2 anos" />
                </label>
                <label class="campo">
                  <span>Estilo musical</span>
                  <app-autocomplete-input [valor]="cab().estiloMusical || ''" (valorChange)="atualizarCab('estiloMusical', $event)"
                    [opcoes]="sugestoesEstilo" ariaLabel="Estilo musical" placeholder="Ex.: MPB, Pop, Gospel" />
                </label>
              </div>
              <label class="campo">
                <span>Dificuldade relatada</span>
                <textarea class="textarea" rows="2" [ngModel]="cab().dificuldadeRelatada" (ngModelChange)="atualizarCab('dificuldadeRelatada', $event)"></textarea>
              </label>
              <label class="campo">
                <span>Objetivos vocais</span>
                <textarea class="textarea" rows="2" [ngModel]="cab().objetivosVocais" (ngModelChange)="atualizarCab('objetivosVocais', $event)"></textarea>
              </label>

              <h4>Classificacao vocal (hipotese pedagogica)</h4>
              <div class="opcoes-vocal">
                @for (op of cat.classificacoesVocais; track op) {
                  <label class="opcao-vocal" [class.marcada]="classificacaoSelecionada(op)">
                    <input type="radio" name="classificacao" [checked]="classificacaoSelecionada(op)" (change)="escolherClassificacao(op)" />
                    {{ op }}
                  </label>
                }
                <label class="opcao-vocal" [class.marcada]="ehOutraClassificacao()">
                  <input type="radio" name="classificacao" [checked]="ehOutraClassificacao()" (change)="escolherClassificacao('__outra')" />
                  Outra:
                </label>
                @if (ehOutraClassificacao()) {
                  <input class="input" style="max-width:220px" [ngModel]="cab().classificacaoVocalOutra" (ngModelChange)="atualizarCab('classificacaoVocalOutra', $event)" placeholder="Classificacao" aria-label="Outra classificacao vocal" />
                }
              </div>
              <label class="campo">
                <span>Timbre e zonas de passagem observadas</span>
                <app-autocomplete-input [valor]="cab().timbrePassagem || ''" (valorChange)="atualizarCab('timbrePassagem', $event)"
                  [opcoes]="sugestoesTimbre" ariaLabel="Timbre e zonas de passagem" placeholder="Ex.: timbre claro; passagem em E4" />
              </label>
              <p class="doc-nota">Nao classificar apenas pela extensao: considerar tessitura, timbre e zonas de passagem.</p>
            </section>

            <!-- SECOES DINAMICAS DA GRADE -->
            @for (sec of secoesDaGrade(); track sec.id) {
              <section class="doc-secao">
                <h3>{{ sec.nome }}</h3>
                @if (sec.descricao) { <p class="doc-nota">{{ sec.descricao }}</p> }
                <div class="tabela-wrap">
                  <table class="grade">
                    <thead>
                      <tr>
                        <th class="col-param">Parametro</th>
                        @for (c of cat.conjuntos; track c.id) { <th>{{ c.nome }}</th> }
                      </tr>
                    </thead>
                    <tbody>
                      @for (item of sec.itens; track item.id) {
                        <tr>
                          <th scope="row">{{ item.nome }}</th>
                          @for (c of cat.conjuntos; track c.id) {
                            <td>
                              <app-autocomplete-input
                                [valor]="celula(sec.id, item.id, c.id)"
                                (valorChange)="definirCelula(sec, item, c.id, $event)"
                                [opcoes]="sugestoesDaCelula(sec, item)"
                                [ariaLabel]="item.nome + ' - ' + c.nome"
                                placeholder="—" />
                            </td>
                          }
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>

              </section>
            }
            @if (secoesDaGrade().length > 0) {
              <div class="datas-reavaliacao">
                <span class="muted small">Datas das reavaliacoes:</span>
                <label class="campo-inline">30 dias <input class="input" type="date" [ngModel]="cab().reavaliacao30" (ngModelChange)="atualizarCab('reavaliacao30', $event)" /></label>
                <label class="campo-inline">60 dias <input class="input" type="date" [ngModel]="cab().reavaliacao60" (ngModelChange)="atualizarCab('reavaliacao60', $event)" /></label>
                <label class="campo-inline">90 dias <input class="input" type="date" [ngModel]="cab().reavaliacao90" (ngModelChange)="atualizarCab('reavaliacao90', $event)" /></label>
              </div>
            }

            <!-- 4. AUTOAVALIACAO -->
            <section class="doc-secao">
              <h3>4. Autoavaliacao do cantor</h3>
              <p class="doc-nota">Resposta / observacoes</p>
              <div class="tabela-wrap">
                <table class="grade">
                  <thead>
                    <tr><th class="col-param">Pergunta</th><th>Resposta</th></tr>
                  </thead>
                  <tbody>
                    @for (p of cat.perguntasAutoavaliacao; track p; let i = $index) {
                      <tr>
                        <th scope="row">{{ p }}</th>
                        <td>
                          <app-autocomplete-input
                            [valor]="autoavaliacao(i)"
                            (valorChange)="definirAutoavaliacao(i, $event)"
                            [opcoes]="sugestoesAuto"
                            [ariaLabel]="p"
                            placeholder="Resposta / observacoes" />
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            </section>

            <!-- 5. SINTESE -->
            <section class="doc-secao">
              <h3>5. Sintese e planejamento</h3>
              <label class="campo">
                <span>Principais avancos</span>
                <textarea class="textarea" rows="2" [ngModel]="cab().principaisAvancos" (ngModelChange)="atualizarCab('principaisAvancos', $event)"></textarea>
              </label>
              <label class="campo">
                <span>Pontos a desenvolver</span>
                <textarea class="textarea" rows="2" [ngModel]="cab().pontosADesenvolver" (ngModelChange)="atualizarCab('pontosADesenvolver', $event)"></textarea>
              </label>
              <label class="campo">
                <span>Metas para o proximo periodo</span>
                <textarea class="textarea" rows="2" [ngModel]="cab().metasProximoPeriodo" (ngModelChange)="atualizarCab('metasProximoPeriodo', $event)"></textarea>
              </label>
            </section>

            <!-- 6. SESSOES -->
            <section class="doc-secao">
              <h3>6. Acompanhamento das sessoes</h3>
              <div class="row wrap no-print" style="margin-bottom:.5rem">
                <label class="campo-inline">Periodo
                  <input class="input" style="max-width:220px" [ngModel]="cab().periodoAcompanhamento" (ngModelChange)="atualizarCab('periodoAcompanhamento', $event)" placeholder="Ex.: 2026/1" />
                </label>
              </div>
              <div class="tabela-wrap">
                <table class="grade grade-sessoes">
                  <thead>
                    <tr>
                      <th>Data</th><th>Objetivo da aula</th><th>Exercicios aplicados</th><th>Resposta vocal</th><th>Orientacoes</th>
                      <th class="no-print"></th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (s of sessoes(); track s.id) {
                      <tr>
                        <td><input class="input" type="date" [ngModel]="s.data" (ngModelChange)="editarSessao(s, 'data', $event)" /></td>
                        <td><app-autocomplete-input [valor]="s.objetivoAula || ''" (valorChange)="editarSessao(s, 'objetivoAula', $event)" [opcoes]="sugestoesObjetivo" ariaLabel="Objetivo da aula" /></td>
                        <td><app-autocomplete-input [valor]="s.exerciciosAplicados || ''" (valorChange)="editarSessao(s, 'exerciciosAplicados', $event)" [opcoes]="sugestoesExercicios" ariaLabel="Exercicios aplicados" /></td>
                        <td><app-autocomplete-input [valor]="s.respostaVocal || ''" (valorChange)="editarSessao(s, 'respostaVocal', $event)" [opcoes]="sugestoesResposta" ariaLabel="Resposta vocal" /></td>
                        <td><app-autocomplete-input [valor]="s.orientacoes || ''" (valorChange)="editarSessao(s, 'orientacoes', $event)" [opcoes]="sugestoesOrientacoes" ariaLabel="Orientacoes" /></td>
                        <td class="no-print">
                          <button type="button" class="btn btn-ghost btn-sm" (click)="removerSessao(s)" aria-label="Remover sessao">✕</button>
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              <button class="btn btn-ghost btn-sm no-print" type="button" (click)="adicionarSessao()">+ Adicionar sessao</button>
              <label class="campo" style="margin-top:.75rem">
                <span>Observacoes adicionais</span>
                <textarea class="textarea" rows="2" [ngModel]="cab().observacoesAdicionais" (ngModelChange)="atualizarCab('observacoesAdicionais', $event)"></textarea>
              </label>
            </section>

            <footer class="doc-rodape">
              Instrumento de acompanhamento pedagogico, com escala descritiva propria; nao substitui avaliacao clinica fonoaudiologica.
            </footer>
          </article>
        }
      }
      }
    </div>

    <!-- MODAL: NOVO DOSSIE -->
    @if (!verTipos() && novoAberto()) {
      <div class="overlay no-print" (click)="fecharNovo()"></div>
      <aside class="modal no-print" role="dialog" aria-modal="true" aria-labelledby="titulo-novo-dossie">
        <div class="between">
          <h2 id="titulo-novo-dossie" style="margin:0">Novo dossie</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fecharNovo()" aria-label="Fechar">✕</button>
        </div>
        <p class="muted small">Escolha o aluno e, conforme os cursos em que ele esta, o tipo de dossie disponivel.</p>

        <div class="field">
          <label for="aluno-novo">Aluno</label>
          <select id="aluno-novo" class="select" [ngModel]="alunoSelecionado()" (ngModelChange)="escolherAlunoNovo($event)">
            <option [ngValue]="null">Selecione...</option>
            @for (a of alunos(); track a.id) { <option [ngValue]="a.id">{{ a.nome }}</option> }
          </select>
        </div>

        @if (disponibilidade(); as disp) {
          @if (disp.opcoes.length === 0) {
            <div class="alert alert-info" role="status">
              <span>Este aluno nao esta em nenhum curso que libere um dossie (hoje: cursos de canto).</span>
            </div>
          } @else {
            <div class="field">
              <label id="rotulo-tipo-novo">Tipo de dossie disponivel para o aluno</label>
              <div class="opcoes-dossie" role="radiogroup" aria-labelledby="rotulo-tipo-novo">
                @for (o of disp.opcoes; track o.dossieTipoId + '|' + o.projetoId; let i = $index) {
                  <label class="opcao-dossie" [class.marcada]="i === opcaoSelecionada()">
                    <input type="radio" name="tipo-dossie" [checked]="i === opcaoSelecionada()" (change)="escolherOpcao(i)" />
                    <span>
                      <strong>{{ o.tipoNome }}</strong>
                      <small class="muted">{{ o.projetoNome }} ({{ o.projetoCategoria }})</small>
                      @if (o.dossieId) { <small class="badge badge-ok">ja existe</small> }
                    </span>
                  </label>
                }
              </div>
              <p class="muted small" style="margin:.35rem 0 0">
                @if (disp.opcoes.length === 1) {
                  Unico dossie disponivel para este aluno.
                } @else {
                  Escolha um dos dossies disponiveis.
                }
              </p>
            </div>
          }
        }

        <div class="row" style="justify-content:flex-end;margin-top:1rem">
          <button class="btn btn-ghost btn-sm" type="button" (click)="fecharNovo()">Cancelar</button>
          <button class="btn btn-primary btn-sm" type="button" (click)="criarDossie()" [disabled]="!opcaoSelecionadaValida() || criando()">
            {{ criando() ? 'Criando...' : 'Criar dossie' }}
          </button>
        </div>
      </aside>
    }
  `,
  styles: [`
    .dossie-card { display: flex; flex-direction: column; gap: .6rem; cursor: pointer; }
    .dossie-meta { gap: 1rem; }
    .dossie-acoes { position: sticky; top: 64px; z-index: 5; background: var(--canvas); padding: .4rem 0; }

    /* ---------- Documento (folha) ---------- */
    .doc { background: var(--surface); border: 1px solid var(--line); border-radius: var(--r-lg); padding: 1.75rem; box-shadow: var(--shadow-sm); }
    .doc-topo { border-bottom: 2px solid var(--brand); padding-bottom: .75rem; margin-bottom: 1rem; }
    .doc-topo .doc-titulo { font-size: 1.25rem; margin: 0; }
    .doc-sub { font-size: .78rem; font-weight: 700; letter-spacing: .06em; text-transform: uppercase; color: var(--brand); margin: .2rem 0 0; }
    .doc-secao { padding: 1rem 0; border-bottom: 1px solid var(--line); }
    .doc-secao:last-of-type { border-bottom: 0; }
    .doc-secao h3 { font-size: 1rem; margin: 0 0 .6rem; }
    .doc-secao h4 { font-size: .85rem; margin: .9rem 0 .4rem; color: var(--ink-2); }
    .doc-nota { font-size: .76rem; color: var(--ink-3); margin: .35rem 0; }
    .campos-grade { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: .6rem .9rem; }
    .campo { display: flex; flex-direction: column; gap: .25rem; margin-bottom: .55rem; }
    .campo > span { font-size: .74rem; font-weight: 600; color: var(--ink-2); }
    .campo-curto { max-width: 120px; }
    .campo-inline { display: inline-flex; align-items: center; gap: .35rem; font-size: .78rem; }
    .campo-inline .input { max-width: 150px; padding: .3rem .5rem; }

    .opcoes-vocal { display: flex; flex-wrap: wrap; gap: .35rem .8rem; align-items: center; margin-bottom: .65rem; }
    .opcao-vocal { display: inline-flex; align-items: center; gap: .3rem; font-size: .85rem; padding: .15rem .45rem; border-radius: var(--r-sm); cursor: pointer; }
    .opcao-vocal.marcada { background: var(--brand-soft); color: var(--brand); font-weight: 600; }

    .tabela-wrap { overflow-x: auto; }
    .grade { width: 100%; border-collapse: collapse; font-size: .82rem; }
    .grade th, .grade td { border: 1px solid var(--line); padding: .35rem; vertical-align: middle; }
    .grade thead th { background: var(--canvas); font-weight: 700; text-align: center; white-space: nowrap; }
    .grade tbody th { text-align: left; font-weight: 600; background: var(--canvas); min-width: 190px; }
    .grade .col-param { text-align: left; min-width: 190px; }
    .grade td { min-width: 110px; }
    .grade td .input { padding: .3rem .45rem; font-size: .8rem; }
    .grade-sessoes td { min-width: 140px; }
    .datas-reavaliacao { display: flex; flex-wrap: wrap; gap: .75rem; align-items: center; padding: .5rem 0; }
    .doc-rodape { font-size: .72rem; color: var(--ink-3); border-top: 1px dashed var(--line); padding-top: .6rem; margin-top: .5rem; }

    /* ---------- Editor do formulario ---------- */
    .editor { display: flex; flex-direction: column; gap: .5rem; }
    .editor-titulo { font-size: .78rem; text-transform: uppercase; letter-spacing: .05em; color: var(--ink-3); margin: .8rem 0 .2rem; }
    .secao-edit { border: 1px dashed var(--line); border-radius: var(--r-md); padding: .6rem .75rem; }
    .chips { display: flex; flex-wrap: wrap; gap: .35rem; }
    .chip-edit {
      display: inline-flex; align-items: center; gap: .3rem; padding: .2rem .5rem;
      border-radius: var(--r-full); background: var(--canvas); border: 1px solid var(--line);
      font-size: .78rem;
    }
    .chip-x { border: 0; background: transparent; cursor: pointer; color: var(--danger); font-weight: 800; line-height: 1; }

    /* ---------- Modal ---------- */
    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .modal {
      position: fixed; top: 50%; left: 50%; transform: translate(-50%, -50%);
      width: min(520px, 94vw); max-height: 90vh; overflow-y: auto;
      background: var(--surface); border-radius: var(--r-lg);
      padding: 1.25rem; z-index: 50; box-shadow: var(--shadow-lg);
      display: flex; flex-direction: column; gap: .6rem;
    }
    .opcoes-dossie { display: flex; flex-direction: column; gap: .4rem; }
    .opcao-dossie {
      display: flex; align-items: flex-start; gap: .55rem; padding: .55rem .7rem;
      border: 1px solid var(--line); border-radius: var(--r-md); cursor: pointer;
    }
    .opcao-dossie input { margin-top: .15rem; }
    .opcao-dossie span { display: flex; flex-direction: column; gap: .1rem; }
    .opcao-dossie small { font-size: .74rem; }
    .opcao-dossie.marcada { border-color: var(--brand); background: var(--brand-soft); }

    /* ---------- Impressao / PDF ---------- */
    @media print {
      .no-print { display: none !important; }
      .doc { border: 0; box-shadow: none; padding: 0; }
      .grade td .input, .grade th, .grade td { border-color: #999 !important; }
      .input, .textarea { border: 0 !important; background: transparent !important; padding: 0 !important; }
      .doc-secao { break-inside: avoid; }
      .grade tr { break-inside: avoid; }
      a[href]:after { content: ''; }
    }
    @media (max-width: 640px) { .campos-grade { grid-template-columns: 1fr; } }
  `],
})
export class DossiesComponent {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  readonly auth = inject(AuthService);

  // tela de Tipos de dossie (CRI-013): aberta pelo botao no cabecalho,
  // apenas para ADMIN/PROFESSOR (a rota ja e do professorGuard; o servidor
  // tambem responde 403 para ALUNO).
  readonly verTipos = signal(false);

  readonly dossies = signal<DossieResumo[]>([]);
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly dossie = signal<DossieVocal | null>(null);
  readonly catalogo = signal<DossieCatalogo | null>(null);
  readonly editorAberto = signal(false);
  readonly salvando = signal(false);

  // formulario separado: o que o usuario edita no documento
  readonly cab = signal<DossieVocalPayload>({ respostas: [] });

  // editor do catalogo
  novoParametro = signal('');
  novasSugestoes = signal('');
  novaSecao = signal('');
  tipoSecao = signal<DossieTipoSecao>('MEDIDAS');
  novoConjunto = '';

  // modal novo dossie
  readonly novoAberto = signal(false);
  readonly alunos = signal<{ id: Guid; nome: string }[]>([]);
  readonly alunoSelecionado = signal<Guid | null>(null);
  readonly disponibilidade = signal<DossieAlunoDisponibilidade | null>(null);
  readonly tipos = signal<DossieTipo[]>([]);
  /** Indice da opcao (tipo x curso) escolhida no modal. */
  readonly opcaoSelecionada = signal(-1);
  readonly criando = signal(false);

  /** Opcoes exibidas: tipo de dossie x curso do aluno, apenas os tipos disponiveis. */
  readonly opcoesNovo = computed<DossieOpcao[]>(() => {
    const disp = this.disponibilidade();
    if (!disp) return [];
    const disponiveis = new Set(this.tipos().filter((t) => t.disponivel).map((t) => t.id));
    return disp.opcoes.filter((o) => disponiveis.has(o.dossieTipoId));
  });

  readonly opcaoAtual = computed<DossieOpcao | null>(() => {
    const i = this.opcaoSelecionada();
    return i >= 0 ? (this.opcoesNovo()[i] ?? null) : null;
  });

  readonly opcaoSelecionadaValida = computed(() => this.opcaoAtual() !== null && !!this.alunoSelecionado());

  // grade em memoria: chave "secaoId|itemId|conjuntoId" -> valor
  private readonly celulas = signal<Record<string, string>>({});
  // respostas do ultimo save: o PUT envia o "delta" das celulas tocadas
  private readonly respostasEditadas = new Map<string, DossieRespostaPayload>();

  // sugestoes de autocomplete (livres, nao sao fixas no backend)
  readonly sugestoesExperiencia = ['Nenhuma', 'Iniciante', 'Coral por 1-2 anos', 'Aulas anteriores', 'Autodidata', 'Palco/banda'];
  readonly sugestoesEstilo = ['MPB', 'Pop', 'Rock', 'Gospel', 'Samba', 'Sertanejo', 'Jazz', 'Blues', 'Clássico', 'Lírico'];
  readonly sugestoesTimbre = ['Timbre claro', 'Timbre escuro', 'Timbre nasal', 'Timbre encorpado', 'Voz aguda', 'Voz grave', 'Passagem em E4', 'Passagem em A4'];
  readonly sugestoesAuto = ['Sim', 'Nao', 'Parcialmente', 'Melhorou', 'Sem mudanca', 'Sim, com facilidade'];
  readonly sugestoesObjetivo = ['Aquecimento', 'Apoio respiratorio', 'Afinacao', 'Ressonancia', 'Repertorio', 'Transicao de registro', 'Interpretacao'];
  readonly sugestoesExercicios = ['Vocalizos 1-5', 'Lip trill', 'Siren', 'Escala pentatonica', 'Staccato', 'Legato', 'Sustentacao de nota'];
  readonly sugestoesResposta = ['Boa resposta', 'Melhorou o apoio', 'Ainda tenso', 'Sem dor', 'Leve cansaço', 'Evolução consistente'];
  readonly sugestoesOrientacoes = ['Praticar 10 min/dia', 'Hidratacao', 'Repouso vocal', 'Gravar e ouvir', 'Exercicios em casa', 'Revisar respiracao'];

  readonly secoesDaGrade = computed(() =>
    (this.catalogo()?.secoes ?? []).filter((s) => s.tipo !== 'SESSOES'),
  );
  readonly sessoes = signal<DossieSessao[]>([]);

  constructor() {
    this.carregarTipos();
    this.carregarCatalogo();
    this.carregarLista();
    this.lerQueryAbrir();
  }

  /**
   * Vem do botao da area de Alunos: `?abrir=<id>`. Se o id for de um dossie,
   * abre; se for de um ALUNO, cai na tentativa de abrir o dossie dele e, sem
   * dossie, abre o modal de criacao ja com o aluno selecionado.
   */
  private lerQueryAbrir(): void {
    const abrir = this.route.snapshot.queryParamMap.get('abrir');
    if (!abrir) return;
    this.api.obterDossie(abrir).subscribe({
      next: (d) => this.montarDocumento(d),
      error: () => this.abrirPeloAluno(abrir),
    });
  }

  private abrirPeloAluno(alunoId: Guid): void {
    this.api.obterDossieDoAluno(alunoId).subscribe({
      next: (disp) => {
        const existente = disp.opcoes.find((o) => o.dossieId)?.dossieId;
        if (existente) { this.abrir(existente); return; }
        this.abrirNovo();
        this.escolherAlunoNovo(alunoId);
      },
      error: () => { /* aluno sem dossie/escopo: a lista segue normal */ },
    });
  }

  // ---------------- carregamento ----------------

  carregarTipos(): void {
    this.api.listarTiposDossie().subscribe({
      next: (t) => this.tipos.set(t),
      error: () => { /* a lista de tipos e usada no modal; o catalogo segue */ },
    });
  }

  carregarCatalogo(): void {
    this.api.obterCatalogoDossie().subscribe({
      next: (c) => this.catalogo.set(c),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  carregarLista(): void {
    this.carregando.set(true);
    this.api.listarDossies().subscribe({
      next: (l) => { this.dossies.set(l); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  abrir(id: Guid): void {
    this.erro.set(null);
    this.aviso.set(null);
    this.api.obterDossie(id).subscribe({
      next: (d) => this.montarDocumento(d),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  private montarDocumento(d: DossieVocal): void {
    this.dossie.set(d);
    const respostas = [...d.respostas];
    this.cab.set({
      nome: d.nome ?? d.alunoNome,
      idade: d.idade ?? '',
      dataAvaliacao: this.dataInput(d.dataAvaliacao),
      experienciaMusical: d.experienciaMusical ?? '',
      estiloMusical: d.estiloMusical ?? '',
      dificuldadeRelatada: d.dificuldadeRelatada ?? '',
      objetivosVocais: d.objetivosVocais ?? '',
      classificacaoVocal: d.classificacaoVocal ?? '',
      classificacaoVocalOutra: d.classificacaoVocalOutra ?? '',
      timbrePassagem: d.timbrePassagem ?? '',
      reavaliacao30: this.dataInput(d.reavaliacao30),
      reavaliacao60: this.dataInput(d.reavaliacao60),
      reavaliacao90: this.dataInput(d.reavaliacao90),
      autoSenteFacilidade: d.autoSenteFacilidade ?? '',
      autoReducaoEsforco: d.autoReducaoEsforco ?? '',
      autoCansaco: d.autoCansaco ?? '',
      autoNotasMaisConforto: d.autoNotasMaisConforto ?? '',
      autoSegurancaRepertorio: d.autoSegurancaRepertorio ?? '',
      principaisAvancos: d.principaisAvancos ?? '',
      pontosADesenvolver: d.pontosADesenvolver ?? '',
      metasProximoPeriodo: d.metasProximoPeriodo ?? '',
      observacoesAdicionais: d.observacoesAdicionais ?? '',
      periodoAcompanhamento: d.periodoAcompanhamento ?? '',
      respostas: [],
    });
    this.celulas.set(this.chavear(respostas));
    this.sessoes.set(d.sessoes.map((s) => ({ ...s, data: this.dataInput(s.data) })));
    this.respostasEditadas.clear();
  }

  private chavear(respostas: DossieVocal['respostas']): Record<string, string> {
    const mapa: Record<string, string> = {};
    for (const r of respostas) {
      // O item da resposta e casado pelo ID; respostas antigas sem ID caem
      // para o NOME (o servico semeia o item quando o nome e novo).
      const itemKey = r.itemId ?? this.idPorNome(r.secaoId, r.itemNome) ?? 'nome:' + r.itemNome;
      mapa[`${r.secaoId}|${itemKey}|${r.conjuntoId}`] = r.valor ?? '';
    }
    return mapa;
  }

  private dataInput(iso?: string | null): string {
    if (!iso) return '';
    const s = String(iso);
    return s.length >= 10 ? s.slice(0, 10) : s;
  }

  fechar(): void {
    this.dossie.set(null);
    this.editorAberto.set(false);
    this.carregarLista();
  }

  // ---------------- documento: cabecalho e celulas ----------------

  atualizarCab(campo: keyof DossieVocalPayload, valor: string): void {
    this.cab.update((c) => ({ ...c, [campo]: valor }));
  }

  /** Chave da celula: itemId (ou nome sem id) + conjunto. */
  celula(secaoId: Guid, itemId: Guid | null, conjuntoId: Guid): string {
    const key = itemId ? `${secaoId}|${itemId}|${conjuntoId}` : `${secaoId}|nome:${this.nomeItem(secaoId, itemId)}|${conjuntoId}`;
    return this.celulas()[key] ?? '';
  }

  private nomeItem(secaoId: Guid, itemId: Guid | null): string {
    return this.catalogo()?.secoes.find((s) => s.id === secaoId)?.itens.find((i) => i.id === itemId)?.nome ?? '';
  }

  private idPorNome(secaoId: Guid, nome: string): Guid | null {
    return this.catalogo()?.secoes.find((s) => s.id === secaoId)
      ?.itens.find((i) => i.nome.toLowerCase() === (nome || '').toLowerCase())?.id ?? null;
  }

  definirCelula(secao: DossieSecao, item: DossieItem, conjuntoId: Guid, valor: string): void {
    const key = `${secao.id}|${item.id}|${conjuntoId}`;
    this.celulas.update((m) => ({ ...m, [key]: valor }));
    this.respostasEditadas.set(key, {
      secaoId: secao.id, itemId: item.id, itemNome: item.nome, conjuntoId, valor
    });
  }

  /** Sugestoes do autocomplete de cada celula, conforme o tipo da secao. */
  sugestoesDaCelula(sec: DossieSecao, item: DossieItem): string[] {
    return [...item.sugestoes, ...likelyBase(sec, item)].filter((v, i, a) => a.indexOf(v) === i);
  }

  modo(sec: DossieSecao): Modo {
    return sec.tipo === 'REGISTROS' ? 'registros' : sec.tipo === 'ESCALA' ? 'escala' : 'medidas';
  }

  // ---------------- autoavaliacao (5 perguntas fixas do documento) ----------------

  autoavaliacao(i: number): string {
    const keys: (keyof DossieVocalPayload)[] = [
      'autoSenteFacilidade', 'autoReducaoEsforco', 'autoCansaco', 'autoNotasMaisConforto', 'autoSegurancaRepertorio'
    ];
    return (this.cab()[keys[i]] as string) ?? '';
  }

  definirAutoavaliacao(i: number, valor: string): void {
    const keys: (keyof DossieVocalPayload)[] = [
      'autoSenteFacilidade', 'autoReducaoEsforco', 'autoCansaco', 'autoNotasMaisConforto', 'autoSegurancaRepertorio'
    ];
    this.atualizarCab(keys[i], valor);
  }

  // ---------------- classificacao vocal ----------------

  classificacaoSelecionada(opcao: string): boolean {
    return (this.cab().classificacaoVocal ?? '') === opcao;
  }

  ehOutraClassificacao(): boolean {
    const v = this.cab().classificacaoVocal ?? '';
    if (!v || v === '__outra') return v === '__outra';
    return !(this.catalogo()?.classificacoesVocais ?? []).includes(v);
  }

  escolherClassificacao(opcao: string): void {
    this.atualizarCab('classificacaoVocal', opcao);
    if (opcao !== '__outra') this.atualizarCab('classificacaoVocalOutra', '');
  }

  // ---------------- save ----------------

  salvar(): void {
    const d = this.dossie();
    if (!d) return;

    // Envia o cabecalho + TODAS as celulas tocadas (delta) + controle por
    // chave. O backend faz upsert e uma celula vazia apaga a linha.
    let respostas = [...this.respostasEditadas.values()];

    // O documento tambem pode ter sido preenchido antes de tocar a celula:
    // envia as celulas preenchidas atuais das secoes dinâmicas.
    if (respostas.length === 0) {
      respostas = this.celulasPreenchidas(d);
    }

    const payload: DossieVocalPayload = { ...this.cab(), respostas };
    this.salvando.set(true);
    this.api.atualizarDossie(d.id, payload).subscribe({
      next: (atualizado) => {
        this.salvando.set(false);
        this.montarDocumento(atualizado);
        this.aviso.set('Dossie salvo.');
      },
      error: (e) => { this.salvando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  private celulasPreenchidas(_d: DossieVocal): DossieRespostaPayload[] {
    const mapa = this.celulas();
    const saida: DossieRespostaPayload[] = [];
    for (const sec of this.secoesDaGrade()) {
      for (const item of sec.itens) {
        for (const c of this.catalogo()?.conjuntos ?? []) {
          const valor = mapa[`${sec.id}|${item.id}|${c.id}`];
          if (valor !== undefined && valor !== null && String(valor).trim() !== '') {
            saida.push({ secaoId: sec.id, itemId: item.id, itemNome: item.nome, conjuntoId: c.id, valor });
          }
        }
      }
    }
    return saida;
  }

  // ---------------- sessoes ----------------

  adicionarSessao(): void {
    const d = this.dossie();
    if (!d) return;
    this.api.adicionarSessaoDossie(d.id, { data: new Date().toISOString().slice(0, 10) }).subscribe({
      next: (s) => this.sessoes.update((l) => [...l, { ...s, data: this.dataInput(s.data) }]),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  editarSessao(s: DossieSessao, campo: keyof DossieSessao, valor: string): void {
    const d = this.dossie();
    if (!d) return;
    this.sessoes.update((l) => l.map((x) => (x.id === s.id ? { ...x, [campo]: valor } : x)));
    const payload = {
      data: campo === 'data' ? valor : s.data,
      objetivoAula: campo === 'objetivoAula' ? valor : s.objetivoAula,
      exerciciosAplicados: campo === 'exerciciosAplicados' ? valor : s.exerciciosAplicados,
      respostaVocal: campo === 'respostaVocal' ? valor : s.respostaVocal,
      orientacoes: campo === 'orientacoes' ? valor : s.orientacoes,
    };
    this.api.atualizarSessaoDossie(d.id, s.id, payload).subscribe({
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  removerSessao(s: DossieSessao): void {
    const d = this.dossie();
    if (!d) return;
    this.api.removerSessaoDossie(d.id, s.id).subscribe({
      next: () => this.sessoes.update((l) => l.filter((x) => x.id !== s.id)),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  // ---------------- editor do catalogo (formulario dinamico) ----------------

  adicionarConjunto(): void {
    const nome = this.novoConjunto.trim();
    if (!nome) return;
    this.api.criarConjuntoDossie({ nome }).subscribe({
      next: () => { this.novoConjunto = ''; this.recarregarCatalogo(); this.aviso.set('Coluna adicionada.'); },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  removerConjunto(id: Guid): void {
    this.api.removerConjuntoDossie(id).subscribe({
      next: () => { this.recarregarCatalogo(); this.aviso.set('Coluna removida.'); },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  adicionarItem(secao: DossieSecao): void {
    const nome = this.novoParametro().trim();
    if (!nome) return;
    const sugestoes = this.novasSugestoes().trim();
    this.api.criarItemDossie({ secaoId: secao.id, nome, sugestoes: sugestoes || null }).subscribe({
      next: () => { this.novoParametro.set(''); this.novasSugestoes.set(''); this.recarregarCatalogo(); this.aviso.set('Parametro adicionado.'); },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  removerItem(item: DossieItem): void {
    this.api.removerItemDossie(item.id).subscribe({
      next: () => { this.recarregarCatalogo(); this.aviso.set('Parametro removido.'); },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  adicionarSecao(): void {
    const nome = this.novaSecao().trim();
    if (!nome) return;
    this.api.criarSecaoDossie({ nome, tipo: this.tipoSecao() }).subscribe({
      next: () => { this.novaSecao.set(''); this.recarregarCatalogo(); this.aviso.set('Secao adicionada.'); },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  removerSecao(secao: DossieSecao): void {
    this.api.removerSecaoDossie(secao.id).subscribe({
      next: () => { this.recarregarCatalogo(); this.aviso.set('Secao removida.'); },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  private recarregarCatalogo(): void {
    this.carregarCatalogo();
  }

  abrirTipos(): void {
    this.verTipos.set(true);
  }

  fecharTipos(): void {
    this.verTipos.set(false);
  }

  /** Um tipo foi criado/alterado: a lista de dossies e os tipos recarregam. */
  aoAtualizarTipos(): void {
    this.carregarTipos();
    this.carregarLista();
  }

  // ---------------- modal novo dossie ----------------

  abrirNovo(): void {
    this.erro.set(null);
    this.aviso.set(null);
    this.novoAberto.set(true);
    this.alunoSelecionado.set(null);
    this.disponibilidade.set(null);
    this.opcaoSelecionada.set(-1);
    this.carregarTipos();
    // A lista do modal "Novo dossie" vem da ADMINISTRACAO de usuarios (todos os
    // alunos), e nao de /api/alunos, que so lista quem esta em turma: o aluno
    // pode estar vinculado ao curso (AlunoProjetos) antes de existir turma.
    this.api.listarUsuarios('ALUNO').subscribe({
      next: (us) => this.alunos.set(us.map((x) => ({ id: x.id, nome: x.nome }))),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  fecharNovo(): void {
    this.novoAberto.set(false);
  }

  escolherAlunoNovo(id: Guid | null): void {
    this.alunoSelecionado.set(id);
    this.disponibilidade.set(null);
    this.opcaoSelecionada.set(-1);
    if (!id) return;
    this.api.obterDossieDoAluno(id).subscribe({
      next: (disp) => {
        this.disponibilidade.set(disp);
        // Se o aluno so tem UM dossie disponivel, ele ja vem selecionado.
        // Se tem mais de um (ex.: canto e teclado), o gestor escolhe.
        this.opcaoSelecionada.set(this.opcoesNovo().length === 1 ? 0 : -1);
      },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  escolherOpcao(indice: number): void {
    this.opcaoSelecionada.set(indice);
  }

  criarDossie(): void {
    const alunoId = this.alunoSelecionado();
    const opcao = this.opcaoAtual();
    if (!alunoId || !opcao) return;
    this.criando.set(true);
    this.api.criarDossie(alunoId, opcao.projetoId, opcao.dossieTipoId).subscribe({
      next: (d) => {
        this.criando.set(false);
        this.novoAberto.set(false);
        this.montarDocumento(d);
        this.aviso.set('Dossie criado.');
        this.carregarLista();
      },
      error: (e) => { this.criando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  // ---------------- utilidades ----------------

  dataCurta(iso: string): string {
    return new Date(iso).toLocaleDateString('pt-BR', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  imprimir(): void {
    window.print();
  }
}

// ---- sugestoes base por tipo de secao (autocomplete) ----
function likelyBase(sec: DossieSecao, item: DossieItem): string[] {
  const nome = item.nome.toLowerCase();
  if (sec.tipo === 'ESCALA') return ['1', '2', '3', '4', '5', 'N/A'];
  if (sec.tipo === 'REGISTROS') {
    // Registro/coordenacao: nota grave e nota aguda (notas com oitava).
    return ['Grave', 'Aguda', 'N/A', 'C3', 'D3', 'E3', 'F3', 'G3', 'A3', 'C4', 'D4', 'E4', 'F4', 'G4', 'A4', 'C5', 'D5', 'E5', 'F5', 'G5', 'A5'];
  }
  if (nome.includes('semitons')) return ['12', '18', '24', '30', '36'];
  if (nome.includes('fonacao')) return ['10', '15', '20', '25', '30', '40', '45', '60'];
  if (nome.includes('esforco') || nome.includes('fadiga')) return ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '10'];
  return ['N/A'];
}



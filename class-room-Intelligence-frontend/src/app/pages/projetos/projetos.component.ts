import { Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DecimalPipe, UpperCasePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { AlunoResumo, Aula, Classe, Guid, Projeto, ProjetoPayload, UsuarioCriado } from '../../core/models';
import { StorageFilesService } from '../../core/storage-files.service';

/** Cores sugeridas para o professor (a gravacao aceita qualquer #RRGGBB). */
const PALETA = ['#4F46E5', '#0EA5E9', '#059669', '#F97316', '#DB2777', '#7C3AED', '#0891B2', '#65A30D'] as const;

/**
 * Projetos = CURSOS.
 *
 * O card e a vitrine do curso: capa, cor, preco, descricao e a avaliacao
 * calculada pelos alunos (media das notas das aulas). O professor configura
 * tudo; o aluno enxerga como uma oferta de curso.
 *
 * Estrutura do dominio: Projeto -> Classe (turma) -> Matriculas.
 */
@Component({
  selector: 'app-projetos',
  standalone: true,
  imports: [ReactiveFormsModule, CurrencyPipe, DecimalPipe, UpperCasePipe, RouterLink],
  template: `
    <div class="stack">
      <header class="between">
        <div>
          <h1>Projetos</h1>
          <p class="muted">Cada projeto e um curso: capa, preco, descricao e a avaliacao dos alunos.</p>
        </div>
        @if (auth.podeGerenciar()) {
          <button class="btn btn-accent" type="button" (click)="abrir()">+ Novo curso</button>
        }
      </header>

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok" role="status">{{ aviso() }}</div> }

      @if (categorias().length > 0) {
        <div class="categorias" role="group" aria-label="Filtrar por categoria">
          <button class="chip" type="button" [class.ativa]="!categoriaAtiva()"
                  (click)="filtrarCategoria(null)">Todos</button>
          @for (cat of categorias(); track cat) {
            <button class="chip" type="button" [class.ativa]="categoriaAtiva() === cat"
                    (click)="filtrarCategoria(cat)">{{ cat }}</button>
          }
        </div>
      }

      @if (carregando()) {
        <div class="grid">
          <div class="skeleton" style="height:132px"></div>
          <div class="skeleton" style="height:132px"></div>
        </div>
      } @else if (projetos().length === 0) {
        <div class="vazio">
          <strong>Nenhum projeto ainda</strong>
          @if (categoriaAtiva()) {
            Nenhum curso nesta categoria. <button class="btn btn-ghost btn-sm" type="button" (click)="filtrarCategoria(null)">Ver todos</button>
          } @else {
            Crie o primeiro: nele ficam as turmas e as aulas.
          }
        </div>
      } @else {
        <div class="grid">
          @for (p of projetos(); track p.id) {
            <article class="card card-hover curso" [class.selecionado]="projetoSelecionado()?.id === p.id"
                     [style.--cor-curso]="corDoCurso(p)"
                     (click)="selecionar(p)">
              <!-- Capa: imagem enviada pelo professor, com gradiente da cor como
                   fundo para a capa nunca parecer "quebrada". -->
              <div class="capa" [class.com-imagem]="!!imagemDoCurso(p)"
                   [style.background-image]="capaFundo(p)">
                <span class="selo">{{ p.ativo ? 'Curso' : 'Inativo' }}</span>
                @if (p.categoria) { <span class="selo-categoria">{{ p.categoria }}</span> }
                @if (auth.podeGerenciar()) {
                  <button class="btn btn-ghost btn-sm editar-curso" type="button"
                          (click)="$event.stopPropagation(); editar(p)" aria-label="Editar curso">✎ Editar</button>
                }
                @if (imagemDoCurso(p); as capa) {
                  <img class="capa-img" [src]="capa" [alt]="'Capa de ' + p.nome"
                       loading="lazy" (error)="capaFalhou(p)" />
                } @else {
                  <!-- Sem capa: as iniciais sobre o gradiente da cor. Uma area
                       vazia na vitrine parece imagem quebrada. -->
                  <span class="capa-iniciais" aria-hidden="true">{{ iniciais(p.nome) }}</span>
                }
              </div>

              <div class="corpo">
                <h3>{{ p.nome }}</h3>
                @if (p.resumo || p.descricao) {
                  <p class="small descricao">{{ p.resumo || p.descricao }}</p>
                } @else {
                  <p class="small descricao sem-descricao">Sem descricao cadastrada.</p>
                }

                @if (professoresDoCurso(p); as equipe) {
                  <p class="equipe small" [title]="equipe">
                    <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/></svg>
                    {{ equipe }}
                  </p>
                }
                @if (periodoDoCurso(p); as periodo) {
                  <p class="periodo small">
                    <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><rect x="3" y="5" width="18" height="16" rx="2"/><path d="M8 3v4M16 3v4M3 10h18"/></svg>
                    {{ periodo }}
                  </p>
                }

                <div class="avaliacao" [attr.aria-label]="'Avaliacao ' + (p.mediaAvaliacao | number:'1.1-1') + ' de 5'">
                  <!-- Estrelas com preenchimento PARCIAL: 4,5 nao vira 5 cheias.
                       A camada dourada e recortada na largura da media. -->
                  <span class="estrelas" aria-hidden="true" [style.--preenchimento]="percentualEstrelas(p.mediaAvaliacao) + '%'">
                    <span class="estrelas-base">★★★★★</span>
                    <span class="estrelas-cheias">★★★★★</span>
                  </span>
                  @if (p.quantidadeAvaliacoes > 0) {
                    <strong class="nota">{{ p.mediaAvaliacao | number:'1.1-1' }}</strong>
                    <span class="muted small">({{ p.quantidadeAvaliacoes }})</span>
                  } @else {
                    <span class="muted small">Novo · sem avaliacoes</span>
                  }
                </div>

                <div class="rodape">
                  <span class="preco" [class.gratuito]="!p.preco">
                    {{ p.preco ? (p.preco | currency:'BRL':'symbol':'1.2-2') : 'Gratuito' }}
                  </span>
                  <span class="contagem">
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/></svg>
                    {{ p.quantidadeClasses }} turma(s)
                  </span>
                  @if (p.cargaHoraria) {
                    <span class="contagem" title="Carga horaria declarada do curso">
                      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></svg>
                      {{ p.cargaHoraria | number:'1.0-1' }}h
                    </span>
                  }
                </div>
              </div>
            </article>
          }
        </div>
      }

      @if (projetoSelecionado(); as p) {
        <section class="card painel">
          <!-- Detalhes do curso: resumo, categoria, equipe e carga. -->
          @if (p.resumo || p.descricao) {
            <p class="small detalhe-curso">{{ p.resumo || p.descricao }}</p>
          }
          <div class="metas">
            @if (p.categoria) { <span class="badge badge-neutral">{{ p.categoria }}</span> }
            @if (p.cargaHoraria) { <span class="badge badge-neutral">Carga {{ p.cargaHoraria | number:'1.0-1' }}h</span> }
            @if (periodoDoCurso(p); as periodo) { <span class="badge badge-neutral">{{ periodo }}</span> }
            <span class="badge badge-neutral" [title]="'Soma das cargas informadas nas aulas ativas do curso'">
              {{ p.quantidadeAulas }} aula(s) · {{ p.cargaHorariaAulas | number:'1.0-1' }}h nas aulas
            </span>
          </div>
          @if (p.professores.length > 0) {
            <div class="equipe-curso">
              <strong class="small">Quem da o curso</strong>
              <ul class="lista-professores">
                @for (prof of p.professores; track prof.id) {
                  @if (prof.principal) {
                    <li>
                      <span class="avatar sm">{{ prof.nome.charAt(0) }}</span>
                      <span class="small">{{ prof.nome }}</span>
                      <span class="badge badge-ok">Dono</span>
                    </li>
                  }
                }
                @for (prof of p.professores; track prof.id) {
                  @if (prof.responsavel) {
                    <li>
                      <span class="avatar sm">{{ prof.nome.charAt(0) }}</span>
                      <span class="small">{{ prof.nome }}</span>
                      <span class="badge badge-brand">Responsavel</span>
                    </li>
                  }
                }
                @for (prof of p.professores; track prof.id) {
                  @if (!prof.principal && !prof.responsavel) {
                    <li>
                      <span class="avatar sm">{{ prof.nome.charAt(0) }}</span>
                      <span class="small">{{ prof.nome }}</span>
                    </li>
                  }
                }
              </ul>
            </div>
          }

          <div class="between">
            <div>
              <h2>Turmas de {{ p.nome }}</h2>
              <p class="muted small">Clique numa turma para gerenciar os alunos.</p>
            </div>
            <div class="row">
              @if (auth.podeGerenciar()) {
                <button class="btn btn-primary btn-sm" type="button" (click)="abrirTurma(p)">
                  + Nova turma
                </button>
              }
              <button class="btn btn-ghost btn-sm" type="button" (click)="fecharSelecao()">Fechar</button>
            </div>
          </div>

          @if (carregandoTurmas()) {
            <div class="skeleton" style="height:80px;margin-top:1rem"></div>
          } @else if (turmas().length === 0) {
            <div class="vazio" style="margin-top:1rem"><strong>Sem turmas</strong>Ainda nao ha turma neste projeto.</div>
          } @else {
            <div class="grid" style="margin-top:1rem">
              @for (c of turmas(); track c.id) {
                <div class="card card-hover turma" [class.ativa]="turmaSelecionada()?.id === c.id" (click)="abrirTurmaDetalhe(c)">
                  <div class="between">
                    <h3>{{ c.nome }}</h3>
                    <span class="badge badge-neutral">{{ c.quantidadeAlunos }} aluno(s)</span>
                  </div>
                  <p class="small muted">
                    @if (c.ano || c.semestre) { {{ c.ano }} · {{ c.semestre }} semestre } @else { Sem periodo definido }
                  </p>
                  <span class="small link">Gerenciar alunos →</span>

                  <!-- Aulas da turma com QUEM DA a aula e o botao que abre a aula. -->
                  @if (turmaSelecionada()?.id === c.id) {
                    <div class="aula-detalhe" style="margin-top:.5rem" (click)="$event.stopPropagation()">
                      @if (carregandoAulasTurma()) {
                        <span class="hint">Carregando aulas...</span>
                      } @else if (aulasDaTurma().length === 0) {
                        <span class="hint">Nenhuma aula nesta turma.</span>
                      } @else {
                        <ul class="lista-aulas">
                          @for (a of aulasDaTurma(); track a.id) {
                            <li>
                              <span class="data-curta">{{ dataCurtaAula(a.dataAula) }}</span>
                              <div class="grow">
                                <strong class="small">{{ a.titulo }}</strong>
                                <div class="professores-aula">
                                  @for (p of a.professores; track p.id) {
                                    <span class="professor-nome">
                                      <span class="mini-avatar">{{ p.nome.charAt(0) }}</span>{{ p.nome }}
                                      @if (p.responsavel) { <span class="badge badge-brand">Responsavel</span> }
                                    </span>
                                  }
                                </div>
                              </div>
                              <a class="btn btn-ghost btn-sm" [routerLink]="['/app/aulas']"
                                 [queryParams]="{ aulaId: a.id, classeId: c.id }">Abrir aula →</a>
                            </li>
                          }
                        </ul>
                      }
                    </div>
                  }
                </div>
              }
            </div>
          }

          @if (turmaSelecionada(); as c) {
            <div class="matriculas">
              <div class="between">
                <h3>Alunos de {{ c.nome }}</h3>
                <span class="muted small">{{ alunos().length }} matriculado(s)</span>
              </div>

              @if (alunos().length === 0) {
                <p class="muted small">Nenhum aluno matriculado.</p>
              } @else {
                <ul class="lista-alunos">
                  @for (a of alunos(); track a.id) {
                    <li>
                      <span class="avatar sm">{{ a.nome.charAt(0) }}</span>
                      <div class="grow">
                        <strong class="small">{{ a.nome }}</strong>
                        <div class="muted small">{{ a.email }}</div>
                      </div>
                      <span class="badge badge-ok">{{ a.situacao }}</span>
                      @if (auth.podeGerenciar()) {
                        <button class="btn btn-danger btn-sm" type="button" (click)="desmatricular(c.id, a.id)"
                                [disabled]="processando()">Remover</button>
                      }
                    </li>
                  }
                </ul>
              }

              @if (auth.podeGerenciar()) {
                <form class="matricular" (submit)="matricular(c.id, $event)">
                  <select class="select grow" [value]="alunoParaMatricular()"
                          (change)="alunoParaMatricular.set(valorGuid($event))" aria-label="Aluno">
                    <option value="">Selecione um aluno...</option>
                    @for (u of alunosDisponiveis(); track u.id) {
                      <option [value]="u.id">{{ u.nome }} ({{ u.email }})</option>
                    }
                  </select>
                  <button class="btn btn-primary" type="submit" [disabled]="!alunoParaMatricular() || processando()">
                    Matricular
                  </button>
                </form>
                @if (alunosDisponiveis().length === 0) {
                  <p class="hint">
                    @if (auth.ehAdmin()) {
                      Nenhum aluno livre. Cadastre alunos em <strong>Usuarios</strong>.
                    } @else {
                      A lista de alunos para matricula e mantida pelo administrador.
                    }
                  </p>
                }
              }
            </div>
          }
        </section>
      }
    </div>

    @if (drawer()) {
      <div class="overlay" (click)="fechar()"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-drawer">
        <div class="between">
          <h2 id="titulo-drawer">{{ editandoId() ? 'Editar curso' : 'Novo curso' }}</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fechar()" aria-label="Fechar">✕</button>
        </div>

        <form [formGroup]="form" (ngSubmit)="salvar()" novalidate style="margin-top:1.25rem">
          @if (erroForm()) { <div class="alert alert-erro" role="alert">{{ erroForm() }}</div> }

          <div class="field">
            <label for="nome">Nome do curso</label>
            <input id="nome" class="input" formControlName="nome" placeholder="Ex.: Reforco de Matematica" />
            @if (form.controls.nome.touched && form.controls.nome.invalid) {
              <span class="erro-campo">Informe um nome (2 a 150 caracteres).</span>
            }
          </div>

          <div class="field">
            <label for="resumo">Resumo</label>
            <textarea id="resumo" class="textarea" formControlName="resumo" rows="2"
                      placeholder="2 a 3 linhas que aparecem no card e no topo do detalhe"></textarea>
          </div>

          <div class="field">
            <label for="desc">Descricao</label>
            <textarea id="desc" class="textarea" formControlName="descricao"
                      placeholder="O que este curso cobre, para quem e o diferencial"></textarea>
          </div>

          <div class="row">
            <div class="field grow">
              <label for="categoria">Categoria</label>
              <!-- Select com os tipos de curso CONHECIDOS (+ os ja usados).
                   Para um rotulo fora do elenco, "Outra..." abre o texto livre. -->
              @if (categoriasConhecidas().length > 0) {
                <select id="categoria" class="select" formControlName="categoria">
                  <option value="">Sem categoria</option>
                  @for (cat of categoriasConhecidas(); track cat) {
                    <option [value]="cat">{{ cat }}</option>
                  }
                  <option value="__outra">Outra (digitar)...</option>
                </select>
                @if (form.controls.categoria.value === '__outra') {
                  <input class="input" style="margin-top:.4rem" formControlName="categoriaOutra"
                         maxlength="60" placeholder="Ex.: Astronomia amadora" aria-label="Outra categoria" />
                }
              } @else {
                <input id="categoria" class="input" formControlName="categoria"
                       placeholder="Ex.: Matematica" maxlength="60" />
              }
            </div>
            <div class="field grow">
              <label for="carga">Carga (h)</label>
              <input id="carga" class="input" type="number" min="0" step="0.5" formControlName="cargaHoraria"
                     placeholder="Ex.: 40" />
            </div>
          </div>

          <!-- Periodo da oferta: inicio e fim do curso (vazio = nao informado). -->
          <div class="row">
            <div class="field grow">
              <label for="data-inicio">Data de inicio</label>
              <input id="data-inicio" class="input" type="date" formControlName="dataInicio" />
            </div>
            <div class="field grow">
              <label for="data-fim">Data de fim</label>
              <input id="data-fim" class="input" type="date" formControlName="dataFim" />
            </div>
          </div>
          @if (form.controls.dataInicio.value && form.controls.dataFim.value &&
               form.controls.dataFim.value < form.controls.dataInicio.value) {
            <span class="erro-campo">A data de fim nao pode ser anterior a data de inicio.</span>
          }

          <!-- Capa: upload para a Storage API; guardamos so o fileId (RN07). -->
          <div class="field">
            <label for="capa">Imagem de capa</label>
            <div class="capa-campo" [style.background-image]="previewCapaFundo()">
              @if (!previewCapaUrl()) { <span class="capa-vazia">Sem capa</span> }
            </div>
            <div class="capa-acoes">
              <label class="btn btn-ghost btn-sm">
                {{ imagemCapaFileId() ? 'Trocar imagem' : 'Enviar imagem' }}
                <input id="capa" class="visually-hidden" type="file" accept="image/*"
                       (change)="enviarCapa($event)" [disabled]="enviandoCapa()" />
              </label>
              @if (imagemCapaFileId()) {
                <button class="btn btn-ghost btn-sm" type="button" (click)="removerCapa()">Remover capa</button>
              }
              @if (enviandoCapa()) { <span class="hint">Enviando...</span> }
            </div>
          </div>

          <div class="row">
            <div class="field grow">
              <label for="preco">Preco (R$)</label>
              <input id="preco" class="input" type="number" min="0" step="0.01" formControlName="preco"
                     placeholder="0,00 ou vazio = gratuito" />
            </div>
            <div class="field grow">
              <label for="cor">Cor do card</label>
              <div class="cor-campo">
                <input id="cor" class="input" type="color" formControlName="cor" aria-label="Cor do card" />
                <span class="codigo-cor">{{ form.controls.cor.value | uppercase }}</span>
              </div>
            </div>
          </div>

          <div class="field">
            <label>Sugestoes de cor</label>
            <div class="paleta">
              @for (c of paleta; track c) {
                <button class="amostra" type="button" [style.background]="c"
                        [class.ativa]="form.controls.cor.value.toUpperCase() === c.toUpperCase()"
                        (click)="form.controls.cor.setValue(c)" [attr.aria-label]="'Cor ' + c"></button>
              }
            </div>
          </div>

          <!-- Equipe: SO o ADMIN troca quem da o curso (RN19). O dono vem do
               token e nao entra aqui. -->
          @if (auth.ehAdmin()) {
            <div class="field">
              <label>Professores do curso</label>
              <p class="hint" style="margin:.2rem 0 .5rem">
                Voce e o responsavel pelo curso. Marque colegas que tambem dao aula nele.
              </p>
              @if (professoresDisponiveis().length === 0) {
                <p class="hint">Nenhum outro professor cadastrado.</p>
              } @else {
                <ul class="lista-check">
                  @for (prof of professoresDisponiveis(); track prof.id) {
                    <li>
                      <label class="check">
                        <input type="checkbox" [checked]="equipe().has(prof.id)"
                               (change)="alternarProfessor(prof.id, $event)" />
                        <span>{{ prof.nome }}</span>
                      </label>
                    </li>
                  }
                </ul>
              }
              <div class="field" style="margin-top:.8rem">
                <label for="responsavel">Responsavel pelo curso</label>
                <select id="responsavel" class="select" formControlName="responsavelId">
                  <option [ngValue]="null">O proprio dono (voce)</option>
                  @for (prof of professoresDisponiveis(); track prof.id) {
                    @if (equipe().has(prof.id)) { <option [ngValue]="prof.id">{{ prof.nome }}</option> }
                  }
                </select>
                <span class="hint">O responsavel precisa estar na equipe do curso.</span>
              </div>
            </div>
          }

          <button class="btn btn-primary btn-block" type="submit" [disabled]="salvando() || enviandoCapa()">
            {{ salvando() ? 'Salvando...' : editandoId() ? 'Salvar alteracoes' : 'Criar curso' }}
          </button>
        </form>
      </aside>
    }

    @if (drawerTurma()) {
      <div class="overlay" (click)="fecharTurma()"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-turma">
        <div class="between">
          <h2 id="titulo-turma">Nova turma</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fecharTurma()" aria-label="Fechar">✕</button>
        </div>

        <form [formGroup]="formTurma" (ngSubmit)="salvarTurma()" novalidate style="margin-top:1.25rem">
          @if (erroFormTurma()) { <div class="alert alert-erro" role="alert">{{ erroFormTurma() }}</div> }

          <div class="field">
            <label for="nome-turma">Nome da turma</label>
            <input id="nome-turma" class="input" formControlName="nome" placeholder="Ex.: Turma A - Manha" />
          </div>
          <div class="row">
            <div class="field grow">
              <label for="ano">Ano</label>
              <input id="ano" class="input" formControlName="ano" placeholder="2026" />
            </div>
            <div class="field grow">
              <label for="semestre">Semestre</label>
              <input id="semestre" class="input" formControlName="semestre" placeholder="1" />
            </div>
          </div>

          <button class="btn btn-primary btn-block" type="submit" [disabled]="salvandoTurma()">
            {{ salvandoTurma() ? 'Salvando...' : 'Criar turma' }}
          </button>
        </form>
      </aside>
    }
  `,
  styles: [`
    .curso {
      display: flex; flex-direction: column; padding: 0; overflow: hidden; cursor: pointer;
      transition: box-shadow .18s, transform .18s, border-color .18s;
    }
    .curso:hover { transform: translateY(-3px); box-shadow: var(--shadow-lg); }
    .curso.selecionado { border-color: var(--cor-curso); box-shadow: 0 0 0 3px color-mix(in srgb, var(--cor-curso) 22%, transparent); }

    /* Capa: 16:9 com gradiente da cor do curso. Quando ha imagem, ela cobre a
       area; o gradiente fica por baixo para nao haver "buraco" se a imagem
       falhar (a Storage pode estar fora do ar). */
    .capa {
      position: relative; aspect-ratio: 16 / 9;
      background-image: linear-gradient(135deg, var(--cor-curso), color-mix(in srgb, var(--cor-curso) 55%, #0f172a));
      background-size: cover; background-position: center;
    }
    .capa.com-imagem { background-color: var(--cor-curso); }
    .capa-img {
      position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; display: block;
    }
    .capa-iniciais {
      position: absolute; inset: 0; display: grid; place-items: center;
      font-size: 2.6rem; font-weight: 900; letter-spacing: .04em; color: rgba(255,255,255,.92);
      text-shadow: 0 2px 10px rgba(0,0,0,.25);
    }
    .sem-descricao { color: var(--ink-3); font-style: italic; }
    .equipe { margin: 0; color: var(--ink-3); display: flex; align-items: center; gap: .3rem; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .periodo { margin: 0; color: var(--ink-3); display: flex; align-items: center; gap: .3rem; }

    .categorias { display: flex; flex-wrap: wrap; gap: .45rem; }
    .chip {
      font: inherit; font-size: .8rem; font-weight: 700; cursor: pointer;
      padding: .3rem .8rem; border-radius: var(--r-full);
      border: 1px solid var(--line); background: var(--surface); color: var(--ink-2);
    }
    .chip:hover { border-color: var(--brand); color: var(--brand); }
    .chip.ativa { background: var(--brand); border-color: var(--brand); color: #fff; }
    .selo-categoria {
      position: absolute; left: .75rem; top: 2.35rem; z-index: 1; padding: .15rem .55rem;
      border-radius: var(--r-full); background: rgba(15,23,42,.55); color: #fff;
      font-size: .7rem; font-weight: 700; letter-spacing: .03em; backdrop-filter: blur(4px);
    }

    .detalhe-curso { margin: 0 0 .85rem; color: var(--ink-2); }
    .metas { display: flex; flex-wrap: wrap; gap: .45rem; margin-bottom: 1rem; }
    .equipe-curso { display: flex; flex-direction: column; gap: .5rem; margin-bottom: 1.25rem; }
    .lista-professores { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: .5rem 1rem; }
    .lista-professores li { display: flex; align-items: center; gap: .45rem; }

    .lista-check { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .35rem; }
    .lista-check li { padding: .45rem .6rem; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--soft-bg); }
    .check { display: flex; align-items: center; gap: .65rem; cursor: pointer; font-size: .88rem; }
    /* Selo e botao ficam ACIMA da capa (z-index). Sem isso a imagem cobre os
       controles e o clique no "Editar" cai na imagem. */
    .selo, .editar-curso { z-index: 1; }
    /* Texto em tinta neutra: na cor do curso, o selo some sobre capas da mesma
       tonalidade (o "Curso" azul sumia na capa coral). */
    .selo {
      position: absolute; left: .75rem; top: .75rem; padding: .2rem .6rem; border-radius: var(--r-full);
      background: rgba(255,255,255,.92); color: var(--ink); font-size: .72rem; font-weight: 800;
      letter-spacing: .04em; text-transform: uppercase;
      box-shadow: 0 1px 3px rgba(15,23,42,.18);
    }
    .editar-curso {
      position: absolute; right: .6rem; top: .6rem; background: rgba(255,255,255,.92);
      color: var(--ink); font-weight: 700; backdrop-filter: blur(4px);
    }

    .corpo { display: flex; flex-direction: column; gap: .5rem; padding: 1rem 1.15rem 1.15rem; }
    .curso h3 { font-size: 1.02rem; line-height: 1.3; }
    .descricao {
      margin: 0; color: var(--ink-2);
      display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden;
      min-height: 2.6em;
    }
    .avaliacao { display: flex; align-items: center; gap: .35rem; }
    .estrelas {
      position: relative; display: inline-block; letter-spacing: .04em; font-size: .92rem; line-height: 1;
      --preenchimento: 0%;
    }
    .estrelas-base { color: var(--star-off); }
    .estrelas-cheias {
      position: absolute; left: 0; top: 0; width: var(--preenchimento);
      overflow: hidden; white-space: nowrap; color: #f59e0b;
    }
    .nota { font-size: .86rem; }
    .rodape {
      display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: .35rem .5rem;
      margin-top: auto; padding-top: .75rem; border-top: 1px solid var(--line);
    }
    .preco { font-weight: 800; font-size: 1.05rem; color: var(--cor-curso); }
    .preco.gratuito { color: #059669; }
    .contagem { display: inline-flex; align-items: center; gap: .3rem; font-size: .78rem; color: var(--ink-3); font-weight: 600; }

    .capa-campo {
      height: 120px; border-radius: var(--r-md); border: 1px dashed var(--line);
      background-color: var(--canvas); background-size: cover; background-position: center;
      display: grid; place-items: center; color: var(--ink-3); font-size: .82rem;
    }
    .capa-acoes { display: flex; align-items: center; flex-wrap: wrap; gap: .5rem; }
    /* O input de arquivo nativo exibe rotulos do SISTEMA ("Choose File / No
       file chosen") -- em ingles e fora do design. Fica invisivel e o botao
       em portugues dispara o dialogo via <label>. */
    .visually-hidden {
      position: absolute; width: 1px; height: 1px; padding: 0; margin: -1px;
      overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; border: 0;
    }
    .capa-acoes label.btn { cursor: pointer; }

    .cor-campo { display: flex; align-items: center; gap: .6rem; }
    .cor-campo input[type=color] {
      width: 46px; min-width: 46px; height: 40px; padding: .15rem; cursor: pointer; flex: 0 0 46px;
      border: 1px solid var(--line); border-radius: var(--r-md); background: var(--surface);
    }
    .codigo-cor {
      flex: 1 1 auto; min-width: 0; font-size: .82rem; color: var(--ink-3); font-weight: 600;
      white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
    }
    .paleta { display: flex; flex-wrap: wrap; gap: .45rem; }
    .amostra {
      width: 28px; height: 28px; border-radius: var(--r-full); border: 2px solid transparent;
      cursor: pointer; box-shadow: inset 0 0 0 1px rgba(0,0,0,.08);
    }
    .amostra.ativa { border-color: #0f172a; }

    .turma { cursor: pointer; display: flex; flex-direction: column; gap: .4rem; }
    .turma h3 { font-size: .98rem; }

    /* Turmas do curso no detalhe: a turma expande com as aulas e o botao leva a aula. */
    .professores-aula { display: flex; flex-wrap: wrap; gap: .3rem .5rem; }
    .mini-avatar {
      width: 20px; height: 20px; border-radius: 999px; display: inline-grid; place-items: center;
      background: var(--brand-soft); color: var(--brand); font-size: .62rem; font-weight: 800;
    }
    .aula-detalhe { display: flex; flex-direction: column; gap: .35rem; }
    .meta-linha { display: flex; flex-wrap: wrap; align-items: center; gap: .4rem; }
    .professor-nome { display: inline-flex; align-items: center; gap: .3rem; font-size: .78rem; }
    .lista-aulas { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .4rem; }
    .lista-aulas li { display: flex; align-items: center; gap: .6rem; padding: .5rem .7rem; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--soft-bg); }
    .lista-aulas .data-curta { font-weight: 700; font-size: .76rem; color: var(--brand); white-space: nowrap; }
    .link { color: var(--brand); font-weight: 600; }

    .matriculas { margin-top: 1.25rem; padding-top: 1.25rem; border-top: 1px dashed var(--line); display: flex; flex-direction: column; gap: .75rem; }
    .lista-alunos { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .4rem; }
    .lista-alunos li { display: flex; align-items: center; gap: .7rem; padding: .55rem .75rem; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--soft-bg); }
    .avatar { width: 30px; height: 30px; border-radius: var(--r-full); display: grid; place-items: center; background: var(--accent-soft); color: var(--accent-ink); font-weight: 700; font-size: .78rem; flex: 0 0 auto; }
    .matricular { display: flex; gap: .6rem; }

    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .drawer {
      position: fixed; top: 0; right: 0; height: 100vh; width: min(460px, 100%);
      background: var(--surface); z-index: 50; padding: 1.5rem;
      box-shadow: var(--shadow-lg); overflow-y: auto;
      animation: entrar .18s ease;
    }
    @keyframes entrar { from { transform: translateX(24px); opacity: 0 } to { transform: none; opacity: 1 } }

    @media (max-width: 640px) { .matricular { flex-direction: column; } }
  `],
})
export class ProjetosComponent {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  readonly auth = inject(AuthService);
  readonly storage = inject(StorageFilesService);

  readonly paleta = PALETA;

  readonly projetos = signal<Projeto[]>([]);
  readonly categorias = signal<string[]>([]);
  /** Opcoes do SELECT do formulario (tipos conhecidos + usados). */
  readonly categoriasConhecidas = signal<string[]>([]);
  /** Categoria do filtro da vitrine (null = todos). */
  readonly categoriaAtiva = signal<string | null>(null);
  /** Professores do formulario (ADMIN); o ADMIN nao aparece como co-atuante. */
  readonly professoresDisponiveis = signal<UsuarioCriado[]>([]);
  /** Co-atuantes marcados no formulario (ids). */
  readonly equipe = signal<ReadonlySet<Guid>>(new Set());
  readonly turmas = signal<Classe[]>([]);
  readonly alunos = signal<AlunoResumo[]>([]);
  readonly alunosDisponiveis = signal<UsuarioCriado[]>([]);
  readonly carregando = signal(true);
  readonly carregandoTurmas = signal(false);
  readonly processando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly drawer = signal(false);
  readonly salvando = signal(false);
  readonly erroForm = signal<string | null>(null);
  readonly editandoId = signal<Guid | null>(null);
  /** fileId da capa em edicao no formulario (null = sem capa). */
  readonly imagemCapaFileId = signal<string | null>(null);
  readonly enviandoCapa = signal(false);
  /** Capas cuja imagem falhou ao carregar: cai para o gradiente da cor. */
  private readonly capasComErro = signal<ReadonlySet<string>>(new Set());
  readonly projetoSelecionado = signal<Projeto | null>(null);
  readonly turmaSelecionada = signal<Classe | null>(null);
  /** Aulas da turma aberta (com os professores de cada uma) para o detalhe do curso. */
  readonly aulasDaTurma = signal<Aula[]>([]);
  readonly carregandoAulasTurma = signal(false);
  readonly selecionado = this.projetoSelecionado;

  readonly drawerTurma = signal(false);
  readonly salvandoTurma = signal(false);
  readonly erroFormTurma = signal<string | null>(null);
  // Aluno e PESSOA (id GUID); o <select> guarda o GUID como string.
  readonly alunoParaMatricular = signal<Guid | null>(null);

  readonly form = this.fb.nonNullable.group({
    nome: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(150)]],
    descricao: ['', [Validators.maxLength(1000)]],
    resumo: ['', [Validators.maxLength(300)]],
    categoria: ['', [Validators.maxLength(60)]],
    categoriaOutra: ['', [Validators.maxLength(60)]],
    responsavelId: [null as Guid | null],
    carga: [null as number | null, [Validators.min(0), Validators.max(99999)]],
    dataInicio: ['', []],
    dataFim: ['', []],
    // O input type=number devolve number|null; 0 e "gratuito", igual a vazio.
    preco: [null as number | null, [Validators.min(0)]],
    cor: ['#4F46E5', [Validators.pattern(/^#[0-9A-Fa-f]{6}$/)]],
  });

  readonly formTurma = this.fb.nonNullable.group({
    nome: ['', [Validators.required, Validators.maxLength(150)]],
    ano: ['', [Validators.maxLength(20)]],
    semestre: ['', [Validators.maxLength(20)]],
  });

  constructor() {
    this.carregar();
    if (this.auth.ehAdmin()) {
      this.api.listarUsuarios('PROFESSOR').subscribe({
        next: (us) => this.professoresDisponiveis.set(us),
        error: () => { /* a equipe e opcional; sem a lista o form continua */ },
      });
    }
  }

  carregar(): void {
    this.carregando.set(true);
    this.api.listarProjetos(this.categoriaAtiva()).subscribe({
      next: (p) => { this.projetos.set(p); this.carregando.set(false); },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
    this.api.listarCategorias().subscribe({
      next: (c) => this.categorias.set(c),
      error: () => { /* o filtro e um extra; a vitrine segue sem ele */ },
    });
    this.api.listarCategoriasConhecidas().subscribe({
      next: (c) => this.categoriasConhecidas.set(c),
      error: () => { /* o select cai para o texto livre */ },
    });
  }

  filtrarCategoria(cat: string | null): void {
    this.categoriaAtiva.set(cat);
    this.carregar();
  }

  abrir(): void {
    this.editandoId.set(null);
    this.imagemCapaFileId.set(null);
    this.equipe.set(new Set());
    this.form.reset({ nome: '', descricao: '', resumo: '', categoria: '', categoriaOutra: '', responsavelId: null, carga: null, dataInicio: '', dataFim: '', preco: null, cor: '#4F46E5' });
    this.erroForm.set(null);
    this.drawer.set(true);
  }

  /** Abre o formulario ja preenchido com a vitrine do curso. */
  editar(p: Projeto): void {
    this.editandoId.set(p.id);
    this.imagemCapaFileId.set(p.imagemCapaFileId ?? null);
    this.equipe.set(new Set(p.professores.filter((x) => !x.principal).map((x) => x.id)));
    this.form.reset({
      nome: p.nome,
      descricao: p.descricao ?? '',
      resumo: p.resumo ?? '',
      // Categoria gravada que nao esta no elenco entra como "Outra".
      categoria: p.categoria
        ? (this.categoriasConhecidas().includes(p.categoria) ? p.categoria : '__outra')
        : '',
      categoriaOutra: p.categoria && !this.categoriasConhecidas().includes(p.categoria) ? p.categoria : '',
      responsavelId: p.responsavelId ?? null,
      carga: p.cargaHoraria ?? null,
      dataInicio: p.dataInicio ?? '',
      dataFim: p.dataFim ?? '',
      preco: p.preco ?? null,
      cor: p.cor ?? '#4F46E5',
    });
    this.erroForm.set(null);
    this.drawer.set(true);
  }

  fechar(): void { this.drawer.set(false); }

  salvar(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.salvando.set(true);
    this.erroForm.set(null);
    const { nome, descricao, resumo, categoria, categoriaOutra, responsavelId, carga, dataInicio, dataFim, preco, cor } = this.form.getRawValue();
    // Select -> valor final: "__outra" vira o texto livre digitado.
    const categoriaFinal = categoria === '__outra' ? categoriaOutra : categoria;
    if (dataInicio && dataFim && dataFim < dataInicio) {
      this.salvando.set(false);
      this.erroForm.set('A data de fim nao pode ser anterior a data de inicio.');
      return;
    }
    const payload: ProjetoPayload = {
      nome: nome.trim(),
      descricao: descricao?.trim() || undefined,
      resumo: resumo?.trim() || null,
      categoria: categoriaFinal?.trim() || null,
      cargaHoraria: carga && carga > 0 ? carga : null,
      dataInicio: dataInicio || null,
      dataFim: dataFim || null,
      // 0 ou vazio = gratuito (null no backend).
      preco: preco && preco > 0 ? preco : null,
      imagemCapaFileId: this.imagemCapaFileId(),
      cor,
    };
    // A equipe so vai no corpo para o ADMIN: o servico ignora a lista vinda do
    // professor (RN19), mas nem vale envia-la.
    if (this.auth.ehAdmin()) {
      payload.professorIds = [...this.equipe()];
      // Responsavel: precisa estar na equipe que vai ser gravada agora.
      const equipe = new Set(payload.professorIds);
      payload.responsavelId = responsavelId && equipe.has(responsavelId) ? responsavelId : null;
    }

    const id = this.editandoId();
    const req$ = id ? this.api.atualizarProjeto(id, payload) : this.api.criarProjeto(payload);

    req$.subscribe({
      next: () => {
        this.salvando.set(false);
        this.fechar();
        this.aviso.set(id ? 'Curso atualizado.' : 'Curso criado.');
        this.carregar();
      },
      error: (e) => { this.salvando.set(false); this.erroForm.set(mensagemErro(e)); },
    });
  }

  // ---------------- Vitrine: capa, cor e avaliacao ----------------

  /**
   * Cor do card; cai para o azul da marca quando o curso nao definiu uma.
   * Sem cor, a capa de TODOS os cursos ficaria identica na vitrine -- por isso
   * o padrao varia por curso (deterministico pelo id, sem sortear a cada
   * re-render).
   */
  corDoCurso(p: Projeto): string {
    if (p.cor) return p.cor;
    const hash = [...p.id].reduce((acc, ch) => (acc * 31 + ch.charCodeAt(0)) >>> 0, 0);
    return PALETA[hash % PALETA.length];
  }

  /** Iniciais do curso para a capa sem imagem ("Matematica para o ENEM" -> "ME"). */
  iniciais(nome: string): string {
    const partes = (nome || '?').trim().split(/\s+/).filter((x) => x.length > 2);
    if (partes.length === 0) return (nome || '?').charAt(0).toUpperCase();
    return (partes[0].charAt(0) + (partes[1]?.charAt(0) ?? '')).toUpperCase();
  }

  /** URL publica da capa, ou null (cai para o gradiente da cor). */
  imagemDoCurso(p: Projeto): string | null {
    if (!p.imagemCapaFileId || this.capasComErro().has(p.imagemCapaFileId)) return null;
    return this.storage.publicFileUrl(p.imagemCapaFileId);
  }

  /** `background-image` do card: a capa (se houver) sobre o gradiente da cor. */
  capaFundo(p: Projeto): string {
    const imagem = this.imagemDoCurso(p);
    return imagem ? `url("${imagem}")` : '';
  }

  capaFalhou(p: Projeto): void {
    if (!p.imagemCapaFileId) return;
    this.capasComErro.update((atual) => new Set(atual).add(p.imagemCapaFileId!));
  }

  /** Preview da capa dentro do formulario. */
  previewCapaUrl(): string | null {
    const id = this.imagemCapaFileId();
    return id ? this.storage.publicFileUrl(id) : null;
  }
  previewCapaFundo(): string {
    const url = this.previewCapaUrl();
    return url ? `url("${url}")` : '';
  }

  /** Upload da capa para a Storage API; guarda so o fileId (RN07). */
  enviarCapa(ev: Event): void {
    const input = ev.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    if (!file.type.startsWith('image/')) { this.erroForm.set('Selecione um arquivo de imagem.'); input.value = ''; return; }
    if (file.size > 5 * 1024 * 1024) { this.erroForm.set('Imagem acima de 5 MB.'); input.value = ''; return; }

    this.enviandoCapa.set(true);
    this.erroForm.set(null);
    this.storage.uploadFile(file, file.name, 'Capa do curso').subscribe({
      next: (ref) => { this.enviandoCapa.set(false); this.imagemCapaFileId.set(ref.id); input.value = ''; },
      error: (e) => { this.enviandoCapa.set(false); this.erroForm.set(`Falha no upload: ${mensagemErro(e)}`); input.value = ''; },
    });
  }

  removerCapa(): void { this.imagemCapaFileId.set(null); }

  /** Percentual de preenchimento da barra de estrelas (0..100). */
  percentualEstrelas(media: number): number {
    const m = Math.min(5, Math.max(0, media || 0));
    return (m / 5) * 100;
  }

  /** Nomes da equipe do curso: dono primeiro, depois os co-atuantes. */
  professoresDoCurso(p: Projeto): string {
    return (p.professores ?? []).map((x) => x.nome).join(' · ');
  }

  /** "02/03/2026 a 18/12/2026" (ou só o inicio / "a definir" se so tem fim). */
  periodoDoCurso(p: Projeto): string {
    const fmt = (d: string) => {
      const [a, m, dia] = d.slice(0, 10).split('-');
      return `${dia}/${m}/${a}`;
    };
    if (p.dataInicio && p.dataFim) return `${fmt(p.dataInicio)} a ${fmt(p.dataFim)}`;
    if (p.dataInicio) return `Inicio ${fmt(p.dataInicio)}`;
    if (p.dataFim) return `Ate ${fmt(p.dataFim)}`;
    return '';
  }

  alternarProfessor(id: Guid, ev: Event): void {
    const marcado = (ev.target as HTMLInputElement).checked;
    this.equipe.update((atual) => {
      const novo = new Set(atual);
      if (marcado) novo.add(id); else novo.delete(id);
      return novo;
    });
  }

  selecionar(p: Projeto): void {
    if (this.projetoSelecionado()?.id === p.id) { this.fecharSelecao(); return; }
    this.projetoSelecionado.set(p);
    this.turmaSelecionada.set(null);
    this.carregarTurmas(p.id);
  }

  fecharSelecao(): void {
    this.projetoSelecionado.set(null);
    this.turmaSelecionada.set(null);
    this.turmas.set([]);
    this.aulasDaTurma.set([]);
  }

  carregarTurmas(projetoId: Guid): void {
    this.carregandoTurmas.set(true);
    this.api.listarClasses(projetoId).subscribe({
      next: (c) => { this.turmas.set(c); this.carregandoTurmas.set(false); },
      error: (e) => { this.carregandoTurmas.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  abrirTurma(p: Projeto): void {
    this.formTurma.reset({ nome: '', ano: String(new Date().getFullYear()), semestre: '1' });
    this.erroFormTurma.set(null);
    this.drawerTurma.set(true);
  }
  fecharTurma(): void { this.drawerTurma.set(false); }

  salvarTurma(): void {
    const projeto = this.projetoSelecionado();
    if (!projeto || this.formTurma.invalid) { this.formTurma.markAllAsTouched(); return; }
    this.salvandoTurma.set(true);
    const v = this.formTurma.getRawValue();
    this.api.criarClasse(projeto.id, v.nome.trim(), v.ano?.trim() || undefined, v.semestre?.trim() || undefined).subscribe({
      next: () => {
        this.salvandoTurma.set(false);
        this.fecharTurma();
        this.aviso.set('Turma criada.');
        this.carregarTurmas(projeto.id);
        this.carregar();
      },
      error: (e) => { this.salvandoTurma.set(false); this.erroFormTurma.set(mensagemErro(e)); },
    });
  }

  abrirTurmaDetalhe(c: Classe): void {
    if (this.turmaSelecionada()?.id === c.id) { this.turmaSelecionada.set(null); this.aulasDaTurma.set([]); return; }
    this.turmaSelecionada.set(c);
    this.alunoParaMatricular.set(null);
    this.carregarAlunos(c.id);
    this.carregarAulasDaTurma(c.id);
  }

  /** Aulas da turma com QUEM DA cada aula -- exibidas no detalhe do curso. */
  carregarAulasDaTurma(classeId: Guid): void {
    this.carregandoAulasTurma.set(true);
    this.api.listarAulas({ classeId }).subscribe({
      next: (a) => { this.aulasDaTurma.set(a); this.carregandoAulasTurma.set(false); },
      error: (e) => { this.carregandoAulasTurma.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  dataCurtaAula(iso: string): string {
    return new Date(iso).toLocaleDateString('pt-BR', { day: '2-digit', month: 'short' });
  }

  carregarAlunos(classeId: Guid): void {
    this.api.listarAlunosDaClasse(classeId).subscribe({
      next: (a) => this.alunos.set(a),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
    if (this.auth.ehAdmin()) {
      this.api.listarUsuarios('ALUNO').subscribe({
        next: (us) => {
          const matriculados = new Set(this.alunos().map((a) => a.id));
          this.alunosDisponiveis.set(us.filter((u) => !matriculados.has(u.id)));
        },
        error: () => { },
      });
    }
  }

  matricular(classeId: Guid, ev: Event): void {
    ev.preventDefault();
    const alunoId = this.alunoParaMatricular();
    if (!alunoId) return;
    this.processando.set(true);
    this.api.matricular(classeId, alunoId).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Aluno matriculado.');
        this.carregarAlunos(classeId);
        this.carregarTurmas(this.projetoSelecionado()!.id);
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  desmatricular(classeId: Guid, alunoId: Guid): void {
    this.processando.set(true);
    this.api.desmatricular(classeId, alunoId).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Matricula cancelada.');
        this.carregarAlunos(classeId);
        this.carregarTurmas(this.projetoSelecionado()!.id);
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  valorGuid(ev: Event): Guid | null {
    const v = (ev.target as HTMLSelectElement).value;
    return v ? v : null;
  }
}

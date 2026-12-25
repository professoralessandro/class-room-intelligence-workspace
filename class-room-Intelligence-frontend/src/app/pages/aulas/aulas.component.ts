import { Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError, map } from 'rxjs/operators';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { mensagemErro } from '../../core/auth.interceptor';
import { Aula, Classe, Comentario, FormularioAula, FormularioAulaPainel, Guid, Material, PerguntaFormularioPayload, ProfessorResumo, ProgressoAula, Projeto, RespostaItem, TipoMaterial, TipoPergunta, Visibilidade } from '../../core/models';
import { rotuloStatus, statusDaAula } from '../../core/aula-status';
import { PerfilFotoService } from '../../core/perfil-foto.service';
import { StorageFilesService } from '../../core/storage-files.service';
import { TurmasComponent } from './turmas.component';

/**
 * Aulas.
 *
 * O fluxo principal: escolher a turma, escrever a aula, anexar materiais
 * (arquivo -> Storage API, ou link) e publicar para a turma ou para alunos
 * especificos. Abaixo da lista, os comentarios da aula aberta.
 */
@Component({
  selector: 'app-aulas',
  standalone: true,
  imports: [ReactiveFormsModule, FormsModule, DecimalPipe, TurmasComponent],
  template: `
    <div class="stack">
      @if (!verTurmas()) {
      <header class="between">
        <div>
          <h1>Aulas</h1>
          <p class="muted">Publique a aula da semana com os materiais.</p>
        </div>
        @if (auth.podeGerenciar()) {
          <div class="row wrap">
            <button class="btn btn-ghost" type="button" (click)="abrirTurmas()">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>
              Turmas
            </button>
            <button class="btn btn-accent" type="button" (click)="abrirFormulario()">+ Nova aula</button>
          </div>
        }
      </header>
      }

      @if (verTurmas()) {
        <app-turmas (fechar)="fecharTurmas()" (atualizado)="aoAtualizarTurmas()" />
      } @else {

      @if (erro()) { <div class="alert alert-erro" role="alert">{{ erro() }}</div> }
      @if (aviso()) { <div class="alert alert-ok" role="status">{{ aviso() }}</div> }

      @if (auth.ehAluno()) {
        <div class="card minha-foto">
          @if (perfilFoto.fotoUrl(); as foto) {
            <img class="avatar-foto" [src]="foto" [alt]="'Foto de ' + auth.nome()" />
          } @else {
            <span class="avatar-inicial">{{ auth.nome().charAt(0).toUpperCase() }}</span>
          }
          <div class="grow">
            <strong class="small">Minha foto de perfil</strong>
            <span class="muted small" style="display:block">
              Professores veem esta foto na area de Alunos.
            </span>
            @if (erroFoto()) { <span class="erro-campo">{{ erroFoto() }}</span> }
          </div>
          <input class="input" type="file" accept="image/*" (change)="enviarMinhaFoto($event)"
                 [disabled]="enviandoMinhaFoto()" aria-label="Foto de perfil" style="max-width:220px" />
          @if (enviandoMinhaFoto()) { <span class="hint">Enviando...</span> }
        </div>

        @if (pendenciasDoAluno(); as pend) {
          @if (pend.atrasadas > 0 || pend.pendentes > 0) {
            <div class="alert" [class.alert-erro]="pend.atrasadas > 0" role="status">
              {{ pend.atrasadas }} aula(s) em atraso e {{ pend.pendentes }} pendente(s).
              Conclua a aula para registrar seu progresso.
            </div>
          }
        }
      }

      <div class="filtros card">
        <div class="field" style="margin:0">
          <label for="filtro-turma">Turma</label>
          <select id="filtro-turma" class="select" [ngModel]="classeFiltro()" (ngModelChange)="filtrar($event)">
            <option [ngValue]="null">Todas as turmas</option>
            @for (g of classesPorProjeto(); track g.projetoId) {
              <optgroup [label]="g.projetoNome">
                @for (c of g.classes; track c.id) { <option [ngValue]="c.id">{{ c.nome }}</option> }
              </optgroup>
            }
          </select>
        </div>
        <div class="field" style="margin:0">
          <label for="filtro-busca">Buscar</label>
          <input id="filtro-busca" class="input" [ngModel]="busca()" (ngModelChange)="busca.set($event)"
                 placeholder="Titulo da aula" />
        </div>
      </div>

      @if (carregando()) {
        <div class="stack"><div class="skeleton" style="height:88px"></div><div class="skeleton" style="height:88px"></div></div>
      } @else if (visiveis().length === 0) {
        <div class="vazio">
          <strong>Nenhuma aula</strong>
          {{ busca() ? 'Nenhuma aula com esse titulo.' : 'Publique a primeira aula desta turma.' }}
        </div>
      } @else {
        <div class="stack">
          @for (a of visiveis(); track a.id) {
            <article class="card aula" [class.aberta]="aulaAberta()?.id === a.id" [id]="'aula-' + a.id">
              <div class="between">
                <div class="row">
                  <div class="data">
                    <span class="dia">{{ dia(a.dataAula) }}</span>
                    <span class="mes">{{ mes(a.dataAula) }}</span>
                  </div>
                  <div>
                    <h3>{{ a.titulo }}</h3>
                    <span class="muted small">{{ a.classeNome }} · {{ a.materiais.length }} material(is)@if (a.cargaHoraria) { · {{ a.cargaHoraria | number:'1.0-1' }}h }@if (a.formulario) { · formulario }@if (!a.estreiaImediata && a.dataEstreia) { · estreia {{ a.dataEstreia.slice(0, 10) }} }</span>
                    @if (a.professores.length) {
                      <div class="muted small">{{ nomesProfessores(a) }}</div>
                    }
                  </div>
                </div>
                <div class="row">
                  <span class="badge" [class.badge-brand]="a.paraTurmaInteira" [class.badge-accent]="!a.paraTurmaInteira">
                    {{ a.paraTurmaInteira ? 'Turma inteira' : 'Individual' }}
                  </span>
                  @if (auth.ehAluno()) {
                    <span class="badge" [class.badge-ok]="a.progresso?.concluida"
                          [class.badge-danger]="emAtraso(a)"
                          [class.badge-neutral]="!a.progresso?.concluida && !emAtraso(a)">
                      {{ statusAluno(a) }}
                    </span>
                  }
                  <button class="btn btn-ghost btn-sm" type="button" (click)="abrirAula(a)">
                    {{ aulaAberta()?.id === a.id ? 'Fechar' : 'Abrir' }}
                  </button>
                  @if (auth.podeGerenciar()) {
                    <button class="btn btn-ghost btn-sm" type="button" (click)="editar(a)"
                            aria-label="Editar aula">Editar</button>
                    <button class="btn btn-danger btn-sm" type="button" (click)="desativar(a)"
                            [disabled]="processando()">Remover</button>
                  }
                </div>
              </div>

              @if (aulaAberta()?.id === a.id) {
                <div class="detalhe">
                  <p class="conteudo">{{ a.conteudo }}</p>

                  @if (a.professores.length) {
                    <div class="professores-card">
                      <span class="small muted">Professores:</span>
                      @for (p of a.professores; track p.id) {
                        <span class="professor-nome">
                          <span class="mini-avatar">{{ p.nome.charAt(0) }}</span>{{ p.nome }}
                          @if (p.responsavel) { <span class="badge badge-brand">Responsavel</span> }
                        </span>
                      }
                    </div>
                  }

                  @if (a.materiais.length) {
                    <div class="materiais">
                      @for (m of a.materiais; track m.id) {
                        <!-- VIDEO (CRI-009): player em escala grande, dentro da
                             plataforma. YouTube = iframe; arquivo = <video>;
                             link sem embed = botao para nova aba. -->
                        @if (m.video; as video) {
                          <div class="video-player">
                            @switch (video.fonte) {
                              @case ('Youtube') {
                                <iframe
                                  [src]="youtubeEmbed(video.videoYoutubeId!)"
                                  [title]="'Video: ' + (m.titulo || 'Aula')"
                                  loading="lazy"
                                  referrerpolicy="strict-origin-when-cross-origin"
                                  allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share"
                                  allowfullscreen></iframe>
                              }
                              @case ('Arquivo') {
                                <!-- FileId = arquivo na Storage; sem FileId = link
                                     direto de arquivo (ex.: .mp4). -->
                                <video
                                  [src]="m.arquivoFileId ? storage.publicFileUrl(m.arquivoFileId) : m.urlExterna!"
                                  controls preload="metadata" playsinline
                                  [attr.aria-label]="'Video: ' + (m.titulo || 'Aula')">
                                  Seu navegador nao reproduz este video.
                                  <a [href]="m.arquivoFileId ? storage.publicFileUrl(m.arquivoFileId) : m.urlExterna!"
                                     target="_blank" rel="noopener">Abrir o arquivo</a>.
                                </video>
                              }
                              @case ('Link') {
                                <div class="video-externo">
                                  <p class="small muted">Este video esta num site externo que nao permite exibir aqui.</p>
                                  <a class="btn btn-primary btn-sm" [href]="video.url!" target="_blank" rel="noopener">
                                    Assistir em nova aba
                                  </a>
                                </div>
                              }
                              @default {
                                <div class="video-externo">
                                  <p class="small muted">Video sem arquivo ou link. Edite a aula para anexar o video.</p>
                                </div>
                              }
                            }
                            <div class="video-legenda">
                              <strong class="small">{{ m.titulo || rotuloTipo(m.tipo) }}</strong>
                              <span class="badge badge-neutral">{{ rotuloTipo(m.tipo) }}</span>
                            </div>
                          </div>
                        } @else {
                        <div class="material">
                          @if (youtubeId(m); as yt) {
                            <a class="preview yt" [href]="m.urlExterna!" target="_blank" rel="noopener"
                               [style.background-image]="thumbnailYoutube(yt)" aria-label="Assistir no YouTube">
                              <span class="play">▶</span>
                            </a>
                          } @else if (typeImagem(m)) {
                            <a class="preview" [href]="storage.publicFileUrl(m.arquivoFileId!)" target="_blank" rel="noopener">
                              <img [src]="storage.publicFileUrl(m.arquivoFileId!)" [alt]="m.titulo || 'Imagem'" loading="lazy" />
                            </a>
                          } @else {
                            <span class="preview icone">{{ icone(m.tipo) }}</span>
                          }

                          <div class="grow">
                            <strong class="small">{{ m.titulo || rotuloTipo(m.tipo) }}</strong>
                            <div class="muted small">{{ rotuloTipo(m.tipo) }}</div>
                          </div>

                          <div class="row acoes-material">
                            @if (m.arquivoFileId) {
                              <a class="btn btn-ghost btn-sm" [href]="storage.publicFileUrl(m.arquivoFileId)"
                                 target="_blank" rel="noopener">Abrir</a>
                              <a class="btn btn-ghost btn-sm" [href]="storage.publicFileUrl(m.arquivoFileId)"
                                 [download]="m.titulo || 'material'" rel="noopener">Baixar</a>
                            } @else if (m.urlExterna) {
                              <a class="btn btn-ghost btn-sm" [href]="m.urlExterna" target="_blank" rel="noopener">Abrir link</a>
                            }
                          </div>
                        </div>
                        }

                        @if (pdfPreview(m); as pdfUrl) {
                          <iframe class="pdf" [src]="pdfUrl" title="Pre-visualizacao do PDF"></iframe>
                        }
                      }
                    </div>
                  } @else {
                    <p class="muted small">Sem materiais anexados.</p>
                  }

                  <!-- RN11: so o ALUNO conclui e avalia. -->
                  @if (auth.ehAluno()) {
                    <section class="progresso">
                      @if (!a.progresso?.concluida) {
                        <button class="btn btn-primary" type="button" (click)="concluir(a)" [disabled]="concluindo()">
                          {{ concluindo() ? 'Marcando...' : '✓ Marcar aula como concluida' }}
                        </button>
                        <p class="muted small">Conclua a aula para poder avalia-la.</p>
                      } @else {
                        <div class="concluida-badge">✓ Aula concluida</div>
                        <div class="avaliacao">
                          <span class="small">Sua avaliacao:</span>
                          <div class="estrelas" role="radiogroup" aria-label="Avaliar aula">
                            @for (n of estrelas; track n) {
                              <button class="estrela" type="button" role="radio"
                                      [class.ativa]="n <= (a.progresso?.nota || 0)"
                                      [attr.aria-checked]="n === a.progresso?.nota"
                                      (click)="avaliar(a, n)" [disabled]="avaliando()"
                                      [attr.aria-label]="n + ' estrelas'">★</button>
                            }
                          </div>
                        </div>
                      }
                    </section>
                  }

                  @if (a.quantidadeAvaliacoes > 0) {
                    <div class="rating-publico">
                      <span class="estrelas-leitura">{{ estrelasCheias(a.mediaNotas) }}</span>
                      <span class="small muted">{{ a.mediaNotas.toFixed(1) }} · {{ a.quantidadeAvaliacoes }} avaliacao(oes)</span>
                    </div>
                  }

                  <!-- FORMULARIO DA AULA (prova/questionario) -->
                  @if (a.formulario; as f) {
                    <section class="formulario">
                      <div class="between">
                        <h4>Formulario da aula</h4>
                        @if (f.notaMaxima) { <span class="badge badge-neutral">Nota ate {{ f.notaMaxima | number:'1.0-2' }}</span> }
                      </div>

                      @if (auth.ehAluno()) {
                        <!-- O aluno responde; depois de responder ve o proprio resultado.
                             O GABARITO nao vem no JSON: o servidor so manda as opcoes. -->
                        @if (f.minhaResposta; as r) {
                          <div class="resposta-badge">
                            ✓ Respondido em {{ (r.respondidaEm || '').slice(0, 10) }}
                            @if (r.nota !== null && r.nota !== undefined) {
                              <span class="badge badge-ok">Nota: {{ r.nota | number:'1.0-2' }}{{ f.notaMaxima ? ' / ' + (f.notaMaxima | number:'1.0-2') : '' }}</span>
                            }
                          </div>
                        } @else if (!f.ativo) {
                          <p class="muted small">O formulario nao esta mais aceitando respostas.</p>
                        }

                        @for (q of f.perguntas; track q.id; let qi = $index) {
                          <div class="questao">
                            <p class="enunciado"><strong>{{ qi + 1 }}.</strong> {{ q.enunciado }}</p>
                            @switch (q.tipo) {
                              @case ('Radio') {
                                <div class="opcoes">
                                  @for (o of q.opcoes; track o.id) {
                                    <label class="check">
                                      <input type="radio" [name]="'r-' + a.id + '-' + q.id"
                                             [attr.data-pergunta]="q.id"
                                             [checked]="opcaoEscolhida(a.id, q.id) === o.id"
                                             [disabled]="(!f.ativo && !f.minhaResposta) || enviandoResposta()"
                                             (change)="marcarResposta(a.id, q.id, o.id)" />
                                      <span>{{ o.texto }}</span>
                                    </label>
                                  }
                                </div>
                              }
                              @case ('Numerico') {
                                <input class="input" type="number" step="any" data-tipo="numerico"
                                       [value]="textoResposta(a.id, q.id)"
                                       [disabled]="(!f.ativo && !f.minhaResposta) || enviandoResposta()"
                                       (input)="escreverResposta(a.id, q.id, $any($event.target).value)"
                                       placeholder="Digite o numero" [attr.aria-label]="q.enunciado" />
                              }
                              @default {
                                <textarea class="textarea" data-tipo="texto" [rows]="q.tipo === 'Textarea' ? 3 : 1"
                                          [value]="textoResposta(a.id, q.id)"
                                          [disabled]="(!f.ativo && !f.minhaResposta) || enviandoResposta()"
                                          (input)="escreverResposta(a.id, q.id, $any($event.target).value)"
                                          placeholder="Sua resposta" [attr.aria-label]="q.enunciado"></textarea>
                              }
                            }
                          </div>
                        }

                        @if (f.ativo) {
                          <button class="btn btn-primary btn-sm" type="button" (click)="enviarResposta(a)"
                                  [disabled]="enviandoResposta()">
                            {{ enviandoResposta() ? 'Enviando...' : f.minhaResposta ? 'Atualizar respostas' : 'Enviar respostas' }}
                          </button>
                          @if (f.minhaResposta) {
                            <span class="hint">Reenviar sobrescreve suas respostas; a nota ja lancada e mantida.</span>
                          }
                        }
                      } @else {
                        <!-- Professor/ADMIN: gabarito e correcao. -->
                        @for (q of f.perguntas; track q.id; let qi = $index) {
                          <div class="questao">
                            <p class="enunciado"><strong>{{ qi + 1 }}.</strong> {{ q.enunciado }}
                              <span class="badge badge-neutral">{{ rotuloTipoPergunta(q.tipo) }}</span>
                            </p>
                            @if (q.tipo === 'Radio') {
                              <ul class="opcoes-gabarito">
                                @for (o of q.opcoes; track o.id) {
                                  <li [class.correta]="o.correta">{{ o.texto }} @if (o.correta) { <span class="badge badge-ok">correta</span> }</li>
                                }
                              </ul>
                            } @else if (q.tipo === 'Numerico' && q.respostaEsperada) {
                              <p class="small muted">Resposta esperada: <strong>{{ q.respostaEsperada }}</strong></p>
                            }
                          </div>
                        }

                        @if (painelFormulario()?.aulaId === a.id) {
                          <div class="painel-notas">
                            <p class="small muted">
                              {{ painelFormulario()!.respostas.length }} resposta(s) ·
                              {{ painelFormulario()!.pendentes.length }} aluno(s) sem responder.
                            </p>
                            @if (painelFormulario()!.respostas.length === 0) {
                              <p class="muted small">Nenhum aluno respondeu ainda.</p>
                            }
                            @for (r of painelFormulario()!.respostas; track r.alunoId) {
                              <div class="linha-nota">
                                <div class="grow">
                                  <strong class="small">{{ r.alunoNome }}</strong>
                                  @if (r.totalCorrigiveis > 0) {
                                    <span class="muted small" style="display:block">
                                      {{ r.acertos }}/{{ r.totalCorrigiveis }} na correcao automatica
                                    </span>
                                  }
                                  <div class="respostas-aluno">
                                    @for (item of r.itens; track item.perguntaId) {
                                      <span class="item-resposta"
                                            [class.certo]="item.respondidaCorretamente === true"
                                            [class.errado]="item.respondidaCorretamente === false">
                                        {{ textoDoItem(item, a) }}
                                      </span>
                                    }
                                  </div>
                                </div>
                                <div class="campo-nota">
                                  <!-- type=text + inputmode: aceita "8,5" (a virgula e o
                                       separador brasileiro; number rejeitaria o texto). -->
                                  <input class="input" type="text" inputmode="decimal" data-nota
                                         [value]="r.nota ?? ''"
                                         (change)="lancarNota(a, r.alunoId, $any($event.target).value)"
                                         [attr.placeholder]="f.notaMaxima ? 'Nota /' + f.notaMaxima : 'Nota'"
                                         aria-label="Nota do aluno" />
                                </div>
                              </div>
                            }
                          </div>
                        }
                      }
                    </section>
                  }

                  <section class="comentarios">
                    <h4>Comentarios</h4>
                    @if (comentarios().length === 0) {
                      <p class="muted small">Nenhum comentario ainda.</p>
                    } @else {
                      <ul class="lista-comentarios">
                        @for (c of comentarios(); track c.id) {
                          <li [class.privado]="c.visibilidade === 'Privado'">
                            <div class="between">
                              <strong class="small">{{ c.autorNome }}</strong>
                              @if (c.visibilidade === 'Privado') {
                                <span class="badge badge-danger">Privado</span>
                              }
                            </div>
                            <p class="small">{{ c.texto }}</p>
                          </li>
                        }
                      </ul>
                    }

                    <form class="novo-comentario" [formGroup]="formComentario" (ngSubmit)="comentar()">
                      <textarea class="textarea" formControlName="texto" placeholder="Escreva um comentario..."
                                aria-label="Novo comentario"></textarea>
                      <div class="row">
                        <!-- Comentario de ALUNO e SEMPRE publico (RN03 no servidor):
                             sem seletor, apenas o aviso. Professor/ADMIN escolhem. -->
                        @if (auth.podeVerPrivado()) {
                          <select class="select" formControlName="visibilidade" aria-label="Visibilidade">
                            <option value="Publico">Publico</option>
                            <option value="Privado">Privado (so professores)</option>
                          </select>
                        } @else {
                          <span class="badge">Comentario publico</span>
                        }
                        <button class="btn btn-primary btn-sm" type="submit" [disabled]="comentando()">
                          {{ comentando() ? 'Enviando...' : 'Comentar' }}
                        </button>
                      </div>
                    </form>
                  </section>
                </div>
              }
            </article>
          }
        </div>
      }
      }
    </div>

    @if (drawer()) {
      <div class="overlay" (click)="fecharFormulario()"></div>
      <aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="titulo-aula">
        <div class="between">
          <h2 id="titulo-aula">{{ editandoId() ? 'Editar aula' : 'Nova aula' }}</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="fecharFormulario()" aria-label="Fechar">✕</button>
        </div>

        <form [formGroup]="form" (ngSubmit)="publicar()" novalidate style="margin-top:1.25rem">
          @if (erroForm()) { <div class="alert alert-erro" role="alert">{{ erroForm() }}</div> }

          <div class="field">
            <label for="turma">Turma</label>
            <select id="turma" class="select" [formControl]="form.controls.classeId"
                    [class.desabilitado]="!!editandoId()"
                    [attr.aria-disabled]="editandoId() ? 'true' : null"
                    (change)="aoTrocarTurma(form.controls.classeId.value)">
              <option [ngValue]="null">Selecione...</option>
              @for (g of classesPorProjeto(); track g.projetoId) {
                <optgroup [label]="g.projetoNome">
                  @for (c of g.classes; track c.id) {
                    <option [ngValue]="c.id" [disabled]="!!editandoId() && c.id !== form.controls.classeId.value">{{ c.nome }}</option>
                  }
                </optgroup>
              }
            </select>
            @if (editandoId()) {
              <span class="hint">A turma nao muda na edicao -- para outra turma, publique uma aula nova.</span>
            }
          </div>

          <div class="field">
            <label for="titulo">Titulo</label>
            <input id="titulo" class="input" formControlName="titulo" placeholder="Ex.: Equacoes de 1o grau" />
            @if (form.controls.titulo.touched && form.controls.titulo.invalid) {
              <span class="erro-campo">Informe o titulo.</span>
            }
          </div>

          <div class="row">
            <div class="field grow">
              <label for="data">Data da aula</label>
              <input id="data" class="input" type="date" formControlName="dataAula" />
              @if (form.controls.dataAula.touched && form.controls.dataAula.invalid) {
                <span class="erro-campo">Informe a data.</span>
              }
            </div>
            <div class="field grow">
              <label for="carga-aula">Carga horaria (h)</label>
              <input id="carga-aula" class="input" type="number" min="0" max="999" step="0.5"
                     formControlName="cargaHoraria" placeholder="Ex.: 1.5" />
            </div>
          </div>

          <!-- Professores DESTA aula: da equipe do curso. Vazio = equipe inteira. -->
          <div class="field">
            <label>Professores desta aula</label>
            @if (equipeDaTurma().length === 0) {
              <span class="hint">Selecione a turma para ver os professores do curso.</span>
            } @else {
              <p class="hint" style="margin:.2rem 0 .5rem">
                Marque quem da esta aula. Nada marcado = a equipe inteira do curso e apresentada.
              </p>
              <div class="lista-alunos check-lista">
                @for (p of equipeDaTurma(); track p.id) {
                  <label class="check">
                    <input type="checkbox" [checked]="professoresAula().includes(p.id)"
                           (change)="alternarProfessorDaAula(p.id)" />
                    {{ p.nome }}
                    @if (p.responsavel) { <span class="badge badge-brand" style="font-size:.6rem">Responsavel</span> }
                  </label>
                }
              </div>
            }
          </div>

          <!-- Estreia: na hora ou agendada. O aluno so ve a aula depois dela. -->
          <div class="field">
            <label for="estreia">Estreia da aula</label>
            <select id="estreia" class="select" formControlName="estreiaModo">
              <option value="agora">Estreia na hora (publica ja)</option>
              <option value="data">Agendar estreia para uma data</option>
            </select>
            @if (form.controls.estreiaModo.value === 'data') {
              <input id="data-estreia" class="input" style="margin-top:.4rem" type="date"
                     formControlName="dataEstreia" aria-label="Data de estreia" />
              @if (form.controls.dataEstreia.touched && form.controls.dataEstreia.invalid) {
                <span class="erro-campo">Informe a data de estreia.</span>
              }
            }
          </div>

          <div class="field">
            <label for="conteudo">Conteudo</label>
            <textarea id="conteudo" class="textarea" formControlName="conteudo"
                      placeholder="O que sera visto nesta aula"></textarea>
            @if (form.controls.conteudo.touched && form.controls.conteudo.invalid) {
              <span class="erro-campo">Informe o conteudo.</span>
            }
          </div>

          <div class="field">
            <label for="destino">Publicar para</label>
            <select id="destino" class="select" [ngModel]="modoDestino()" (ngModelChange)="modoDestino.set($event)"
                    [ngModelOptions]="{ standalone: true }">
              <option value="turma">Turma inteira</option>
              <option value="alunos">Alunos especificos</option>
            </select>
          </div>

          @if (modoDestino() === 'alunos') {
            <div class="field">
              <label>Alunos</label>
              @if (editandoId()) {
                <span class="hint">Os destinatarios ja nao mudam numa aula publicada.</span>
              }
              @if (alunosDaTurma().length === 0) {
                <span class="hint">Selecione a turma para listar os alunos.</span>
              } @else {
                <div class="lista-alunos check-lista">
                  @for (al of alunosDaTurma(); track al.id) {
                    <label class="check">
                      <input type="checkbox" [checked]="destinatarios().includes(al.id)"
                             (change)="alternarDestinatario(al.id)" />
                      {{ al.nome }}
                    </label>
                  }
                </div>
              }
            </div>
          }

          <div class="field">
            <label>Materiais</label>

            <div class="row wrap">
              <select class="select" style="max-width:150px" [ngModel]="tipoNovo()" (ngModelChange)="tipoNovo.set($event)"
                      [ngModelOptions]="{ standalone: true }" aria-label="Tipo de material">
                <option value="Youtube">YouTube</option>
                <option value="Link">Link</option>
                <option value="Pdf">PDF</option>
                <option value="Imagem">Imagem</option>
                <option value="Video">Video</option>
              </select>

              @if (tipoNovo() === 'Youtube' || tipoNovo() === 'Link') {
                <input class="input grow" [ngModel]="urlNova()" (ngModelChange)="urlNova.set($event)"
                       [ngModelOptions]="{ standalone: true }" placeholder="https://..." aria-label="URL do material"
                       (keydown.enter)="$event.preventDefault(); adicionarLink()" />
                <button class="btn btn-ghost btn-sm" type="button" (click)="adicionarLink()">Adicionar</button>
              } @else {
                <input class="input grow" type="file" (change)="enviarArquivo($event)"
                       [accept]="tipoNovo() === 'Pdf' ? 'application/pdf' : tipoNovo() === 'Imagem' ? 'image/*' : 'video/*'"
                       aria-label="Arquivo do material" />
              }
            </div>

            @if (enviando()) { <span class="hint">Enviando para a Storage API...</span> }
            @if (erroMaterial()) { <span class="erro-campo">{{ erroMaterial() }}</span> }

            @if (materiais().length) {
              <ul class="lista-materiais">
                @for (m of materiais(); track $index) {
                  <li>
                    <span>{{ icone(m.tipo) }} {{ m.titulo || rotuloTipo(m.tipo) }}</span>
                    <button class="btn btn-ghost btn-sm" type="button" (click)="removerMaterial($index)" aria-label="Remover">✕</button>
                  </li>
                }
              </ul>
            }
          </div>

          <!-- FORMULARIO DA AULA: prova/questionario montado junto com a aula.
               As perguntas sao geradas dinamicamente (texto, textarea, numero
               ou multipla escolha) e a nota e lancada depois, na propria aula. -->
          <div class="field">
            <label for="tem-formulario">Formulario da aula</label>
            <select id="tem-formulario" class="select" [ngModel]="temFormulario()"
                    (ngModelChange)="definirFormulario($event)" [ngModelOptions]="{ standalone: true }">
              <option [ngValue]="false">Sem formulario (aula normal)</option>
              <option [ngValue]="true">Com formulario (prova ou questionario)</option>
            </select>
            @if (temFormulario()) {
              <div class="row" style="margin-top:.5rem">
                <label class="check grow">Contar como prova
                  <span class="hint" style="margin:0">(o professor lanca a nota depois)</span>
                </label>
                <div class="field" style="margin:0; max-width:150px">
                  <label for="nota-maxima">Nota maxima</label>
                  <input id="nota-maxima" class="input" type="number" min="0" max="9999" step="0.5"
                         [ngModel]="notaMaxima()" (ngModelChange)="notaMaxima.set($event === '' ? null : +$event)"
                         [ngModelOptions]="{ standalone: true }" placeholder="Ex.: 10" />
                </div>
              </div>

              <div class="lista-perguntas">
                @for (q of perguntas(); track $index; let qi = $index) {
                  <div class="pergunta-editor">
                    <div class="between">
                      <strong class="small">Questao {{ qi + 1 }}</strong>
                      <button class="btn btn-ghost btn-sm" type="button" (click)="removerPergunta(qi)" aria-label="Remover questao">✕</button>
                    </div>

                    <input class="input" [ngModel]="q.enunciado" (ngModelChange)="alterarEnunciado(qi, $event)"
                           [ngModelOptions]="{ standalone: true }" placeholder="Ex.: Quantos R tem na palavra rua?"
                           [attr.aria-label]="'Enunciado da questao ' + (qi + 1)" />

                    <div class="row">
                      <select class="select" style="max-width:170px" [ngModel]="q.tipo"
                              (ngModelChange)="alterarTipo(qi, $event)" [ngModelOptions]="{ standalone: true }"
                              [attr.aria-label]="'Tipo da questao ' + (qi + 1)">
                        <option value="Texto">Texto (uma linha)</option>
                        <option value="Textarea">Texto longo</option>
                        <option value="Numerico">Numero</option>
                        <option value="Radio">Multipla escolha</option>
                      </select>

                      @if (q.tipo === 'Numerico') {
                        <input class="input grow" [ngModel]="q.respostaEsperada"
                               (ngModelChange)="alterarCorretaNumerica(qi, $event)"
                               [ngModelOptions]="{ standalone: true }"
                               placeholder="Resposta certa (opcional)" aria-label="Resposta esperada" />
                      }
                    </div>

                    @if (q.tipo === 'Radio') {
                      <div class="opcoes-editor">
                        @for (o of q.opcoes; track $index; let oi = $index) {
                          <div class="row">
                            <!-- O radio marca a UNICA opcao correta da questao (gabarito). -->
                            <input type="radio" [name]="'correta-' + qi" [checked]="o.correta"
                                   (change)="marcarCorreta(qi, oi)"
                                   [attr.aria-label]="'Opcao ' + (oi + 1) + ' correta'" />
                            <input class="input grow" [ngModel]="o.texto" (ngModelChange)="alterarOpcao(qi, oi, $event)"
                                   [ngModelOptions]="{ standalone: true }" [attr.placeholder]="'Opcao ' + (oi + 1)"
                                   [attr.aria-label]="'Texto da opcao ' + (oi + 1)" />
                            <button class="btn btn-ghost btn-sm" type="button" (click)="removerOpcao(qi, oi)"
                                    [disabled]="q.opcoes.length <= 2" aria-label="Remover opcao">✕</button>
                          </div>
                        }
                        @if (q.opcoes.length < 10) {
                          <button class="btn btn-ghost btn-sm" type="button" (click)="adicionarOpcao(qi)">+ Opcao</button>
                        }
                        <span class="hint">Marque no circulo qual opcao e a correta.</span>
                      </div>
                    }
                  </div>
                }
              </div>

              <button class="btn btn-ghost btn-sm" type="button" (click)="adicionarPergunta()">+ Adicionar questao</button>
            }
          </div>

          <button class="btn btn-primary btn-block" type="submit" [disabled]="salvando()">
            {{ salvando() ? 'Salvando...' : editandoId() ? 'Salvar alteracoes' : 'Publicar aula' }}
          </button>
        </form>
      </aside>
    }
  `,
  styles: [`
    .filtros { display: grid; grid-template-columns: 1fr 2fr; gap: 1rem; }
    .minha-foto { display: flex; align-items: center; gap: .9rem; padding: .85rem 1rem; }
    .avatar-foto { width: 46px; height: 46px; border-radius: var(--r-full); object-fit: cover; border: 1px solid var(--line); flex: 0 0 auto; }
    .avatar-inicial {
      width: 46px; height: 46px; border-radius: var(--r-full); display: grid; place-items: center;
      background: var(--brand-soft); color: var(--brand); font-weight: 800; flex: 0 0 auto;
    }
    .data {
      display: flex; flex-direction: column; align-items: center; justify-content: center;
      width: 48px; height: 48px; border-radius: var(--r-md); background: var(--brand-soft); color: var(--brand);
      flex: 0 0 auto;
    }
    .dia { font-weight: 800; font-size: 1.05rem; line-height: 1; }
    .mes { font-size: .68rem; text-transform: uppercase; font-weight: 700; }
    .aula.aberta { border-color: var(--brand-line); box-shadow: 0 0 0 3px var(--brand-soft); }
    .detalhe { margin-top: 1rem; padding-top: 1rem; border-top: 1px solid var(--line); display: flex; flex-direction: column; gap: 1rem; }
    .conteudo { white-space: pre-wrap; }

    .materiais { display: flex; flex-direction: column; gap: .5rem; }
    .material { display: flex; align-items: center; gap: .7rem; padding: .55rem .75rem; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--soft-bg); }
    .tipo { font-size: 1rem; }

    /* Preview: thumbnail clicavel do material. */
    .preview {
      flex: 0 0 auto; width: 76px; height: 52px; border-radius: var(--r-sm); overflow: hidden;
      background: var(--canvas); display: flex; align-items: center; justify-content: center;
      border: 1px solid var(--line); text-decoration: none;
    }
    .preview img { width: 100%; height: 100%; object-fit: cover; display: block; }
    .preview.icone { font-size: 1.5rem; }
    .preview.yt { background-size: cover; background-position: center; position: relative; }
    .preview.yt .play {
      position: absolute; inset: 0; display: flex; align-items: center; justify-content: center;
      color: #fff; font-size: 1.3rem; text-shadow: 0 1px 4px rgba(0,0,0,.6);
    }
    .acoes-material { gap: .3rem; flex-wrap: wrap; }
    .pdf { width: 100%; height: 520px; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--surface); }

    /* Player de video (CRI-009): 16:9, largura total da aula, escuro por
       dentro -- video em moldura clara "brilha" na tela. O iframe e o <video>
       ocupam tudo; a legenda fica embaixo, com titulo e tipo. */
    .video-player {
      display: flex; flex-direction: column; gap: .4rem; width: 100%;
    }
    .video-player iframe,
    .video-player video {
      width: 100%; aspect-ratio: 16 / 9; border: 0; border-radius: var(--r-md);
      background: #000; display: block; box-shadow: var(--shadow-sm);
    }
    .video-player iframe { max-height: 68vh; }
    .video-legenda { display: flex; align-items: center; gap: .5rem; flex-wrap: wrap; }
    .video-externo {
      display: flex; flex-direction: column; align-items: center; justify-content: center;
      gap: .6rem; width: 100%; aspect-ratio: 16 / 9; max-height: 48vh;
      border: 1px dashed var(--line); border-radius: var(--r-md); background: var(--canvas);
      padding: 1rem; text-align: center;
    }

    /* Progresso + estrelas (RN11). */
    .progresso { display: flex; flex-direction: column; gap: .5rem; padding: .8rem; border: 1px dashed var(--line); border-radius: var(--r-md); background: var(--canvas); }
    .concluida-badge { color: #15803d; font-weight: 700; font-size: .9rem; }
    .avaliacao { display: flex; align-items: center; gap: .6rem; flex-wrap: wrap; }
    .estrelas { display: inline-flex; gap: .1rem; }
    .estrela { background: none; border: 0; cursor: pointer; font-size: 1.7rem; line-height: 1; color: var(--star-off); padding: 0 .05rem; }
    .estrela.ativa { color: #f59e0b; }
    .estrela:disabled { cursor: default; }
    .rating-publico { display: flex; align-items: center; gap: .5rem; }
    .estrelas-leitura { color: #f59e0b; letter-spacing: .05em; }

    .professores-card { display: flex; flex-wrap: wrap; align-items: center; gap: .35rem .6rem; }
    .professor-nome { display: inline-flex; align-items: center; gap: .3rem; font-size: .8rem; }
    .mini-avatar {
      width: 20px; height: 20px; border-radius: 999px; display: inline-grid; place-items: center;
      background: var(--brand-soft); color: var(--brand); font-size: .62rem; font-weight: 800;
    }

    .comentarios { border-top: 1px dashed var(--line); padding-top: 1rem; }
    .comentarios h4 { font-size: .9rem; margin-bottom: .6rem; }
    .lista-comentarios { list-style: none; margin: 0 0 .8rem; padding: 0; display: flex; flex-direction: column; gap: .5rem; }
    .lista-comentarios li { padding: .6rem .75rem; border-radius: var(--r-md); background: var(--canvas); }
    .lista-comentarios li.privado { background: var(--danger-soft); border: 1px solid var(--danger-line); }
    .novo-comentario { display: flex; flex-direction: column; gap: .5rem; }
    .novo-comentario .textarea { min-height: 68px; }

    .overlay { position: fixed; inset: 0; background: rgba(15,23,42,.35); z-index: 40; }
    .drawer {
      position: fixed; top: 0; right: 0; height: 100vh; width: min(520px, 100%);
      background: var(--surface); z-index: 50; padding: 1.5rem; overflow-y: auto;
      box-shadow: var(--shadow-lg); animation: entrar .18s ease;
    }
    @keyframes entrar { from { transform: translateX(24px); opacity: 0 } to { transform: none; opacity: 1 } }

    .lista-alunos { display: flex; flex-direction: column; gap: .3rem; max-height: 160px; overflow-y: auto; padding: .4rem; border: 1px solid var(--line); border-radius: var(--r-md); }
    .check { display: flex; align-items: center; gap: .5rem; font-size: .88rem; }
    .lista-materiais { list-style: none; margin: .6rem 0 0; padding: 0; display: flex; flex-direction: column; gap: .3rem; }
    .lista-materiais li { display: flex; align-items: center; justify-content: space-between; gap: .5rem; padding: .4rem .6rem; background: var(--canvas); border-radius: var(--r-sm); font-size: .86rem; }

    /* Formulario da aula (prova/questionario). */
    .formulario { border: 1px solid var(--brand-line); background: var(--brand-soft); border-radius: var(--r-md); padding: .9rem; display: flex; flex-direction: column; gap: .6rem; }
    .formulario h4 { font-size: .95rem; margin: 0; }
    .resposta-badge { display: flex; align-items: center; gap: .5rem; flex-wrap: wrap; color: #15803d; font-weight: 700; font-size: .85rem; }
    .questao { background: var(--surface); border: 1px solid var(--line); border-radius: var(--r-md); padding: .7rem .8rem; display: flex; flex-direction: column; gap: .45rem; }
    .questao .enunciado { margin: 0; display: flex; align-items: center; gap: .4rem; flex-wrap: wrap; }
    .opcoes { display: flex; flex-direction: column; gap: .3rem; }
    .opcoes-gabarito { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: .2rem; font-size: .86rem; }
    .opcoes-gabarito li { display: flex; align-items: center; gap: .4rem; }
    .opcoes-gabarito li.correta { font-weight: 700; }
    .painel-notas { display: flex; flex-direction: column; gap: .5rem; border-top: 1px dashed var(--line); padding-top: .6rem; }
    .linha-nota { display: flex; align-items: flex-start; gap: .6rem; padding: .5rem .6rem; background: var(--surface); border: 1px solid var(--line); border-radius: var(--r-sm); }
    .campo-nota { width: 92px; flex: 0 0 auto; }
    .respostas-aluno { display: flex; flex-wrap: wrap; gap: .25rem; margin-top: .25rem; }
    .item-resposta { font-size: .74rem; padding: .12rem .4rem; border-radius: var(--r-sm); background: var(--canvas); border: 1px solid var(--line); }
    .item-resposta.certo { border-color: #86efac; background: #f0fdf4; }
    .item-resposta.errado { border-color: #fca5a5; background: #fef2f2; }

    /* Editor do formulario (drawer). */
    .lista-perguntas { display: flex; flex-direction: column; gap: .6rem; margin: .6rem 0; }
    .pergunta-editor { display: flex; flex-direction: column; gap: .45rem; padding: .6rem; border: 1px solid var(--line); border-radius: var(--r-md); background: var(--canvas); }
    .opcoes-editor { display: flex; flex-direction: column; gap: .3rem; }
    .opcoes-editor .input { min-width: 0; }

    @media (max-width: 640px) {
      .pdf { height: 360px; }
      .material { flex-wrap: wrap; }
      .filtros { grid-template-columns: 1fr; }
      .minha-foto { flex-wrap: wrap; }
      /* Cabecalho do card de aula: data + titulo + acoes nao cabem em 390px.
         Empilha e deixa a linha de acoes quebrar em vez de estourar a pagina. */
      .aula > .between { flex-wrap: wrap; align-items: flex-start; }
      .aula > .between > .row:last-child { flex-wrap: wrap; width: 100%; }
      .aula > .between > .row:last-child .btn { flex: 1 1 auto; }
    }
  `],
})
export class AulasComponent {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  readonly auth = inject(AuthService);
  readonly storage = inject(StorageFilesService);
  readonly perfilFoto = inject(PerfilFotoService);
  private readonly sanitizer = inject(DomSanitizer);

  /**
   * Cache dos iframes do YouTube por id (CRI-009).
   *
   * Por que nao `[src]="url"` direto: o Angular trata `iframe.src` como URL de
   * RECURSO e aplica sanitizacao; um valor que ele nao reconhece vira
   * `unsafe:`/some, e o video fica em branco (o defeito pego no E2E). Como a URL
   * e montada por NOS a partir de um id de 11 caracteres (regex no servidor),
   * `bypassSecurityTrustResourceUrl` e seguro aqui. O cache evita recriar o
   * objeto a cada ciclo de deteccao de mudanca (o que recarregaria o iframe).
   */
  private readonly embeds = new Map<string, SafeResourceUrl>();

  readonly aulas = signal<Aula[]>([]);
  readonly classes = signal<Classe[]>([]);

  // CRI-014: tela de Turmas dentro da rota /app/aulas (ADMIN/PROFESSOR).
  readonly verTurmas = signal(false);

  /**
   * Turmas agrupadas por projeto.
   *
   * O nome da turma so e unico DENTRO do projeto (indice (ProjetoId, Nome)).
   * Uma lista achatada mostrava "Turma A" tres vezes sem dizer de qual
   * projeto -- o usuario escolhia a turma errada sem ter como saber.
   */
  readonly classesPorProjeto = computed(() => {
    const grupos = new Map<Guid, { projetoId: Guid; projetoNome: string; classes: Classe[] }>();
    for (const c of this.classes()) {
      const g = grupos.get(c.projetoId) ?? {
        projetoId: c.projetoId,
        projetoNome: c.projetoNome ?? `Projeto ${c.projetoId}`,
        classes: [],
      };
      g.classes.push(c);
      grupos.set(c.projetoId, g);
    }
    return [...grupos.values()]
      .map((g) => ({ ...g, classes: [...g.classes].sort((a, b) => a.nome.localeCompare(b.nome)) }))
      .sort((a, b) => a.projetoNome.localeCompare(b.projetoNome));
  });
  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly classeFiltro = signal<Guid | null>(null);
  readonly busca = signal('');
  readonly aulaAberta = signal<Aula | null>(null);
  readonly comentarios = signal<Comentario[]>([]);
  readonly comentando = signal(false);
  readonly processando = signal(false);
  readonly concluindo = signal(false);
  readonly avaliando = signal(false);

  /** Estrelas 1..5 do seletor de avaliacao. */
  readonly estrelas = [1, 2, 3, 4, 5] as const;

  readonly drawer = signal(false);
  readonly salvando = signal(false);
  readonly erroForm = signal<string | null>(null);
  /** Aula em edicao (null = criando). O formulario e o mesmo nos dois modos. */
  readonly editandoId = signal<Guid | null>(null);
  /**
   * Turma escolhida ANTES de entrar em modo edicao. `editandoId()` tambem e
   * setado em `editar()` antes de carregar a turma, entao sem este campo o
   * guarda de `aoTrocarTurma` recusaria a propria turma da aula.
   */
  private turmaAnteriorEdicao: Guid | null = null;

  readonly modoDestino = signal<'turma' | 'alunos'>('turma');
  // Aluno e uma PESSOA: id GUID. Turma/aula/projeto continuam com id number.
  readonly alunosDaTurma = signal<{ id: Guid; nome: string }[]>([]);
  readonly destinatarios = signal<Guid[]>([]);
  /** Professores DESTA aula (ids); vazio = equipe inteira do curso. */
  readonly professoresAula = signal<Guid[]>([]);
  /** Equipe do curso da turma escolhida (dono + co-atuantes + responsavel). */
  readonly equipeDaTurma = signal<ProfessorResumo[]>([]);

  readonly tipoNovo = signal<TipoMaterial>('Youtube');
  readonly urlNova = signal('');
  readonly materiais = signal<Material[]>([]);
  readonly enviando = signal(false);
  readonly erroMaterial = signal<string | null>(null);

  // ---------------- Formulario da aula (prova/questionario) ----------------

  /** "Contar como prova" no cadastro: true = a aula leva formulario. */
  readonly temFormulario = signal(false);
  readonly notaMaxima = signal<number | null>(null);
  readonly perguntas = signal<PerguntaFormularioPayload[]>([]);

  /** Painel de correcao (gabarito + respostas) carregado por aula aberta. */
  readonly painelFormulario = signal<FormularioAulaPainel | null>(null);
  readonly enviandoResposta = signal(false);

  /**
   * Rascunho das respostas do ALUNO por aula: valores DIGITADOS (texto e
   * numero) e a opcao marcada em cada questao radio. Um `Map` reativo (signal)
   * mantem os inputs preenchidos entre ciclos; sobe para o servidor no
   * "Enviar respostas".
   */
  private readonly rascunhos = signal<Map<Guid, Map<Guid, { texto?: string; opcaoId?: Guid | null }>>>(new Map());

  readonly form = this.fb.nonNullable.group({
    classeId: [null as Guid | null, [Validators.required]],
    titulo: ['', [Validators.required, Validators.maxLength(200)]],
    dataAula: ['', [Validators.required]],
    // Carga da aula em horas (ex.: 1.5). Vazio = nao informada.
    cargaHoraria: [null as number | null, [Validators.min(0), Validators.max(999)]],
    // Estreia: "agora" = visivel ja; "data" = so a partir de dataEstreia.
    estreiaModo: ['agora' as 'agora' | 'data'],
    dataEstreia: ['', []],
    conteudo: ['', [Validators.required]],
  });

  readonly formComentario = this.fb.nonNullable.group({
    texto: ['', [Validators.required, Validators.maxLength(2000)]],
    visibilidade: ['Publico' as Visibilidade, [Validators.required]],
  });

  readonly visiveis = computed(() => {
    const termo = this.busca().trim().toLowerCase();
    if (!termo) return this.aulas();
    return this.aulas().filter((a) => a.titulo.toLowerCase().includes(termo));
  });

  constructor() {
    this.carregarClasses();
    this.carregarAulas();

    // Navegacao vinda do CALENDARIO / do detalhe do curso: ?aulaId&classeId.
    // A aula so pode ser aberta depois que a lista chegou (o cartao precisa
    // existir); por isso o subscribe roda sobre `aulas`.
    const qp = this.route.snapshot.queryParamMap;
    const aulaId = qp.get('aulaId');
    const classeId = qp.get('classeId');
    if (classeId) {
      this.classeFiltro.set(classeId);
      this.carregarAulas();
    }
    if (aulaId) {
      this.pendenteAulaId = aulaId;
    }
  }

  /** Aula a abrir quando a listagem chegar (deep link do calendario). */
  private pendenteAulaId: Guid | null = null;

  // ---------------- CRI-014: Turmas (dentro da rota /app/aulas) ----------------

  abrirTurmas(): void {
    this.verTurmas.set(true);
  }

  fecharTurmas(): void {
    this.verTurmas.set(false);
    this.carregarClasses();
  }

  /** Uma turma foi criada/editada/removida: os filtros de turma recarregam. */
  aoAtualizarTurmas(): void {
    this.carregarClasses();
  }

  carregarClasses(): void {
    this.api.listarProjetos().subscribe({
      next: (projetos: Projeto[]) => {
        if (projetos.length === 0) return;
        const pedidos = projetos.map((p) =>
          this.api.listarClasses(p.id).pipe(
            catchError(() => of([] as Classe[])),
            // O DTO de classe nao traz o nome do projeto; carimba aqui para o
            // <optgroup> e para qualquer rotulo que precise do contexto.
            map((cs) => cs.map((c) => ({ ...c, projetoNome: p.nome }))),
          ),
        );
        forkJoin(pedidos).subscribe((listas) => {
          this.classes.set(listas.flat());
        });
      },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  carregarAulas(): void {
    this.carregando.set(true);
    this.api.listarAulas({ classeId: this.classeFiltro() ?? undefined }).subscribe({
      next: (a) => {
        this.aulas.set(a);
        this.carregando.set(false);
        this.abrirPendente(a);
      },
      error: (e) => { this.carregando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  /** Abre e rola ate a aula pedida por query param (uma vez). */
  private abrirPendente(aulas: Aula[]): void {
    const id = this.pendenteAulaId;
    if (!id) return;
    this.pendenteAulaId = null;
    const aula = aulas.find((a) => a.id === id);
    if (!aula) return;
    this.abrirAula(aula);
    setTimeout(() => document.getElementById('aula-' + id)?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 150);
  }

  filtrar(id: Guid | null): void {
    this.classeFiltro.set(id);
    this.aulaAberta.set(null);
    this.carregarAulas();
  }

  abrirAula(a: Aula): void {
    if (this.aulaAberta()?.id === a.id) { this.aulaAberta.set(null); return; }
    this.aulaAberta.set(a);
    this.formComentario.reset({ texto: '', visibilidade: 'Publico' });
    this.api.listarComentarios(a.id).subscribe({
      next: (c) => this.comentarios.set(c),
      error: (e) => this.erro.set(mensagemErro(e)),
    });
    // O detalhe traz progresso do aluno + media de notas (RN11). A lista nao
    // carrega progresso individual (evita N chamadas); busca ao abrir.
    this.api.obterAula(a.id).subscribe({
      next: (detalhe) => {
        this.aulaAberta.set(detalhe);
        this.aulas.update((l) => l.map((x) => (x.id === detalhe.id ? { ...x, ...detalhe } : x)));
        this.prepararFormulario(detalhe);
      },
      error: () => { /* mantem o resumo ja exibido */ },
    });
  }

  // =========================================================================
  // FORMULARIO DA AULA (prova/questionario)
  // =========================================================================

  /** Rascunho ja preenchido com a ultima resposta do aluno (se houver). */
  private prepararFormulario(a: Aula): void {
    this.painelFormulario.set(null);
    const form = a.formulario;
    if (!form) return;

    if (this.auth.ehAluno()) {
      const mapa = new Map<Guid, { texto?: string; opcaoId?: Guid | null }>();
      for (const item of form.minhaResposta?.itens ?? []) {
        mapa.set(item.perguntaId, {
          texto: item.opcaoId
            ? undefined
            : item.valorNumero !== null && item.valorNumero !== undefined
              ? String(item.valorNumero)
              : item.valorTexto ?? '',
          opcaoId: item.opcaoId ?? null,
        });
      }
      this.rascunhos.update((m) => new Map(m).set(a.id, mapa));
      return;
    }

    // Professor/ADMIN: gabarito e respostas da turma vem de um GET a parte.
    this.api.obterPainelFormulario(a.id).subscribe({
      next: (p) => { if (this.aulaAberta()?.id === a.id) this.painelFormulario.set(p); },
      error: () => { /* sem painel, o gabarito do detalhe ja aparece */ },
    });
  }

  /** "Contar como prova": liga/desliga o formulario e ja cria uma questao vazia. */
  definirFormulario(ativo: boolean): void {
    this.temFormulario.set(ativo);
    if (ativo && this.perguntas().length === 0) this.adicionarPergunta();
  }

  private novaPergunta(): PerguntaFormularioPayload {
    return { enunciado: '', tipo: 'Texto', respostaEsperada: null, opcoes: [] };
  }

  adicionarPergunta(): void {
    this.perguntas.update((l) => [...l, this.novaPergunta()]);
  }

  removerPergunta(i: number): void {
    this.perguntas.update((l) => l.filter((_, idx) => idx !== i));
  }

  private alterarPergunta(i: number, mudanca: Partial<PerguntaFormularioPayload>): void {
    this.perguntas.update((l) => l.map((p, idx) => (idx === i ? { ...p, ...mudanca } : p)));
  }

  alterarEnunciado(i: number, enunciado: string): void {
    this.alterarPergunta(i, { enunciado });
  }

  alterarCorretaNumerica(i: number, valor: string): void {
    this.alterarPergunta(i, { respostaEsperada: valor });
  }

  /**
   * Troca o tipo da questao. Ao escolher Radio numa questao sem opcoes, nascem
   * quatro (o exemplo classico "1, 2, 3, 4"); os outros tipos descartam as
   * opcoes e o gabarito numerico, que nao fazem sentido fora do seu tipo.
   */
  alterarTipo(i: number, tipo: TipoPergunta): void {
    const opcoes = tipo === 'Radio'
      ? (this.perguntas()[i].opcoes.length >= 2
          ? this.perguntas()[i].opcoes
          : [{ texto: '', correta: true }, { texto: '', correta: false }, { texto: '', correta: false }, { texto: '', correta: false }])
      : [];
    this.alterarPergunta(i, {
      tipo,
      opcoes,
      respostaEsperada: tipo === 'Numerico' ? this.perguntas()[i].respostaEsperada : null,
    });
  }

  adicionarOpcao(i: number): void {
    const q = this.perguntas()[i];
    if (q.opcoes.length >= 10) return;
    // A primeira opcao marcada sem nenhuma correta vira a correta.
    const opcoes = [...q.opcoes, { texto: '', correta: !q.opcoes.some((o) => o.correta) }];
    this.alterarPergunta(i, { opcoes });
  }

  removerOpcao(i: number, oi: number): void {
    const q = this.perguntas()[i];
    if (q.opcoes.length <= 2) return;
    const opcoes = q.opcoes.filter((_, idx) => idx !== oi);
    // Se saiu a correta, a primeira assume o gabarito (sempre UMA correta).
    if (!opcoes.some((o) => o.correta)) opcoes[0] = { ...opcoes[0], correta: true };
    this.alterarPergunta(i, { opcoes });
  }

  alterarOpcao(i: number, oi: number, texto: string): void {
    const opcoes = this.perguntas()[i].opcoes.map((o, idx) => (idx === oi ? { ...o, texto } : o));
    this.alterarPergunta(i, { opcoes });
  }

  /** Marca a opcao CORRETA (radio): so uma por questao. */
  marcarCorreta(i: number, oi: number): void {
    const opcoes = this.perguntas()[i].opcoes.map((o, idx) => ({ ...o, correta: idx === oi }));
    this.alterarPergunta(i, { opcoes });
  }

  /**
   * Valida e monta o bloco do formulario para o corpo da aula. Devolve
   * `payload: null` quando a aula nao tem formulario, e a mensagem de erro
   * quando falta alguma coisa -- o servidor valida de novo, mas avisar antes
   * evita perder o que foi digitado.
   */
  private montarFormulario(): { payload?: { notaMaxima: number | null; perguntas: PerguntaFormularioPayload[] } | null; erro?: string } {
    if (!this.temFormulario()) return { payload: null };

    const perguntas = this.perguntas();
    if (perguntas.length === 0) return { erro: 'Adicione ao menos uma questao ao formulario.' };

    for (let i = 0; i < perguntas.length; i++) {
      const q = perguntas[i];
      if (!q.enunciado.trim()) return { erro: `Questao ${i + 1}: informe o enunciado.` };
      if (q.tipo === 'Radio') {
        const opcoes = q.opcoes.map((o) => ({ ...o, texto: o.texto.trim() })).filter((o) => o.texto);
        if (opcoes.length < 2) return { erro: `Questao ${i + 1}: a multipla escolha precisa de ao menos 2 opcoes.` };
        if (opcoes.filter((o) => o.correta).length !== 1) return { erro: `Questao ${i + 1}: marque uma opcao correta.` };
        q.opcoes = opcoes;
      }
    }

    return {
      payload: {
        notaMaxima: this.notaMaxima(),
        perguntas: perguntas.map((q) => ({
          enunciado: q.enunciado.trim(),
          tipo: q.tipo,
          respostaEsperada: q.tipo === 'Numerico' ? (q.respostaEsperada || null) : null,
          opcoes: q.tipo === 'Radio' ? q.opcoes : [],
        })),
      },
    };
  }

  // ---------------- Respostas do ALUNO ----------------

  private mapaRespostas(aulaId: Guid): Map<Guid, { texto?: string; opcaoId?: Guid | null }> {
    return this.rascunhos().get(aulaId) ?? new Map();
  }

  opcaoEscolhida(aulaId: Guid, perguntaId: Guid): Guid | null {
    return this.mapaRespostas(aulaId).get(perguntaId)?.opcaoId ?? null;
  }

  textoResposta(aulaId: Guid, perguntaId: Guid): string {
    return this.mapaRespostas(aulaId).get(perguntaId)?.texto ?? '';
  }

  marcarResposta(aulaId: Guid, perguntaId: Guid, opcaoId: Guid): void {
    this.rascunhos.update((m) => {
      const aulas = new Map(m);
      const resposta = new Map(aulas.get(aulaId) ?? new Map());
      resposta.set(perguntaId, { opcaoId });
      aulas.set(aulaId, resposta);
      return aulas;
    });
  }

  escreverResposta(aulaId: Guid, perguntaId: Guid, texto: string): void {
    this.rascunhos.update((m) => {
      const aulas = new Map(m);
      const resposta = new Map(aulas.get(aulaId) ?? new Map());
      resposta.set(perguntaId, { texto, opcaoId: null });
      aulas.set(aulaId, resposta);
      return aulas;
    });
  }

  /** Envia as respostas da aula. Todas as questoes sao obrigatorias. */
  enviarResposta(a: Aula): void {
    const f = a.formulario;
    if (!f) return;

    const rascunho = this.mapaRespostas(a.id);
    const itens = [];
    for (let i = 0; i < f.perguntas.length; i++) {
      const q = f.perguntas[i];
      const r = rascunho.get(q.id);
      if (q.tipo === 'Radio' && !r?.opcaoId) { this.erro.set(`Questao ${i + 1}: escolha uma opcao.`); return; }
      if (q.tipo === 'Numerico' && !r?.texto?.trim()) { this.erro.set(`Questao ${i + 1}: digite o numero.`); return; }
      if ((q.tipo === 'Texto' || q.tipo === 'Textarea') && !r?.texto?.trim()) { this.erro.set(`Questao ${i + 1}: escreva a resposta.`); return; }

      itens.push({
        perguntaId: q.id,
        opcaoId: q.tipo === 'Radio' ? r!.opcaoId : null,
        valorTexto: q.tipo === 'Radio' ? null : r!.texto!.trim(),
        valorNumero: q.tipo === 'Numerico' ? Number(r!.texto!.replace(',', '.')) : null,
      });
    }

    this.enviandoResposta.set(true);
    this.erro.set(null);
    this.api.responderFormulario(a.id, itens).subscribe({
      next: (resposta) => {
        this.enviandoResposta.set(false);
        this.aviso.set('Respostas enviadas. Voce pode corrigir enquanto o formulario estiver aberto.');
        this.aulaAberta.update((x) => (x && x.id === a.id
          ? { ...x, formulario: { ...x.formulario!, minhaResposta: resposta } }
          : x));
        this.aulas.update((l) => l.map((x) => (x.id === a.id && x.formulario
          ? { ...x, formulario: { ...x.formulario, minhaResposta: resposta } }
          : x)));
      },
      error: (e) => { this.enviandoResposta.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  rotuloTipoPergunta(t: TipoPergunta): string {
    return { Texto: 'Texto', Textarea: 'Texto longo', Numerico: 'Numero', Radio: 'Multipla escolha' }[t];
  }

  /** Texto da resposta de um item, resolvendo a opcao escolhida pelo id. */
  textoDoItem(item: RespostaItem, a: Aula): string {
    if (item.opcaoId) {
      for (const q of a.formulario?.perguntas ?? []) {
        const opcao = q.opcoes.find((o) => o.id === item.opcaoId);
        if (opcao) return opcao.texto;
      }
      return 'opcao removida';
    }
    if (item.valorNumero !== null && item.valorNumero !== undefined) return String(item.valorNumero);
    return item.valorTexto ?? '';
  }

  /**
   * Nota lancada pelo professor (OPCIONAL). Campo vazio = remove a nota. O
   * valor e conferido pelo servidor contra a nota maxima da prova.
   */
  lancarNota(a: Aula, alunoId: Guid, valor: string): void {
    const texto = (valor ?? '').trim();
    const nota = texto === '' ? null : Number(texto.replace(',', '.'));
    if (nota !== null && Number.isNaN(nota)) { this.erro.set('Nota invalida.'); return; }

    this.api.lancarNotaFormulario(a.id, alunoId, nota).subscribe({
      next: (atualizada) => {
        this.painelFormulario.update((p) => p && p.aulaId === a.id
          ? { ...p, respostas: p.respostas.map((r) => (r.alunoId === alunoId ? { ...r, ...atualizada } : r)) }
          : p);
        this.aviso.set(nota === null ? 'Nota removida.' : 'Nota lancada.');
      },
      error: (e) => this.erro.set(mensagemErro(e)),
    });
  }

  concluir(a: Aula): void {
    this.concluindo.set(true);
    this.api.concluirAula(a.id).subscribe({
      next: (p) => {
        this.concluindo.set(false);
        this.atualizarProgresso(a.id, p);
      },
      error: (e) => { this.concluindo.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  avaliar(a: Aula, nota: number): void {
    this.avaliando.set(true);
    this.api.avaliarAula(a.id, nota).subscribe({
      next: (p) => {
        this.avaliando.set(false);
        this.atualizarProgresso(a.id, p);
        this.aviso.set('Obrigado por avaliar a aula!');
        // A media muda apos votar: recarrega o detalhe para refletir o rating.
        this.recarregarDetalhe(a.id);
      },
      error: (e) => { this.avaliando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  private atualizarProgresso(aulaId: Guid, progresso: ProgressoAula): void {
    this.aulaAberta.update((x) => (x && x.id === aulaId ? { ...x, progresso } : x));
    this.aulas.update((l) => l.map((x) => (x.id === aulaId ? { ...x, progresso } : x)));
  }

  private recarregarDetalhe(aulaId: Guid): void {
    this.api.obterAula(aulaId).subscribe({
      next: (d) => {
        if (this.aulaAberta()?.id === aulaId) this.aulaAberta.set(d);
        this.aulas.update((l) => l.map((x) => (x.id === aulaId ? { ...x, ...d } : x)));
      },
      error: () => { /* nao bloqueia */ },
    });
  }

  comentar(): void {
    const aula = this.aulaAberta();
    if (!aula || this.formComentario.invalid) { this.formComentario.markAllAsTouched(); return; }
    this.comentando.set(true);
    const { texto, visibilidade } = this.formComentario.getRawValue();
    // Aluno nao tem o seletor: manda Publico sempre (o backend forca de qualquer
    // forma, mas explicitamente evita um 403 de "privado" que o aluno nao pediu).
    const vis = this.auth.podeVerPrivado() ? visibilidade : 'Publico';
    this.api.comentar(aula.id, texto.trim(), vis).subscribe({
      next: (c) => {
        this.comentando.set(false);
        this.comentarios.update((lista) => [...lista, c]);
        this.formComentario.reset({ texto: '', visibilidade: 'Publico' });
      },
      error: (e) => { this.comentando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  desativar(a: Aula): void {
    if (!confirm(`Remover a aula "${a.titulo}"? O historico fica preservado (exclusao logica).`)) return;
    this.processando.set(true);
    this.api.desativarAula(a.id).subscribe({
      next: () => {
        this.processando.set(false);
        this.aviso.set('Aula removida.');
        if (this.aulaAberta()?.id === a.id) this.aulaAberta.set(null);
        this.carregarAulas();
      },
      error: (e) => { this.processando.set(false); this.erro.set(mensagemErro(e)); },
    });
  }

  abrirFormulario(): void {
    this.editandoId.set(null);
    this.form.reset({ classeId: this.classeFiltro(), titulo: '', dataAula: '', cargaHoraria: null, estreiaModo: 'agora', dataEstreia: '', conteudo: '' });
    this.professoresAula.set([]);
    this.equipeDaTurma.set([]);
    if (this.classeFiltro()) this.aoTrocarTurma(this.classeFiltro());
    this.materiais.set([]);
    this.destinatarios.set([]);
    this.modoDestino.set('turma');
    this.temFormulario.set(false);
    this.perguntas.set([]);
    this.notaMaxima.set(null);
    this.erroForm.set(null);
    this.erroMaterial.set(null);
    this.drawer.set(true);
  }

  /**
   * Abre o formulario em MODO EDICAO, preenchido com a aula (CRI-011).
   *
   * A turma NAO e editavel: mover a aula de turma mudaria a matricula e os
   * destinatarios de quem ja recebeu. Para outra turma, publica-se outra aula.
   * Destinatarios tambem nao sao reescritos na edicao (regra do servico).
   */
  editar(a: Aula): void {
    // Ordem importa: guarda a turma ANTERIOR, marca o modo edicao e so entao
    // chama aoTrocarTurma -- que aceita a turma quando ela e a da aula.
    this.turmaAnteriorEdicao = this.form.controls.classeId.value;
    this.editandoId.set(a.id);
    this.erroForm.set(null);
    this.erroMaterial.set(null);

    this.form.reset({
      classeId: a.classeId,
      titulo: a.titulo,
      dataAula: a.dataAula.slice(0, 10),
      cargaHoraria: a.cargaHoraria ?? null,
      estreiaModo: a.estreiaImediata ? 'agora' : 'data',
      dataEstreia: a.dataEstreia ? a.dataEstreia.slice(0, 10) : '',
      conteudo: a.conteudo,
    });

    this.materiais.set((a.materiais ?? []).map((m) => ({ ...m })));
    this.professoresAula.set((a.professores ?? []).map((p) => p.id));
    this.turmaAnteriorEdicao = a.classeId;
    this.aoTrocarTurma(a.classeId);   // carrega equipe e alunos da turma

    this.modoDestino.set(a.paraTurmaInteira ? 'turma' : 'alunos');
    this.destinatarios.set([...a.alunosDestinatarios]);
    this.prepararFormularioDaEdicao(a.formulario ?? null);
    this.drawer.set(true);
  }

  /**
   * Leva o formulario da aula para o editor. `null` = aula sem formulario.
   * O gabarito so chega ao gestor, entao editar a prova exige ser quem corrige
   * (o botao "Editar" ja e so de gestor).
   */
  private prepararFormularioDaEdicao(f: FormularioAula | null): void {
    if (!f) {
      this.temFormulario.set(false);
      this.perguntas.set([]);
      this.notaMaxima.set(null);
      return;
    }

    this.temFormulario.set(true);
    this.notaMaxima.set(f.notaMaxima ?? null);
    this.perguntas.set(f.perguntas.map((p) => ({
      enunciado: p.enunciado,
      tipo: p.tipo,
      respostaEsperada: p.respostaEsperada ?? null,
      opcoes: p.opcoes.map((o) => ({ texto: o.texto, correta: o.correta })),
    })));
  }
  fecharFormulario(): void { this.drawer.set(false); this.editandoId.set(null); }

  aoTrocarTurma(id: Guid | null): void {
    // Na edicao a turma NAO muda (trocar mudaria a matricula de quem ja recebeu).
    // A unica troca aceita e a que o proprio `editar()` faz, da turma anterior
    // para a turma da aula.
    if (this.editandoId() && id !== this.turmaAnteriorEdicao) return;
    this.form.controls.classeId.setValue(id);
    this.alunosDaTurma.set([]);
    this.equipeDaTurma.set([]);
    this.professoresAula.set([]);
    if (!id) return;
    this.api.listarAlunosDaClasse(id).subscribe({
      next: (a) => this.alunosDaTurma.set(a.map((x) => ({ id: x.id, nome: x.nome }))),
      error: () => { /* turma sem aluno e valida */ },
    });
    // Equipe = professores do CURSO da turma: so eles podem dar esta aula.
    const classe = this.classes().find((c) => c.id === id);
    if (classe) {
      this.api.listarProjetos().subscribe({
        next: (projetos) => {
          const projeto = projetos.find((p) => p.id === classe.projetoId);
          this.equipeDaTurma.set(projeto?.professores ?? []);
        },
        error: () => { /* sem equipe, a aula herda o curso no servidor */ },
      });
    }
  }

  alternarProfessorDaAula(id: Guid): void {
    this.professoresAula.update((l) => (l.includes(id) ? l.filter((x) => x !== id) : [...l, id]));
  }

  /** Nomes dos professores da aula, com o responsavel primeiro. */
  nomesProfessores(a: Aula): string {
    const lista = a.professores ?? [];
    const ordenados = [...lista].sort((x, y) => Number(y.responsavel) - Number(x.responsavel));
    return 'Prof.: ' + ordenados.map((p) => p.nome).join(', ');
  }

  alternarDestinatario(id: Guid): void {
    this.destinatarios.update((l) => (l.includes(id) ? l.filter((x) => x !== id) : [...l, id]));
  }

  adicionarLink(): void {
    const url = this.urlNova().trim();
    if (!url) return;
    this.erroMaterial.set(null);
    this.materiais.update((l) => [
      ...l,
      { tipo: this.tipoNovo(), urlExterna: url, titulo: this.tituloDoLink(url) },
    ]);
    this.urlNova.set('');
  }

  /**
   * Envia o arquivo para a Storage API e guarda SO o fileId (RN07).
   * O backend do class-room nunca recebe o binario.
   */
  enviarArquivo(ev: Event): void {
    const input = ev.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;

    // A Storage API limita o upload a 5 MB (RequestSizeLimit). Video tem faixa
    // propria (CRI-009): o arquivo vai em base64 (~33% maior), entao 5 MB de
    // video viraria ~6,7 MB e o limite do endpoint mataria o upload. 24 MB de
    // arquivo ~ 32 MB em base64, que o nginx (36m) e o proxy aceitam; acima
    // disso, o caminho e o link do YouTube (sem upload).
    const limite = file.type.startsWith('video/') ? 24 * 1024 * 1024 : 5 * 1024 * 1024;
    if (file.size > limite) {
      this.erroMaterial.set(file.type.startsWith('video/')
        ? 'Video acima de 24 MB. Envie um arquivo menor ou use um link do YouTube.'
        : 'Arquivo acima de 5 MB. Para videos grandes, use um link do YouTube.');
      input.value = '';
      return;
    }

    this.enviando.set(true);
    this.erroMaterial.set(null);
    this.storage.uploadFile(file, file.name, 'Material de aula').subscribe({
      next: (ref) => {
        this.enviando.set(false);
        this.materiais.update((l) => [
          ...l,
          { tipo: this.tipoNovo(), arquivoFileId: ref.id, titulo: file.name },
        ]);
        input.value = '';
      },
      error: (e) => {
        this.enviando.set(false);
        this.erroMaterial.set(`Falha no upload: ${mensagemErro(e)}`);
        input.value = '';
      },
    });
  }

  removerMaterial(i: number): void {
    this.materiais.update((l) => l.filter((_, idx) => idx !== i));
  }

  publicar(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    const v = this.form.getRawValue();
    if (this.modoDestino() === 'alunos' && this.destinatarios().length === 0) {
      this.erroForm.set('Selecione ao menos um aluno, ou publique para a turma inteira.');
      return;
    }

    const formulario = this.montarFormulario();
    if (formulario.erro) { this.erroForm.set(formulario.erro); return; }

    this.salvando.set(true);
    this.erroForm.set(null);

    const payload = {
      classeId: v.classeId!,
      titulo: v.titulo.trim(),
      conteudo: v.conteudo,
      // YYYY-MM-DD: DateTime do C# recebe isso como meia-noite; enviar o
      // ISO completo com fuso deslocaria a data em um dia.
      dataAula: v.dataAula,
      cargaHoraria: v.cargaHoraria && v.cargaHoraria > 0 ? v.cargaHoraria : null,
      estreiaImediata: v.estreiaModo === 'agora',
      dataEstreia: v.estreiaModo === 'data' ? (v.dataEstreia || null) : null,
      professorIds: this.professoresAula(),
      alunosDestinatarios: this.modoDestino() === 'alunos' ? this.destinatarios() : [],
      materiais: this.materiais(),
      formulario: formulario.payload ?? null,
    };

    const id = this.editandoId();
    const req$ = id ? this.api.atualizarAula(id, payload) : this.api.criarAula(payload);

    req$.subscribe({
      next: () => {
        this.salvando.set(false);
        this.fecharFormulario();
        this.aviso.set(id ? 'Aula atualizada.' : 'Aula publicada.');
        this.carregarAulas();
      },
      error: (e) => { this.salvando.set(false); this.erroForm.set(mensagemErro(e)); },
    });
  }

  dia(iso: string): string { return String(new Date(iso).getDate()).padStart(2, '0'); }
  mes(iso: string): string {
    return ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'][new Date(iso).getMonth()];
  }
  rotuloTipo(t: TipoMaterial): string {
    return { Imagem: 'Imagem', Pdf: 'PDF', Video: 'Video', Youtube: 'YouTube', Link: 'Link' }[t];
  }
  icone(t: TipoMaterial): string {
    return { Imagem: '🖼', Pdf: '📄', Video: '🎬', Youtube: '▶', Link: '🔗' }[t];
  }
  private tituloDoLink(url: string): string {
    if (url.includes('youtu')) return 'Videoaula (YouTube)';
    try { return new URL(url).hostname; } catch { return url; }
  }

  // ---------------- Previews e rating (RN11) ----------------

  /** Extrai o id do video do YouTube de varios formatos de URL (ou null). */
  youtubeId(m: Material): string | null {
    const url = m.urlExterna;
    if (!url) return null;
    const achado = url.match(
      /(?:youtube\.com\/(?:watch\?v=|embed\/|shorts\/|live\/)|youtu\.be\/)([A-Za-z0-9_-]{11})/,
    );
    return achado ? achado[1] : null;
  }

  thumbnailYoutube(ytId: string): string {
    return `url(https://img.youtube.com/vi/${ytId}/hqdefault.jpg)`;
  }

  /**
   * URL do iframe do YouTube (CRI-009). `youtube-nocookie` evita cookies de
   * rastreamento antes do play (politica de privacidade das escolas);
   * `rel=0` limita os "videos sugeridos" ao mesmo canal.
   */
  youtubeEmbed(ytId: string): SafeResourceUrl {
    const cache = this.embeds.get(ytId);
    if (cache) return cache;
    const url = this.sanitizer.bypassSecurityTrustResourceUrl(
      `https://www.youtube-nocookie.com/embed/${ytId}?rel=0&modestbranding=1`,
    );
    this.embeds.set(ytId, url);
    return url;
  }

  typeImagem(m: Material): boolean {
    return m.tipo === 'Imagem' && !!m.arquivoFileId;
  }

  /** URL de pre-visualizacao do PDF (iframe), quando o material e um PDF. */
  pdfPreview(m: Material): string | null {
    return m.tipo === 'Pdf' && m.arquivoFileId ? this.storage.publicFileUrl(m.arquivoFileId) : null;
  }

  /** Estrelas cheias (arredondando) para leitura da media. */
  estrelasCheias(media: number): string {
    const n = Math.round(media);
    return '\u2605'.repeat(n) + '\u2606'.repeat(Math.max(0, 5 - n));
  }

  // ---------------- Status da aula para o ALUNO (esta historia) ----------------

  /**
   * Concluida / Em atraso / Pendente vista PELO ALUNO. Cai para 'pendente'
   * quando o backend ainda nao entregou o progresso (lista sem detalhe).
   */
  statusAluno(a: Aula): string {
    return rotuloStatus(statusDaAula(a));
  }

  emAtraso(a: Aula): boolean {
    return statusDaAula(a) === 'atraso';
  }

  /** Aulas que o aluno ainda precisa fechar (atrasadas + pendentes). */
  readonly pendenciasDoAluno = computed(() => {
    if (!this.auth.ehAluno()) return { atrasadas: 0, pendentes: 0 };
    return {
      atrasadas: this.aulas().filter((a) => statusDaAula(a) === 'atraso').length,
      pendentes: this.aulas().filter((a) => statusDaAula(a) === 'pendente').length,
    };
  });

  // ---------------- Minha foto de perfil ----------------

  readonly enviandoMinhaFoto = signal(false);
  readonly erroFoto = signal<string | null>(null);

  /**
   * O aluno define a propria foto (PLAY: GET/PUT /api/perfil). O binario vai
   * para a Storage API; a API de dominio recebe so o fileId (RN07).
   */
  enviarMinhaFoto(ev: Event): void {
    const input = ev.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    if (!file.type.startsWith('image/')) { this.erroFoto.set('Selecione um arquivo de imagem.'); input.value = ''; return; }
    if (file.size > 5 * 1024 * 1024) { this.erroFoto.set('Imagem acima de 5 MB.'); input.value = ''; return; }

    this.enviandoMinhaFoto.set(true);
    this.erroFoto.set(null);
    this.storage.uploadFile(file, file.name, 'Foto de perfil').subscribe({
      next: (ref) => this.api.atualizarMeuPerfil({ nome: this.auth.nome(), fotoFileId: ref.id }).subscribe({
        next: (p) => {
          this.enviandoMinhaFoto.set(false);
          this.perfilFoto.definir(p.fotoFileId);
          this.aviso.set('Foto de perfil atualizada.');
          input.value = '';
        },
        error: (e) => { this.enviandoMinhaFoto.set(false); this.erroFoto.set(mensagemErro(e)); input.value = ''; },
      }),
      error: (e) => { this.enviandoMinhaFoto.set(false); this.erroFoto.set(`Falha no upload: ${mensagemErro(e)}`); input.value = ''; },
    });
  }
}

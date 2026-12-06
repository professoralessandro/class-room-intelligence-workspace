import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, shareReplay, tap, throwError } from 'rxjs';
import { environment } from '../../environments/environment';
import { LoginResponse, Perfil } from './models';

const CHAVE_TOKEN = 'cri.token';
const CHAVE_SESSAO = 'cri.sessao';

/**
 * Sessao do usuario.
 *
 * O token fica no localStorage e e lido no construtor: um F5 nao derruba o
 * login. O perfil vem do JWT (o backend ja devolve em /auth/login) -- o
 * frontend nunca decide o perfil por conta propria, so exibe o que o servidor
 * autorizou. Se o token expirar, a API responde 401 e o interceptor desloga.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly _sessao = signal<LoginResponse | null>(this.lerSessao());

  /**
   * Credenciais da sessao ATUAL, so em memoria.
   *
   * Servem para RENOVAR o token quando ele expira (o JWT dura 8h): sem isto o
   * usuario seria deslogado no meio de uma tela. Ficam em memoria de proposito
   * -- gravar a senha no localStorage deixaria a senha legivel por qualquer
   * script da pagina. Depois de um F5 elas somem e a renovacao cai no login.
   */
  private credenciais: { email: string; senha: string } | null = null;

  /**
   * Renovacao em andamento, compartilhada entre requisicoes concorrentes.
   *
   * Duas chamadas que tomam 401 ao mesmo tempo (a tela dispara projetos e
   * aulas em paralelo) precisam de UM login, nao dois: sem isto cada uma
   * pediria seu proprio token e a ultima gravada venceria por sorte.
   */
  private renovacao$: Observable<LoginResponse> | null = null;

  readonly sessao = this._sessao.asReadonly();
  readonly autenticado = computed(() => this._sessao() !== null);
  readonly perfil = computed<Perfil | null>(() => this._sessao()?.perfil ?? null);
  readonly nome = computed(() => this._sessao()?.nome ?? '');

  readonly ehAdmin = computed(() => this.perfil() === 'ADMIN');
  readonly ehProfessor = computed(() => this.perfil() === 'PROFESSOR');
  readonly ehAluno = computed(() => this.perfil() === 'ALUNO');

  /** Perfil ADMIN, PROFESSOR ou ALUNO em portuques claro, pronto para a tela. */
  readonly rotuloPerfil = computed(() => {
    const p = this.perfil();
    return p === 'ADMIN' ? 'Administrador' : p === 'PROFESSOR' ? 'Professor' : p === 'ALUNO' ? 'Aluno' : '';
  });

  /** Aluno nao publica aula nem cria projeto/turma (o backend responde 403). */
  readonly podeGerenciar = computed(() => this.ehAdmin() || this.ehProfessor());

  /** Admin e professor leem comentarios privados (RN04 no servidor). */
  readonly podeVerPrivado = computed(() => this.ehAdmin() || this.ehProfessor());

  login(email: string, senha: string) {
    return this.http.post<LoginResponse>(`${environment.apiUrl}/auth/login`, { email, senha }).pipe(
      tap((s) => {
        this.gravar(s);
        this.credenciais = { email, senha };
      }),
    );
  }

  /**
   * Renova o token reaproveitando as credenciais em memoria.
   *
   * Usado pelo interceptor no 401. Quando nao ha credenciais (F5, sessao de
   * outra aba), devolve 401 -- o interceptor entao desloga, que e o unico
   * caminho honesto: nao da para renovar sem a senha.
   */
  renovarToken(): Observable<LoginResponse> {
    if (this.renovacao$) return this.renovacao$;

    const c = this.credenciais;
    if (!c) {
      return throwError(
        () => new HttpErrorResponse({ status: 401, statusText: 'Sessao expirada' }),
      );
    }

    this.renovacao$ = this.http
      .post<LoginResponse>(`${environment.apiUrl}/auth/login`, { email: c.email, senha: c.senha })
      .pipe(
        tap((s) => this.gravar(s)),
        finalize(() => { this.renovacao$ = null; }),
        shareReplay({ bufferSize: 1, refCount: true }),
      );

    return this.renovacao$;
  }

  sair(): void {
    this.credenciais = null;
    this.renovacao$ = null;
    localStorage.removeItem(CHAVE_TOKEN);
    localStorage.removeItem(CHAVE_SESSAO);
    this._sessao.set(null);
    void this.router.navigateByUrl('/login');
  }

  private gravar(s: LoginResponse): void {
    localStorage.setItem(CHAVE_TOKEN, s.token);
    localStorage.setItem(CHAVE_SESSAO, JSON.stringify(s));
    this._sessao.set(s);
  }

  token(): string | null {
    return localStorage.getItem(CHAVE_TOKEN);
  }

  private lerSessao(): LoginResponse | null {
    const bruto = localStorage.getItem(CHAVE_SESSAO);
    if (!bruto) return null;
    try {
      const s = JSON.parse(bruto) as LoginResponse;
      // Sessao de outro ambiente/versao (sem token) e descartada em vez de
      // quebrar o app com um objeto incompleto.
      return s?.token ? s : null;
    } catch {
      return null;
    }
  }
}

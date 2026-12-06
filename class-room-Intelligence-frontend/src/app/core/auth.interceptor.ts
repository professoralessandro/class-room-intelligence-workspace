import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Acrescenta o Bearer token, RENOVA no 401 e reage ao 403.
 *
 * 401: token ausente/expirado -> tenta renovar UMA vez com as credenciais em
 *      memoria e repete a requisicao. Se a renovacao falhar (sem credenciais,
 *      senha trocada), desloga -- melhor voltar ao /login do que mostrar telas
 *      vazias que parecem bug.
 * 403: autenticado sem permissao -> NAO desloga e NAO renova; a tela mostra a
 *      mensagem. Um aluno pedindo comentario privado recebe 403 e continua
 *      logado. Renovar um token valido nao mudaria a permissao, so geraria
 *      uma requisicao extra.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);

  const comToken = (r: HttpRequest<unknown>) => {
    const token = auth.token();
    return token && !r.url.includes('/auth/login')
      ? r.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
      : r;
  };

  return next(comToken(req)).pipe(
    catchError((err: HttpErrorResponse) => {
      // Login em si nunca renova: um 401 ali e credencial errada.
      if (err.status !== 401 || req.url.includes('/auth/login')) {
        return throwError(() => err);
      }

      return auth.renovarToken().pipe(
        switchMap(() => next(comToken(req))),
        catchError(() => {
          auth.sair();
          return throwError(() => err);
        }),
      );
    }),
  );
};

/** Extrai a mensagem legivel de um ProblemDetails (o middleware do backend). */
export function mensagemErro(err: unknown): string {
  const e = err as HttpErrorResponse;
  const detalhe = e?.error?.detail ?? e?.error?.message ?? e?.error?.title;
  if (typeof detalhe === 'string' && detalhe.trim()) {
    // 5xx nunca mostra o texto cru do servidor (o backend ja devolve generico,
    // mas se algo passar por cima, nao vaza stack para a tela).
    return e.status >= 500 ? 'Ocorreu um erro ao processar a requisicao. Tente novamente.' : detalhe;
  }
  if (e?.status === 0) return 'Nao foi possivel falar com o servidor. Ele esta rodando?';
  if (e?.status === 403) return 'Voce nao tem permissao para esta acao.';
  if (e?.status === 404) return 'Registro nao encontrado.';
  if (e?.status === 409) return 'Ja existe um registro com esses dados.';
  return 'Ocorreu um erro inesperado.';
}

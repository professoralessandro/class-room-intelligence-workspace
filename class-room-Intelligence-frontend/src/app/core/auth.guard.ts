import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Bloqueia rota sem sessao. A autorizacao real e do servidor (403). */
export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (auth.autenticado()) return true;
  return router.createUrlTree(['/login']);
};

/** Area de alunos: ADMIN e PROFESSOR (o backend responde 403 para ALUNO). */
export const professorGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.autenticado()) return router.createUrlTree(['/login']);
  return auth.podeVerPrivado() ? true : router.createUrlTree(['/app/inicio']);
};

/** Cadastro de usuarios: somente ADMIN. */
export const adminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.autenticado()) return router.createUrlTree(['/login']);
  return auth.ehAdmin() ? true : router.createUrlTree(['/app/inicio']);
};

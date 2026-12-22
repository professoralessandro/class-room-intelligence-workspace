import { Routes } from '@angular/router';
import { authGuard, adminGuard, professorGuard } from './core/auth.guard';

/**
 * Rotas.
 *
 * Tudo lazy: o login nao carrega as telas internas, e a area do aluno nao
 * carrega a tela de usuarios. As guardas sao COSMETICAS -- a autoridade e o
 * servidor (403), como diz o comentario do auth.guard.
 */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'app/inicio' },
  {
    path: 'login',
    loadComponent: () => import('./pages/login/login.component').then((m) => m.LoginComponent),
    title: 'Entrar · Class Room Intelligence',
  },
  {
    path: 'app',
    canActivate: [authGuard],
    loadComponent: () => import('./shell/shell.component').then((m) => m.ShellComponent),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'inicio' },
      {
        path: 'inicio',
        loadComponent: () => import('./pages/inicio/inicio.component').then((m) => m.InicioComponent),
        title: 'Inicio · Class Room Intelligence',
      },
      {
        path: 'dashboard',
        loadComponent: () => import('./pages/dashboard/dashboard.component').then((m) => m.DashboardComponent),
        title: 'Dashboard · Class Room Intelligence',
      },
      {
        path: 'projetos',
        loadComponent: () => import('./pages/projetos/projetos.component').then((m) => m.ProjetosComponent),
        title: 'Projetos · Class Room Intelligence',
      },
      {
        path: 'aulas',
        loadComponent: () => import('./pages/aulas/aulas.component').then((m) => m.AulasComponent),
        title: 'Aulas · Class Room Intelligence',
      },
      {
        path: 'calendario',
        loadComponent: () =>
          import('./pages/calendario/calendario.component').then((m) => m.CalendarioComponent),
        title: 'Calendario · Class Room Intelligence',
      },
      {
        path: 'alunos',
        canActivate: [professorGuard],
        loadComponent: () => import('./pages/alunos/alunos.component').then((m) => m.AlunosComponent),
        title: 'Alunos · Class Room Intelligence',
      },
      {
        path: 'dossies',
        canActivate: [professorGuard],
        loadComponent: () => import('./pages/dossies/dossies.component').then((m) => m.DossiesComponent),
        title: 'Dossie vocal · Class Room Intelligence',
      },
      {
        path: 'usuarios',
        canActivate: [adminGuard],
        loadComponent: () => import('./pages/usuarios/usuarios.component').then((m) => m.UsuariosComponent),
        title: 'Usuarios · Class Room Intelligence',
      },
    ],
  },
  { path: '**', redirectTo: 'app/inicio' },
];

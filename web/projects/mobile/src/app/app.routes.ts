import { Routes } from '@angular/router';
import { interestsGuard } from './core/guards';

export const routes: Routes = [
  {
    path: 'onboarding',
    loadComponent: () => import('./onboarding/onboarding.page').then((m) => m.OnboardingPage),
  },
  {
    // Full-screen quiz, outside the tabs so nothing distracts from the timer.
    path: 'daily/play',
    canActivate: [interestsGuard],
    loadComponent: () => import('./daily/play.page').then((m) => m.PlayPage),
  },
  {
    path: 'daily/result/:date',
    canActivate: [interestsGuard],
    loadComponent: () => import('./daily/result.page').then((m) => m.ResultPage),
  },
  {
    path: 'practice/play',
    canActivate: [interestsGuard],
    loadComponent: () => import('./practice/practice-play.page').then((m) => m.PracticePlayPage),
  },
  {
    path: 'stats',
    canActivate: [interestsGuard],
    loadComponent: () => import('./stats/stats.page').then((m) => m.StatsPage),
  },
  {
    path: '',
    canActivate: [interestsGuard],
    loadChildren: () => import('./tabs/tabs.routes').then((m) => m.TAB_ROUTES),
  },
];

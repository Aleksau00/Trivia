import { Routes } from '@angular/router';
import { TabsPage } from './tabs.page';

/** The four main tabs (PRD §12.1). */
export const TAB_ROUTES: Routes = [
  {
    path: 'tabs',
    component: TabsPage,
    children: [
      {
        path: 'today',
        loadComponent: () => import('../today/today.page').then((m) => m.TodayPage),
      },
      {
        path: 'practice',
        loadComponent: () => import('../practice/practice.page').then((m) => m.PracticePage),
      },
      {
        path: 'leaderboards',
        loadComponent: () =>
          import('../leaderboards/leaderboards.page').then((m) => m.LeaderboardsPage),
      },
      {
        path: 'profile',
        loadComponent: () => import('../profile/profile.page').then((m) => m.ProfilePage),
      },
      { path: '', redirectTo: '/tabs/today', pathMatch: 'full' },
    ],
  },
  { path: '', redirectTo: '/tabs/today', pathMatch: 'full' },
];

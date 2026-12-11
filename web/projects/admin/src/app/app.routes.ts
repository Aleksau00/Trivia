import { Routes } from '@angular/router';
import { signedInGuard } from './core/admin-auth';
import { DashboardPage } from './dashboard/dashboard.page';
import { LoginPage } from './login/login.page';
import { QuestionEditPage } from './questions/question-edit.page';
import { QuestionListPage } from './questions/question-list.page';
import { ReviewPage } from './review/review.page';
import { Shell } from './shell/shell';

export const routes: Routes = [
  { path: 'login', component: LoginPage, title: 'Sign in · Kvizu Admin' },
  {
    path: '',
    component: Shell,
    canActivate: [signedInGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: DashboardPage, title: 'Dashboard · Kvizu Admin' },
      { path: 'questions', component: QuestionListPage, title: 'Questions · Kvizu Admin' },
      // ":id" is "new" for the create form.
      { path: 'questions/:id', component: QuestionEditPage, title: 'Question · Kvizu Admin' },
      { path: 'review', component: ReviewPage, title: 'Review queue · Kvizu Admin' },
    ],
  },
  { path: '**', redirectTo: '' },
];

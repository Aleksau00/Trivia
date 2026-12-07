import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AdminSession } from '../core/admin-session';

@Component({
  selector: 'adm-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <header class="bar">
      <strong>Daily Trivia · Admin</strong>
      <nav aria-label="Main">
        <a routerLink="/dashboard" routerLinkActive="active">Dashboard</a>
        <a routerLink="/questions" routerLinkActive="active">Questions</a>
        <a routerLink="/review" routerLinkActive="active">Review queue</a>
      </nav>
      <button type="button" class="link" (click)="signOut()">Sign out</button>
    </header>
    <main class="page">
      <router-outlet />
    </main>
  `,
  styles: `
    .bar {
      display: flex;
      align-items: center;
      gap: 24px;
      padding: 12px 24px;
      background: var(--brand);
      color: #fff;
    }
    nav {
      display: flex;
      gap: 4px;
      flex: 1;
    }
    nav a {
      color: #fff;
      text-decoration: none;
      padding: 6px 12px;
      border-radius: 6px;
    }
    nav a.active,
    nav a:hover {
      background: rgb(255 255 255 / 0.18);
    }
    .link {
      color: #fff;
    }
    .page {
      padding: 24px;
      max-width: 1200px;
      margin: 0 auto;
    }
  `,
})
export class Shell {
  private readonly session = inject(AdminSession);
  private readonly router = inject(Router);

  protected async signOut(): Promise<void> {
    this.session.end();
    await this.router.navigateByUrl('/login');
  }
}

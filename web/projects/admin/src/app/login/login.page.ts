import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { adminLogin, Api } from '@daily-trivia/shared';
import { AdminSession } from '../core/admin-session';

@Component({
  selector: 'adm-login',
  imports: [FormsModule],
  template: `
    <main class="login">
      <h1>Daily Trivia · Admin</h1>
      @if (expired) {
        <p class="note">Your session ended. Please sign in again.</p>
      }
      <form (ngSubmit)="signIn()" class="card stack">
        <label>
          Email
          <input type="email" name="email" autocomplete="username" required [(ngModel)]="email" />
        </label>
        <label>
          Password
          <input type="password" name="password" autocomplete="current-password" required [(ngModel)]="password" />
        </label>
        @if (error()) {
          <p class="error" role="alert">{{ error() }}</p>
        }
        <button type="submit" class="primary" [disabled]="busy() || !email || !password">Sign in</button>
      </form>
    </main>
  `,
  styles: `
    .login {
      max-width: 360px;
      margin: 10vh auto;
    }
    h1 {
      font-size: 1.4rem;
    }
  `,
})
export class LoginPage {
  private readonly api = inject(Api);
  private readonly session = inject(AdminSession);
  private readonly router = inject(Router);

  protected readonly expired = inject(ActivatedRoute).snapshot.queryParamMap.has('expired');
  protected email = '';
  protected password = '';
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected async signIn(): Promise<void> {
    this.busy.set(true);
    this.error.set('');
    try {
      this.session.start(await this.api.invoke(adminLogin, { body: { email: this.email, password: this.password } }));
      await this.router.navigateByUrl('/');
    } catch (error) {
      this.error.set(messageFor(error));
    } finally {
      this.busy.set(false);
    }
  }
}

function messageFor(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'Sign-in failed.';
  }
  switch (error.status) {
    case 0:
      return "Can't reach the API at http://localhost:5080. Is it running?";
    case 401:
      return 'The email or password is wrong.';
    case 429:
      return 'Too many attempts. Wait a minute and try again.';
    case 503:
      return 'No admin account is configured. Set Admin:Email and Admin:Password with dotnet user-secrets (see README).';
    default:
      return 'Sign-in failed.';
  }
}

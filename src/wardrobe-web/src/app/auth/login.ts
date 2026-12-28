import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { apiProblem } from '../api/api-problem';
import { returnPath, Session } from './session';
import { SessionState } from './session-state';

@Component({
  selector: 'app-login',
  templateUrl: './login.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Login {
  readonly session = inject(Session);
  readonly state = inject(SessionState);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  readonly checking = signal(false);
  readonly pending = signal(false);
  readonly error = signal('');
  constructor() {
    if (this.session.secure) this.checkSession();
  }
  checkSession(): void {
    if (!this.session.secure || this.pending() || this.checking()) return;
    this.checking.set(true);
    this.error.set('');
    this.session
      .restore()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (owner) => {
          this.checking.set(false);
          if (owner) this.goBack();
        },
        error: (error: unknown) => {
          this.checking.set(false);
          this.error.set(apiProblem(error).message);
        },
      });
  }
  submit(event: Event): void {
    event.preventDefault();
    if (!this.session.secure || this.pending() || this.checking()) return;
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.reportValidity()) return;
    const input = form.elements.namedItem('password');
    if (!(input instanceof HTMLInputElement)) return;
    const password = input.value;
    input.value = '';
    this.pending.set(true);
    this.error.set('');
    this.session
      .login(password)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.pending.set(false);
          this.goBack();
        },
        error: (error: unknown) => {
          this.pending.set(false);
          const problem = apiProblem(error);
          this.error.set(
            problem.message +
              (problem.retryAfterSeconds
                ? ' Wait at least ' + problem.retryAfterSeconds + ' seconds.'
                : ''),
          );
          input.focus();
        },
      });
  }
  private goBack(): void {
    void this.router.navigateByUrl(returnPath(this.route.snapshot.queryParamMap.get('returnUrl')));
  }
}

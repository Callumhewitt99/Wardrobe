import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { apiProblem } from './api/api-problem';
import { returnPath, Session } from './auth/session';
import { SessionState } from './auth/session-state';
import { UploadQueue } from './wardrobe/upload-queue';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  readonly session = inject(SessionState);
  readonly queue = inject(UploadQueue);
  private readonly auth = inject(Session);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  readonly signingOut = signal(false);
  readonly error = signal('');
  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() =>
        requestAnimationFrame(() =>
          document.getElementById('main')?.focus({ preventScroll: true }),
        ),
      );
    effect(() => {
      const revision = this.session.revision();
      if (revision > 0 && !this.session.owner()) {
        const returnUrl = returnPath(this.router.url);
        void this.router.navigate(['/login'], {
          queryParams: this.session.expired() ? { returnUrl } : {},
        });
      }
    });
  }
  logout(): void {
    if (this.signingOut()) return;
    this.signingOut.set(true);
    this.error.set('');
    this.auth
      .logout()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.signingOut.set(false);
          this.queue.clear();
        },
        error: (error: unknown) => {
          this.signingOut.set(false);
          this.error.set(apiProblem(error).message);
        },
      });
  }
}

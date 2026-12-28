import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { calendarToday } from '../api/stylist-contracts';
import { TripBasics } from '../api/trip-contracts';
import { TripClient } from '../api/trip-client';
import { UnsavedPage } from '../auth/session';
import { SessionState } from '../auth/session-state';
import { TripBasicsForm } from './trip-basics-form';

@Component({
  selector: 'app-trip-create-page',
  imports: [RouterLink, TripBasicsForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a class="back-link" routerLink="/trips">← Trips</a>
    <header class="page-heading">
      <div>
        <h1>New trip</h1>
        <p class="introduction">Set the dates first. Then add activities and plan what to pack.</p>
      </div>
    </header>
    <section class="simple-panel trip-create-panel" aria-label="Trip details">
      <app-trip-basics-form
        [today]="today"
        [busy]="busy()"
        (submitted)="create($event)"
        (edited)="dirty.set(true)"
      />
      @if (error()) {
        <div class="notice error" role="alert">
          <p>{{ error() }}</p>
          <a class="text-link" routerLink="/trips">Back to trips →</a>
        </div>
      }
    </section>
  `,
})
export class TripCreatePage implements UnsavedPage {
  private readonly api = inject(TripClient);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  readonly today = calendarToday(inject(SessionState).owner()?.timeZoneId ?? 'UTC');
  readonly busy = signal(false);
  readonly dirty = signal(false);
  readonly error = signal('');

  constructor() {
    window.addEventListener('beforeunload', this.beforeUnload);
    this.destroyRef.onDestroy(() => window.removeEventListener('beforeunload', this.beforeUnload));
  }
  canLeave(): boolean {
    return !this.dirty() || window.confirm('Leave without creating this trip?');
  }
  create(request: TripBasics): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.api
      .create(request)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (trip) => {
          this.dirty.set(false);
          void this.router.navigate(['/trips', trip.id]);
        },
        error: (error: unknown) => {
          const problem = apiProblem(
            error,
            'The trip could not be created. Check the details and try again.',
          );
          this.error.set(
            problem.status === 0
              ? 'Trip creation could not be confirmed. Check Trips before trying again.'
              : problem.message,
          );
        },
      });
  }
  private readonly beforeUnload = (event: BeforeUnloadEvent) => {
    if (this.dirty()) {
      event.preventDefault();
      event.returnValue = '';
    }
  };
}

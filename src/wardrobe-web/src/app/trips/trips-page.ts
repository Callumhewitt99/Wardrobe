import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { apiProblem } from '../api/api-problem';
import { TripClient } from '../api/trip-client';
import { TripSummary } from '../api/trip-contracts';
import { PagedResponse } from '../api/wardrobe-contracts';
import { calendarDays, longDate } from './trip-dates';

@Component({
  selector: 'app-trips-page',
  imports: [RouterLink],
  templateUrl: './trips-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TripsPage {
  private readonly api = inject(TripClient);
  private readonly destroyRef = inject(DestroyRef);
  private requested = 1;
  readonly result = signal<PagedResponse<TripSummary> | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly longDate = longDate;
  readonly calendarDays = calendarDays;

  constructor() {
    this.load(1);
  }
  load(page: number): void {
    if (this.loading() || page < 1 || page > 1000000) return;
    this.requested = page;
    this.loading.set(true);
    this.error.set('');
    this.api
      .list(page)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.loading.set(false);
          const last = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
          if (page > last) this.load(last);
          else this.result.set(result);
        },
        error: (error: unknown) => {
          this.loading.set(false);
          this.error.set(apiProblem(error, 'Trips could not be loaded. Try again.').message);
        },
      });
  }
  retry(): void {
    this.load(this.requested);
  }
}

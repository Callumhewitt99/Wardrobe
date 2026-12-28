import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { WardrobeClient } from '../api/wardrobe-client';
import { ClothingSummary } from '../api/wardrobe-contracts';
import { SessionState } from '../auth/session-state';
import { GarmentCard } from '../wardrobe/garment-card';

@Component({
  selector: 'app-home',
  imports: [RouterLink, GarmentCard],
  templateUrl: './home.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Home {
  private readonly api = inject(WardrobeClient);
  private readonly destroyRef = inject(DestroyRef);
  readonly session = inject(SessionState);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly total = signal(0);
  readonly review = signal(0);
  readonly recent = signal<ClothingSummary[]>([]);
  constructor() {
    this.load();
  }
  load(): void {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    forkJoin({
      recent: this.api.list({ page: 1, pageSize: 4 }),
      review: this.api.list({ reviewState: 'NeedsReview', page: 1, pageSize: 1 }),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.total.set(result.recent.totalCount);
          this.review.set(result.review.totalCount);
          this.recent.set(result.recent.items);
          this.loading.set(false);
        },
        error: (error: unknown) => {
          this.error.set(apiProblem(error).message);
          this.loading.set(false);
        },
      });
  }
}

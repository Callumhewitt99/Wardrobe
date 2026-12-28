import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { StylistClient } from '../api/stylist-client';
import { OutfitDetail } from '../api/stylist-contracts';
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
  private readonly stylist = inject(StylistClient);
  private readonly destroyRef = inject(DestroyRef);
  readonly session = inject(SessionState);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly total = signal(0);
  readonly review = signal(0);
  readonly recent = signal<ClothingSummary[]>([]);
  readonly savedLooks = signal<OutfitDetail[] | null>(null);
  readonly savedError = signal(false);
  constructor() {
    this.load();
    this.loadLooks();
  }
  loadLooks(): void {
    this.savedError.set(false);
    this.stylist
      .list(1, 3)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => this.savedLooks.set(page.items),
        error: () => this.savedError.set(true),
      });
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

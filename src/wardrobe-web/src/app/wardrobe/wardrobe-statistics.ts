import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { finalize, timeout } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { PagedResponse } from '../api/wardrobe-contracts';
import { priceText } from './money';

interface GarmentUsage {
  id: string;
  name: string;
  isArchived: boolean;
  wearCount: number;
  purchasePriceMinor: string | null;
  currencyCode: string | null;
  costPerWearMinor: string | null;
}

@Component({
  selector: 'app-wardrobe-statistics',
  imports: [RouterLink],
  templateUrl: './wardrobe-statistics.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WardrobeStatistics {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);

  readonly result = signal<PagedResponse<GarmentUsage> | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly includeArchived = signal(false);

  constructor() {
    this.load(1);
  }

  toggleArchived(event: Event): void {
    if (!(event.target instanceof HTMLInputElement) || this.loading()) return;
    this.includeArchived.set(event.target.checked);
    this.load(1);
  }

  load(page: number): void {
    if (this.loading() || page < 1 || page > 1000000) return;
    this.loading.set(true);
    this.error.set('');
    this.result.set(null);
    this.http
      .get<PagedResponse<GarmentUsage>>('/api/v1/wardrobe/statistics', {
        params: { page, includeArchived: this.includeArchived() },
      })
      .pipe(
        timeout(15000),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: (result) => this.result.set(result),
        error: (error: unknown) =>
          this.error.set(apiProblem(error, 'Wear statistics are unavailable.').message),
      });
  }

  amount(minor: string | null, currency: string | null): string {
    if (!minor || !currency || !/^\d+$/.test(minor) || !/^[A-Z]{3}$/.test(currency))
      return 'Unavailable';
    return currency + ' ' + priceText(minor, currency);
  }
}

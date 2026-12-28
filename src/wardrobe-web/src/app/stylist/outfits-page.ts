import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { apiProblem } from '../api/api-problem';
import { StylistClient } from '../api/stylist-client';
import { OutfitDetail } from '../api/stylist-contracts';
import { PagedResponse } from '../api/wardrobe-contracts';
import { GarmentImage } from '../wardrobe/garment-image';

@Component({
  selector: 'app-outfits-page',
  imports: [RouterLink, GarmentImage],
  templateUrl: './outfits-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OutfitsPage {
  private readonly api = inject(StylistClient);
  private readonly destroyRef = inject(DestroyRef);
  readonly page = signal<PagedResponse<OutfitDetail> | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  private requestedPage = 1;

  constructor() {
    this.load(1);
  }
  load(page: number): void {
    if (this.loading() || page < 1 || page > 1000000) return;
    this.requestedPage = page;
    this.loading.set(true);
    this.error.set('');
    this.api
      .list(page)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.loading.set(false);
          const lastPage = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
          if (page > lastPage) this.load(lastPage);
          else this.page.set(result);
        },
        error: (error: unknown) => {
          this.loading.set(false);
          this.error.set(apiProblem(error).message);
        },
      });
  }
  retry(): void {
    this.load(this.requestedPage);
  }
}

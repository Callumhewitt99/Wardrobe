import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, catchError, EMPTY, startWith, switchMap, tap } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { outfitSlots, OutfitSlot, slotCategory, StyledGarment } from '../api/stylist-contracts';
import { WardrobeClient } from '../api/wardrobe-client';
import { ClothingSummary, label, PagedResponse } from '../api/wardrobe-contracts';

@Component({
  selector: 'app-outfit-picker',
  templateUrl: './outfit-picker.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OutfitPicker {
  private readonly api = inject(WardrobeClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly requests = new Subject<{ slot: OutfitSlot; search: string; page: number }>();
  readonly chosen = output<StyledGarment>();
  readonly slots = outfitSlots;
  readonly label = label;
  readonly slot = signal<OutfitSlot>('Outerwear');
  readonly search = signal('');
  readonly page = signal<PagedResponse<ClothingSummary> | null>(null);
  readonly busy = signal(true);
  readonly error = signal('');

  constructor() {
    this.requests
      .pipe(
        startWith({ slot: this.slot(), search: '', page: 1 }),
        tap(() => {
          this.busy.set(true);
          this.error.set('');
          this.page.set(null);
        }),
        switchMap((request) =>
          this.api
            .list({
              category: slotCategory[request.slot],
              availability: 'Available',
              reviewState: 'Ready',
              search: request.search,
              page: request.page,
              pageSize: 8,
            })
            .pipe(
              catchError((error: unknown) => {
                this.error.set(apiProblem(error).message);
                this.busy.set(false);
                return EMPTY;
              }),
            ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((page) => {
        this.page.set(page);
        this.busy.set(false);
      });
  }
  filter(event: Event): void {
    event.preventDefault();
    if (!(event.target instanceof HTMLFormElement)) return;
    const data = new FormData(event.target);
    const slot = outfitSlots.find((value) => value === data.get('slot'));
    if (!slot) return;
    this.slot.set(slot);
    this.search.set(String(data.get('search') ?? '').trim());
    this.load(1);
  }
  load(page: number): void {
    if (page < 1 || page > 1000000) return;
    this.requests.next({ slot: this.slot(), search: this.search(), page });
  }
  choose(item: ClothingSummary): void {
    this.chosen.emit({
      clothingItemId: item.id,
      slot: this.slot(),
      isLocked: true,
      name: item.name,
      category: item.category,
      primaryColour: item.primaryColour,
      availability: item.availability,
      reviewState: item.reviewState,
      isArchived: false,
      imageUrl: item.thumbnailUrl,
    });
  }
}

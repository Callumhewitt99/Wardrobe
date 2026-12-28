import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { WardrobeClient } from '../api/wardrobe-client';
import { privateImageUrl } from '../api/wardrobe-contracts';

@Component({
  selector: 'app-garment-image',
  template: `
    <div class="garment-image">
      @if (url(); as url) {
        <img
          [src]="url"
          [alt]="name()"
          [loading]="priority() ? 'eager' : 'lazy'"
          decoding="async"
          (error)="failed()"
        />
      } @else {
        <div class="image-placeholder">
          <span aria-hidden="true">↟</span>
          <p>Photo unavailable</p>
          <button
            type="button"
            class="quiet small"
            (click)="retry()"
            [attr.aria-label]="'Retry photo for ' + name()"
          >
            Retry photo
          </button>
        </div>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GarmentImage {
  private readonly api = inject(WardrobeClient);
  private readonly destroyRef = inject(DestroyRef);
  readonly source = input<string | null>(null);
  readonly original = input<string | null>(null);
  readonly itemId = input<string | null>(null);
  readonly name = input.required<string>();
  readonly priority = input(false);
  readonly revision = input(0);
  private readonly rejected = signal<string[]>([]);
  private readonly fetchedOriginal = signal<string | null>(null);
  private readonly attempt = signal(0);
  private fetched = false;
  private generation = 0;
  readonly path = computed(() => {
    const paths = [this.source(), this.original(), this.fetchedOriginal()].map(privateImageUrl);
    return paths.find((path) => path && !this.rejected().includes(path)) ?? null;
  });
  readonly url = computed(() => {
    const path = this.path();
    return path ? path + '?v=' + this.revision() + '-' + this.attempt() : null;
  });
  constructor() {
    effect(() => {
      this.source();
      this.original();
      this.itemId();
      this.revision();
      this.generation++;
      this.rejected.set([]);
      this.fetchedOriginal.set(null);
      this.fetched = false;
    });
  }
  failed(): void {
    const path = this.path();
    if (path) this.rejected.update((values) => [...values, path]);
    const id = this.itemId();
    if (this.path() || this.original() || !id || this.fetched) return;
    this.fetched = true;
    const generation = this.generation;
    this.api
      .get(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (detail) => {
          if (generation === this.generation)
            this.fetchedOriginal.set(
              detail.images.find((image) => image.kind === 'Original')?.url ?? null,
            );
        },
        error: () => {
          /* Keep the text fallback; API failures are handled by the session boundary. */
        },
      });
  }
  retry(): void {
    this.rejected.set([]);
    this.fetched = false;
    this.attempt.update((value) => value + 1);
    if (!this.path()) this.failed();
  }
}

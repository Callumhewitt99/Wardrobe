import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { apiProblem } from '../api/api-problem';
import { WardrobeClient } from '../api/wardrobe-client';
import { BackgroundRemovalStatus, VisionStatus } from '../api/wardrobe-contracts';
import { UploadQueue } from './upload-queue';

@Component({
  selector: 'app-upload-page',
  imports: [RouterLink],
  templateUrl: './upload-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UploadPage {
  readonly queue = inject(UploadQueue);
  private readonly api = inject(WardrobeClient);
  private readonly destroyRef = inject(DestroyRef);
  readonly vision = signal<VisionStatus | null>(null);
  readonly background = signal<BackgroundRemovalStatus | null>(null);
  readonly statusError = signal('');
  constructor() {
    this.loadStatus();
  }
  loadStatus(): void {
    this.statusError.set('');
    this.api
      .vision()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => this.vision.set(status),
        error: (error: unknown) => this.statusError.set(apiProblem(error).message),
      });
    this.api
      .backgroundRemoval()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => this.background.set(status),
        error: () => this.background.set(null),
      });
  }
  choose(event: Event): void {
    const input = event.target;
    if (!(input instanceof HTMLInputElement) || !input.files) return;
    this.queue.add(input.files);
    input.value = '';
  }
  rename(id: string, event: Event): void {
    if (event.target instanceof HTMLInputElement) this.queue.rename(id, event.target.value);
  }
  hasQueued(): boolean {
    return this.queue.entries().some((entry) => entry.state === 'queued');
  }
}

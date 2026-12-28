import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  catchError,
  EMPTY,
  exhaustMap,
  filter,
  finalize,
  map,
  Observable,
  of,
  startWith,
  Subject,
  switchMap,
  takeUntil,
  takeWhile,
  tap,
  timer,
} from 'rxjs';
import { apiProblem, UiProblem } from '../api/api-problem';
import { WardrobeClient } from '../api/wardrobe-client';
import {
  activeJobs,
  BackgroundRemovalStatus,
  ClothingDetail,
  ClothingPatch,
  ClothingSuggestion,
  ImageKind,
  JobOperation,
  JobSummary,
  label,
  SuggestionFields,
  suggestionFieldNames,
  SuggestionFieldName,
  VisionStatus,
} from '../api/wardrobe-contracts';
import { SessionState } from '../auth/session-state';
import { UnsavedPage } from '../auth/session';
import { GarmentImage } from './garment-image';
import { MetadataEditor } from './metadata-editor';

@Component({
  selector: 'app-item-page',
  imports: [RouterLink, DatePipe, GarmentImage, MetadataEditor],
  templateUrl: './item-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ItemPage implements UnsavedPage {
  private readonly api = inject(WardrobeClient);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshes = new Subject<void>();
  private readonly cancelReads = new Subject<void>();
  private readonly cancelMutations = new Subject<void>();
  private signature = '';
  private imageSignature = '';
  private imageChosen = false;
  private forceForm = false;
  readonly session = inject(SessionState);
  readonly item = signal<ClothingDetail | null>(null);
  readonly editor = signal<{ key: number; item: ClothingDetail }[]>([]);
  readonly dirty = signal(false);
  readonly loading = signal(true);
  readonly polling = signal(false);
  readonly busy = signal(false);
  readonly error = signal<UiProblem | null>(null);
  readonly message = signal('');
  readonly vision = signal<VisionStatus | null>(null);
  readonly background = signal<BackgroundRemovalStatus | null>(null);
  private visionLoading = false;
  private backgroundLoading = false;
  readonly selectedId = signal<string | null>(null);
  readonly imageKind = signal<ImageKind>('Original');
  readonly imageRevision = signal(0);
  readonly label = label;
  readonly suggestionFields = suggestionFieldNames;
  readonly selectedSuggestion = computed(
    () => this.item()?.suggestions.find((value) => value.id === this.selectedId()) ?? null,
  );
  readonly original = computed(
    () => this.item()?.images.find((image) => image.kind === 'Original')?.url ?? null,
  );
  readonly displayImage = computed(
    () =>
      this.item()?.images.find((image) => image.kind === this.imageKind())?.url ?? this.original(),
  );
  readonly hasProcessing = computed(() => activeJobs(this.item()?.jobs ?? []));
  readonly canStartBackground = computed(() => {
    const item = this.item();
    return (
      !!item &&
      !this.busy() &&
      !!this.original() &&
      this.background()?.isAvailable === true &&
      !item.jobs.some((job) => job.operation === 'BackgroundRemoval')
    );
  });
  readonly newSavedVersion = computed(() => {
    const editor = this.editor()[0];
    return this.dirty() && editor && editor.item.version !== this.item()?.version;
  });
  constructor() {
    window.addEventListener('beforeunload', this.beforeUnload);
    this.destroyRef.onDestroy(() => window.removeEventListener('beforeunload', this.beforeUnload));
    this.loadVision();
    this.loadBackground();
    this.route.paramMap
      .pipe(
        map((params) => params.get('id') ?? ''),
        tap(() => {
          this.cancelMutations.next();
          this.busy.set(false);
          this.forceForm = false;
          this.item.set(null);
          this.editor.set([]);
          this.dirty.set(false);
          this.selectedId.set(null);
          this.loading.set(true);
          this.signature = '';
          this.imageSignature = '';
          this.imageChosen = false;
        }),
        switchMap((id) =>
          this.refreshes.pipe(
            startWith(undefined),
            switchMap(() => this.watch(id)),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
  private readonly beforeUnload = (event: BeforeUnloadEvent) => {
    if (this.dirty()) {
      event.preventDefault();
      event.returnValue = '';
    }
  };
  canLeave(): boolean {
    return !this.dirty() || window.confirm('Leave this item without saving your edits?');
  }
  refresh(): void {
    if (!this.busy()) {
      this.loadVision();
      this.loadBackground();
      this.refreshes.next();
    }
  }
  reloadForm(): void {
    if (this.busy()) return;
    // This explicitly labelled action discards local edits only after a saved detail is fetched.
    this.forceForm = true;
    this.busy.set(true);
    this.refreshes.next();
  }
  select(suggestion: ClothingSuggestion): void {
    if (this.busy() || suggestion.reviewStatus !== 'Pending' || suggestion.isStale) return;
    this.selectedId.set(suggestion.id);
    document
      .getElementById('metadata-heading')
      ?.scrollIntoView({ behavior: 'auto', block: 'start' });
    requestAnimationFrame(() =>
      document.getElementById('item-name')?.focus({ preventScroll: true }),
    );
  }
  hasImage(kind: ImageKind): boolean {
    return this.item()?.images.some((image) => image.kind === kind) ?? false;
  }
  image(kind: ImageKind): void {
    this.imageChosen = true;
    this.imageKind.set(kind);
  }
  fieldValue(fields: SuggestionFields, name: SuggestionFieldName): string {
    const value = fields[name];
    if (value === null) return 'Not identified';
    if (Array.isArray(value)) return value.map(label).join(', ');
    return ['category', 'primaryColour', 'secondaryColour', 'formality', 'warmth'].includes(name)
      ? label(value)
      : value;
  }
  canRetry(job: JobSummary): boolean {
    if (this.busy()) return false;
    if (job.operation === 'BackgroundRemoval' && !this.background()?.isAvailable) return false;
    if (job.operation === 'Tagging' && (this.item()?.archivedUtc || !this.vision()?.isAvailable))
      return false;
    return (
      job.status === 'Failed' ||
      job.status === 'Cancelled' ||
      (job.operation === 'Tagging' && job.status === 'Succeeded')
    );
  }
  save(patch: ClothingPatch): void {
    const item = this.item();
    const suggestion = this.selectedSuggestion();
    if (!item || this.busy() || suggestion?.isStale) return;
    this.run(
      this.api.approve(item.id, patch, suggestion?.id),
      'Details approved. This piece is ready.',
      true,
    );
  }
  discard(suggestion: ClothingSuggestion): void {
    const item = this.item();
    if (!item || this.busy()) return;
    this.run(this.api.discard(item.id, suggestion.id, item.version), 'Suggestion discarded.');
  }
  favourite(): void {
    const item = this.item();
    if (!item || this.busy() || this.dirty()) return;
    this.run(
      this.api.favourite(item.id, item.version, !item.isFavourite),
      item.isFavourite ? 'Removed from favourites.' : 'Added to favourites.',
    );
  }
  archive(): void {
    const item = this.item();
    if (!item || this.busy()) return;
    if (this.dirty()) {
      this.message.set('Save your edits or reload the saved form before archiving or restoring.');
      return;
    }
    this.run(
      this.api.archive(item.id, item.version, !item.archivedUtc),
      item.archivedUtc ? 'Garment restored.' : 'Garment archived. You can restore it here.',
      true,
    );
  }
  retry(job: JobSummary): void {
    const item = this.item();
    if (!item || !this.canRetry(job)) return;
    this.queueJob(item.id, job.operation);
  }
  startBackground(): void {
    const item = this.item();
    if (item && this.canStartBackground()) this.queueJob(item.id, 'BackgroundRemoval');
  }
  private queueJob(id: string, operation: JobOperation): void {
    this.cancelReads.next();
    this.busy.set(true);
    this.error.set(null);
    this.message.set('');
    this.api
      .retry(id, operation)
      .pipe(takeUntil(this.cancelMutations), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.message.set(
            operation === 'BackgroundRemoval' ? 'Background removal queued.' : 'Processing queued.',
          );
          this.refresh();
        },
        error: (error: unknown) => {
          this.busy.set(false);
          this.error.set(apiProblem(error));
        },
      });
  }
  private run(request: Observable<ClothingDetail>, message: string, resetForm = false): void {
    this.cancelReads.next();
    this.busy.set(true);
    this.error.set(null);
    this.message.set('');
    request.pipe(takeUntil(this.cancelMutations), takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (detail) => {
        this.busy.set(false);
        if (resetForm) {
          this.dirty.set(false);
          this.selectedId.set(null);
          this.setEditor(detail);
        } else if (this.selectedSuggestion()?.reviewStatus !== 'Pending') this.selectedId.set(null);
        this.apply(detail);
        if (this.selectedSuggestion()?.reviewStatus !== 'Pending') this.selectedId.set(null);
        this.message.set(message);
        this.refresh();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.error.set(apiProblem(error));
      },
    });
  }
  private watch(id: string): Observable<unknown> {
    this.error.set(null);
    return this.api.get(id).pipe(
      tap((detail) => {
        if (this.forceForm) {
          this.setEditor(detail);
          this.dirty.set(false);
          this.selectedId.set(null);
          this.forceForm = false;
          this.busy.set(false);
        }
        this.apply(detail);
      }),
      switchMap((detail) => {
        this.polling.set(activeJobs(detail.jobs));
        return !activeJobs(detail.jobs)
          ? EMPTY
          : timer(2000, 2000).pipe(
              filter(() => document.visibilityState === 'visible' && !this.busy()),
              exhaustMap(() =>
                this.api.jobs(id).pipe(
                  takeWhile((jobs) => activeJobs(jobs), true),
                  switchMap((jobs) => {
                    const changed = JSON.stringify(jobs) !== this.signature;
                    return changed ? this.api.get(id) : of(null);
                  }),
                ),
              ),
              tap((value) => {
                if (value) this.apply(value);
              }),
              takeWhile(() => this.hasProcessing()),
            );
      }),
      takeUntil(this.cancelReads),
      catchError((error: unknown) => {
        this.loading.set(false);
        if (this.forceForm) this.busy.set(false);
        this.forceForm = false;
        this.error.set(apiProblem(error));
        return EMPTY;
      }),
      finalize(() => this.polling.set(false)),
    );
  }
  private apply(detail: ClothingDetail): void {
    const signature = JSON.stringify(detail.jobs);
    const imageSignature = JSON.stringify([
      detail.images,
      detail.jobs
        .filter((job) => job.operation !== 'Tagging' && job.status === 'Succeeded')
        .map((job) => job.completedUtc),
    ]);
    if (imageSignature !== this.imageSignature) this.imageRevision.update((value) => value + 1);
    this.imageSignature = imageSignature;
    this.signature = signature;
    if (!this.imageChosen)
      this.imageKind.set(
        detail.images.some((image) => image.kind === 'Thumbnail') ? 'Thumbnail' : 'Original',
      );
    this.item.set(detail);
    this.loading.set(false);
    if (this.selectedId() && this.selectedSuggestion()?.reviewStatus !== 'Pending')
      this.selectedId.set(null);
    const editor = this.editor()[0];
    if (!editor || (!this.dirty() && editor.item.version !== detail.version))
      this.setEditor(detail);
  }
  private setEditor(item: ClothingDetail): void {
    this.editor.set([{ key: (this.editor()[0]?.key ?? 0) + 1, item }]);
  }
  private loadVision(): void {
    if (this.visionLoading) return;
    this.visionLoading = true;
    this.api
      .vision()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => {
          this.visionLoading = false;
        }),
      )
      .subscribe({
        next: (status) => this.vision.set(status),
        error: () => this.vision.set(null),
      });
  }
  private loadBackground(): void {
    if (this.backgroundLoading) return;
    this.backgroundLoading = true;
    this.api
      .backgroundRemoval()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => {
          this.backgroundLoading = false;
        }),
      )
      .subscribe({
        next: (status) => this.background.set(status),
        error: () => this.background.set(null),
      });
  }
}

import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  catchError,
  distinctUntilChanged,
  EMPTY,
  finalize,
  map,
  merge,
  Observable,
  startWith,
  Subject,
  switchMap,
  takeUntil,
  tap,
} from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { StylistClient } from '../api/stylist-client';
import { calendarToday, OutfitDetail, WearEvent } from '../api/stylist-contracts';
import { label, PagedResponse } from '../api/wardrobe-contracts';
import { UnsavedPage } from '../auth/session';
import { SessionState } from '../auth/session-state';
import { OutfitBoard } from './outfit-board';

@Component({
  selector: 'app-saved-outfit-page',
  imports: [RouterLink, OutfitBoard],
  templateUrl: './saved-outfit-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SavedOutfitPage implements UnsavedPage {
  private readonly api = inject(StylistClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly session = inject(SessionState);
  private readonly reloads = new Subject<void>();
  private readonly historyReloads = new Subject<void>();
  private readonly routeChanged = new Subject<void>();
  readonly outfit = signal<OutfitDetail | null>(null);
  readonly history = signal<PagedResponse<WearEvent> | null>(null);
  readonly loading = signal(true);
  readonly historyLoading = signal(true);
  readonly loadError = signal('');
  readonly historyError = signal('');
  readonly editError = signal('');
  readonly wearError = signal('');
  readonly deleteError = signal('');
  readonly action = signal<'edit' | 'wear' | 'delete' | null>(null);
  readonly notice = signal('');
  readonly name = signal('');
  readonly notes = signal('');
  readonly dirty = computed(() => {
    const outfit = this.outfit();
    return !!outfit && (this.name() !== outfit.name || this.notes() !== (outfit.notes ?? ''));
  });
  readonly today = calendarToday(this.session.owner()?.timeZoneId ?? 'UTC');
  readonly label = label;

  constructor() {
    window.addEventListener('beforeunload', this.beforeUnload);
    this.destroyRef.onDestroy(() => window.removeEventListener('beforeunload', this.beforeUnload));
    this.route.paramMap
      .pipe(
        map((params) => params.get('id') ?? ''),
        distinctUntilChanged(),
        switchMap((id) => {
          this.routeChanged.next();
          this.outfit.set(null);
          this.history.set(null);
          this.notice.set('');
          this.editError.set('');
          this.wearError.set('');
          this.deleteError.set('');
          return merge(
            this.reloads.pipe(
              startWith(undefined),
              switchMap(() => this.readOutfit(id)),
            ),
            this.historyReloads.pipe(
              startWith(undefined),
              switchMap(() => this.readHistory(id)),
            ),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
  canLeave(): boolean {
    return !this.dirty() || window.confirm('Leave this look without saving your edits?');
  }
  reload(): void {
    if (!this.action()) this.reloads.next();
  }
  reloadHistory(): void {
    this.historyReloads.next();
  }
  update(event: Event, field: 'name' | 'notes'): void {
    if (event.target instanceof HTMLInputElement || event.target instanceof HTMLTextAreaElement)
      (field === 'name' ? this.name : this.notes).set(event.target.value);
  }
  edit(event: Event): void {
    event.preventDefault();
    const outfit = this.outfit();
    if (!outfit || this.action() || this.loading() || !this.dirty()) return;
    const name = this.name().trim();
    if (!name) {
      this.editError.set('Enter a name for this look.');
      return;
    }
    this.editError.set('');
    this.run(
      'edit',
      this.api.edit(outfit.id, {
        expectedVersion: outfit.version,
        name,
        notes: this.notes().trim() || null,
      }),
      (saved) => {
        this.showOutfit(saved);
        this.notice.set('Look updated.');
      },
      (error) => this.editError.set(apiProblem(error, 'The changes could not be saved.').message),
    );
  }
  markWorn(event: Event): void {
    event.preventDefault();
    const outfit = this.outfit();
    if (!outfit || this.action() || this.loading() || !(event.target instanceof HTMLFormElement))
      return;
    const form = event.target;
    const data = new FormData(form);
    const date = String(data.get('wornDate') ?? '');
    const notes = String(data.get('wearNotes') ?? '').trim() || null;
    if (!/^\d{4}-\d{2}-\d{2}$/.test(date)) {
      this.wearError.set('Choose the date you wore this look.');
      return;
    }
    this.wearError.set('');
    this.run(
      'wear',
      this.api.markWorn(outfit.id, date, notes),
      (wear) => {
        form.reset();
        this.notice.set('Wear recorded for ' + wear.wornDate + '.');
        this.reloadHistory();
      },
      (error) => {
        const problem = apiProblem(error, 'Wear could not be recorded.');
        this.wearError.set(
          problem.status === 0
            ? 'The wear entry could not be confirmed. Check recent wear before retrying.'
            : problem.message,
        );
        this.reloadHistory();
      },
    );
  }
  remove(): void {
    const outfit = this.outfit();
    if (
      !outfit ||
      this.action() ||
      this.loading() ||
      this.dirty() ||
      !window.confirm('Remove this saved look? Its wear history will be kept.')
    )
      return;
    this.deleteError.set('');
    this.run(
      'delete',
      this.api.remove(outfit.id, outfit.version),
      () => {
        void this.router.navigate(['/outfits']);
      },
      (error) => this.deleteError.set(apiProblem(error, 'The look could not be removed.').message),
    );
  }

  private readonly beforeUnload = (event: BeforeUnloadEvent) => {
    if (this.dirty()) {
      event.preventDefault();
      event.returnValue = '';
    }
  };
  private run<T>(
    action: 'edit' | 'wear' | 'delete',
    request: Observable<T>,
    next: (value: T) => void,
    error: (reason: unknown) => void,
  ): void {
    this.action.set(action);
    this.notice.set('');
    request
      .pipe(
        takeUntil(this.routeChanged),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.action.set(null)),
      )
      .subscribe({ next, error });
  }
  private readOutfit(id: string) {
    this.loading.set(true);
    this.loadError.set('');
    return this.api.get(id).pipe(
      tap((outfit) => {
        this.showOutfit(outfit);
        this.editError.set('');
        this.deleteError.set('');
      }),
      catchError((error: unknown) => {
        this.loadError.set(apiProblem(error).message);
        return EMPTY;
      }),
      finalize(() => this.loading.set(false)),
    );
  }
  private readHistory(id: string) {
    this.historyLoading.set(true);
    this.historyError.set('');
    return this.api.wearHistory(id).pipe(
      tap((history) => this.history.set(history)),
      catchError((error: unknown) => {
        this.historyError.set(apiProblem(error).message);
        return EMPTY;
      }),
      finalize(() => this.historyLoading.set(false)),
    );
  }
  private showOutfit(outfit: OutfitDetail): void {
    this.outfit.set(outfit);
    this.name.set(outfit.name);
    this.notes.set(outfit.notes ?? '');
  }
}

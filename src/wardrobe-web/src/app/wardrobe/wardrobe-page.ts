import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import {
  catchError,
  combineLatest,
  EMPTY,
  finalize,
  map,
  startWith,
  Subject,
  switchMap,
  tap,
} from 'rxjs';
import { apiProblem, UiProblem } from '../api/api-problem';
import { WardrobeClient } from '../api/wardrobe-client';
import {
  availabilities,
  categories,
  ClothingQuery,
  ClothingSummary,
  colours,
  formalities,
  label,
  PagedResponse,
  reviewStates,
  seasons,
} from '../api/wardrobe-contracts';
import { GarmentCard } from './garment-card';

@Component({
  selector: 'app-wardrobe-page',
  imports: [RouterLink, GarmentCard],
  templateUrl: './wardrobe-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WardrobePage {
  private readonly api = inject(WardrobeClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly refreshes = new Subject<void>();
  private readonly filterForm = viewChild<ElementRef<HTMLFormElement>>('filterForm');
  readonly query = signal<ClothingQuery>({ page: 1, pageSize: 24 });
  readonly result = signal<PagedResponse<ClothingSummary> | null>(null);
  readonly loading = signal(true);
  readonly error = signal<UiProblem | null>(null);
  readonly selected = signal<ReadonlySet<string>>(new Set());
  readonly laundryBusy = signal(false);
  readonly laundryMessage = signal('');
  readonly laundryError = signal('');
  readonly laundryAction = computed(() => {
    const query = this.query();
    if (query.includeArchived) return null;
    if (query.availability === 'Available') return 'send';
    if (query.availability === 'Laundry') return 'return';
    return null;
  });
  readonly categories = categories;
  readonly colours = colours;
  readonly formalities = formalities;
  readonly seasons = seasons;
  readonly availabilities = availabilities;
  readonly reviewStates = reviewStates;
  readonly label = label;

  constructor() {
    combineLatest([this.route.queryParamMap, this.refreshes.pipe(startWith(undefined))])
      .pipe(
        map(([params]) => this.readQuery(params)),
        tap((query) => {
          this.query.set(query);
          this.loading.set(true);
          this.error.set(null);
          this.result.set(null);
          this.selected.set(new Set());
        }),
        switchMap((query) =>
          this.api.list(query).pipe(
            catchError((error: unknown) => {
              this.error.set(apiProblem(error));
              this.loading.set(false);
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.result.set(result);
        this.loading.set(false);
      });
  }
  filter(event: Event): void {
    event.preventDefault();
    if (this.laundryBusy() || !(event.target instanceof HTMLFormElement)) return;
    const form = new FormData(event.target);
    const query: Record<string, string | number | null> = { page: 1 };
    for (const key of [
      'search',
      'category',
      'colour',
      'formality',
      'season',
      'availability',
      'reviewState',
    ]) {
      query[key] = String(form.get(key) ?? '').trim() || null;
    }
    query['includeArchived'] = form.has('includeArchived') ? 'true' : null;
    query['favouritesOnly'] = form.has('favouritesOnly') ? 'true' : null;
    void this.router.navigate([], { relativeTo: this.route, queryParams: query });
  }
  page(page: number): void {
    if (this.laundryBusy() || page < 1 || page > 1000000) return;
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { ...this.query(), page },
    });
  }
  reset(): void {
    if (this.laundryBusy()) return;
    this.filterForm()?.nativeElement.reset();
    void this.router.navigate(['/wardrobe']);
  }
  reload(): void {
    this.refreshes.next();
  }
  selectLaundry(id: string, event: Event): void {
    if (!(event.target instanceof HTMLInputElement) || this.laundryBusy()) return;
    const checked = event.target.checked;
    this.selected.update((existing) => {
      const next = new Set(existing);
      if (checked) next.add(id);
      else next.delete(id);
      return next;
    });
    this.laundryMessage.set('');
    this.laundryError.set('');
  }
  saveLaundry(): void {
    const action = this.laundryAction();
    if (!action || this.laundryBusy() || this.loading()) return;
    const items = this.result()?.items.filter((item) => this.selected().has(item.id)) ?? [];
    if (
      !items.length ||
      items.some((item) => !Number.isSafeInteger(item.version) || item.version < 1)
    )
      return;
    this.laundryError.set('');
    this.laundryMessage.set('');
    this.laundryBusy.set(true);
    this.api
      .laundry(
        action === 'send',
        items.map((item) => ({ id: item.id, expectedVersion: item.version })),
      )
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.laundryBusy.set(false)),
      )
      .subscribe({
        next: () => {
          this.laundryMessage.set(
            action === 'send'
              ? 'Selected garments moved to laundry.'
              : 'Selected garments are available.',
          );
          this.reload();
        },
        error: (error: unknown) => {
          const problem = apiProblem(error, 'Laundry could not be updated.');
          this.laundryError.set(
            problem.status === 0
              ? 'The update could not be confirmed. Check the refreshed collection.'
              : problem.message,
          );
          if (problem.status === 0 || problem.status === 409 || problem.status === 404)
            this.reload();
        },
      });
  }
  private readQuery(params: ParamMap): ClothingQuery {
    const choice = <T extends string>(name: string, options: readonly T[]) =>
      options.find((value) => value === params.get(name));
    const page = Number(params.get('page') ?? 1);
    return {
      search: params.get('search')?.slice(0, 200) || undefined,
      category: choice('category', categories),
      colour: choice('colour', colours),
      formality: choice('formality', formalities),
      season: choice('season', seasons),
      availability: choice('availability', availabilities),
      reviewState: choice('reviewState', reviewStates),
      includeArchived: params.get('includeArchived') === 'true',
      favouritesOnly: params.get('favouritesOnly') === 'true',
      page: Number.isSafeInteger(page) && page >= 1 && page <= 1000000 ? page : 1,
      pageSize: 24,
    };
  }
}

import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { catchError, combineLatest, EMPTY, map, startWith, Subject, switchMap, tap } from 'rxjs';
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
    if (!(event.target instanceof HTMLFormElement)) return;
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
    void this.router.navigate([], { relativeTo: this.route, queryParams: query });
  }
  page(page: number): void {
    if (page < 1 || page > 1000000) return;
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { ...this.query(), page },
    });
  }
  reset(): void {
    this.filterForm()?.nativeElement.reset();
    void this.router.navigate(['/wardrobe']);
  }
  reload(): void {
    this.refreshes.next();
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
      page: Number.isSafeInteger(page) && page >= 1 && page <= 1000000 ? page : 1,
      pageSize: 24,
    };
  }
}

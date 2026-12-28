import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { TripDetail } from '../api/trip-contracts';
import { WeatherClient, WeatherContext, WeatherLocation, WeatherMode } from '../api/weather-client';
import { shortDate } from './trip-dates';

@Component({
  selector: 'app-trip-forecast',
  imports: [DatePipe],
  templateUrl: './trip-forecast.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TripForecast {
  private readonly api = inject(WeatherClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly result = signal<{ scope: string; context: WeatherContext } | null>(null);
  private readonly errorState = signal<{ scope: string; message: string } | null>(null);
  private readonly scope = computed(() => this.tripScope(this.trip()));

  readonly trip = input.required<TripDetail>();
  readonly disabled = input(false);
  readonly mode = signal<WeatherMode>('Manual');
  readonly loading = signal(false);
  readonly selected = signal<string | null>(null);
  readonly preview = computed(() => {
    const result = this.result();
    return result?.scope === this.scope() ? result.context : null;
  });
  readonly error = computed(() => {
    const error = this.errorState();
    return error?.scope === this.scope() ? error.message : '';
  });
  readonly manualDates = computed(
    () =>
      new Set(
        this.trip()
          .days.filter((day) => day.weather !== null)
          .map((day) => day.date),
      ),
  );
  readonly shortDate = shortDate;

  constructor() {
    this.api
      .status()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => this.mode.set(status.activeMode),
        // The trip editor already supports manual weather when status cannot be loaded.
        error: () => this.mode.set('Manual'),
      });
  }

  load(refresh = false, placeId?: number): void {
    if (this.disabled() || this.loading() || this.mode() === 'Manual') return;
    const trip = this.trip();
    const scope = this.scope();
    this.loading.set(true);
    this.errorState.set(null);
    this.selected.set(null);
    this.result.set(null);
    this.api
      .context(trip.destination, trip.startDate, trip.endDate, refresh, placeId)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: (context) => this.result.set({ scope, context }),
        error: (error: unknown) =>
          this.errorState.set({
            scope,
            message: apiProblem(error, 'Weather is unavailable. Enter conditions manually.')
              .message,
          }),
      });
  }

  select(contextId: string): void {
    if (this.disabled() || this.loading() || this.preview()?.contextId !== contextId) return;
    this.selected.update((id) => (id === contextId ? null : contextId));
  }

  selectedFor(trip: TripDetail): string | undefined {
    const result = this.result();
    const selected = this.selected();
    return selected &&
      result?.scope === this.tripScope(trip) &&
      selected === result.context.contextId
      ? selected
      : undefined;
  }

  locationName(location: WeatherLocation): string {
    return [...new Set([location.name, location.region, location.country].filter(Boolean))].join(
      ', ',
    );
  }

  private tripScope(trip: TripDetail): string {
    return JSON.stringify([trip.id, trip.destination, trip.startDate, trip.endDate]);
  }
}

import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
  viewChild,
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
import { sourceLabel } from '../api/stylist-contracts';
import { TripClient } from '../api/trip-client';
import {
  EditTripRequest,
  PackingDetail,
  PackingEdit,
  TripBasics,
  TripDayInput,
  TripDetail,
} from '../api/trip-contracts';
import { label } from '../api/wardrobe-contracts';
import { UnsavedPage } from '../auth/session';
import { OutfitBoard } from '../stylist/outfit-board';
import { TripBasicsForm } from './trip-basics-form';
import { TripDayEditor } from './trip-day-editor';
import { isCalendarDate, longDate, shortDate, weekdayDate } from './trip-dates';
import { TripForecast } from './trip-forecast';
import { PackingDraft, PackingSubmission, TripPacking } from './trip-packing';

type TripPanel = 'itinerary' | 'packing' | 'details';
type TripAction = 'details' | 'day' | 'generation' | 'packing' | 'remove';
interface TripIssue {
  message: string;
  dates: string[];
  code: string | null;
}

@Component({
  selector: 'app-trip-page',
  imports: [
    RouterLink,
    DatePipe,
    OutfitBoard,
    TripBasicsForm,
    TripDayEditor,
    TripForecast,
    TripPacking,
  ],
  templateUrl: './trip-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TripPage implements UnsavedPage {
  private readonly api = inject(TripClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly reloads = new Subject<void>();
  private readonly routeChanged = new Subject<void>();
  private readonly stopPlanning = new Subject<void>();
  private readonly forecast = viewChild(TripForecast);
  private packingEditorKey = 0;
  readonly trip = signal<TripDetail | null>(null);
  readonly panel = signal<TripPanel>('itinerary');
  readonly date = signal<string | null>(null);
  readonly day = computed(() => this.trip()?.days.find((day) => day.date === this.date()) ?? null);
  readonly dayEditorOpen = signal(false);
  readonly packingDraft = signal<PackingDraft | null>(null);
  readonly basicsRevision = signal(0);
  readonly dirty = signal(false);
  readonly loading = signal(true);
  readonly action = signal<TripAction | null>(null);
  readonly needsRefresh = signal(false);
  readonly blocked = computed(() => this.loading() || !!this.action() || this.needsRefresh());
  readonly issue = signal<TripIssue | null>(null);
  readonly loadError = signal('');
  readonly notice = signal('');
  readonly dateConfirmation = signal<{ request: EditTripRequest; dates: string[] } | null>(null);
  readonly sourceLabel = sourceLabel;
  readonly shortDate = shortDate;
  readonly longDate = longDate;
  readonly weekdayDate = weekdayDate;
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
          this.trip.set(null);
          this.date.set(null);
          this.panel.set('itinerary');
          this.issue.set(null);
          this.notice.set('');
          this.clearDraft();
          return this.reloads.pipe(
            startWith(undefined),
            switchMap(() => this.read(id)),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }

  canLeave(): boolean {
    return this.canDiscard();
  }

  choosePanel(panel: TripPanel): void {
    if (panel === this.panel() || this.action() || this.loading() || !this.canDiscard()) return;
    this.clearDraft();
    this.issue.set(null);
    this.panel.set(panel);
  }
  chooseDay(date: string): void {
    if (this.action() || this.loading() || this.date() === date || !this.canDiscard()) return;
    this.clearDraft();
    this.issue.set(null);
    this.date.set(date);
  }
  markEdited(): void {
    this.dirty.set(true);
    this.dateConfirmation.set(null);
  }
  editDay(): void {
    if (this.blocked() || !this.day()) return;
    this.dayEditorOpen.set(true);
    this.focus('day-activity');
  }
  closeDay(): void {
    if (this.action() || !this.canDiscard()) return;
    this.clearDraft();
    this.issue.set(null);
    this.focus('edit-trip-day');
  }
  reload(): void {
    if (this.action() || this.loading() || !this.canDiscard()) return;
    this.reloads.next();
  }
  saveDetails(basics: TripBasics): void {
    const trip = this.trip();
    if (!trip || this.blocked()) return;
    this.sendDetails(trip.id, { ...basics, expectedVersion: trip.version });
  }
  confirmDates(): void {
    const trip = this.trip();
    const confirmation = this.dateConfirmation();
    if (!trip || !confirmation || this.blocked()) return;
    this.sendDetails(trip.id, { ...confirmation.request, confirmRemovePlannedDays: true });
  }
  saveDay(day: TripDayInput): void {
    const trip = this.trip();
    if (!trip || this.blocked() || day.date !== this.date()) return;
    this.write(
      'day',
      this.api.edit(trip.id, { expectedVersion: trip.version, days: [day] }),
      () => {
        this.clearDraft();
        this.notice.set('Day saved.');
        this.focus('edit-trip-day');
      },
    );
  }
  generate(): void {
    const trip = this.trip();
    if (!trip || this.blocked() || this.dirty()) return;
    if (
      (trip.plan || trip.days.some((day) => day.outfits.length)) &&
      !window.confirm(
        'Replace the planned outfits? Manual extras and packed flags for retained garments will be kept.',
      )
    )
      return;
    this.write(
      'generation',
      this.api.generate(trip.id, trip.version, this.forecast()?.selectedFor(trip)),
      () => this.notice.set('Plan saved. The packing checklist is up to date.'),
    );
  }
  cancelGeneration(): void {
    if (this.action() !== 'generation') return;
    this.stopPlanning.next();
    this.needsRefresh.set(true);
    this.notice.set('Stopped waiting. Reload the trip to check whether the plan was saved.');
    this.focus('reload-trip');
  }
  openPacking(entry: PackingDetail | null): void {
    if (this.blocked() || !this.canDiscard()) return;
    this.issue.set(null);
    this.dirty.set(false);
    this.packingDraft.set({
      key: ++this.packingEditorKey,
      entryId: entry?.id ?? null,
      fields: { label: entry?.label ?? '', quantity: entry?.quantity ?? 1 },
    });
    this.focus('packing-label');
  }
  closePacking(): void {
    if (this.action() || !this.canDiscard()) return;
    this.clearDraft();
    this.issue.set(null);
    this.focus('add-packing-extra');
  }
  savePacking(submission: PackingSubmission): void {
    const trip = this.trip();
    if (!trip || this.blocked() || !this.packingDraft()) return;
    const request = submission.entryId
      ? this.api.editPacking(trip.id, trip.version, {
          id: submission.entryId,
          fields: submission.fields,
        })
      : this.api.addPacking(trip.id, trip.version, submission.fields);
    this.write('packing', request, () => {
      this.clearDraft();
      this.notice.set(submission.entryId ? 'Manual extra updated.' : 'Manual extra added.');
      this.focus('add-packing-extra');
    });
  }
  togglePacked(edit: PackingEdit): void {
    const trip = this.trip();
    if (!trip || this.blocked()) return;
    this.write('packing', this.api.editPacking(trip.id, trip.version, edit), () =>
      this.notice.set(edit.fields.isPacked ? 'Piece marked packed.' : 'Piece marked unpacked.'),
    );
  }
  removePacking(entry: PackingDetail): void {
    const trip = this.trip();
    if (
      !trip ||
      this.blocked() ||
      !window.confirm('Remove this manual extra from the packing list?')
    )
      return;
    this.write('packing', this.api.removePacking(trip.id, entry.id, trip.version), () => {
      if (this.packingDraft()?.entryId === entry.id) this.clearDraft();
      this.notice.set('Manual extra removed.');
    });
  }
  removeTrip(): void {
    const trip = this.trip();
    if (
      !trip ||
      this.blocked() ||
      this.dirty() ||
      !window.confirm('Delete this trip and its saved itinerary and packing list?')
    )
      return;
    this.action.set('remove');
    this.issue.set(null);
    this.notice.set('');
    this.api
      .remove(trip.id, trip.version)
      .pipe(
        takeUntil(this.routeChanged),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.action.set(null)),
      )
      .subscribe({
        next: () => {
          void this.router.navigate(['/trips']);
        },
        error: (error: unknown) => this.showIssue(error),
      });
  }

  private readonly beforeUnload = (event: BeforeUnloadEvent) => {
    if (this.dirty()) {
      event.preventDefault();
      event.returnValue = '';
    }
  };
  private canDiscard(): boolean {
    return !this.dirty() || window.confirm('Discard the unsaved changes to this trip?');
  }
  private clearDraft(): void {
    this.dirty.set(false);
    this.dayEditorOpen.set(false);
    this.packingDraft.set(null);
    this.dateConfirmation.set(null);
    this.basicsRevision.update((value) => value + 1);
  }
  private read(id: string) {
    this.loading.set(true);
    this.loadError.set('');
    return this.api.get(id).pipe(
      tap((trip) => {
        this.accept(trip);
        this.clearDraft();
        this.needsRefresh.set(false);
        this.issue.set(null);
        this.notice.set('');
      }),
      catchError((error: unknown) => {
        const problem = apiProblem(error, 'The trip could not be loaded. Try again.');
        if (problem.status === 404) {
          this.trip.set(null);
          this.clearDraft();
        }
        this.loadError.set(problem.message);
        return EMPTY;
      }),
      finalize(() => this.loading.set(false)),
    );
  }
  private accept(trip: TripDetail): void {
    this.trip.set(trip);
    if (!trip.days.some((day) => day.date === this.date()))
      this.date.set(trip.days[0]?.date ?? null);
  }
  private sendDetails(id: string, request: EditTripRequest): void {
    this.dateConfirmation.set(null);
    this.write(
      'details',
      this.api.edit(id, request),
      () => {
        this.clearDraft();
        this.notice.set('Trip details saved.');
      },
      (error: unknown) => {
        const issue = this.parseIssue(error);
        if (issue.code === 'trip_date_confirmation_required' && issue.dates.length) {
          this.dateConfirmation.set({ request, dates: issue.dates });
          this.focus('confirm-trip-dates');
        } else this.showIssue(error);
      },
    );
  }
  private write(
    action: TripAction,
    request: Observable<TripDetail>,
    done: () => void,
    error: (reason: unknown) => void = (reason) => this.showIssue(reason),
  ): void {
    this.action.set(action);
    this.notice.set('');
    this.issue.set(null);
    const cancel =
      action === 'generation' ? merge(this.stopPlanning, this.routeChanged) : this.routeChanged;
    request
      .pipe(
        takeUntil(cancel),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.action.set(null)),
      )
      .subscribe({
        next: (trip) => {
          this.accept(trip);
          done();
        },
        error,
      });
  }
  private showIssue(error: unknown): void {
    const problem = apiProblem(error);
    const issue = this.parseIssue(error);
    if (
      issue.code === 'stale_version' ||
      issue.code === 'trip_days_changed' ||
      problem.status === 0
    ) {
      this.needsRefresh.set(true);
    }
    this.issue.set(
      problem.status === 0
        ? {
            ...issue,
            message: 'The change could not be confirmed. Reload the trip to see what was saved.',
          }
        : issue,
    );
    this.focus('trip-action-error');
  }
  private parseIssue(error: unknown): TripIssue {
    const problem = apiProblem(error, 'The trip change could not be completed. Try again.');
    const body: unknown = error instanceof HttpErrorResponse ? error.error : null;
    const dates: unknown = body && typeof body === 'object' && 'dates' in body ? body.dates : null;
    return {
      code: problem.code,
      message: problem.message,
      dates: Array.isArray(dates)
        ? [...new Set(dates.filter(isCalendarDate))].sort().slice(0, 14)
        : [],
    };
  }
  private focus(id: string): void {
    requestAnimationFrame(() => document.getElementById(id)?.focus());
  }
}

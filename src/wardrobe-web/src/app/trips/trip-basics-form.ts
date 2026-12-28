import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { TripBasics, TripDetail } from '../api/trip-contracts';
import { calendarDays } from './trip-dates';

@Component({
  selector: 'app-trip-basics-form',
  templateUrl: './trip-basics-form.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TripBasicsForm {
  readonly initial = input<TripDetail | null>(null);
  readonly today = input('');
  readonly busy = input(false);
  readonly submitted = output<TripBasics>();
  readonly edited = output<void>();
  readonly error = signal('');
  private readonly editingRange = signal<{ start: string; end: string } | null>(null);
  readonly duration = computed(() => {
    const range = this.editingRange();
    return calendarDays(
      range?.start ?? this.initial()?.startDate ?? this.today(),
      range?.end ?? this.initial()?.endDate ?? this.today(),
    );
  });

  change(event: Event): void {
    const form = event.currentTarget;
    if (form instanceof HTMLFormElement) {
      const data = new FormData(form);
      this.editingRange.set({
        start: String(data.get('startDate') ?? ''),
        end: String(data.get('endDate') ?? ''),
      });
    }
    this.error.set('');
    this.edited.emit();
  }
  submit(event: Event): void {
    event.preventDefault();
    if (this.busy() || !(event.target instanceof HTMLFormElement)) return;
    const data = new FormData(event.target);
    const text = (name: string) => String(data.get(name) ?? '').trim();
    const title = text('title');
    const destination = text('destination');
    const startDate = text('startDate');
    const endDate = text('endDate');
    const duration = calendarDays(startDate, endDate);
    if (!title || !destination) {
      this.error.set('Enter a trip name and destination.');
      return;
    }
    if (duration === null || duration < 1 || duration > 14) {
      this.error.set('Choose an end date on or after the start. A trip can cover up to 14 days.');
      return;
    }
    const rawTarget = text('target');
    const target = rawTarget === '' ? null : Number(rawTarget);
    if (target !== null && (!Number.isInteger(target) || target < 1 || target > 280)) {
      this.error.set('Use a target from 1 to 280 pieces, or leave it blank.');
      return;
    }
    this.error.set('');
    this.submitted.emit({
      title,
      destination,
      startDate,
      endDate,
      timeZoneId: text('timeZoneId') || null,
      ...(this.initial()
        ? {
            preferences: {
              allowClothingReuse: data.has('allowReuse'),
              hasLaundryAccess: data.has('laundry'),
              maxDistinctClothingItems: target,
            },
          }
        : {}),
    });
  }
}

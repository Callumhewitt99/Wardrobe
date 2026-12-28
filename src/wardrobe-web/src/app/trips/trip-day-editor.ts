import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';
import { precipitationChoices } from '../api/stylist-contracts';
import { TripDayDetail, TripDayInput } from '../api/trip-contracts';
import { formalities, label } from '../api/wardrobe-contracts';

@Component({
  selector: 'app-trip-day-editor',
  templateUrl: './trip-day-editor.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TripDayEditor {
  readonly day = input.required<TripDayDetail>();
  readonly busy = input(false);
  readonly submitted = output<TripDayInput>();
  readonly edited = output<void>();
  readonly cancelled = output<void>();
  readonly error = signal('');
  readonly dressCodes = formalities.filter((value) => value !== 'Unknown');
  readonly conditions = precipitationChoices;
  readonly label = label;

  edit(): void {
    this.error.set('');
    this.edited.emit();
  }
  submit(event: Event): void {
    event.preventDefault();
    if (this.busy() || !(event.target instanceof HTMLFormElement)) return;
    const data = new FormData(event.target);
    const text = (name: string) => String(data.get(name) ?? '').trim();
    const number = (name: string) => (text(name) ? Number(text(name)) : null);
    const dressCode = (name: string) =>
      this.dressCodes.find((value) => value === text(name)) ?? null;
    const lowC = number('low');
    const highC = number('high');
    const precipitation =
      precipitationChoices.find((value) => value === text('precipitation')) ?? 'Unknown';
    if (
      [lowC, highC].some(
        (value) => value !== null && (!Number.isFinite(value) || value < -60 || value > 60),
      ) ||
      (lowC !== null && highC !== null && lowC > highC)
    ) {
      this.error.set(
        'Use temperatures between −60 and 60 °C. The low must be at or below the high.',
      );
      return;
    }
    const eveningActivityNotes = text('evening') || null;
    this.submitted.emit({
      date: this.day().date,
      activityNotes: text('activity') || null,
      dressCode: dressCode('dressCode'),
      eveningActivityNotes,
      eveningDressCode: eveningActivityNotes ? dressCode('eveningDressCode') : null,
      weather:
        lowC !== null || highC !== null || precipitation !== 'Unknown'
          ? { lowC, highC, precipitation }
          : null,
    });
  }
}

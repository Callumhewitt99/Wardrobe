import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  input,
  output,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { PackingDetail, PackingEdit, PackingFields } from '../api/trip-contracts';
import { longDate, shortDate } from './trip-dates';

export interface PackingDraft {
  key: number;
  entryId: string | null;
  fields: PackingFields;
}
export interface PackingSubmission {
  entryId: string | null;
  fields: PackingFields;
}

@Component({
  selector: 'app-trip-packing',
  imports: [RouterLink],
  templateUrl: './trip-packing.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TripPacking {
  readonly entries = input.required<PackingDetail[]>();
  readonly draft = input<PackingDraft | null>(null);
  readonly busy = input(false);
  readonly planning = input(false);
  readonly started = output<PackingDetail | null>();
  readonly submitted = output<PackingSubmission>();
  readonly cancelled = output<void>();
  readonly edited = output<void>();
  readonly toggled = output<PackingEdit>();
  readonly removed = output<PackingDetail>();
  readonly generated = computed(() =>
    this.entries().filter((entry) => entry.source === 'Generated'),
  );
  readonly extras = computed(() => this.entries().filter((entry) => entry.source === 'Manual'));
  readonly packed = computed(() => this.entries().filter((entry) => entry.isPacked).length);
  readonly editor = computed(() => {
    const draft = this.draft();
    return draft ? [draft] : [];
  });
  readonly error = signal('');
  readonly shortDate = shortDate;
  readonly longDate = longDate;

  constructor() {
    effect(() => {
      this.draft();
      this.error.set('');
    });
  }

  toggle(event: Event, entry: PackingDetail): void {
    if (!(event.target instanceof HTMLInputElement)) return;
    const checked = event.target.checked;
    // The next checked value comes from the versioned write response.
    event.target.checked = entry.isPacked;
    if (!this.busy()) this.toggled.emit({ id: entry.id, fields: { isPacked: checked } });
  }
  submit(event: Event, draft: PackingDraft): void {
    event.preventDefault();
    if (this.busy() || !(event.target instanceof HTMLFormElement)) return;
    const data = new FormData(event.target);
    const label = String(data.get('label') ?? '').trim();
    const quantity = Number(data.get('quantity'));
    if (!label || !Number.isInteger(quantity) || quantity < 1 || quantity > 9999) {
      this.error.set('Enter a label and a whole quantity from 1 to 9999.');
      return;
    }
    this.error.set('');
    this.submitted.emit({ entryId: draft.entryId, fields: { label, quantity } });
  }
}

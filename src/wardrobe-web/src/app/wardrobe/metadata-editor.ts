import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';
import {
  availabilities,
  categories,
  ClothingDetail,
  ClothingPatch,
  ClothingSuggestion,
  colours,
  EditableFields,
  formalities,
  label,
  seasons,
  Season,
  warmths,
} from '../api/wardrobe-contracts';
import { parsePrice, priceText } from './money';

@Component({
  selector: 'app-metadata-editor',
  templateUrl: './metadata-editor.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MetadataEditor {
  readonly initial = input.required<ClothingDetail>();
  readonly suggestion = input<ClothingSuggestion | null>(null);
  readonly defaultCurrency = input('GBP');
  readonly busy = input(false);
  readonly submitted = output<ClothingPatch>();
  readonly edited = output<void>();
  readonly manual = output<void>();
  readonly error = signal('');
  readonly categories = categories;
  readonly colours = colours;
  readonly formalities = formalities;
  readonly seasons = seasons;
  readonly warmths = warmths;
  readonly availabilities = availabilities;
  readonly label = label;
  readonly priceText = priceText;
  private readonly touched = new Set<keyof EditableFields>();

  markEdited(event: Event): void {
    const control = event.target;
    if (
      control instanceof HTMLInputElement ||
      control instanceof HTMLSelectElement ||
      control instanceof HTMLTextAreaElement
    ) {
      if (control.name === 'price' || control.name === 'currencyCode') {
        this.touched.add('purchasePriceMinor');
        this.touched.add('currencyCode');
      } else this.touched.add(control.name as keyof EditableFields);
    }
    this.edited.emit();
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.suggestion()?.isStale) return;
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.reportValidity()) return;
    try {
      const data = new FormData(form);
      const text = (name: string) => String(data.get(name) ?? '').trim();
      const nullable = (name: string) => text(name) || null;
      const choice = <T extends string>(name: string, values: readonly T[]): T => {
        const selected = values.find((value) => value === text(name));
        if (!selected) throw new Error('Choose a supported ' + label(name).toLowerCase() + '.');
        return selected;
      };
      let selectedSeasons = data.getAll('seasons').map((value) => {
        const selected = seasons.find((season) => season === value);
        if (!selected) throw new Error('Choose supported seasons.');
        return selected;
      });
      if (!selectedSeasons.length) throw new Error('Choose at least one season.');
      selectedSeasons = selectedSeasons.includes('AllSeason')
        ? ['AllSeason']
        : selectedSeasons
            .filter(
              (value) =>
                value !== 'Unknown' || selectedSeasons.every((season) => season === 'Unknown'),
            )
            .sort();
      const secondary = text('secondaryColour');
      const currency = text('currencyCode').toUpperCase();
      const price = parsePrice(text('price'), currency || this.defaultCurrency());
      const values: EditableFields = {
        name: text('name'),
        category: choice('category', categories),
        subcategory: nullable('subcategory'),
        brand: nullable('brand'),
        sizeLabel: nullable('sizeLabel'),
        material: nullable('material'),
        primaryColour: choice('primaryColour', colours),
        secondaryColour: secondary ? choice('secondaryColour', colours) : null,
        formality: choice('formality', formalities),
        seasons: selectedSeasons as Season[],
        warmth: choice('warmth', warmths),
        availability: choice('availability', availabilities),
        notes: nullable('notes'),
        purchasePriceMinor: price,
        currencyCode: price === null ? null : currency,
      };
      if (!values.name) throw new Error('A name is required.');
      if (price !== null && !/^[A-Z]{3}$/.test(currency))
        throw new Error('Enter a three-letter currency code with the price.');
      const patch: ClothingPatch = { expectedVersion: this.initial().version };
      // Untouched, unchanged fields must not override a proposal; explicit edits always win.
      for (const key of Object.keys(values) as (keyof EditableFields)[]) {
        const before = this.initial()[key];
        const after = values[key];
        const same =
          Array.isArray(before) && Array.isArray(after)
            ? [...before].sort().join('|') === [...after].sort().join('|')
            : before === after;
        if (!same || this.touched.has(key)) Object.assign(patch, { [key]: after });
      }
      if ('purchasePriceMinor' in patch || 'currencyCode' in patch) {
        patch.purchasePriceMinor = values.purchasePriceMinor;
        patch.currencyCode = values.currencyCode;
      }
      this.error.set('');
      this.submitted.emit(patch);
    } catch (error) {
      this.error.set(error instanceof Error ? error.message : 'Check the form before saving.');
    }
  }
}

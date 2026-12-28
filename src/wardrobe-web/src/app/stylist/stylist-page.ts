import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { finalize, Subject, takeUntil, TimeoutError } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { StylistClient } from '../api/stylist-client';
import {
  GenerateOutfitsRequest,
  OutfitGeneration,
  OutfitSuggestion,
  precipitationChoices,
  sourceLabel,
  StyledGarment,
} from '../api/stylist-contracts';
import { categories, Category, formalities, label } from '../api/wardrobe-contracts';
import { OutfitBoard } from './outfit-board';
import { OutfitPicker } from './outfit-picker';

interface GenerationResult {
  request: GenerateOutfitsRequest;
  response: OutfitGeneration;
}
interface GenerationIssue {
  message: string;
  missing: Category[];
}

@Component({
  selector: 'app-stylist-page',
  imports: [RouterLink, OutfitBoard, OutfitPicker],
  templateUrl: './stylist-page.html',
  styleUrl: './stylist-page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StylistPage {
  private readonly api = inject(StylistClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly abort = new Subject<void>();
  readonly generating = signal(false);
  readonly saving = signal(false);
  readonly busy = computed(() => this.generating() || this.saving());
  readonly result = signal<GenerationResult | null>(null);
  readonly selected = signal(0);
  readonly look = computed(() => this.result()?.response.suggestions[this.selected()] ?? null);
  readonly savedByOption = signal<Record<number, string>>({});
  readonly savedId = computed(() => this.savedByOption()[this.selected()] ?? null);
  readonly saveName = signal('');
  readonly saveNotes = signal('');
  readonly issue = signal<GenerationIssue | null>(null);
  readonly notice = signal('');
  readonly constraintNotice = signal('');
  readonly saveError = signal('');
  readonly pickerOpen = signal(false);
  readonly locks = signal<StyledGarment[]>([]);
  readonly exclusions = signal<StyledGarment[]>([]);
  readonly lockIds = computed(() => this.locks().map((item) => item.clothingItemId));
  readonly lockKeys = computed(() =>
    this.locks().map((item) => item.clothingItemId + ':' + item.slot),
  );
  readonly excludeIds = computed(() => this.exclusions().map((item) => item.clothingItemId));
  readonly options = formalities;
  readonly precipitationOptions = precipitationChoices;
  readonly label = label;
  readonly sourceLabel = sourceLabel;
  readonly matchesConstraints = computed(() => {
    const look = this.look();
    return (
      !!look &&
      this.locks().every((item) =>
        look.items.some(
          (piece) => item.clothingItemId === piece.clothingItemId && item.slot === piece.slot,
        ),
      ) &&
      !look.items.some((item) => this.excludeIds().includes(item.clothingItemId))
    );
  });

  generate(event: Event): void {
    event.preventDefault();
    if (this.busy() || !(event.target instanceof HTMLFormElement)) return;
    const data = new FormData(event.target);
    const occasion = String(data.get('occasion') ?? '').trim();
    const count = Number(data.get('count'));
    const temperature = String(data.get('temperature') ?? '').trim();
    const temperatureC = temperature === '' ? null : Number(temperature);
    if (
      !occasion ||
      ![1, 2, 3].includes(count) ||
      (temperatureC !== null &&
        (!Number.isFinite(temperatureC) || temperatureC < -60 || temperatureC > 60))
    ) {
      this.issue.set({
        message:
          'Enter an occasion, one to three options, and a temperature between −60 and 60 °C if known.',
        missing: [],
      });
      return;
    }
    const dressCode = formalities.find((value) => value === data.get('dressCode')) ?? null;
    const precipitation =
      precipitationChoices.find((value) => value === data.get('precipitation')) ?? 'Unknown';
    const request: GenerateOutfitsRequest = {
      occasion,
      dressCode,
      count,
      weather:
        temperatureC === null && precipitation === 'Unknown'
          ? null
          : { temperatureC, precipitation, source: 'Manual' },
      lockedItems: this.locks().map(({ clothingItemId, slot }) => ({ clothingItemId, slot })),
      excludedItemIds: this.excludeIds(),
    };
    this.generating.set(true);
    this.pickerOpen.set(false);
    this.issue.set(null);
    this.notice.set('');
    this.saveError.set('');
    this.api
      .generate(request)
      .pipe(
        takeUntil(this.abort),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.generating.set(false)),
      )
      .subscribe({
        next: (response) => this.showResult(request, response),
        error: (error: unknown) => this.issue.set(this.generationIssue(error)),
      });
  }
  cancel(): void {
    this.abort.next();
    this.notice.set('Generation cancelled. Any previous options are still available.');
    requestAnimationFrame(() => document.getElementById('generate-outfits')?.focus());
  }
  toggleLock(item: StyledGarment): void {
    const same = this.locks().some(
      (current) => current.clothingItemId === item.clothingItemId && current.slot === item.slot,
    );
    if (same) this.removeLock(item.clothingItemId);
    else this.addLock(item);
  }
  addLock(item: StyledGarment): void {
    if (this.busy()) return;
    const locks = this.locks();
    if (locks.some((current) => current.clothingItemId === item.clothingItemId)) {
      this.constraintNotice.set('Unlock this garment before choosing a different slot for it.');
      return;
    }
    if (item.slot !== 'Accessory' && locks.some((current) => current.slot === item.slot)) {
      this.constraintNotice.set(
        'Unlock the current ' + label(item.slot).toLowerCase() + ' before choosing another.',
      );
      return;
    }
    const onePieceConflict =
      item.slot === 'OnePiece'
        ? locks.some((current) => current.slot === 'BaseTop' || current.slot === 'Bottom')
        : (item.slot === 'BaseTop' || item.slot === 'Bottom') &&
          locks.some((current) => current.slot === 'OnePiece');
    if (onePieceConflict || locks.length >= 10) {
      this.constraintNotice.set(
        onePieceConflict
          ? 'Choose a one-piece or separate top and bottom locks.'
          : 'You can lock up to ten pieces.',
      );
      return;
    }
    this.exclusions.update((items) =>
      items.filter((current) => current.clothingItemId !== item.clothingItemId),
    );
    this.locks.update((items) => [...items, item]);
    this.constraintNotice.set(item.name + ' is locked as ' + label(item.slot).toLowerCase() + '.');
  }
  removeLock(id: string): void {
    if (this.busy()) return;
    this.locks.update((items) => items.filter((item) => item.clothingItemId !== id));
    this.constraintNotice.set('Lock removed.');
  }
  toggleExclude(item: StyledGarment): void {
    if (this.busy() || this.lockIds().includes(item.clothingItemId)) return;
    if (this.excludeIds().includes(item.clothingItemId)) {
      this.removeExclusion(item.clothingItemId);
    } else if (this.exclusions().length < 100) {
      this.exclusions.update((items) => [...items, item]);
      this.constraintNotice.set(item.name + ' will be skipped on the next generation.');
    } else this.constraintNotice.set('Remove an exclusion before adding another.');
  }
  removeExclusion(id: string): void {
    if (this.busy()) return;
    this.exclusions.update((items) => items.filter((item) => item.clothingItemId !== id));
    this.constraintNotice.set('Exclusion removed.');
  }
  select(index: number): void {
    const suggestion = this.result()?.response.suggestions[index];
    if (!suggestion) return;
    this.selected.set(index);
    this.initSave(suggestion);
  }
  editSaveField(event: Event, field: 'name' | 'notes'): void {
    const target = event.target;
    if (target instanceof HTMLInputElement || target instanceof HTMLTextAreaElement) {
      (field === 'name' ? this.saveName : this.saveNotes).set(target.value);
    }
  }
  save(event: Event): void {
    event.preventDefault();
    const result = this.result();
    const look = this.look();
    if (!result || !look || this.busy() || this.savedId() || !this.matchesConstraints()) return;
    const name = this.saveName().trim();
    if (!name) {
      this.saveError.set('Give this look a name before saving.');
      return;
    }
    const selected = this.selected();
    this.saving.set(true);
    this.saveError.set('');
    this.api
      .save({
        name,
        occasion: result.request.occasion,
        dressCode: result.request.dressCode,
        weather: result.request.weather,
        notes: this.saveNotes().trim() || null,
        explanation: look.explanation,
        source: result.response.source === 'AI' ? 'AI' : 'Manual',
        items: look.items.map(({ clothingItemId, slot }) => ({
          clothingItemId,
          slot,
          isLocked: this.lockKeys().includes(clothingItemId + ':' + slot),
        })),
      })
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: (saved) =>
          this.savedByOption.update((values) => ({ ...values, [selected]: saved.id })),
        error: (error: unknown) => {
          const problem = apiProblem(error, 'The look could not be saved. Try again.');
          this.saveError.set(
            problem.status === 0
              ? 'Saving could not be confirmed. Check Saved looks before retrying.'
              : problem.message,
          );
        },
      });
  }

  private showResult(request: GenerateOutfitsRequest, response: OutfitGeneration): void {
    const first = response.suggestions[0];
    if (!first) {
      this.issue.set({
        message:
          'No complete outfit was returned. Adjust your locks or check for ready, available wardrobe pieces.',
        missing: [],
      });
      return;
    }
    const previous = this.result()?.response.suggestions ?? [];
    const key = (look: OutfitSuggestion) =>
      look.items
        .map((item) => item.clothingItemId)
        .sort()
        .join(',');
    const previousKeys = new Set(previous.map(key));
    this.result.set({ request, response });
    this.selected.set(0);
    this.savedByOption.set({});
    this.initSave(first);
    this.notice.set(
      response.suggestions.every((look) => previousKeys.has(key(look)))
        ? 'These options repeat an earlier combination. Exclude an unlocked piece if you want to try a different one.'
        : 'Your outfit options are ready.',
    );
    requestAnimationFrame(() => document.getElementById('stylist-results')?.focus());
  }
  private initSave(look: OutfitSuggestion): void {
    this.saveName.set(look.title);
    this.saveNotes.set('');
    this.saveError.set('');
  }
  private generationIssue(error: unknown): GenerationIssue {
    const problem = apiProblem(error, 'The outfit could not be generated. Try again.');
    const body: unknown = error instanceof HttpErrorResponse ? error.error : null;
    const missing: unknown =
      body && typeof body === 'object' && 'missingCategories' in body
        ? body.missingCategories
        : null;
    return {
      message:
        error instanceof TimeoutError
          ? 'Generation took too long. Your previous options are still available.'
          : problem.message,
      missing: Array.isArray(missing)
        ? categories.filter((category) => missing.includes(category))
        : [],
    };
  }
}

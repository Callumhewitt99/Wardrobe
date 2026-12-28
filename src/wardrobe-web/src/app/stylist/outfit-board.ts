import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StyledGarment } from '../api/stylist-contracts';
import { label } from '../api/wardrobe-contracts';
import { GarmentImage } from '../wardrobe/garment-image';

@Component({
  selector: 'app-outfit-board',
  imports: [RouterLink, GarmentImage],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul class="outfit-board">
      @for (item of items(); track item.clothingItemId) {
        <li class="outfit-piece">
          <app-garment-image
            [source]="item.imageUrl"
            [itemId]="item.clothingItemId"
            [name]="item.name"
          />
          <div class="outfit-piece-copy">
            <p class="outfit-slot">{{ label(item.slot) }}</p>
            <a class="piece-name" [routerLink]="['/wardrobe', item.clothingItemId]">{{
              item.name
            }}</a>
            <p class="field-help">
              {{ label(item.primaryColour) }}
              @if (item.isArchived) {
                · Archived
              }
              @if (item.availability !== 'Available') {
                · {{ item.availability }}
              }
              @if (item.reviewState !== 'Ready') {
                · {{ label(item.reviewState) }}
              }
            </p>
            @if (interactive()) {
              <div class="piece-actions">
                <button
                  type="button"
                  class="quiet small"
                  [disabled]="busy()"
                  [attr.aria-pressed]="isLocked(item)"
                  [attr.aria-label]="'Lock ' + item.name + ' in ' + label(item.slot)"
                  (click)="lock.emit(item)"
                >
                  {{ isLocked(item) ? 'Locked' : 'Lock' }}
                </button>
                <button
                  type="button"
                  class="quiet small"
                  [disabled]="busy() || lockItems().includes(item.clothingItemId)"
                  [attr.aria-pressed]="excluded().includes(item.clothingItemId)"
                  [attr.aria-label]="'Exclude ' + item.name + ' from generation'"
                  (click)="exclude.emit(item)"
                >
                  {{ excluded().includes(item.clothingItemId) ? 'Excluded' : 'Exclude' }}
                </button>
              </div>
            } @else if (item.isLocked) {
              <span class="status-chip">Locked in saved look</span>
            }
          </div>
        </li>
      }
    </ul>
  `,
})
export class OutfitBoard {
  readonly items = input.required<StyledGarment[]>();
  readonly interactive = input(false);
  readonly busy = input(false);
  readonly lockKeys = input<readonly string[]>([]);
  readonly lockItems = input<readonly string[]>([]);
  readonly excluded = input<readonly string[]>([]);
  readonly lock = output<StyledGarment>();
  readonly exclude = output<StyledGarment>();
  readonly label = label;
  isLocked(item: StyledGarment): boolean {
    return this.lockKeys().includes(item.clothingItemId + ':' + item.slot);
  }
}

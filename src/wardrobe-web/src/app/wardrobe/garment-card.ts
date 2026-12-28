import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClothingSummary, label } from '../api/wardrobe-contracts';
import { GarmentImage } from './garment-image';

@Component({
  selector: 'app-garment-card',
  imports: [RouterLink, GarmentImage],
  template: `
    <article class="garment-card">
      <app-garment-image [source]="item().thumbnailUrl" [itemId]="item().id" [name]="item().name" />
      <div class="card-copy">
        <div class="card-kicker">
          <span>{{ label(item().category) }}</span><span class="status-chip">{{
            label(item().reviewState)
          }}</span>
        </div>
        <h2>
          <a [routerLink]="['/wardrobe', item().id]">{{ item().name }}</a>
        </h2>
        <p>
          {{ label(item().primaryColour) }} · {{ label(item().availability) }}
          @if (item().isFavourite) {
            · Favourite
          }
        </p>
      </div>
    </article>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GarmentCard {
  readonly item = input.required<ClothingSummary>();
  readonly label = label;
}

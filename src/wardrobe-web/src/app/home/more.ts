import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-more',
  imports: [RouterLink],
  template: `
    <header class="page-heading">
      <div>
        <p class="eyebrow">Your own space</p>
        <h1>A little more.</h1>
        <p class="introduction">Useful places, and what’s still to come.</p>
      </div>
    </header>
    <div class="more-layout">
      <section class="simple-panel">
        <h2>Find your way</h2>
        <ul class="link-list">
          <li><a routerLink="/">Today →</a></li>
          <li><a routerLink="/wardrobe">Your wardrobe →</a></li>
          <li><a routerLink="/wardrobe/add">Add clothing →</a></li>
          <li><a routerLink="/stylist">Style an outfit →</a></li>
          <li><a routerLink="/outfits">Saved looks →</a></li>
          <li><a routerLink="/trips">Trips and packing →</a></li>
        </ul>
      </section>
      <section class="simple-panel">
        <h2>Your privacy</h2>
        <p>
          Photos are private and sign-in uses a secure server session. No password, photos, or
          upload queue are saved in browser storage.
        </p>
        <p>
          Cloud recognition is controlled by the owner’s host configuration. Its status is shown
          before upload. This app cannot enable it or reveal provider keys.
        </p>
        <p>
          Sign out using the button above. Signing out clears unsaved uploads and edits in this tab.
          Closing a tab loses its in-memory queue; check the wardrobe before selecting interrupted
          uploads again.
        </p>
      </section>
      <section class="simple-panel">
        <h2>Still to come</h2>
        <p>Provider settings and backup and restore arrive in later work packages.</p>
      </section>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class More {}

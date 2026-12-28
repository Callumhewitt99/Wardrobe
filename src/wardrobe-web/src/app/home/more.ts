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
          <li><a routerLink="/settings">Settings and privacy →</a></li>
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
      <section class="simple-panel" aria-labelledby="install-heading">
        <h2 id="install-heading">Use Threadkeep as an app</h2>
        @if (standalone) {
          <p>Threadkeep is open as a web app.</p>
        } @else {
          <dl>
            <dt><strong>iPhone or iPad</strong></dt>
            <dd>
              In Safari, open Share, choose Add to Home Screen, and enable Open as Web App if
              offered.
            </dd>
            <dt><strong>Desktop or Android</strong></dt>
            <dd>Choose Install or Add to Home Screen from your browser’s menu when available.</dd>
          </dl>
        }
        <p>The app connects to your Threadkeep host over trusted HTTPS each time you use it.</p>
      </section>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class More {
  protected readonly standalone =
    window.matchMedia('(display-mode: standalone)').matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true;
}

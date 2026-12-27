import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-login',
  imports: [RouterLink],
  template: `
    <section class="welcome" aria-labelledby="login-heading">
      <p class="eyebrow">Your private space</p>
      <h1 id="login-heading">A place of<br />your own.</h1>
      <p class="introduction">
        Sign-in is not available in this development preview. Local owner setup and secure sessions
        will arrive with the authentication work package.
      </p>
      <a class="text-link" routerLink="/">Return to welcome <span aria-hidden="true">↗</span></a>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Login {}

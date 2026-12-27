import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { appConfig } from './app/app.config';

bootstrapApplication(App, appConfig).catch(() => {
  // Do not put runtime errors, configuration, or personal data into browser logs.
  document
    .querySelector('app-root')
    ?.replaceChildren(
      document.createTextNode('Threadkeep could not start. Reload the page to try again.'),
    );
});

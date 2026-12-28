import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { OwnerPreferences, SettingsClient, SettingsView } from '../api/settings-client';
import { formalities, label } from '../api/wardrobe-contracts';
import { UnsavedPage } from '../auth/session';
import { SessionState } from '../auth/session-state';

@Component({
  selector: 'app-settings-page',
  templateUrl: './settings-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage implements UnsavedPage {
  private readonly api = inject(SettingsClient);
  private readonly session = inject(SessionState);
  private readonly destroyRef = inject(DestroyRef);
  readonly settings = signal<SettingsView | null>(null);
  readonly revision = signal(0);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly dirty = signal(false);
  readonly stale = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly dressCodes = formalities;
  readonly label = label;
  readonly policyLabels: Record<string, string> = {
    Recognition: 'WARDROBE_ALLOW_CLOUD_PHOTOS',
    Stylist: 'WARDROBE_ALLOW_CLOUD_STYLING',
    Trips: 'WARDROBE_ALLOW_CLOUD_TRIP_PLANNING',
    Weather: 'WARDROBE_ALLOW_WEATHER_LOOKUP',
  };

  constructor() {
    window.addEventListener('beforeunload', this.beforeUnload);
    this.destroyRef.onDestroy(() => window.removeEventListener('beforeunload', this.beforeUnload));
    this.load();
  }
  canLeave(): boolean {
    return !this.dirty() || window.confirm('Leave without saving your preferences?');
  }
  reload(): void {
    if (
      this.saving() ||
      this.loading() ||
      (this.dirty() &&
        !window.confirm('Reload the saved preferences and discard your current edits?'))
    )
      return;
    this.load();
  }
  save(event: Event): void {
    event.preventDefault();
    const settings = this.settings();
    if (
      !settings ||
      this.saving() ||
      this.loading() ||
      this.stale() ||
      !(event.target instanceof HTMLFormElement)
    )
      return;
    const data = new FormData(event.target);
    const text = (name: string) => String(data.get(name) ?? '').trim();
    const displayName = text('displayName');
    const timeZoneId = text('timeZoneId');
    const currencyCode = text('currencyCode').toUpperCase();
    if (!displayName || !timeZoneId || !/^[A-Z]{3}$/.test(currencyCode)) {
      this.error.set('Enter a display name, a time zone and a three-letter currency code.');
      return;
    }
    const defaultDressPreference =
      formalities.find((value) => value === text('dressCode')) ?? 'Unknown';
    this.saving.set(true);
    this.error.set('');
    this.notice.set('');
    this.api
      .update({
        expectedVersion: settings.profile.version,
        displayName,
        timeZoneId,
        currencyCode,
        defaultDressPreference,
        allowClothingReuse: data.has('reuse'),
      })
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: (profile) => {
          this.accept({ ...settings, profile });
          this.notice.set('Preferences saved.');
        },
        error: (error: unknown) => {
          const problem = apiProblem(error, 'Preferences could not be saved.');
          this.stale.set(problem.code === 'stale_version' || problem.status === 0);
          this.error.set(
            problem.status === 0
              ? 'Saving could not be confirmed. Reload the saved settings before trying again.'
              : problem.message,
          );
        },
      });
  }
  mode(value: string): string {
    if (value === 'RuleBased') return 'Rule-based';
    if (value === 'Fake') return 'Development fake';
    if (value === 'Cloud') return 'Cloud enabled';
    if (value === 'OpenMeteo') return 'Open-Meteo';
    return value;
  }
  private readonly beforeUnload = (event: BeforeUnloadEvent) => {
    if (this.dirty()) {
      event.preventDefault();
      event.returnValue = '';
    }
  };
  private load(): void {
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    this.api
      .get()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: (settings) => this.accept(settings),
        error: (error: unknown) =>
          this.error.set(apiProblem(error, 'Settings could not be loaded.').message),
      });
  }
  private accept(settings: SettingsView): void {
    this.settings.set(settings);
    this.updateSession(settings.profile);
    this.revision.update((value) => value + 1);
    this.dirty.set(false);
    this.stale.set(false);
  }
  private updateSession(profile: OwnerPreferences): void {
    this.session.owner.update((owner) => (owner?.id === profile.owner.id ? profile.owner : owner));
  }
}

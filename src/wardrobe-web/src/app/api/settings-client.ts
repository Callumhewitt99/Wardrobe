import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, timeout } from 'rxjs';
import { Csrf } from '../auth/csrf';
import { Formality, OwnerSummary } from './wardrobe-contracts';

export interface OwnerPreferences {
  owner: OwnerSummary;
  defaultDressPreference: Formality;
  allowClothingReuse: boolean;
  version: number;
}
export interface ProfileUpdate {
  expectedVersion: number;
  displayName: string;
  timeZoneId: string;
  currencyCode: string;
  defaultDressPreference: Formality;
  allowClothingReuse: boolean;
}
export interface ProviderSetting {
  feature: string;
  configuredMode: string;
  activeMode: string;
  hostConsent: boolean | null;
  detail: string;
}
export interface SettingsView {
  profile: OwnerPreferences;
  providers: ProviderSetting[];
  hourlyCloudCallLimit: number;
}

@Injectable({ providedIn: 'root' })
export class SettingsClient {
  private readonly http = inject(HttpClient);
  private readonly csrf = inject(Csrf);

  get() {
    return this.http.get<SettingsView>('/api/v1/settings').pipe(
      timeout(15000),
      map((view) => {
        this.checkVersion(view.profile);
        return view;
      }),
    );
  }
  update(request: ProfileUpdate) {
    return this.csrf
      .protect((token) =>
        this.http.patch<OwnerPreferences>('/api/v1/settings/profile', request, {
          headers: { 'X-XSRF-TOKEN': token },
        }),
      )
      .pipe(
        timeout(20000),
        map((profile) => {
          this.checkVersion(profile);
          return profile;
        }),
      );
  }
  private checkVersion(profile: OwnerPreferences): void {
    if (!Number.isSafeInteger(profile.version) || profile.version < 1)
      throw new Error('Unsupported profile version');
  }
}

import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { timeout } from 'rxjs';
import { TripWeather } from './trip-contracts';

export type WeatherMode = 'Manual' | 'Fake' | 'OpenMeteo';
export type WeatherCoverage =
  'Manual' | 'Unavailable' | 'NoMatch' | 'Ambiguous' | 'OutsideCoverage' | 'Partial' | 'Covered';

export interface WeatherLocation {
  id: number;
  name: string;
  region: string | null;
  country: string | null;
}
export interface WeatherContext {
  coverage: WeatherCoverage;
  source: string | null;
  retrievedUtc: string | null;
  expiresUtc: string | null;
  contextId: string | null;
  location: WeatherLocation | null;
  alternatives: WeatherLocation[];
  days: { date: string; weather: TripWeather | null }[];
}
interface WeatherStatus {
  configuredMode: WeatherMode;
  activeMode: WeatherMode;
  hostConsent: boolean;
}

@Injectable({ providedIn: 'root' })
export class WeatherClient {
  private readonly http = inject(HttpClient);

  status() {
    return this.http.get<WeatherStatus>('/api/v1/weather/status').pipe(timeout(10000));
  }

  context(
    location: string,
    startDate: string,
    endDate: string,
    refresh: boolean,
    placeId?: number,
  ) {
    let params = new HttpParams({ fromObject: { location, startDate, endDate, refresh } });
    if (placeId !== undefined) params = params.set('placeId', placeId);
    return this.http
      .get<WeatherContext>('/api/v1/weather/context', { params })
      .pipe(timeout(15000));
  }
}

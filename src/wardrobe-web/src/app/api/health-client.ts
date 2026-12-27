import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, timeout } from 'rxjs';

export interface HealthResponse {
  status: 'ok';
}

@Injectable({ providedIn: 'root' })
export class HealthClient {
  private readonly http = inject(HttpClient);

  check() {
    return this.http.get<HealthResponse>('/api/v1/health').pipe(
      timeout(10_000),
      map((response) => {
        if (response.status !== 'ok') throw new Error('Unexpected health response');
        return response;
      }),
    );
  }
}

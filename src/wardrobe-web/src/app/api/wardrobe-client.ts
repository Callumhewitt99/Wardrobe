import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, timeout } from 'rxjs';
import { Csrf } from '../auth/csrf';
import {
  BackgroundRemovalStatus,
  ClothingDetail,
  ClothingPatch,
  ClothingQuery,
  ClothingSummary,
  JobOperation,
  JobSummary,
  PagedResponse,
  VisionStatus,
} from './wardrobe-contracts';

@Injectable({ providedIn: 'root' })
export class WardrobeClient {
  private readonly http = inject(HttpClient);
  private readonly csrf = inject(Csrf);
  list(query: ClothingQuery = {}) {
    let params = new HttpParams();
    for (const [name, value] of Object.entries(query))
      if (value !== undefined && value !== '') params = params.set(name, String(value));
    return this.http
      .get<PagedResponse<ClothingSummary>>('/api/v1/clothes', { params })
      .pipe(timeout(15000));
  }
  get(id: string) {
    return this.http.get<ClothingDetail>(this.path(id)).pipe(
      timeout(15000),
      map((detail) => this.safeNumbers(detail)),
    );
  }
  vision() {
    return this.http.get<VisionStatus>('/api/v1/recognition/status').pipe(timeout(15000));
  }
  backgroundRemoval() {
    return this.http
      .get<BackgroundRemovalStatus>('/api/v1/clothes/background-removal/status')
      .pipe(timeout(15000));
  }
  jobs(id: string) {
    return this.http.get<JobSummary[]>(this.path(id) + '/jobs').pipe(timeout(15000));
  }
  approve(id: string, patch: ClothingPatch, suggestionId?: string) {
    const suffix = suggestionId
      ? '/suggestions/' + encodeURIComponent(suggestionId) + '/approve'
      : '/approve';
    return this.post<ClothingDetail>(this.path(id) + suffix, patch).pipe(
      map((detail) => this.safeNumbers(detail)),
    );
  }
  discard(id: string, suggestionId: string, expectedVersion: number) {
    return this.post<ClothingDetail>(
      this.path(id) + '/suggestions/' + encodeURIComponent(suggestionId) + '/discard',
      { expectedVersion },
    ).pipe(map((detail) => this.safeNumbers(detail)));
  }
  archive(id: string, expectedVersion: number, archived: boolean) {
    return this.post<ClothingDetail>(this.path(id) + (archived ? '/archive' : '/restore'), {
      expectedVersion,
    }).pipe(map((detail) => this.safeNumbers(detail)));
  }
  favourite(id: string, expectedVersion: number, isFavourite: boolean) {
    return this.csrf
      .protect((token) =>
        this.http.patch<ClothingDetail>(
          this.path(id) + '/favourite',
          { expectedVersion, isFavourite },
          {
            headers: { 'X-XSRF-TOKEN': token },
          },
        ),
      )
      .pipe(
        timeout(20000),
        map((detail) => this.safeNumbers(detail)),
      );
  }
  laundry(inLaundry: boolean, items: readonly { id: string; expectedVersion: number }[]) {
    return this.csrf
      .protect((token) =>
        this.http.patch<void>(
          '/api/v1/clothes/laundry',
          { inLaundry, items },
          {
            headers: { 'X-XSRF-TOKEN': token },
          },
        ),
      )
      .pipe(timeout(20000));
  }
  retry(id: string, operation: JobOperation) {
    return this.post<JobSummary>(this.path(id) + '/jobs/retry', { operation });
  }
  upload(file: File, name: string, key: string) {
    const body = new FormData();
    // The server ignores this neutral filename; the original local name is never sent.
    body.append('image', file, 'garment');
    if (name) body.append('name', name);
    return this.csrf
      .protect((token) =>
        this.http.post<ClothingDetail>('/api/v1/clothes', body, {
          headers: { 'Idempotency-Key': key, 'X-XSRF-TOKEN': token },
          observe: 'events',
          reportUploadProgress: true,
        }),
      )
      .pipe(timeout({ each: 180000 }));
  }
  private post<T>(path: string, body: unknown) {
    return this.csrf
      .protect((token) => this.http.post<T>(path, body, { headers: { 'X-XSRF-TOKEN': token } }))
      .pipe(timeout(20000));
  }
  private path(id: string): string {
    return '/api/v1/clothes/' + encodeURIComponent(id);
  }
  private safeNumbers(detail: ClothingDetail): ClothingDetail {
    if (
      !Number.isSafeInteger(detail.version) ||
      detail.version < 1 ||
      (detail.purchasePriceMinor !== null &&
        (!Number.isSafeInteger(detail.purchasePriceMinor) || detail.purchasePriceMinor < 0))
    ) {
      throw new Error('Unsupported numeric precision');
    }
    return detail;
  }
}

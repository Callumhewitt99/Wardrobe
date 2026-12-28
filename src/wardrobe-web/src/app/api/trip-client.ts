import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable, timeout } from 'rxjs';
import { Csrf } from '../auth/csrf';
import {
  EditTripRequest,
  PackingEdit,
  PackingFields,
  TripBasics,
  TripDetail,
  TripSummary,
} from './trip-contracts';
import { PagedResponse } from './wardrobe-contracts';

@Injectable({ providedIn: 'root' })
export class TripClient {
  private readonly http = inject(HttpClient);
  private readonly csrf = inject(Csrf);

  list(page = 1, pageSize = 12) {
    return this.http
      .get<PagedResponse<TripSummary>>('/api/v1/trips', { params: { page, pageSize } })
      .pipe(timeout(15000));
  }
  get(id: string) {
    return this.http.get<TripDetail>(this.path(id)).pipe(timeout(15000), map(this.requireVersion));
  }
  create(request: TripBasics) {
    return this.write((token) =>
      this.http.post<TripDetail>('/api/v1/trips', request, this.headers(token)),
    );
  }
  edit(id: string, request: EditTripRequest) {
    return this.write((token) =>
      this.http.patch<TripDetail>(this.path(id), request, this.headers(token)),
    );
  }
  generate(id: string, expectedVersion: number, weatherContextId?: string) {
    return this.write(
      (token) =>
        this.http.post<TripDetail>(
          this.path(id) + '/generate',
          { expectedVersion, weatherContextId },
          this.headers(token),
        ),
      145000,
    );
  }
  addPacking(id: string, expectedVersion: number, fields: PackingFields) {
    return this.write((token) =>
      this.http.post<TripDetail>(
        this.path(id) + '/packing',
        { expectedVersion, ...fields },
        this.headers(token),
      ),
    );
  }
  editPacking(id: string, expectedVersion: number, edit: PackingEdit) {
    return this.write((token) =>
      this.http.patch<TripDetail>(
        this.path(id) + '/packing/' + encodeURIComponent(edit.id),
        { expectedVersion, ...edit.fields },
        this.headers(token),
      ),
    );
  }
  removePacking(id: string, entryId: string, expectedVersion: number) {
    return this.write((token) =>
      this.http.delete<TripDetail>(this.path(id) + '/packing/' + encodeURIComponent(entryId), {
        ...this.headers(token),
        params: { expectedVersion },
      }),
    );
  }
  remove(id: string, expectedVersion: number) {
    return this.csrf
      .protect((token) =>
        this.http.delete<void>(this.path(id), {
          ...this.headers(token),
          params: { expectedVersion },
        }),
      )
      .pipe(timeout(30000));
  }
  private write(send: (token: string) => Observable<TripDetail>, deadline = 30000) {
    return this.csrf.protect(send).pipe(timeout(deadline), map(this.requireVersion));
  }
  private headers(token: string) {
    return { headers: { 'X-XSRF-TOKEN': token } };
  }
  private path(id: string) {
    return '/api/v1/trips/' + encodeURIComponent(id);
  }
  private requireVersion(trip: TripDetail): TripDetail {
    if (!Number.isSafeInteger(trip.version) || trip.version < 1)
      throw new Error('Unsupported trip version');
    return trip;
  }
}

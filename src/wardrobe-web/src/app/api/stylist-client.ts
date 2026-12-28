import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable, timeout } from 'rxjs';
import { Csrf } from '../auth/csrf';
import {
  EditOutfitRequest,
  GenerateOutfitsRequest,
  OutfitDetail,
  OutfitGeneration,
  SaveOutfitRequest,
  WearEvent,
} from './stylist-contracts';
import { PagedResponse } from './wardrobe-contracts';

@Injectable({ providedIn: 'root' })
export class StylistClient {
  private readonly http = inject(HttpClient);
  private readonly csrf = inject(Csrf);

  generate(request: GenerateOutfitsRequest) {
    return this.mutate(
      (token) =>
        this.http.post<OutfitGeneration>('/api/v1/stylist/generate', request, this.headers(token)),
      100000,
    );
  }
  list(page = 1, pageSize = 12) {
    return this.http
      .get<PagedResponse<OutfitDetail>>('/api/v1/outfits', { params: { page, pageSize } })
      .pipe(timeout(15000));
  }
  get(id: string) {
    return this.http
      .get<OutfitDetail>(this.path(id))
      .pipe(timeout(15000), map(this.requireVersion));
  }
  save(request: SaveOutfitRequest) {
    return this.mutate((token) =>
      this.http.post<OutfitDetail>('/api/v1/outfits', request, this.headers(token)),
    );
  }
  edit(id: string, request: EditOutfitRequest) {
    return this.mutate((token) =>
      this.http.patch<OutfitDetail>(this.path(id), request, this.headers(token)),
    ).pipe(map(this.requireVersion));
  }
  remove(id: string, expectedVersion: number) {
    return this.mutate((token) =>
      this.http.delete<void>(this.path(id), {
        ...this.headers(token),
        params: { expectedVersion },
      }),
    );
  }
  wearHistory(id: string) {
    return this.http
      .get<PagedResponse<WearEvent>>('/api/v1/wear-events', {
        params: { outfitId: id, pageSize: 5 },
      })
      .pipe(timeout(15000));
  }
  markWorn(outfitId: string, wornDate: string, notes: string | null) {
    return this.mutate((token) =>
      this.http.post<WearEvent>(
        '/api/v1/wear-events',
        { outfitId, wornDate, notes },
        this.headers(token),
      ),
    );
  }
  private mutate<T>(send: (token: string) => Observable<T>, deadline = 30000) {
    return this.csrf.protect(send).pipe(timeout(deadline));
  }
  private headers(token: string) {
    return { headers: { 'X-XSRF-TOKEN': token } };
  }
  private path(id: string) {
    return '/api/v1/outfits/' + encodeURIComponent(id);
  }
  private requireVersion(outfit: OutfitDetail): OutfitDetail {
    if (!Number.isSafeInteger(outfit.version) || outfit.version < 1)
      throw new Error('Unsupported outfit version');
    return outfit;
  }
}

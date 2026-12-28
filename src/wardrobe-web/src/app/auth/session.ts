import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import {
  catchError,
  defer,
  finalize,
  map,
  Observable,
  of,
  shareReplay,
  switchMap,
  tap,
  throwError,
  timeout,
} from 'rxjs';
import { CanActivateFn, CanDeactivateFn, Router } from '@angular/router';
import { OwnerSummary } from '../api/wardrobe-contracts';
import { Csrf } from './csrf';
import { SessionState } from './session-state';

export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
  const state = inject(SessionState);
  const csrf = inject(Csrf);
  const revision = state.revision();
  return next(request).pipe(
    catchError((error: unknown) => {
      if (
        request.url.startsWith('/api/v1/') &&
        !request.url.startsWith('/api/v1/auth/') &&
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        state.revision() === revision &&
        state.owner()
      ) {
        csrf.clear();
        state.signedOut(true);
      }
      return throwError(() => error);
    }),
  );
};

@Injectable({ providedIn: 'root' })
export class Session {
  private readonly http = inject(HttpClient);
  private readonly csrf = inject(Csrf);
  private readonly state = inject(SessionState);
  private restoring: Observable<OwnerSummary | null> | null = null;
  readonly secure = location.protocol === 'https:';

  restore(): Observable<OwnerSummary | null> {
    if (!this.secure) return of(null);
    if (this.state.owner()) return of(this.state.owner());
    if (this.restoring) return this.restoring;
    this.restoring = this.http.get<OwnerSummary>('/api/v1/auth/me').pipe(
      timeout(15000),
      tap((owner) => this.state.signedIn(owner)),
      catchError((error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 401) return of(null);
        return throwError(() => error);
      }),
      finalize(() => {
        this.restoring = null;
      }),
      shareReplay({ bufferSize: 1, refCount: true }),
    );
    return this.restoring;
  }
  login(password: string): Observable<OwnerSummary> {
    if (!this.secure)
      return throwError(
        () => new HttpErrorResponse({ status: 403, error: { code: 'https_required' } }),
      );
    return this.csrf
      .protect((token) =>
        this.http.post<OwnerSummary>(
          '/api/v1/auth/login',
          { password },
          { headers: { 'X-XSRF-TOKEN': token } },
        ),
      )
      .pipe(
        timeout(20000),
        tap((owner) => {
          this.csrf.clear();
          this.state.signedIn(owner);
        }),
        switchMap((owner) =>
          this.csrf.token().pipe(
            catchError(() => of(null)),
            map(() => owner),
          ),
        ),
      );
  }
  logout(): Observable<void> {
    return this.csrf
      .protect((token) =>
        this.http.post<void>('/api/v1/auth/logout', {}, { headers: { 'X-XSRF-TOKEN': token } }),
      )
      .pipe(
        timeout(20000),
        catchError((error: unknown) =>
          error instanceof HttpErrorResponse && error.status === 401
            ? of(undefined)
            : throwError(() => error),
        ),
        tap(() => {
          this.csrf.clear();
          this.state.signedOut();
        }),
        switchMap(() =>
          this.csrf.token().pipe(
            catchError(() => of(null)),
            map(() => undefined),
          ),
        ),
      );
  }
}
export function returnPath(value: string | null): string {
  if (!value || value.length > 2048 || /[\\\r\n]/.test(value)) return '/wardrobe';
  return /^\/(?:wardrobe(?:\/add|\/statistics|\/[0-9a-f-]{36})?|stylist|outfits(?:\/[0-9a-f-]{36})?|trips(?:\/new|\/[0-9a-f-]{36})?|settings|more)?(?:\?[^#]*)?$/i.test(
    value,
  )
    ? value
    : '/wardrobe';
}
export const ownerGuard: CanActivateFn = (_route, routeState) => {
  const session = inject(Session);
  const router = inject(Router);
  return defer(() => session.restore()).pipe(
    map((owner) =>
      owner
        ? true
        : router.createUrlTree(['/login'], {
            queryParams: { returnUrl: returnPath(routeState.url) },
          }),
    ),
    catchError(() =>
      of(
        router.createUrlTree(['/login'], {
          queryParams: { returnUrl: returnPath(routeState.url), reason: 'connection' },
        }),
      ),
    ),
  );
};
export interface UnsavedPage {
  canLeave(): boolean;
}
export const unsavedGuard: CanDeactivateFn<UnsavedPage> = (component) => {
  const state = inject(SessionState);
  return !state.owner() || component.canLeave();
};

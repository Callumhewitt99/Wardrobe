import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { defer, finalize, map, Observable, of, shareReplay, tap } from 'rxjs';
import { problemCode } from '../api/api-problem';
import { catchError, switchMap, throwError, timeout } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class Csrf {
  private readonly http = inject(HttpClient);
  private cached: string | null = null;
  private pending: Observable<string> | null = null;
  private epoch = 0;

  clear(): void {
    this.epoch++;
    this.cached = null;
    this.pending = null;
  }
  token(): Observable<string> {
    if (this.cached) return of(this.cached);
    if (this.pending) return this.pending;
    const epoch = this.epoch;
    this.pending = this.http
      .get<{ requestToken: string; headerName: string }>('/api/v1/auth/csrf')
      .pipe(
        timeout(15000),
        map((value) => {
          if (
            epoch !== this.epoch ||
            value.headerName !== 'X-XSRF-TOKEN' ||
            typeof value.requestToken !== 'string' ||
            !value.requestToken ||
            value.requestToken.length > 4096
          ) {
            throw new Error('Security token unavailable');
          }
          return value.requestToken;
        }),
        tap((token) => {
          this.cached = token;
        }),
        finalize(() => {
          if (epoch === this.epoch) this.pending = null;
        }),
        shareReplay({ bufferSize: 1, refCount: true }),
      );
    return this.pending;
  }
  // Only a server-declared CSRF rejection is replayed, once. Other mutations are never retried.
  protect<T>(send: (token: string) => Observable<T>): Observable<T> {
    const attempt = () => defer(() => this.token()).pipe(switchMap(send));
    return attempt().pipe(
      catchError((error) => {
        if (problemCode(error) !== 'csrf_invalid') return throwError(() => error);
        this.clear();
        return attempt();
      }),
    );
  }
}

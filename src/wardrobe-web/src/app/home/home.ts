import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HealthClient } from '../api/health-client';

@Component({
  selector: 'app-home',
  templateUrl: './home.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Home {
  private readonly health = inject(HealthClient);
  private readonly destroyRef = inject(DestroyRef);
  readonly connection = signal<'checking' | 'connected' | 'unavailable'>('checking');

  constructor() {
    this.checkConnection();
  }

  checkConnection(): void {
    this.connection.set('checking');
    this.health
      .check()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.connection.set('connected'),
        error: () => this.connection.set('unavailable'),
      });
  }
}

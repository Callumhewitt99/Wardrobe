import { Injectable, signal } from '@angular/core';
import { OwnerSummary } from '../api/wardrobe-contracts';

@Injectable({ providedIn: 'root' })
export class SessionState {
  readonly owner = signal<OwnerSummary | null>(null);
  readonly expired = signal(false);
  readonly revision = signal(0);
  signedIn(owner: OwnerSummary): void {
    this.owner.set(owner);
    this.expired.set(false);
    this.revision.update((value) => value + 1);
  }
  signedOut(expired = false): void {
    this.owner.set(null);
    this.expired.set(expired);
    this.revision.update((value) => value + 1);
  }
}

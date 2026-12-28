import { HttpEventType } from '@angular/common/http';
import { effect, inject, Injectable, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { apiProblem } from '../api/api-problem';
import { WardrobeClient } from '../api/wardrobe-client';
import { SessionState } from '../auth/session-state';

export interface UploadEntry {
  id: string;
  key: string;
  createdAt: number;
  file: File | null;
  filename: string;
  fingerprint: string;
  bytes: number;
  name: string;
  locked: boolean;
  state: 'queued' | 'uploading' | 'uploaded' | 'error';
  progress: number | null;
  message: string | null;
  itemId: string | null;
}
@Injectable({ providedIn: 'root' })
export class UploadQueue {
  private readonly api = inject(WardrobeClient);
  private readonly session = inject(SessionState);
  private active: { id: string; subscription: Subscription } | null = null;
  private running = false;
  readonly entries = signal<UploadEntry[]>([]);
  readonly selectionMessage = signal('');
  constructor() {
    effect(() => {
      this.session.revision();
      this.clear();
    });
    window.addEventListener('beforeunload', (event) => {
      if (this.entries().some((entry) => entry.file !== null)) {
        event.preventDefault();
        event.returnValue = '';
      }
    });
  }
  add(files: FileList): void {
    const entries = [...this.entries()];
    const rejected: string[] = [];
    for (const file of Array.from(files)) {
      const fingerprint = file.name + ':' + file.size + ':' + file.lastModified;
      if (entries.some((entry) => entry.fingerprint === fingerprint)) {
        rejected.push('A selected file is already in this queue.');
        continue;
      }
      if (
        !/\.(jpe?g|png|webp)$/i.test(file.name) ||
        (file.type && !['image/jpeg', 'image/png', 'image/webp'].includes(file.type))
      ) {
        rejected.push('Choose JPEG, PNG, or WebP. Convert HEIC/HEIF to JPEG first.');
        continue;
      }
      if (file.size === 0 || file.size > 15 * 1024 * 1024) {
        rejected.push('Each photo must be nonempty and at most 15 MiB.');
        continue;
      }
      const heldBytes = entries.reduce((sum, entry) => sum + (entry.file ? entry.bytes : 0), 0);
      if (entries.length >= 20 || heldBytes + file.size > 150 * 1024 * 1024) {
        rejected.push(
          'Keep at most 20 entries and 150 MiB in the queue. Remove finished entries before adding more.',
        );
        break;
      }
      entries.push({
        id: crypto.randomUUID(),
        key: crypto.randomUUID(),
        createdAt: Date.now(),
        file,
        filename: file.name,
        fingerprint,
        bytes: file.size,
        name: '',
        locked: false,
        state: 'queued',
        progress: null,
        message: null,
        itemId: null,
      });
    }
    this.entries.set(entries);
    this.selectionMessage.set([...new Set(rejected)].join(' '));
  }
  rename(id: string, name: string): void {
    this.update(id, (entry) => (entry.locked ? entry : { ...entry, name: name.slice(0, 160) }));
  }
  start(): void {
    if (!this.session.owner()) return;
    this.running = true;
    this.pump();
  }
  retry(id: string): void {
    const entry = this.entries().find((value) => value.id === id);
    if (!entry?.file || entry.state !== 'error') return;
    if (Date.now() - entry.createdAt >= 23 * 60 * 60 * 1000) {
      this.update(id, (value) => ({
        ...value,
        message:
          'This queue entry is too old to retry safely. Check the wardrobe before choosing it again.',
      }));
      return;
    }
    this.update(id, (value) => ({ ...value, state: 'queued', message: null, progress: null }));
    this.start();
  }
  cancel(id: string): void {
    if (this.active?.id !== id) return;
    this.active.subscription.unsubscribe();
    this.active = null;
    this.update(id, (entry) => ({
      ...entry,
      state: 'error',
      message: 'Upload stopped. It may already exist on the server; retry reuses the same key.',
    }));
    this.pump();
  }
  remove(id: string): void {
    if (this.active?.id === id) return;
    this.entries.update((entries) => entries.filter((entry) => entry.id !== id));
  }
  clearFinished(): void {
    this.entries.update((entries) => entries.filter((entry) => entry.state !== 'uploaded'));
  }
  clear(): void {
    this.running = false;
    this.active?.subscription.unsubscribe();
    this.active = null;
    this.entries.set([]);
    this.selectionMessage.set('');
  }
  private pump(): void {
    if (!this.running || this.active || !this.session.owner()) return;
    const entry = this.entries().find((value) => value.state === 'queued' && value.file);
    if (!entry?.file) {
      this.running = false;
      return;
    }
    if (Date.now() - entry.createdAt >= 23 * 60 * 60 * 1000) {
      this.update(entry.id, (value) => ({
        ...value,
        state: 'error',
        message: 'This entry is too old to upload safely. Check the wardrobe first.',
      }));
      this.pump();
      return;
    }
    this.update(entry.id, (value) => ({
      ...value,
      state: 'uploading',
      locked: true,
      message: null,
    }));
    const subscription = new Subscription();
    this.active = { id: entry.id, subscription };
    subscription.add(
      this.api.upload(entry.file, entry.name.trim(), entry.key).subscribe({
        next: (event) => {
          if (event.type === HttpEventType.UploadProgress) {
            this.update(entry.id, (value) => ({
              ...value,
              progress: event.total
                ? Math.min(100, Math.round((100 * event.loaded) / event.total))
                : null,
            }));
          } else if (event.type === HttpEventType.Response && event.body) {
            this.update(entry.id, (value) => ({
              ...value,
              state: 'uploaded',
              progress: 100,
              itemId: event.body!.id,
              file: null,
              message: 'Saved. Open the item to review details and processing.',
            }));
          }
        },
        error: (error: unknown) => {
          const problem = apiProblem(error);
          this.update(entry.id, (value) => ({
            ...value,
            state: 'error',
            message:
              problem.message +
              (problem.retryAfterSeconds
                ? ' Wait at least ' + problem.retryAfterSeconds + ' seconds before retrying.'
                : ''),
          }));
          this.finish(entry.id);
        },
        complete: () => {
          this.update(entry.id, (value) =>
            value.state === 'uploading'
              ? {
                  ...value,
                  state: 'error',
                  message: 'The result was not confirmed. Retry with this same key.',
                }
              : value,
          );
          this.finish(entry.id);
        },
      }),
    );
  }
  private finish(id: string): void {
    if (this.active?.id !== id) return;
    this.active = null;
    this.pump();
  }
  private update(id: string, change: (entry: UploadEntry) => UploadEntry): void {
    this.entries.update((entries) =>
      entries.map((entry) => (entry.id === id ? change(entry) : entry)),
    );
  }
}

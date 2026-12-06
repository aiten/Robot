import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { EMPTY, Observable, catchError, switchMap, timer } from 'rxjs';

import { MappingApi } from './mapping-api';
import { DeviceInfo, MappingEntry, ServerInfo } from './models';

const DEVICE_POLL_MS = 5000;

@Component({
  selector: 'app-root',
  imports: [FormsModule],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  private readonly api = inject(MappingApi);
  private readonly destroyRef = inject(DestroyRef);

  readonly info = signal<ServerInfo | null>(null);
  readonly mapping = signal<MappingEntry[]>([]);
  readonly devices = signal<DeviceInfo[]>([]);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly message = signal<string | null>(null);

  /** edited target per virtual device (key = from) */
  drafts: Record<string, string> = {};

  newFrom = '';
  newTo = '';

  readonly sortedMapping = computed(() => [...this.mapping()].sort((a, b) => a.from.localeCompare(b.from)));

  /** suggestions for the "virtual device" input: devices not yet used as target */
  readonly fromSuggestions = computed(() => {
    const targets = new Set(this.mapping().map(m => m.to));
    return this.devices().map(d => d.name).filter(n => !targets.has(n));
  });

  /** suggestions for the "robot" input: devices that are not virtual */
  readonly toSuggestions = computed(() => {
    const virtuals = new Set(this.mapping().map(m => m.from));
    return this.devices().map(d => d.name).filter(n => !virtuals.has(n));
  });

  ngOnInit(): void {
    this.api.getInfo().subscribe({ next: i => this.info.set(i), error: () => this.info.set(null) });
    this.loadMapping();

    timer(0, DEVICE_POLL_MS)
      .pipe(
        switchMap(() => this.api.getDevices().pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(d => this.devices.set(d));
  }

  loadMapping(): void {
    this.busy.set(true);
    this.api.getMapping().subscribe({
      next: m => {
        this.mapping.set(m);
        this.drafts = Object.fromEntries(m.map(e => [e.from, e.to]));
        this.busy.set(false);
      },
      error: e => this.showError(e),
    });
  }

  isDirty(entry: MappingEntry): boolean {
    const draft = (this.drafts[entry.from] ?? '').trim();
    return draft !== '' && draft !== entry.to;
  }

  save(entry: MappingEntry): void {
    const to = (this.drafts[entry.from] ?? '').trim();
    this.run(this.api.updateMapping(entry.from, to), `${entry.from} → ${to} saved`);
  }

  revert(entry: MappingEntry): void {
    this.drafts[entry.from] = entry.to;
  }

  remove(entry: MappingEntry): void {
    if (confirm(`Remove mapping ${entry.from} → ${entry.to}?`)) {
      this.run(this.api.removeMapping(entry.from), `${entry.from} removed`);
    }
  }

  add(): void {
    const from = this.newFrom.trim();
    const to = this.newTo.trim();
    if (!from || !to) {
      return;
    }
    this.run(this.api.updateMapping(from, to), `${from} → ${to} added`, () => {
      this.newFrom = '';
      this.newTo = '';
    });
  }

  reset(): void {
    if (confirm('Discard all changes and reload the mapping from appsettings.json?')) {
      this.run(this.api.resetMapping(), 'Mapping reloaded from configuration');
    }
  }

  /** Describes mappings that are replaced when "from → to" is saved (a mapping is 1:1). */
  conflicts(from: string, to: string): string | null {
    from = from.trim();
    to = to.trim();
    if (!from || !to) {
      return null;
    }
    if (from === to) {
      return 'A device cannot be mapped to itself';
    }
    const replaced = this.mapping().filter(m => m.from !== from && (m.to === to || m.from === to));
    return replaced.length ? `Replaces ${replaced.map(m => `${m.from} → ${m.to}`).join(', ')}` : null;
  }

  isOnline(name: string): boolean {
    const device = this.devices().find(d => d.name === name);
    return !!device && Date.now() - Date.parse(device.lastSeen) < 60_000;
  }

  ago(iso: string): string {
    const s = Math.max(0, Math.round((Date.now() - Date.parse(iso)) / 1000));
    if (s < 60) return `${s}s ago`;
    if (s < 3600) return `${Math.floor(s / 60)}min ago`;
    return `${Math.floor(s / 3600)}h ago`;
  }

  dismiss(): void {
    this.error.set(null);
    this.message.set(null);
  }

  private run(action: Observable<unknown>, successMessage: string, onSuccess?: () => void): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        onSuccess?.();
        this.message.set(successMessage);
        this.loadMapping();
      },
      error: e => this.showError(e),
    });
  }

  private showError(e: unknown): void {
    this.busy.set(false);
    this.message.set(null);
    if (e instanceof HttpErrorResponse) {
      const detail = typeof e.error === 'string' && e.error ? e.error : e.message;
      this.error.set(`${e.status || 'Network'} error: ${detail}`);
    } else {
      this.error.set(String(e));
    }
  }
}

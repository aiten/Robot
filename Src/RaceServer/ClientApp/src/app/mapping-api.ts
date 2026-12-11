import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { DeviceInfo, MappingEntry, ServerInfo } from './models';

/**
 * Client for the RaceServer minimal API.
 * URLs are relative so they resolve against <base href="./"> (works with and without the "/inputserver" path base).
 */
@Injectable({ providedIn: 'root' })
export class MappingApi {
  private readonly http = inject(HttpClient);

  getMapping(): Observable<MappingEntry[]> {
    return this.http.get<MappingEntry[]>('api/mapping');
  }

  updateMapping(from: string, to: string): Observable<unknown> {
    return this.http.put(`api/mapping/${encodeURIComponent(from)}`, null, { params: { to } });
  }

  removeMapping(from: string): Observable<unknown> {
    return this.http.delete(`api/mapping/${encodeURIComponent(from)}`);
  }

  resetMapping(): Observable<unknown> {
    return this.http.post('api/mapping/reset', null);
  }

  getDevices(): Observable<DeviceInfo[]> {
    return this.http.get<DeviceInfo[]>('api/devices');
  }

  getInfo(): Observable<ServerInfo> {
    return this.http.get<ServerInfo>('api/info');
  }
}

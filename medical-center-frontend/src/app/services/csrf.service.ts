import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map, shareReplay } from 'rxjs';

import { environment } from '../../environments/environment';

const API_URL = environment.apiUrl;

@Injectable({ providedIn: 'root' })
export class CsrfService {
  private token$: Observable<string> | null = null;

  constructor(private http: HttpClient) {}

  getToken(): Observable<string> {
    this.token$ ??= this.http.get<{ token: string }>(`${API_URL}/api/auth/csrf`).pipe(
      map(response => response.token),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    return this.token$;
  }

  invalidate(): void {
    this.token$ = null;
  }
}
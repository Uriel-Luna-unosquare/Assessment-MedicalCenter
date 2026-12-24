import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Observable, tap } from 'rxjs';
import { LoginRequest, LoginResponse } from '../models';
import { CsrfService } from './csrf.service';

import { environment } from '../../environments/environment';

const API_URL = environment.apiUrl;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private currentPatientIdSubject = new BehaviorSubject<number | null>(null);

  constructor(
    private http: HttpClient,
    private csrf: CsrfService
  ) {
    const stored = Number(sessionStorage.getItem('medical_center_patient'));
    if (Number.isFinite(stored)) {
      this.currentPatientIdSubject.next(stored);
    }
  }

  login(request: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${API_URL}/api/auth/login`, request).pipe(
      tap(res => {
        this.currentPatientIdSubject.next(res.patient.id);
        sessionStorage.setItem('medical_center_patient', String(res.patient.id));
        this.csrf.invalidate();
      })
    );
  }

  logout(): Observable<void> {
    return this.http.post<void>(`${API_URL}/api/auth/logout`, {}).pipe(
      tap(() => {
        this.currentPatientIdSubject.next(null);
        sessionStorage.removeItem('medical_center_patient');
        this.csrf.invalidate();
      })
    );
  }

  getCurrentPatientId(): number | null {
    return this.currentPatientIdSubject.value;
  }

  isAuthenticated(): boolean {
    return this.currentPatientIdSubject.value !== null;
  }
}

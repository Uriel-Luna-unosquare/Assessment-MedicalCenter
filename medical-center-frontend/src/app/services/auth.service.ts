import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Observable, tap } from 'rxjs';
import { LoginRequest, LoginResponse, Patient } from '../models';

import { environment } from '../../environments/environment';

const API_URL = environment.apiUrl;

@Injectable({ providedIn: 'root' })
export class AuthService {
  private currentPatientSubject = new BehaviorSubject<Patient | null>(null);
  currentPatient$ = this.currentPatientSubject.asObservable();

  constructor(private http: HttpClient) {
    const stored = sessionStorage.getItem('medical_center_patient');
    if (stored) {
      this.currentPatientSubject.next(JSON.parse(stored));
    }
  }

  login(request: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${API_URL}/api/auth/login`, request).pipe(
      tap(res => {
        this.currentPatientSubject.next(res.patient);
        sessionStorage.setItem('medical_center_patient', JSON.stringify(res.patient));
      })
    );
  }

  logout(): Observable<void> {
    return this.http.post<void>(`${API_URL}/api/auth/logout`, {}).pipe(
      tap(() => {
        this.currentPatientSubject.next(null);
        sessionStorage.removeItem('medical_center_patient');
      })
    );
  }

  getCurrentPatient(): Patient | null {
    return this.currentPatientSubject.value;
  }

  isAuthenticated(): boolean {
    return this.currentPatientSubject.value !== null;
  }
}

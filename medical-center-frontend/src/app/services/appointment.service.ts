import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { BookRequest, Appointment, DashboardResponse } from '../models';

const API_URL = 'http://localhost:5000';

@Injectable({ providedIn: 'root' })
export class AppointmentService {
  constructor(private http: HttpClient) {}

  book(slotId: number): Observable<Appointment> {
    return this.http.post<Appointment>(`${API_URL}/api/appointments`, { slotId });
  }

  cancel(appointmentId: number): Observable<void> {
    return this.http.delete<void>(`${API_URL}/api/appointments/${appointmentId}`);
  }

  dashboard(): Observable<DashboardResponse> {
    return this.http.get<DashboardResponse>(`${API_URL}/api/appointments/dashboard`);
  }
}

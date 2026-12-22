import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SlotsSearchRequest, SlotsSearchResponse, Slot, Specialty, Specialist } from '../models';

import { environment } from '../../environments/environment';

const API_URL = environment.apiUrl;

@Injectable({ providedIn: 'root' })
export class SlotService {
  constructor(private http: HttpClient) {}

  search(request: SlotsSearchRequest): Observable<SlotsSearchResponse> {
    let params = new HttpParams();
    if (request.specialtyId !== undefined) params = params.set('specialtyId', request.specialtyId.toString());
    if (request.specialistId !== undefined) params = params.set('specialistId', request.specialistId.toString());
    if (request.date !== undefined) params = params.set('date', request.date);
    params = params.set('page', request.page.toString());
    params = params.set('pageSize', request.pageSize.toString());
    return this.http.get<SlotsSearchResponse>(`${API_URL}/api/slots`, { params });
  }

  getSpecialties(): Observable<Specialty[]> {
    return this.http.get<Specialty[]>(`${API_URL}/api/slots/specialties`);
  }

  getSpecialists(specialtyId?: number): Observable<Specialist[]> {
    let params = new HttpParams();
    if (specialtyId !== undefined) params = params.set('specialtyId', specialtyId.toString());
    return this.http.get<Specialist[]>(`${API_URL}/api/slots/specialists`, { params });
  }
}

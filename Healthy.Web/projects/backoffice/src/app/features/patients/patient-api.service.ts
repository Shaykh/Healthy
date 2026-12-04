import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import type { PagedResult, PatientResponse, PatientWriteRequest } from './models/patient.models';

/** Gateway → Patient API. Route matches ASP.NET `PatientsController`. */
@Injectable({ providedIn: 'root' })
export class PatientApiService {
  private readonly http = inject(HttpClient);
  private readonly basePath = '/api/v1/Patients';

  list(options: {
    search?: string;
    page: number;
    pageSize: number;
  }): Observable<PagedResult<PatientResponse>> {
    let params = new HttpParams()
      .set('page', String(options.page))
      .set('pageSize', String(options.pageSize));
    const search = options.search?.trim();
    if (search) {
      params = params.set('search', search);
    }
    return this.http.get<PagedResult<PatientResponse>>(this.basePath, { params });
  }

  getById(id: string): Observable<PatientResponse> {
    return this.http.get<PatientResponse>(`${this.basePath}/${id}`);
  }

  create(body: PatientWriteRequest): Observable<PatientResponse> {
    return this.http.post<PatientResponse>(this.basePath, body);
  }

  update(id: string, body: PatientWriteRequest): Observable<PatientResponse> {
    return this.http.put<PatientResponse>(`${this.basePath}/${id}`, body);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.basePath}/${id}`);
  }
}

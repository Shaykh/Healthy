import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import type { PagedResult, StaffResponse, StaffWriteRequest } from './models/staff.models';

/** Gateway → Staff API. Route matches ASP.NET `StaffController`. */
@Injectable({ providedIn: 'root' })
export class StaffApiService {
  private readonly http = inject(HttpClient);
  private readonly basePath = '/api/v1/Staff';

  list(options: {
    search?: string;
    staffType?: number;
    role?: string;
    page: number;
    pageSize: number;
  }): Observable<PagedResult<StaffResponse>> {
    let params = new HttpParams()
      .set('page', String(options.page))
      .set('pageSize', String(options.pageSize));
    const search = options.search?.trim();
    if (search) {
      params = params.set('search', search);
    }
    if (options.staffType !== undefined && options.staffType !== null) {
      params = params.set('staffType', String(options.staffType));
    }
    const role = options.role?.trim();
    if (role) {
      params = params.set('role', role);
    }
    return this.http.get<PagedResult<StaffResponse>>(this.basePath, { params });
  }

  getById(id: string): Observable<StaffResponse> {
    return this.http.get<StaffResponse>(`${this.basePath}/${id}`);
  }

  create(body: StaffWriteRequest): Observable<StaffResponse> {
    return this.http.post<StaffResponse>(this.basePath, body);
  }

  update(id: string, body: StaffWriteRequest): Observable<StaffResponse> {
    return this.http.put<StaffResponse>(`${this.basePath}/${id}`, body);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.basePath}/${id}`);
  }
}

/** Aligns with Healthy.Patient.Application.DTOs.PatientResponse (camelCase JSON). */
export interface PatientResponse {
  id: string;
  patientNumber: string;
  firstName: string;
  lastName: string;
  fullName: string;
  /** ISO date string yyyy-MM-dd */
  dateOfBirth: string;
  email: string | null;
  phoneNumber: string | null;
  /** ISO date-time */
  lastActivityDate: string;
}

/** Healthy.Shared.Application.Pagination.PagedResult */
export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}

/** CreatePatientRequest / UpdatePatientRequest body */
export interface PatientWriteRequest {
  firstName: string;
  lastName: string;
  /** yyyy-MM-dd */
  dateOfBirth: string;
  email?: string | null;
  phoneNumber?: string | null;
}

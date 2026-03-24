/** Aligns with Healthy.Staff.Domain.StaffType. */
export enum StaffType {
  Medical = 0,
  NonMedical = 1,
}

/** Aligns with StaffScheduleEntryDto — TimeOnly serializes as "HH:mm:ss" (or "HH:mm") from the API. */
export interface StaffScheduleEntryDto {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
}

/** Aligns with Healthy.Staff.Application.DTOs.StaffResponse (camelCase JSON). */
export interface StaffResponse {
  id: string;
  employeeNumber: string;
  firstName: string;
  lastName: string;
  fullName: string;
  staffType: StaffType;
  role: string;
  department: string | null;
  specialties: string[];
  schedule: StaffScheduleEntryDto[];
  email: string | null;
  phoneNumber: string | null;
}

/** CreateStaffRequest / UpdateStaffRequest body. */
export interface StaffWriteRequest {
  firstName: string;
  lastName: string;
  staffType: StaffType;
  role: string;
  department?: string | null;
  specialties: string[];
  schedule: StaffScheduleEntryDto[];
  email?: string | null;
  phoneNumber?: string | null;
}

export {type PagedResult} from '../../patients/models/patient.models';
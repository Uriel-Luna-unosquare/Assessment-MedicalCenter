export interface Patient {
  id: number;
  name: string;
  email: string;
  medicalId: string;
}

export interface Specialty {
  id: number;
  name: string;
}

export interface Specialist {
  id: number;
  name: string;
  specialtyId: number;
  specialtyName: string;
  shift: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  token: string;
  patient: Patient;
}

export interface Slot {
  id: number;
  specialistId: number;
  specialistName: string;
  specialtyName: string;
  startUtc: string;
  startLocal: string;
  isBooked: boolean;
}

export interface SlotsSearchRequest {
  specialtyId?: number | null;
  specialistId?: number | null;
  date?: string;
  booked?: string;
  page: number;
  pageSize: number;
}

export interface SlotsSearchResponse {
  slots: Slot[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface BookRequest {
  slotId: number;
}

export interface Appointment {
  id: number;
  slotId: number;
  startUtc: string;
  specialistName: string;
  specialtyName: string;
  state: string;
  bookedAt: string;
  cancelledAt?: string | null;
}

export interface DashboardResponse {
  upcoming: Appointment[];
  cancelled: Appointment[];
}

export interface ApiError {
  title: string;
  status: number;
}

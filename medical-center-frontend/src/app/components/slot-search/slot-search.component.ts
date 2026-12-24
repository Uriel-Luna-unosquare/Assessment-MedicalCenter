import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SlotService } from '../../services/slot.service';
import { AppointmentService } from '../../services/appointment.service';
import { AuthService } from '../../services/auth.service';
import { CancelConfirmationComponent } from '../cancel-confirmation/cancel-confirmation.component';
import { SlotsSearchRequest, SlotsSearchResponse, Specialty, Specialist, Appointment } from '../../models';
import { formatDateTime as formatDateTimeValue, formatOptional as formatOptionalValue } from '../../utils/date-format';

type Tab = 'slots' | 'appointments' | 'cancelled';

interface AppointmentFilter {
  specialtyId: number | null;
  specialistId: number | null;
  date: string;
}

@Component({
  selector: 'app-slot-search',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, CancelConfirmationComponent],
  templateUrl: './slot-search.component.html',
  styleUrl: './slot-search.component.css'
})
export class SlotSearchComponent {
  readonly authService: AuthService;
  specialties = signal<Specialty[]>([]);
  specialists = signal<Specialist[]>([]);
  results = signal<SlotsSearchResponse | null>(null);
  upcoming = signal<Appointment[]>([]);
  cancelled = signal<Appointment[]>([]);
  loading = signal(false);
  error = signal('');
  dashboardError = signal('');
  actionError = signal('');
  pendingCancelId = signal<number | null>(null);
  showUnavailableModal = signal(false);
  bookingSlotId = signal<number | null>(null);
  activeTab = signal<Tab>('slots');
  private specialistsRequestId = 0;

  searchRequest: SlotsSearchRequest = { page: 1, pageSize: 20, specialtyId: null, specialistId: null };
  searchRequestDate: string = '';
  appointmentFilters: AppointmentFilter = { specialtyId: null, specialistId: null, date: '' };
  cancelledFilters: AppointmentFilter = { specialtyId: null, specialistId: null, date: '' };

  get totalPages(): number {
    const r = this.results();
    if (!r) return 1;
    return Math.ceil(r.totalCount / r.pageSize);
  }

  get today(): string {
    return new Date().toISOString().split('T')[0];
  }

  constructor(
    private slotService: SlotService,
    private appointmentService: AppointmentService,
    authService: AuthService
  ) {
    this.authService = authService;
    slotService.getSpecialties().subscribe(s => this.specialties.set(s));
    this.loadSpecialists(null);
    this.loadDashboard();
  }

  selectTab(tab: Tab) {
    if (this.showUnavailableModal()) {
      this.closeModalAndRefresh();
      return;
    }
    if (this.activeTab() !== tab) {
      this.pendingCancelId.set(null);
    }
    this.activeTab.set(tab);
    if (tab === 'appointments' || tab === 'cancelled') {
      this.loadDashboard();
    }
  }

  closeModalAndRefresh() {
    this.showUnavailableModal.set(false);
    this.search();
    this.loadDashboard();
  }

  loadDashboard() {
    this.appointmentService.dashboard().subscribe({
      next: d => {
        this.upcoming.set(d.upcoming);
        this.cancelled.set(d.cancelled);
        this.dashboardError.set('');
      },
      error: () => this.dashboardError.set('Could not load your appointments. Please try again.')
    });
  }

  onSpecialtyChange(event: Event) {
    const specialtyId = this.resolveSpecialtyId(event);
    this.searchRequest.specialtyId = specialtyId;
    this.searchRequest.specialistId = null;
    this.searchRequest.page = 1;
    this.loadSpecialists(specialtyId);
  }

  onAppointmentSpecialtyChange(filter: AppointmentFilter, event: Event) {
    const specialtyId = this.resolveSpecialtyId(event);
    filter.specialtyId = specialtyId;
    filter.specialistId = null;
    this.loadSpecialists(specialtyId);
  }

  private resolveSpecialtyId(event: Event): number | null {
    const select = event.target as HTMLSelectElement;
    const selected = select.selectedOptions[0];
    if (!selected) return null;
    if (selected.textContent?.trim() === 'All specialties') return null;
    const value = Number(select.value);
    return Number.isNaN(value) ? null : value;
  }

  private loadSpecialists(specialtyId: number | null) {
    const requestId = ++this.specialistsRequestId;
    this.slotService.getSpecialists(specialtyId).subscribe(s => {
      if (requestId === this.specialistsRequestId) this.specialists.set(s);
    });
  }

  onDateChange() {
    this.searchRequest.date = this.searchRequestDate || undefined;
    this.searchRequest.page = 1;
  }

  search() {
    this.searchRequest.page = 1;
    this.doSearch();
  }

  private doSearch() {
    this.loading.set(true);
    this.error.set('');
    this.slotService.search(this.searchRequest).subscribe({
      next: r => { this.results.set(r); this.loading.set(false); },
      error: err => { this.error.set(err?.title || 'Search failed'); this.loading.set(false); }
    });
  }

  previousPage() {
    if (this.searchRequest.page > 1) {
      this.searchRequest.page--;
      this.doSearch();
    }
  }

  nextPage() {
    if (this.searchRequest.page >= this.totalPages) return;
    this.searchRequest.page++;
    this.doSearch();
  }

  book(slotId: number) {
    if (this.bookingSlotId() !== null) return;
    this.bookingSlotId.set(slotId);
    this.appointmentService.book(slotId).subscribe({
      next: (appointment) => {
        this.bookingSlotId.set(null);
        this.search();
        this.loadDashboard();
      },
      error: err => {
        this.bookingSlotId.set(null);
        if (err?.status === 409) {
          this.error.set('');
          this.showUnavailableModal.set(true);
        } else {
          this.error.set(err?.title || 'Booking failed');
          this.search();
        }
      }
    });
  }

  cancel(appointmentId: number) {
    this.pendingCancelId.set(appointmentId);
    this.actionError.set('');
  }

  confirmCancel() {
    const appointmentId = this.pendingCancelId();
    if (appointmentId === null) return;
    this.pendingCancelId.set(null);
    this.actionError.set('');
    this.appointmentService.cancel(appointmentId).subscribe({
      next: () => {
        this.search();
        this.loadDashboard();
      },
      error: err => {
        this.actionError.set(err?.title || 'Cancellation failed');
        this.loadDashboard();
      }
    });
  }

  readonly formatDateTime = formatDateTimeValue;
  readonly formatOptional = formatOptionalValue;

  private sameDay(iso: string, date: string): boolean {
    return new Date(iso).toISOString().split('T')[0] === date;
  }

  private matchesFilter(a: Appointment, filter: AppointmentFilter): boolean {
    const specialty = this.specialties().find(s => s.id === filter.specialtyId);
    const specialist = this.specialists().find(s => s.id === filter.specialistId);
    return (!filter.specialtyId || a.specialtyName === specialty?.name) &&
           (!filter.specialistId || a.specialistName === specialist?.name) &&
           (!filter.date || this.sameDay(a.startUtc, filter.date));
  }

  get filteredCancelled() {
    return this.cancelled().filter(a => this.matchesFilter(a, this.cancelledFilters));
  }

  get filteredUpcoming() {
    return this.upcoming().filter(a => this.matchesFilter(a, this.appointmentFilters));
  }
}

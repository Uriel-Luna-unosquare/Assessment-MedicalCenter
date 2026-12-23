import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SlotService } from '../../services/slot.service';
import { AppointmentService } from '../../services/appointment.service';
import { AuthService } from '../../services/auth.service';
import { SlotsSearchRequest, SlotsSearchResponse, Specialty, Specialist, Appointment } from '../../models';
import { formatDateTime as formatDateTimeValue, formatOptional as formatOptionalValue } from '../../utils/date-format';

type Tab = 'slots' | 'appointments' | 'cancelled';

@Component({
  selector: 'app-slot-search',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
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
  showUnavailableModal = signal(false);
  bookingSlotId = signal<number | null>(null);
  activeTab = signal<Tab>('slots');

  searchRequest: SlotsSearchRequest = { page: 1, pageSize: 20, booked: 'all', specialtyId: null, specialistId: null };
  searchRequestDate: string = '';
  cancelledDateFilter: string = '';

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
    slotService.getSpecialists().subscribe(s => this.specialists.set(s));
    this.loadDashboard();
  }

  selectTab(tab: Tab) {
    if (this.showUnavailableModal()) {
      this.closeModalAndRefresh();
      return;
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
      },
      error: () => {}
    });
  }

  onSpecialtyChange() {
    this.searchRequest.specialistId = null;
    this.searchRequest.page = 1;
    this.slotService.getSpecialists(this.searchRequest.specialtyId).subscribe(s => this.specialists.set(s));
  }

  onDateChange() {
    this.searchRequest.date = this.searchRequestDate || undefined;
    this.searchRequest.page = 1;
  }

  onBookedChange() {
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
    if (!confirm('Are you sure you want to cancel this appointment?')) return;
    this.appointmentService.cancel(appointmentId).subscribe({
      next: () => {
        this.search();
        this.loadDashboard();
      },
      error: err => alert(err?.title || 'Cancellation failed')
    });
  }

  readonly formatDateTime = formatDateTimeValue;
  readonly formatOptional = formatOptionalValue;

  private sameDay(iso: string, date: string): boolean {
    return new Date(iso).toISOString().split('T')[0] === date;
  }

  get filteredCancelled() {
    return this.cancelled().filter(a => !this.cancelledDateFilter || this.sameDay(a.startUtc, this.cancelledDateFilter));
  }

  get filteredUpcoming() {
    return this.upcoming().filter(a => !this.searchRequestDate || this.sameDay(a.startUtc, this.searchRequestDate));
  }
}

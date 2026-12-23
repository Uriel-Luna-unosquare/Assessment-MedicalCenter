import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { SlotService } from '../../services/slot.service';
import { AppointmentService } from '../../services/appointment.service';
import { AuthService } from '../../services/auth.service';
import { SlotsSearchRequest, SlotsSearchResponse, Slot, Specialty, Specialist, Appointment } from '../../models';

@Component({
  selector: 'app-slot-search',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './slot-search.component.html',
  styleUrl: './slot-search.component.css'
})
export class SlotSearchComponent {
  readonly authService: AuthService;
  specialties = signal<Specialty[]>([]);
  specialists = signal<Specialist[]>([]);
  results = signal<SlotsSearchResponse | null>(null);
  loading = signal(false);
  error = signal('');
  bookingSlotId = signal<number | null>(null);

  searchRequest: SlotsSearchRequest = { page: 1, pageSize: 20, booked: 'all', specialtyId: null, specialistId: null };
  searchRequestDate: string = '';

  get totalPages(): number {
    const r = this.results();
    if (!r) return 1;
    return Math.ceil(r.totalCount / r.pageSize);
  }

  constructor(
    private slotService: SlotService,
    private appointmentService: AppointmentService,
    authService: AuthService,
    private router: Router
  ) {
    this.authService = authService;
    slotService.getSpecialties().subscribe(s => this.specialties.set(s));
    slotService.getSpecialists().subscribe(s => this.specialists.set(s));
  }

  onSpecialtyChange() {
    this.searchRequest.specialistId = null;
    this.searchRequest.page = 1;
    const specialtyId = this.searchRequest.specialtyId ?? undefined;
    this.slotService.getSpecialists(specialtyId).subscribe(s => this.specialists.set(s));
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
    this.bookingSlotId.set(slotId);
    this.appointmentService.book(slotId).subscribe({
      next: (appointment) => {
        this.bookingSlotId.set(null);
        this.search();
        this.refreshDashboard();
      },
      error: err => {
        this.bookingSlotId.set(null);
        this.error.set(err?.title || 'Booking failed');
        this.search();
      }
    });
  }

  refreshDashboard() {
    this.appointmentService.dashboard().subscribe();
  }

  formatDateTime(utc: string): string {
    return new Date(utc).toLocaleString(undefined, { weekday: 'short', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
  }
}

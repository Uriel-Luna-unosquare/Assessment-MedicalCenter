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
  template: `
    <div class="space-y-6">
      <div class="flex justify-between items-center">
        <h1 class="text-2xl font-bold text-hospital-900">Available Slots</h1>
        <button *ngIf="authService.isAuthenticated()"
                (click)="refreshDashboard()"
                class="text-hospital-600 hover:text-hospital-800 text-sm font-medium flex items-center">
          <svg class="w-4 h-4 mr-1" fill="none" stroke="currentColor" viewBox="0 0 24 24"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"></path></svg>
          Refresh dashboard
        </button>
      </div>

      <div *ngIf="authService.isAuthenticated()" class="bg-white rounded-lg shadow-sm border border-hospital-200 p-6">
        <div class="grid grid-cols-1 md:grid-cols-4 gap-4">
          <div>
            <label class="block text-sm font-medium text-hospital-700 mb-1">Specialty</label>
            <select [(ngModel)]="searchRequest.specialtyId" (change)="onSpecialtyChange()" class="w-full rounded-md border border-hospital-300 hospital-500 focus:ring-hospital-500 focus:border-hospital-500 text-hospital-900 sm:text-sm">
              <option [value]="null">All specialties</option>
              <option *ngFor="let s of specialties()" [value]="s.id">{{ s.name }}</option>
            </select>
          </div>
          <div>
            <label class="block text-sm font-medium text-hospital-700 mb-1">Doctor</label>
            <select [(ngModel)]="searchRequest.specialistId" class="w-full rounded-md border border-hospital-300 hospital-500 focus:ring-hospital-500 focus:border-hospital-500 text-hospital-900 sm:text-sm">
              <option [value]="null">All doctors</option>
              <option *ngFor="let s of specialists()" [value]="s.id">{{ s.name }} ({{ s.shift }})</option>
            </select>
          </div>
          <div>
            <label class="block text-sm font-medium text-hospital-700 mb-1">Availability</label>
            <select [(ngModel)]="searchRequest.booked" (change)="onBookedChange()" class="w-full rounded-md border border-hospital-300 hospital-500 focus:ring-hospital-500 focus:border-hospital-500 text-hospital-900 sm:text-sm">
              <option value="all">All</option>
              <option value="unbooked">Unbooked</option>
              <option value="booked">Booked</option>
            </select>
          </div>
          <div>
            <label class="block text-sm font-medium text-hospital-700 mb-1">Date</label>
            <input type="date" [(ngModel)]="searchRequestDate" (change)="onDateChange()" class="w-full rounded-md border border-hospital-300 hospital-500 focus:ring-hospital-500 focus:border-hospital-500 text-hospital-900 sm:text-sm">
          </div>
          <div class="flex items-end">
            <button (click)="search()" class="bg-hospital-600 hover:bg-hospital-700 text-white font-medium py-2 px-4 rounded-md shadow-sm transition">Search</button>
          </div>
        </div>
      </div>

      <div *ngIf="loading()" class="text-center py-8 text-hospital-500">Loading available slots...</div>

      <div *ngIf="error()" class="rounded-md bg-red-50 p-4 text-sm text-red-700 border border-red-200">{{ error() }}</div>

      <div *ngIf="!loading() && results() && results()!.slots.length === 0 && !error()" class="text-center py-8 text-hospital-500">
        No available slots found matching your criteria.
      </div>

      <div *ngIf="!loading() && results() && results()!.slots.length > 0" class="bg-white rounded-lg shadow-sm border border-hospital-200 overflow-hidden" style="max-height: 60vh;">
        <div class="table-wrapper overflow-y-auto block max-h-[55vh]" style="overflow-x: auto;">
          <table class="w-full text-left">
            <thead class="bg-hospital-50 sticky top-0 z-10">
              <tr>
                <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Doctor</th>
                <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Specialty</th>
                <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Date &amp; Time</th>
                <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Action</th>
              </tr>
            </thead>
            <tbody class="divide-y divide-hospital-100">
              <tr *ngFor="let slot of results()!.slots" class="hover:bg-hospital-50">
                <td class="px-6 py-4 text-hospital-900 font-medium">{{ slot.specialistName }}</td>
                <td class="px-6 py-4 text-hospital-600">{{ slot.specialtyName }}</td>
                <td class="px-6 py-4 text-hospital-900">{{ formatDateTime(slot.startUtc) }}</td>
                <td class="px-6 py-4">
                  <button *ngIf="slot.isBooked; else bookButton"
                    class="bg-red-100 text-red-700 text-sm font-medium py-1.5 px-3 rounded-md shadow-sm disabled:opacity-100 disabled:cursor-not-allowed"
                    disabled>
                    Booked
                  </button>
                  <ng-template #bookButton>
                    <button (click)="book(slot.id)"
                      class="bg-hospital-600 hover:bg-hospital-700 text-white text-sm font-medium py-1.5 px-3 rounded-md shadow-sm transition disabled:opacity-50 disabled:cursor-not-allowed"
                      [disabled]="bookingSlotId() === slot.id">
                      {{ bookingSlotId() === slot.id ? 'Booking...' : 'Book' }}
                    </button>
                  </ng-template>
                </td>
              </tr>
            </tbody>
          </table>
        </div>

        <div *ngIf="results()!.totalCount > results()!.slots.length" class="px-6 py-4 border-t border-hospital-100 flex justify-between items-center">
          <span class="text-sm text-hospital-600">
            Showing {{ results()!.slots.length }} of {{ results()!.totalCount }} slots
          </span>
          <div class="flex items-center space-x-3">
            <button (click)="previousPage()" [disabled]="searchRequest.page <= 1"
              class="text-hospital-600 hover:text-hospital-800 text-sm font-medium px-3 py-1 rounded hover:bg-hospital-100 disabled:opacity-50">Previous</button>
            <span class="text-sm text-hospital-600 font-medium">
              Page {{ results()!.page }} of {{ totalPages }}
            </span>
            <button (click)="nextPage()" [disabled]="results()!.slots.length < searchRequest.pageSize"
              class="text-hospital-600 hover:text-hospital-800 text-sm font-medium px-3 py-1 rounded hover:bg-hospital-100 disabled:opacity-50">Next</button>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: []
})
export class SlotSearchComponent {
  readonly authService: AuthService;
  specialties = signal<Specialty[]>([]);
  specialists = signal<Specialist[]>([]);
  results = signal<SlotsSearchResponse | null>(null);
  loading = signal(false);
  error = signal('');
  bookingSlotId = signal<number | null>(null);

  searchRequest: SlotsSearchRequest = { page: 1, pageSize: 20, booked: 'all' };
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
    this.searchRequest.specialistId = undefined;
    this.searchRequest.page = 1;
    const specialtyId = this.searchRequest.specialtyId;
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

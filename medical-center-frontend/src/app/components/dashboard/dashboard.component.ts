import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, Router } from '@angular/router';
import { AppointmentService } from '../../services/appointment.service';
import { AuthService } from '../../services/auth.service';
import { DashboardResponse, Appointment } from '../../models';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <div class="space-y-6">
      <h1 class="text-2xl font-bold text-hospital-900">My Appointments</h1>

      <div class="bg-white rounded-lg shadow-sm border border-hospital-200 p-6">
        <h2 class="text-lg font-semibold text-hospital-900 mb-4">Upcoming Appointments</h2>
        <div *ngIf="loading()" class="text-center py-8 text-hospital-500">Loading...</div>
        <div *ngIf="!loading() && upcoming().length === 0" class="text-center py-8 text-hospital-500">
          No upcoming appointments. <a [routerLink]="['/slots']" class="text-hospital-600 hover:text-hospital-700 font-medium">Book a slot</a>.
        </div>
        <table *ngIf="!loading() && upcoming().length > 0" class="w-full text-left divide-y divide-hospital-100">
          <thead class="bg-hospital-50">
            <tr>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Doctor</th>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Specialty</th>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Date & Time</th>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Status</th>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Action</th>
            </tr>
          </thead>
          <tbody>
            <tr *ngFor="let ap of upcoming()" class="hover:bg-hospital-50">
              <td class="px-6 py-4 text-hospital-900 font-medium">{{ ap.specialistName }}</td>
              <td class="px-6 py-4 text-hospital-600">{{ ap.specialtyName }}</td>
              <td class="px-6 py-4 text-hospital-900">{{ formatDateTime(ap.startUtc) }}</td>
              <td class="px-6 py-4"><span class="text-hospital-700 font-medium">{{ ap.state }}</span></td>
              <td class="px-6 py-4">
                <button (click)="cancel(ap.id)"
                  class="bg-red-600 hover:bg-red-700 text-white text-sm font-medium py-1.5 px-3 rounded-md shadow-sm transition">
                  Cancel
                </button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>

      <div class="bg-white rounded-lg shadow-sm border border-hospital-200 p-6">
        <h2 class="text-lg font-semibold text-hospital-900 mb-4">Cancelled Appointments</h2>
        <div *ngIf="!loading() && cancelled().length === 0" class="text-center py-8 text-hospital-500">
          No cancelled appointments.
        </div>
        <table *ngIf="!loading() && cancelled().length > 0" class="w-full text-left divide-y divide-hospital-100">
          <thead class="bg-hospital-50">
            <tr>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Doctor</th>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Specialty</th>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Date & Time</th>
              <th class="px-6 py-3 text-xs font-medium text-hospital-600 uppercase tracking-wider">Cancelled</th>
            </tr>
          </thead>
          <tbody>
            <tr *ngFor="let ap of cancelled()" class="hover:bg-hospital-50">
              <td class="px-6 py-4 text-hospital-900 font-medium">{{ ap.specialistName }}</td>
              <td class="px-6 py-4 text-hospital-600">{{ ap.specialtyName }}</td>
              <td class="px-6 py-4 text-hospital-900">{{ formatDateTime(ap.startUtc) }}</td>
              <td class="px-6 py-4 text-hospital-500">{{ ap.bookedAt }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  `,
  styles: []
})
export class DashboardComponent {
  upcoming = signal<Appointment[]>([]);
  cancelled = signal<Appointment[]>([]);
  loading = signal(true);

  constructor(
    private appointmentService: AppointmentService,
    private authService: AuthService,
    private router: Router
  ) {
    this.loadDashboard();
  }

  loadDashboard() {
    this.loading.set(true);
    this.appointmentService.dashboard().subscribe({
      next: d => {
        this.upcoming.set(d.upcoming);
        this.cancelled.set(d.cancelled);
        this.loading.set(false);
      },
      error: () => { this.loading.set(false); }
    });
  }

  cancel(appointmentId: number) {
    if (!confirm('Are you sure you want to cancel this appointment?')) return;
    this.appointmentService.cancel(appointmentId).subscribe({
      next: () => this.loadDashboard(),
      error: err => alert(err?.title || 'Cancellation failed')
    });
  }

  formatDateTime(utc: string): string {
    return new Date(utc).toLocaleString(undefined, { weekday: 'short', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
  }
}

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
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.css'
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

  formatOptional(value: string | null | undefined): string {
    return value ? this.formatDateTime(value) : '—';
  }
}

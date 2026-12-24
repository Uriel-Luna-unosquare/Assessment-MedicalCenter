import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AppointmentService } from '../../services/appointment.service';
import { DashboardResponse, Appointment } from '../../models';
import { CancelConfirmationComponent } from '../cancel-confirmation/cancel-confirmation.component';
import { formatDateTime as formatDateTimeValue, formatOptional as formatOptionalValue } from '../../utils/date-format';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink, CancelConfirmationComponent],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.css'
})
export class DashboardComponent {
  upcoming = signal<Appointment[]>([]);
  cancelled = signal<Appointment[]>([]);
  loading = signal(true);
  error = signal('');
  pendingCancelId = signal<number | null>(null);
  actionError = signal('');

  constructor(
    private appointmentService: AppointmentService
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
        this.error.set('');
      },
      error: () => {
        this.loading.set(false);
        this.error.set('Could not load your appointments. Please try again.');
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
      next: () => this.loadDashboard(),
      error: err => {
        this.actionError.set(err?.title || 'Cancellation failed');
        this.loadDashboard();
      }
    });
  }

  readonly formatDateTime = formatDateTimeValue;
  readonly formatOptional = formatOptionalValue;
}

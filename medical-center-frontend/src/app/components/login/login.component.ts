import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../services/auth.service';
import { LoginRequest } from '../../models';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="min-h-screen flex items-center justify-center bg-hospital-50">
      <div class="max-w-md w-full space-y-8 bg-white p-8 rounded-lg shadow-sm border border-hospital-200">
        <div>
          <h2 class="mt-6 text-center text-3xl font-extrabold text-hospital-900">Sign in</h2>
          <p class="mt-2 text-center text-sm text-hospital-600">
            Access your appointments and book new slots
          </p>
        </div>

        <form class="mt-8 space-y-6" (ngSubmit)="onSubmit()">
          <div>
            <label for="email" class="block text-sm font-medium text-hospital-700">Email address</label>
            <input id="email" name="email" type="email" required
              [(ngModel)]="credentials.email"
              class="mt-1 block w-full rounded-md border border-hospital-300 hospital-500 focus:ring-hospital-500 focus:border-hospital-500 text-hospital-900 sm:text-sm">
          </div>

          <div>
            <label for="password" class="block text-sm font-medium text-hospital-700">Password</label>
            <input id="password" name="password" type="password" required
              [(ngModel)]="credentials.password"
              class="mt-1 block w-full rounded-md border border-hospital-300 hospital-500 focus:ring-hospital-500 focus:border-hospital-500 text-hospital-900 sm:text-sm">
          </div>

          <div *ngIf="error" class="rounded-md bg-red-50 p-3 text-sm text-red-700 border border-red-200">{{ error }}</div>

          <button type="submit"
            class="w-full flex justify-center py-2 px-4 border border-transparent rounded-md shadow-sm text-sm font-medium text-white bg-hospital-600 hover:bg-hospital-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-hospital-600 transition disabled:opacity-50 disabled:cursor-not-allowed"
            [disabled]="loading()">
            {{ loading() ? 'Signing in...' : 'Sign in' }}
          </button>
        </form>

        <div class="mt-8 text-center text-sm text-hospital-600">
          Seeded credentials:<br>
          maria&#64;example.com / Password123!<br>
          luis&#64;example.com / Password123!<br>
          carmen&#64;example.com / Password123!
        </div>
      </div>
    </div>
  `,
  styles: []
})
export class LoginComponent {
  credentials: LoginRequest = { email: '', password: '' };
  error = '';
  loading = signal(false);

  constructor(private authService: AuthService, private router: Router) {}

  onSubmit() {
    this.loading.set(true);
    this.error = '';
    this.authService.login(this.credentials).subscribe({
      next: () => this.router.navigate(['/slots']),
      error: err => {
        this.error = err?.title || 'Invalid email or password';
        this.loading.set(false);
      }
    });
  }
}

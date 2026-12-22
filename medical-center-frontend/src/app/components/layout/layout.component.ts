import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { AuthService } from '../../services/auth.service';

@Component({
  selector: 'app-layout',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterOutlet],
  template: `
    <div class="min-h-screen bg-hospital-50">
      <nav class="bg-white border-b border-hospital-200">
        <div class="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          <div class="flex justify-between h-16">
            <div class="flex items-center">
              <span class="font-bold text-hospital-700 text-xl tracking-tight">Medical Center</span>
              <span class="ml-3 text-xs text-hospital-500 font-mono">Appointment System</span>
            </div>
            <div class="flex items-center space-x-4">
              <button *ngIf="authService.isAuthenticated()"
                      (click)="logout()"
                      class="text-hospital-600 hover:text-hospital-800 font-medium text-sm px-3 py-2 rounded hover:bg-hospital-100 transition">
                Sign out
              </button>
              <button *ngIf="!authService.isAuthenticated()"
                      [routerLink]="['/login']"
                      class="bg-hospital-600 hover:bg-hospital-700 text-white font-medium text-sm px-4 py-2 rounded transition shadow-sm">
                Sign in
              </button>
            </div>
          </div>
        </div>
      </nav>

      <main class="max-w-7xl mx-auto py-6 sm:px-6 lg:px-8">
        <router-outlet></router-outlet>
      </main>
    </div>
  `,
  styles: []
})
export class LayoutComponent {
  constructor(public authService: AuthService, private router: Router) {}

  logout() {
    this.authService.logout().subscribe({
      next: () => this.router.navigate(['/login']),
      error: () => this.router.navigate(['/login'])
    });
  }
}

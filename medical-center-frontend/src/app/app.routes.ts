import { Routes } from '@angular/router';
import { LayoutComponent } from './components/layout/layout.component';
import { LoginComponent } from './components/login/login.component';
import { SlotSearchComponent } from './components/slot-search/slot-search.component';
import { DashboardComponent } from './components/dashboard/dashboard.component';
import { authGuard } from './services/auth.guard';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  {
    path: '',
    component: LayoutComponent,
    canActivate: [authGuard],
    children: [
      { path: '', redirectTo: 'slots', pathMatch: 'full' },
      { path: 'slots', component: SlotSearchComponent },
      { path: 'dashboard', component: DashboardComponent }
    ]
  }
];

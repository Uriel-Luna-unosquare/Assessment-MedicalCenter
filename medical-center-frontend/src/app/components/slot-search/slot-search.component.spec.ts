import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { SlotSearchComponent } from './slot-search.component';
import { SlotService } from '../../services/slot.service';
import { AppointmentService } from '../../services/appointment.service';
import { AuthService } from '../../services/auth.service';

describe('SlotSearchComponent', () => {
  let fixture: ComponentFixture<SlotSearchComponent>;

  beforeEach(async () => {
    const slotService = jasmine.createSpyObj('SlotService', ['getSpecialties', 'getSpecialists', 'search']);
    slotService.getSpecialties.and.returnValue(of([]));
    slotService.getSpecialists.and.returnValue(of([]));
    slotService.search.and.returnValue(of({ slots: [], totalCount: 0, page: 1, pageSize: 20 }));

    const appointmentService = jasmine.createSpyObj('AppointmentService', ['dashboard']);
    appointmentService.dashboard.and.returnValue(of({ upcoming: [], cancelled: [] }));

    const authService = jasmine.createSpyObj('AuthService', ['isAuthenticated']);
    authService.isAuthenticated.and.returnValue(true);

    await TestBed.configureTestingModule({
      imports: [SlotSearchComponent],
      providers: [
        { provide: SlotService, useValue: slotService },
        { provide: AppointmentService, useValue: appointmentService },
        { provide: AuthService, useValue: authService }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(SlotSearchComponent);
    fixture.detectChanges();
  });

  it('shows empty-state message when no slots', () => {
    const text = fixture.nativeElement.textContent;
    expect(text).toContain('No available slots found');
  });

  it('disables Next when on last page', () => {
    const comp = fixture.componentInstance;
    comp.results.set({ slots: [], totalCount: 0, page: 1, pageSize: 20 } as any);
    fixture.detectChanges();
    const next = Array.from(fixture.nativeElement.querySelectorAll('button'))
      .find((b: any) => b.textContent.trim() === 'Next') as HTMLButtonElement;
    expect(next.disabled).toBeTrue();
  });

  it('switches tabs without throwing', () => {
    const comp = fixture.componentInstance;
    expect(() => comp.selectTab('appointments')).not.toThrow();
    expect(comp.activeTab()).toBe('appointments');
  });
});
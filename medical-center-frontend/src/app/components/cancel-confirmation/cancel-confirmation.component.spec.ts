import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CancelConfirmationComponent } from './cancel-confirmation.component';

describe('CancelConfirmationComponent', () => {
  let fixture: ComponentFixture<CancelConfirmationComponent>;
  let component: CancelConfirmationComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CancelConfirmationComponent]
    }).compileComponents();
    fixture = TestBed.createComponent(CancelConfirmationComponent);
    component = fixture.componentInstance;
  });

  it('renders title and message when visible', () => {
    component.visible = true;
    component.title = 'Cancel this appointment?';
    component.message = 'This cannot be undone.';
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent;
    expect(text).toContain('Cancel this appointment?');
    expect(text).toContain('This cannot be undone.');
  });

  it('renders nothing when not visible', () => {
    component.visible = false;
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent.trim()).toBe('');
  });

  it('shows both action buttons', () => {
    component.visible = true;
    fixture.detectChanges();
    const labels = Array.from(fixture.nativeElement.querySelectorAll('button'))
      .map((b: any) => b.textContent.trim());
    expect(labels).toContain('Keep appointment');
    expect(labels).toContain('Yes, cancel');
  });

  it('emits confirmed on "Yes, cancel"', () => {
    component.visible = true;
    fixture.detectChanges();
    const spy = jasmine.createSpy('confirmed');
    component.confirmed.subscribe(spy);
    (Array.from(fixture.nativeElement.querySelectorAll('button'))
      .find((b: any) => b.textContent.trim() === 'Yes, cancel') as HTMLButtonElement).click();
    expect(spy).toHaveBeenCalled();
  });

  it('emits cancelled on "Keep appointment"', () => {
    component.visible = true;
    fixture.detectChanges();
    const spy = jasmine.createSpy('cancelled');
    component.cancelled.subscribe(spy);
    (Array.from(fixture.nativeElement.querySelectorAll('button'))
      .find((b: any) => b.textContent.trim() === 'Keep appointment') as HTMLButtonElement).click();
    expect(spy).toHaveBeenCalled();
  });
});
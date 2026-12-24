import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'app-cancel-confirmation',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './cancel-confirmation.component.html',
  styleUrl: './cancel-confirmation.component.css'
})
export class CancelConfirmationComponent {
  @Input() visible = false;
  @Input() title = 'Cancel appointment?';
  @Input() message = 'This cannot be undone.';

  @Output() confirmed = new EventEmitter<void>();
  @Output() cancelled = new EventEmitter<void>();
}
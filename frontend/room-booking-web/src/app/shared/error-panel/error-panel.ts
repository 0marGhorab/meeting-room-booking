import { Component, input, output } from '@angular/core';

/** An error message with an optional Retry button. Announced to screen readers. */
@Component({
  selector: 'app-error-panel',
  template: `
    <div class="error-panel" role="alert">
      <svg viewBox="0 0 20 20" width="20" height="20" aria-hidden="true">
        <path fill="currentColor" d="M10 1.5a8.5 8.5 0 1 1 0 17 8.5 8.5 0 0 1 0-17Zm0 11.2a1.1 1.1 0 1 0 0 2.2 1.1 1.1 0 0 0 0-2.2ZM10 5a1 1 0 0 0-1 1.05l.3 4.7a.7.7 0 0 0 1.4 0l.3-4.7A1 1 0 0 0 10 5Z" />
      </svg>
      <span class="message">{{ message() }}</span>
      @if (retryable()) {
        <button type="button" class="retry btn btn-ghost btn-sm" (click)="retry.emit()">Retry</button>
      }
    </div>
  `,
  styles: `
    .error-panel {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.75rem;
      padding: 0.9rem 1rem;
      border: 1px solid #f1c9c2;
      border-radius: var(--radius-sm);
      background: var(--danger-soft);
      color: var(--danger);
    }
    .message {
      flex: 1;
    }
  `,
})
export class ErrorPanel {
  readonly message = input.required<string>();
  readonly retryable = input(true);
  readonly retry = output<void>();
}

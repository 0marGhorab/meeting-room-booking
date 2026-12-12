import { Component, input, output } from '@angular/core';

/** An error message with an optional Retry button. Announced to screen readers. */
@Component({
  selector: 'app-error-panel',
  template: `
    <div class="error-panel" role="alert">
      <span>{{ message() }}</span>
      @if (retryable()) {
        <button type="button" class="retry" (click)="retry.emit()">Retry</button>
      }
    </div>
  `,
  styles: `
    .error-panel {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
      padding: 0.75rem 1rem;
      border: 1px solid var(--color-danger);
      border-radius: 6px;
      background: var(--color-danger-bg);
      color: var(--color-danger);
    }
  `,
})
export class ErrorPanel {
  readonly message = input.required<string>();
  readonly retryable = input(true);
  readonly retry = output<void>();
}

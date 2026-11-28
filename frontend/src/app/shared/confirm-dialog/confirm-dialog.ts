import { Component, ElementRef, signal, viewChild } from '@angular/core';
import { DialogDismiss } from '../dialog-dismiss';
import { LampButton } from '../lamp-button/lamp-button';

/**
 * A window that asks before something is done: what it is, in a few words, and a key that does it
 * beside Cancel. Cancel, Esc, ✕ and a press outside leave everything as it was.
 */
@Component({
  imports: [DialogDismiss, LampButton],
  selector: 'lm-confirm-dialog',
  styleUrl: './confirm-dialog.css',
  templateUrl: './confirm-dialog.html',
})
export class ConfirmDialog {
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly title = signal('');
  protected readonly text = signal('');
  protected readonly yes = signal('');
  private done: (() => void) | null = null;

  /** Asks: `title` above `text`, and `yes` on the key that does it, which calls `done`. */
  open(title: string, text: string, yes: string, done: () => void): void {
    this.title.set(title);
    this.text.set(text);
    this.yes.set(yes);
    this.done = done;
    this.dialog().nativeElement.showModal();
  }

  protected confirm(event: Event): void {
    event.preventDefault();
    const done = this.done;
    this.close();
    done?.();
  }

  protected close(): void {
    this.done = null;
    this.dialog().nativeElement.close();
  }
}

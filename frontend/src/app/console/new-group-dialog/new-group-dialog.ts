import { Component, ElementRef, computed, signal, viewChild } from '@angular/core';
import { DialogDismiss } from '../../shared/dialog-dismiss';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import { MAX_LABEL } from '../console';

/**
 * The window of the + beside the group of a button or a clock: the name of a new group. Add makes
 * it, once the name is one no other group has; Cancel, Esc and ✕ leave everything as it was.
 */
@Component({
  imports: [DialogDismiss, LampButton],
  selector: 'lm-new-group-dialog',
  styleUrl: './new-group-dialog.css',
  templateUrl: './new-group-dialog.html',
})
export class NewGroupDialog {
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  protected readonly maxLabel = MAX_LABEL;
  protected readonly name = signal('');
  private problemOf: (name: string) => string | null = () => null;
  private done: ((name: string) => void) | null = null;

  /** What speaks against the name typed, in words; null while nothing does (an empty field says nothing). */
  protected readonly problem = computed(() =>
    this.name().trim() === '' ? null : this.problemOf(this.name()),
  );
  protected readonly usable = computed(() => this.name().trim() !== '' && this.problem() === null);

  /** Opens the window with an empty name: `problemOf` says what is wrong with a name, `done` gets the one added. */
  open(problemOf: (name: string) => string | null, done: (name: string) => void): void {
    this.problemOf = problemOf;
    this.done = done;
    this.name.set('');
    this.dialog().nativeElement.showModal();
    this.field().nativeElement.focus();
  }

  protected type(event: Event): void {
    this.name.set((event.target as HTMLInputElement).value);
  }

  protected add(event: Event): void {
    event.preventDefault();
    if (!this.usable()) return;
    const done = this.done;
    const name = this.name().trim();
    this.close();
    done?.(name);
  }

  protected close(): void {
    this.done = null;
    this.dialog().nativeElement.close();
  }
}

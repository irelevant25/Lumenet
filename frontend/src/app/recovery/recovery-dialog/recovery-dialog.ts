import { Component, ElementRef, afterRenderEffect, computed, inject, viewChild } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { LampButton } from '../../shared/lamp-button/lamp-button';

/**
 * The window of a show that stopped: the desk program stopped in the middle of a show (a crash, a PC that
 * went off), kept it, and waits with the output held, so the lights keep the look they had. Every page
 * shows the window until one chooses: Continue the show, where it stood, or Start clean. Esc and a press
 * outside do not close it: a choice is needed.
 */
@Component({
  imports: [LampButton],
  selector: 'lm-recovery-dialog',
  styleUrl: './recovery-dialog.css',
  templateUrl: './recovery-dialog.html',
})
export class RecoveryDialog {
  protected readonly store = inject(DeskStore);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The show that waits; null while none does. */
  protected readonly offer = this.store.recovery;

  /** When it was kept: its time, with the day when that was not today. */
  protected readonly when = computed(() => {
    const kept = this.offer()?.kept ?? '';
    const today = new Date();
    const day = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;
    return kept.slice(0, 10) === day ? kept.slice(11, 19) : `${kept.slice(0, 10)} ${kept.slice(11, 16)}`;
  });

  constructor() {
    afterRenderEffect(() => {
      const offer = this.offer();
      const dialog = this.dialog().nativeElement;
      if (offer && !dialog.open) dialog.showModal();
      else if (!offer && dialog.open) dialog.close();
    });
  }

  /** Esc does not close it: the desk waits for a choice. */
  protected keepOpen(event: Event): void {
    event.preventDefault();
  }

  protected continueShow(): void {
    this.store.continueShow();
  }

  protected startClean(): void {
    this.store.startClean();
  }
}

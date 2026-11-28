import { Component, computed, inject, input } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { LampButton } from '../../shared/lamp-button/lamp-button';
import { ConsoleControl, consoleKey, toneOf } from '../console';

/**
 * A button of the console: lit as what it drives is on the desk, and pressed as its key there (see
 * DeskStore.pressConsole). A toggle acts on its way down; a flash and a solo hold while it is held,
 * also by the keyboard (its shortcut) and by a key of a MIDI controller, which name it "console.12".
 * While the console is laid out it is only something to place: it presses nothing.
 */
@Component({
  host: { class: 'console-control' },
  imports: [LampButton],
  selector: 'lm-console-button',
  styleUrl: './console-button.css',
  templateUrl: './console-button.html',
})
export class ConsoleButton {
  readonly control = input.required<ConsoleControl>();
  /** True while the console is laid out. */
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);

  protected readonly lamp = computed(() => this.store.consoleLamp(this.control()));
  protected readonly tone = computed(() => {
    const control = this.control();
    if (control.color) return 'console';
    const target = control.targets[0];
    return toneOf(
      target,
      target?.kind === 'memory' && this.store.memorySequence()[target.number - 1],
    );
  });
  protected readonly text = computed(
    () => this.control().label || this.store.consoleTargetName(this.control().targets[0]),
  );
  protected readonly key = computed(() => consoleKey(this.control().id));
  protected readonly big = computed(() => this.control().width >= 2 && this.control().height >= 2);
  protected readonly toggles = computed(() => {
    const kind = this.control().targets[0]?.kind;
    return this.control().mode === 'toggle' && kind !== 'key' && kind !== 'page';
  });

  private pointer: number | null = null;

  protected onDown(event: PointerEvent): void {
    if (this.editing() || event.button !== 0 || this.pointer !== null) return;
    event.preventDefault();
    (event.currentTarget as HTMLElement).setPointerCapture?.(event.pointerId);
    this.pointer = event.pointerId;
    this.store.pressConsole(this.control(), true);
  }

  protected onUp(event: PointerEvent): void {
    if (event.pointerId !== this.pointer) return;
    this.pointer = null;
    this.store.pressConsole(this.control(), false);
  }

  // A click that no pointer made: Enter or Space on the key, a shortcut, a screen reader. A flash
  // then holds for a moment.
  protected onClick(event: MouseEvent): void {
    if (this.editing() || event.detail !== 0) return;
    const control = this.control();
    this.store.pressConsole(control, true);
    if (control.mode === 'toggle') this.store.pressConsole(control, false);
    else setTimeout(() => this.store.pressConsole(control, false), 300);
  }
}

import { Component, computed, inject, input } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import type { ConsoleControl } from '../console';

/** How far the arrow keys move the heads: a fiftieth of the way. */
const KEY_STEP = 0.02;

/**
 * A pad of the console: where the moving heads of a group (or one head) point, pan across and tilt
 * down, each from 0 to 1. A finger or the mouse on it points every head of it there; the arrow keys
 * move them a little. It shows where the first of them points now.
 */
@Component({
  host: {
    class: 'console-control',
    role: 'group',
    '[attr.tabindex]': 'editing() ? -1 : 0',
    '[attr.aria-label]': 'description()',
    '[style.--x]': 'position()?.x ?? 0.5',
    '[style.--y]': 'position()?.y ?? 0.5',
    '[style.--dot]': 'control().color || null',
    '[class.empty]': 'position() === null',
    '(pointerdown)': 'onDown($event)',
    '(pointermove)': 'onMove($event)',
    '(pointerup)': 'onUp($event)',
    '(pointercancel)': 'onUp($event)',
    '(keydown)': 'onKey($event)',
  },
  selector: 'lm-console-pad',
  styleUrl: './console-pad.css',
  templateUrl: './console-pad.html',
})
export class ConsolePad {
  readonly control = input.required<ConsoleControl>();
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);

  protected readonly position = computed(() => {
    const target = this.control().targets[0];
    return target ? this.store.consolePad(target) : null;
  });
  protected readonly name = computed(
    () => this.control().label || this.store.consoleTargetName(this.control().targets[0]),
  );
  protected readonly read = computed(() => {
    const position = this.position();
    if (!position) return 'no moving heads';
    return `pan ${Math.round(position.x * 100)}%, tilt ${Math.round(position.y * 100)}%`;
  });
  protected readonly description = computed(
    () => `${this.name()}: ${this.read()}. The arrow keys move them.`,
  );

  private pointer: number | null = null;

  protected onDown(event: PointerEvent): void {
    if (this.editing() || event.button !== 0 || this.position() === null) return;
    event.preventDefault();
    (event.currentTarget as HTMLElement).setPointerCapture?.(event.pointerId);
    this.pointer = event.pointerId;
    this.pointAt(event);
  }

  protected onMove(event: PointerEvent): void {
    if (event.pointerId === this.pointer) this.pointAt(event);
  }

  protected onUp(event: PointerEvent): void {
    if (event.pointerId === this.pointer) this.pointer = null;
  }

  protected onKey(event: KeyboardEvent): void {
    const position = this.position();
    const step = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[
      event.key
    ];
    if (this.editing() || !position || !step) return;
    event.preventDefault();
    this.move(position.x + step[0] * KEY_STEP, position.y + step[1] * KEY_STEP);
  }

  private pointAt(event: PointerEvent): void {
    const box = (event.currentTarget as HTMLElement).getBoundingClientRect();
    if (box.width <= 0 || box.height <= 0) return;
    this.move((event.clientX - box.left) / box.width, (event.clientY - box.top) / box.height);
  }

  private move(x: number, y: number): void {
    const target = this.control().targets[0];
    const clamp = (value: number) => Math.min(1, Math.max(0, value));
    if (target) this.store.moveConsolePad(target, clamp(x), clamp(y));
  }
}

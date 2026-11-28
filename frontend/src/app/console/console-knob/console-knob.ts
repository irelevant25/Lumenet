import { Component, computed, inject, input } from '@angular/core';
import { DeskStore } from '../../desk/desk-store';
import { MAX_LEVEL } from '../../desk/desk-types';
import { consoleFaderName, placeOfValue, valueText } from '../console';
import type { ConsoleControl } from '../console';

/** The arc of a knob: from down left (135°) round over the top to down right, 270° in all. */
const START = 135;
const SWEEP = 270;
/** How far a drag goes for the whole turn, in pixels. */
const DRAG_RANGE = 200;

/**
 * A knob of the console: a fader in less room, turned by dragging up or down (or with the arrow keys
 * and the wheel). It moves what it drives as that fader on the desk would; a double click puts back a
 * speed, the rate or the size of an effect.
 */
@Component({
  host: {
    class: 'console-control',
    role: 'slider',
    '[attr.tabindex]': 'editing() ? -1 : 0',
    'aria-valuemin': '0',
    '[attr.aria-valuemax]': 'top',
    '[attr.aria-valuenow]': 'place()',
    '[attr.aria-valuetext]': 'value()',
    '[attr.aria-label]': 'name()',
    '[attr.data-fader]': 'editing() ? null : midiName()',
    '[style.--knob]': 'color()',
    '(pointerdown)': 'onDown($event)',
    '(pointermove)': 'onMove($event)',
    '(pointerup)': 'onUp($event)',
    '(pointercancel)': 'onUp($event)',
    '(dblclick)': 'reset()',
    '(keydown)': 'onKey($event)',
    '(wheel)': 'onWheel($event)',
  },
  selector: 'lm-console-knob',
  styleUrl: './console-knob.css',
  templateUrl: './console-knob.html',
})
export class ConsoleKnob {
  readonly control = input.required<ConsoleControl>();
  readonly editing = input(false);

  protected readonly store = inject(DeskStore);
  protected readonly top = MAX_LEVEL;

  private readonly target = computed(() => this.control().targets[0]);
  protected readonly place = computed(() => {
    const target = this.target();
    return target ? this.store.consoleFaderPlace(target) : 0;
  });
  protected readonly value = computed(() => {
    const target = this.target();
    return target ? valueText(target.kind, this.store.consoleFaderValue(target)) : '';
  });
  protected readonly name = computed(
    () => this.control().label || this.store.consoleTargetName(this.target()),
  );
  /** Its name for MIDI and OSC: the console's fader of it (see consoleFaderName). */
  protected readonly midiName = computed(() => consoleFaderName(this.control().id, 1));
  protected readonly color = computed(() => {
    const control = this.control();
    if (control.color) return control.color;
    const kind = control.targets[0]?.kind ?? '';
    if (kind.startsWith('effect')) return 'var(--effect)';
    if (kind.startsWith('sound')) return 'var(--sound)';
    if (kind === 'memory' || kind === 'sequence') return 'var(--memory)';
    if (kind === 'channel' || kind === 'group' || kind === 'fixture') return 'var(--channel)';
    return 'var(--system)';
  });

  /** The path of the arc, lit as far as the knob is turned. */
  protected readonly arc = computed(() =>
    arcPath(START, START + (SWEEP * this.place()) / MAX_LEVEL),
  );
  protected readonly track = arcPath(START, START + SWEEP);
  protected readonly needle = computed(() => {
    const angle = START + (SWEEP * this.place()) / MAX_LEVEL;
    const [x1, y1] = polar(angle, 15);
    const [x2, y2] = polar(angle, 28);
    return { x1, y1, x2, y2 };
  });

  private drag: { pointer: number; y: number; place: number } | null = null;

  protected onDown(event: PointerEvent): void {
    if (this.editing() || event.button !== 0 || this.drag) return;
    event.preventDefault();
    (event.currentTarget as HTMLElement).setPointerCapture?.(event.pointerId);
    this.drag = { pointer: event.pointerId, y: event.clientY, place: this.place() };
  }

  protected onMove(event: PointerEvent): void {
    if (this.drag?.pointer !== event.pointerId) return;
    this.moveTo(this.drag.place + ((this.drag.y - event.clientY) / DRAG_RANGE) * MAX_LEVEL);
  }

  protected onUp(event: PointerEvent): void {
    if (this.drag?.pointer === event.pointerId) this.drag = null;
  }

  protected onKey(event: KeyboardEvent): void {
    if (this.editing()) return;
    const step = {
      ArrowUp: 1,
      ArrowRight: 1,
      ArrowDown: -1,
      ArrowLeft: -1,
      PageUp: 16,
      PageDown: -16,
    }[event.key];
    if (step !== undefined) {
      event.preventDefault();
      this.moveTo(this.place() + step);
    } else if (event.key === 'Home' || event.key === 'End') {
      event.preventDefault();
      this.moveTo(event.key === 'Home' ? 0 : MAX_LEVEL);
    }
  }

  protected onWheel(event: WheelEvent): void {
    if (this.editing() || this.store.mobile()) return;
    event.preventDefault();
    this.moveTo(this.place() + (event.deltaY < 0 ? 1 : -1) * (event.shiftKey ? 1 : 5));
  }

  /** A double click: a speed back to 1x, the rate to 120 BPM, an effect to its own values. */
  protected reset(): void {
    const target = this.target();
    if (this.editing() || !target) return;
    if (target.kind === 'rate') this.moveTo(placeOfValue('rate', 120));
    else if (target.kind === 'sequence') this.moveTo(placeOfValue('sequence', 1));
    else if (target.kind.startsWith('effect-') && this.store.effectsByNumber().has(target.number))
      this.store.effectControl(target.number, 'reset');
  }

  private moveTo(place: number): void {
    const target = this.target();
    if (target)
      this.store.moveConsoleFader(target, Math.round(Math.min(MAX_LEVEL, Math.max(0, place))));
  }
}

// A point at an angle (degrees, clockwise from the right) and a distance from the middle of the knob.
function polar(angle: number, radius: number): [number, number] {
  const turn = (angle * Math.PI) / 180;
  return [50 + radius * Math.cos(turn), 50 + radius * Math.sin(turn)];
}

function arcPath(from: number, to: number): string {
  const radius = 42;
  const [x0, y0] = polar(from, radius);
  const [x1, y1] = polar(Math.max(from + 0.01, to), radius);
  const large = to - from > 180 ? 1 : 0;
  return `M ${x0.toFixed(2)} ${y0.toFixed(2)} A ${radius} ${radius} 0 ${large} 1 ${x1.toFixed(2)} ${y1.toFixed(2)}`;
}

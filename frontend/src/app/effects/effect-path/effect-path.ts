import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { MAX_EFFECT_POINTS, MIN_EFFECT_POINTS } from '../effects';

/** The room around the square of the points, in its own units (the points go from -50 to 50). */
const ROOM = 56;

/** A point of the path: pan across, tilt down, each -50 to 50 per cent of the movement's size. */
interface PathPoint {
  readonly x: number;
  readonly y: number;
}

/**
 * The points of a movement drawn point by point, on a square of the heads' range: a press on the
 * square adds a point (between the two points it is nearest to), a point is dragged to move it, a
 * double click takes it out. With the keyboard a point is chosen with Tab, the arrows move it (with
 * Shift five times as far) and Delete takes it out. The head goes round the points in their order,
 * along straight lines or a smooth curve. Changes are given out when a move ends.
 */
@Component({
  selector: 'lm-effect-path',
  styleUrl: './effect-path.css',
  templateUrl: './effect-path.html',
})
export class EffectPath {
  /** The points, pan and tilt in turn. */
  readonly points = input.required<readonly number[]>();
  readonly smooth = input(false);
  readonly disabled = input(false);
  /** The points after a change, pan and tilt in turn, rounded to one decimal. */
  readonly changed = output<number[]>();

  protected readonly room = ROOM;
  protected readonly lines = [-50, -25, 0, 25, 50];

  /** The points as shown: those given, or those being dragged. */
  protected readonly shown = linkedSignal<PathPoint[]>(() => pairs(this.points()));
  private readonly dragging = signal<number | null>(null);

  /** The way the head goes round them, as an SVG path: straight, or a smooth curve. */
  protected readonly way = computed(() => {
    const points = this.shown();
    if (points.length < 2) return '';
    const drawn = this.smooth() && points.length >= 3 ? curve(points) : points;
    return `M ${drawn.map((point) => `${round(point.x)} ${round(point.y)}`).join(' L ')} Z`;
  });

  protected readonly canRemove = computed(() => this.shown().length > MIN_EFFECT_POINTS);

  protected label(point: PathPoint, index: number): string {
    return `Point ${index + 1}: pan ${round(point.x)} %, tilt ${round(point.y)} %`;
  }

  /** A press on the square, not on a point: a new point there, between the two it is nearest to. */
  protected onSquareDown(event: PointerEvent): void {
    if (this.disabled() || event.button !== 0) return;
    if ((event.target as Element).closest('.point')) return;
    const points = this.shown();
    if (points.length >= MAX_EFFECT_POINTS) return;
    const at = this.placeOf(event);
    const next = [...points];
    next.splice(insertionPlace(points, at), 0, at);
    this.give(next);
  }

  protected onPointDown(index: number, event: PointerEvent): void {
    if (this.disabled() || event.button !== 0) return;
    event.preventDefault();
    this.dragging.set(index);
    try {
      (event.currentTarget as Element).setPointerCapture(event.pointerId);
    } catch {
      // a pointer the browser does not know (a test's event): the drag works without the capture
    }
  }

  protected onPointMove(index: number, event: PointerEvent): void {
    if (this.dragging() !== index) return;
    const at = this.placeOf(event);
    this.shown.update((points) => points.map((point, other) => (other === index ? at : point)));
  }

  protected onPointUp(index: number): void {
    if (this.dragging() !== index) return;
    this.dragging.set(null);
    this.give(this.shown());
  }

  protected onPointDouble(index: number): void {
    this.remove(index);
  }

  protected onPointKey(index: number, event: KeyboardEvent): void {
    if (this.disabled()) return;
    const step = event.shiftKey ? 5 : 1;
    const moves: Record<string, PathPoint> = {
      ArrowLeft: { x: -step, y: 0 },
      ArrowRight: { x: step, y: 0 },
      ArrowUp: { x: 0, y: -step },
      ArrowDown: { x: 0, y: step },
    };
    const move = moves[event.key];
    if (move) {
      event.preventDefault();
      this.give(
        this.shown().map((point, other) =>
          other === index ? kept({ x: point.x + move.x, y: point.y + move.y }) : point,
        ),
      );
    } else if (event.key === 'Delete' || event.key === 'Backspace') {
      event.preventDefault();
      this.remove(index);
    }
  }

  private remove(index: number): void {
    if (this.disabled() || !this.canRemove()) return;
    this.give(this.shown().filter((_, other) => other !== index));
  }

  private give(points: PathPoint[]): void {
    this.shown.set(points);
    this.changed.emit(points.flatMap((point) => [round(point.x), round(point.y)]));
  }

  // Where the pointer is on the square, in per cent from its middle, kept within -50 to 50.
  private placeOf(event: PointerEvent): PathPoint {
    const svg = (event.currentTarget as Element).closest('svg');
    const box = svg?.getBoundingClientRect();
    if (!box || box.width === 0 || box.height === 0) return { x: 0, y: 0 };
    const side = Math.min(box.width, box.height);
    const left = box.left + (box.width - side) / 2;
    const top = box.top + (box.height - side) / 2;
    return kept({
      x: ((event.clientX - left) / side) * ROOM * 2 - ROOM,
      y: ((event.clientY - top) / side) * ROOM * 2 - ROOM,
    });
  }
}

function pairs(parts: readonly number[]): PathPoint[] {
  const points: PathPoint[] = [];
  for (let index = 0; index + 1 < parts.length; index += 2)
    points.push({ x: parts[index], y: parts[index + 1] });
  return points;
}

function kept(point: PathPoint): PathPoint {
  const keep = (value: number) => Math.round(Math.min(50, Math.max(-50, value)) * 10) / 10;
  return { x: keep(point.x), y: keep(point.y) };
}

function round(value: number): number {
  return Math.round(value * 10) / 10;
}

/** Where a new point goes among the others: after the point that starts the side it is nearest to. */
function insertionPlace(points: readonly PathPoint[], at: PathPoint): number {
  if (points.length < 2) return points.length;
  let best = points.length;
  let nearest = Infinity;
  for (let index = 0; index < points.length; index++) {
    const from = points[index];
    const to = points[(index + 1) % points.length];
    const away = distanceToSide(at, from, to);
    if (away < nearest) {
      nearest = away;
      best = index + 1;
    }
  }
  return best;
}

function distanceToSide(at: PathPoint, from: PathPoint, to: PathPoint): number {
  const dx = to.x - from.x;
  const dy = to.y - from.y;
  const length = dx * dx + dy * dy;
  const way =
    length === 0
      ? 0
      : Math.min(1, Math.max(0, ((at.x - from.x) * dx + (at.y - from.y) * dy) / length));
  return Math.hypot(at.x - (from.x + dx * way), at.y - (from.y + dy * way));
}

/** A smooth curve through the points, round: Catmull-Rom, eight steps between two points, as the desk program draws it. */
function curve(points: readonly PathPoint[]): PathPoint[] {
  const steps = 8;
  const out: PathPoint[] = [];
  const count = points.length;
  for (let index = 0; index < count; index++) {
    const a = points[(index + count - 1) % count];
    const b = points[index];
    const c = points[(index + 1) % count];
    const d = points[(index + 2) % count];
    for (let step = 0; step < steps; step++) {
      const t = step / steps;
      const t2 = t * t;
      const t3 = t2 * t;
      const spline = (p0: number, p1: number, p2: number, p3: number) =>
        0.5 *
        (2 * p1 +
          (p2 - p0) * t +
          (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 +
          (3 * p1 - p0 - 3 * p2 + p3) * t3);
      out.push({ x: spline(a.x, b.x, c.x, d.x), y: spline(a.y, b.y, c.y, d.y) });
    }
  }
  return out;
}

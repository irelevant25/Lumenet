import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EffectPath } from './effect-path';

@Component({
  imports: [EffectPath],
  template: `<lm-effect-path
    [points]="points()"
    [smooth]="smooth()"
    (changed)="given.push($event)"
  />`,
})
class Host {
  readonly points = signal<number[]>([0, -50, 50, 0, 0, 50, -50, 0]);
  readonly smooth = signal(false);
  readonly given: number[][] = [];
}

describe('the points of a drawn movement', () => {
  async function start() {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, host: fixture.componentInstance, element };
  }

  const points = (element: HTMLElement) => [
    ...element.querySelectorAll<SVGCircleElement>('.point'),
  ];

  it('shows each point with a name for screen readers, and the way round them', async () => {
    const { element } = await start();
    expect(points(element).map((point) => point.getAttribute('aria-label'))).toEqual([
      'Point 1: pan 0 %, tilt -50 %',
      'Point 2: pan 50 %, tilt 0 %',
      'Point 3: pan 0 %, tilt 50 %',
      'Point 4: pan -50 %, tilt 0 %',
    ]);
    expect(element.querySelector('.way')?.getAttribute('d')).toBe(
      'M 0 -50 L 50 0 L 0 50 L -50 0 Z',
    );
  });

  it('a smooth curve goes through the points in more steps', async () => {
    const { fixture, host, element } = await start();
    host.smooth.set(true);
    fixture.detectChanges();
    const way = element.querySelector('.way')?.getAttribute('d') ?? '';
    expect(way.startsWith('M 0 -50 L')).toBe(true);
    expect(way.split(' L ').length).toBe(32); // 4 points, 8 steps each
  });

  it('the arrows move a point, Delete takes it out but leaves at least three', async () => {
    const { fixture, host, element } = await start();
    points(element)[1].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
    expect(host.given.at(-1)).toEqual([0, -50, 49, 0, 0, 50, -50, 0]);
    points(element)[1].dispatchEvent(
      new KeyboardEvent('keydown', { key: 'ArrowDown', shiftKey: true }),
    );
    expect(host.given.at(-1)).toEqual([0, -50, 49, 5, 0, 50, -50, 0]);

    points(element)[3].dispatchEvent(new KeyboardEvent('keydown', { key: 'Delete' }));
    expect(host.given.at(-1)).toEqual([0, -50, 49, 5, 0, 50]);
    host.points.set(host.given.at(-1)!);
    fixture.detectChanges();
    const before = host.given.length;
    points(element)[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'Delete' }));
    expect(host.given.length).toBe(before); // three are the fewest
  });

  it('a press on the square adds a point between the two it is nearest to', async () => {
    const { host, element } = await start();
    const svg = element.querySelector('svg')!;
    svg.getBoundingClientRect = () =>
      ({ left: 0, top: 0, width: 112, height: 112, right: 112, bottom: 112 }) as DOMRect;
    // Near the middle of the side from point 2 (right) to point 3 (bottom): 25, 25 on the square.
    svg.dispatchEvent(
      new PointerEvent('pointerdown', {
        clientX: 56 + 25,
        clientY: 56 + 25,
        button: 0,
        bubbles: true,
      }),
    );
    expect(host.given.at(-1)).toEqual([0, -50, 50, 0, 25, 25, 0, 50, -50, 0]);
  });
});

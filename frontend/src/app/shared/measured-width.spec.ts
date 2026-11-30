import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MeasuredWidth } from './measured-width';

@Component({
  imports: [MeasuredWidth],
  template: `<div lmMeasuredWidth="--rows-w"></div>`,
})
class Host {}

describe('a measured width', () => {
  let watched: Element[];
  let tell: ResizeObserverCallback | null;
  let stopped: number;

  // the browser's watcher of sizes, which jsdom does not have
  class FakeObserver {
    constructor(callback: ResizeObserverCallback) {
      tell = callback;
    }
    observe(element: Element): void {
      watched.push(element);
    }
    disconnect(): void {
      stopped++;
    }
  }

  beforeEach(() => {
    watched = [];
    tell = null;
    stopped = 0;
    vi.stubGlobal('ResizeObserver', FakeObserver);
  });

  afterEach(() => vi.unstubAllGlobals());

  it('puts the width the browser tells into the variable it names, and stops watching with the element', () => {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    const element = (fixture.nativeElement as HTMLElement).querySelector('div') as HTMLElement;
    expect(watched).toEqual([element]);

    const entry = { contentRect: { width: 1234.5 } } as ResizeObserverEntry;
    tell?.([entry], {} as ResizeObserver);
    expect(element.style.getPropertyValue('--rows-w')).toBe('1234.5px');

    fixture.destroy();
    expect(stopped).toBe(1);
  });
});

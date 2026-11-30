import { ComponentFixture, TestBed } from '@angular/core/testing';
import { App } from '../app';
import { DeskAlive } from '../desk/desk-alive';
import { DeskStore } from '../desk/desk-store';
import { deskPageHelpers, FakeConnection, startDeskPage } from '../testing/desk-page.testing';

describe('the desk page: a desk program that does not respond', () => {
  let connection: FakeConnection;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;
  let store: DeskStore;
  let alive: DeskAlive;
  const { button, press } = deskPageHelpers(() => ({ connection, fixture, page, store }));

  beforeEach(async () => {
    ({ connection, fixture, page, store } = await startDeskPage());
    alive = TestBed.inject(DeskAlive);
  });

  const window = () => page.querySelector('lm-not-answering .stuck');
  const text = () => window()?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  // The page asks at the moment "seconds" from now, as its timer would.
  async function askAt(seconds: number): Promise<void> {
    await alive.ask(Date.now() + seconds * 1000);
    await fixture.whenStable();
  }

  it('after three seconds without an answer the page says so, and counts down with the guard on the PC', async () => {
    connection.network.guard = { port: 5079, token: 'abc' };
    await askAt(0);   // it answers: the page learns where the guard is
    expect(window()).toBeNull();

    connection.network.answers = false;
    await askAt(1);
    expect(window()).toBeNull();   // a second is no reason yet
    connection.network.guardState = { state: 'countdown', secondsLeft: 7 };
    await askAt(3.2);
    expect(text()).toContain('The desk program does not respond');
    expect(text()).toContain('It restarts by itself in 7 s.');
    expect(page.querySelector('.desk')?.hasAttribute('inert')).toBe(true);

    await press(button('Keep waiting'));
    expect(connection.network.asked).toContain('POST http://127.0.0.1:5079/guard/wait?token=abc');
    await press(button('Restart now'));
    expect(connection.network.asked).toContain('POST http://127.0.0.1:5079/guard/restart?token=abc');

    // the guard restarts it: the page waits for it to come back
    connection.network.guardState = { state: 'restarting', secondsLeft: null };
    await askAt(5);
    expect(text()).toContain('It is starting again.');
    connection.online.set(false);
    await askAt(6);
    expect(page.querySelector('.offline h2')?.textContent).toBe('The desk program is starting again');

    connection.online.set(true);
    connection.network.answers = true;
    await askAt(7);
    expect(window()).toBeNull();
    expect(page.querySelector('.desk')?.hasAttribute('inert')).toBe(false);
  });

  it('another device, or a desk program without a guard, only waits', async () => {
    connection.network.answers = false;
    await askAt(0);
    await askAt(3.5);
    expect(text()).toContain('Waiting for it to answer.');
    expect(text()).toContain('If it does not answer, restart it on the PC it runs on.');
    expect(window()?.querySelector('button')).toBeNull();
  });
});

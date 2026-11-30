import { ComponentFixture } from '@angular/core/testing';
import { App } from '../app';
import { DeskStore } from '../desk/desk-store';
import { RecoveryView } from '../desk/desk-types';
import { deskPageHelpers, FakeConnection, startDeskPage } from '../testing/desk-page.testing';

describe('the desk page: a show that stopped', () => {
  let connection: FakeConnection;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;
  let store: DeskStore;
  const { show, button, press, until } = deskPageHelpers(() => ({ connection, fixture, page, store }));

  beforeEach(async () => {
    ({ connection, fixture, page, store } = await startDeskPage());
  });

  const offer: RecoveryView = { project: 'Spring show', cue: '22.0', kept: '2001-02-03T21:43:12+01:00', problem: null };
  const dialog = () => page.querySelector<HTMLDialogElement>('lm-recovery-dialog dialog')!;
  const hellos = () => connection.calls.filter((call) => call.method === 'Hello').length;

  it('every page asks whether the show continues; Esc does not close the window, and Continue goes on', async () => {
    expect(dialog().open).toBe(false);
    connection.emit('RecoveryChanged', offer);
    await fixture.whenStable();
    expect(dialog().open).toBe(true);
    const text = dialog().textContent?.replace(/\s+/g, ' ');
    expect(text).toContain('The show stopped');
    expect(text).toContain('during the show “Spring show” and kept it as it stood at 2001-02-03 21:43, at cue 22.0.');
    expect(text).toContain('Until you choose, nothing goes out to the lights');

    const escape = new Event('cancel', { cancelable: true });
    dialog().dispatchEvent(escape);
    expect(escape.defaultPrevented).toBe(true);

    await press(button('Continue the show'));
    expect(connection.last('ContinueShow')).toEqual([]);

    // the desk program tells every page that the choice was made: the window goes, the page takes the desk anew
    const before = hellos();
    connection.emit('RecoveryChanged', null);
    await fixture.whenStable();
    expect(dialog().open).toBe(false);
    expect(hellos()).toBe(before + 1);
  });

  it('a page that connects while a show waits shows it; Start clean is the way out of one that cannot continue', async () => {
    connection.recovery = { ...offer, cue: null, problem: 'The project of the show, “Spring show”, cannot be opened.' };
    connection.takeAllAgain();
    await until(() => dialog().open);
    expect(dialog().textContent).not.toContain('at cue');
    expect(page.querySelector('lm-recovery-dialog .problem')?.textContent).toContain('cannot be opened');
    expect(button('Continue the show').disabled).toBe(true);

    await press(button('Start clean'));
    expect(connection.last('StartClean')).toEqual([]);
    connection.emit('RecoveryChanged', null);
    await fixture.whenStable();
    expect(dialog().open).toBe(false);
  });

  it('Settings sets what the desk program does as it starts and after a crash, on the PC only', async () => {
    await show('/settings');
    const last = page.querySelector<HTMLSelectElement>('#start-last')!;
    const crash = page.querySelector<HTMLSelectElement>('#start-crash')!;
    const sounds = page.querySelector<HTMLSelectElement>('#start-sounds')!;
    expect([last.value, crash.value, sounds.value]).toEqual(['on', 'ask', '1']);
    expect([...crash.options].map((option) => option.textContent?.trim())).toEqual(['Ask', 'Continue the show', 'Start clean']);
    expect([...sounds.options].map((option) => option.textContent?.trim())).toEqual([
      'Leave them off',
      'At once',
      'Fade in over 1 s',
      'Fade in over 2 s',
      'Fade in over 3 s',
      'Fade in over 5 s',
    ]);

    crash.value = 'continue';
    crash.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(connection.last('SetStartOptions')).toEqual([{ openLastProject: true, afterCrash: 'continue', soundFade: 1 }]);
    sounds.value = '-1';
    sounds.dispatchEvent(new Event('change'));
    last.value = 'off';
    last.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(connection.last('SetStartOptions')).toEqual([{ openLastProject: false, afterCrash: 'continue', soundFade: -1 }]);

    // another page on the PC changed them
    connection.emit('StartOptionsChanged', { openLastProject: true, afterCrash: 'clean', soundFade: 3 });
    await fixture.whenStable();
    expect([last.value, crash.value, sounds.value]).toEqual(['on', 'clean', '3']);

    // a phone cannot set them
    connection.emit('LanAccessChanged', { ...connection.lan, local: false });
    await fixture.whenStable();
    expect(page.querySelector('#start-crash')).toBeNull();
    expect(page.querySelector('lm-main-view-panel')?.textContent).toContain(
      'Only the PC the desk program runs on can set what it does as it starts.',
    );
  });

  it('Go to cue: a key on every row of the stack, and a double click on a cue of the wheel', async () => {
    await show('/stack');
    await press(button('Go to cue 2.0'));
    expect(connection.last('StackGoTo')).toEqual([12]);
    expect(button('Go to cue 1.0').title).toBe('Go live at this cue');

    await show('/');
    const cue = [...page.querySelectorAll<HTMLElement>('lm-stack-section .roller li')].find((place) =>
      place.querySelector('.cue')?.textContent?.trim() === '1.0',
    )!;
    cue.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
    await fixture.whenStable();
    expect(connection.last('StackGoTo')).toEqual([11]);
  });
});

import {
  ConsolePage,
  clockText,
  consoleFaderName,
  consoleKey,
  fits,
  freeSpot,
  groupNameProblem,
  groupsOf,
  matrixPlace,
  newControl,
  nextControlId,
  noClockText,
  parseConsoleFader,
  parseConsoleKey,
  placeOfValue,
  sameColor,
  slidersStand,
  target,
  timeOfDayText,
  valueAtPlace,
  withGroup,
  withGroupRenamed,
  withoutControl,
  withoutGroup,
} from './console';

describe('the console', () => {
  const page = (...controls: ConsolePage['controls']): ConsolePage => ({
    name: 'Opener',
    controls,
  });
  const button = (id: number, x: number, y: number, width = 1, height = 1) =>
    newControl('button', id, { x, y, width, height }, { groups: [] });

  it('lays its controls on a grid of 16 by 10 squares, none over another', () => {
    const opener = page(button(1, 1, 1, 2, 2), button(2, 16, 10));
    expect(fits(opener, { x: 3, y: 1, width: 1, height: 1 })).toBe(true);
    expect(fits(opener, { x: 2, y: 2, width: 1, height: 1 })).toBe(false); // on the first
    expect(fits(opener, { x: 2, y: 2, width: 1, height: 1 }, 1)).toBe(true); // the first itself, being moved
    expect(fits(opener, { x: 16, y: 1, width: 2, height: 1 })).toBe(false); // off the page
    expect(fits(opener, { x: 1, y: 10, width: 1, height: 2 })).toBe(false);

    // the first place with room, row by row from the top left
    expect(freeSpot(opener, 2, 2)).toEqual({ x: 3, y: 1 });
    expect(freeSpot(page(button(1, 1, 1, 16, 9)), 1, 1)).toEqual({ x: 1, y: 10 });
    expect(freeSpot(page(button(1, 1, 1, 16, 10)), 1, 1)).toBeNull();
    expect(nextControlId({ pages: [opener, page(button(7, 1, 1))], groups: [] })).toBe(8);
    expect(
      withoutControl({ pages: [opener], groups: [] }, 1).pages[0].controls.map((control) => control.id),
    ).toEqual([2]);
  });

  it('makes new controls that drive something the project has', () => {
    const stage = {
      groups: [
        { id: 4, name: 'Front', lights: [], note: '' },
        { id: 9, name: 'Back', lights: [], note: '' },
      ],
    };
    expect(newControl('button', 1, { x: 1, y: 1, width: 1, height: 1 }, stage).targets).toEqual([
      target('memory', 1),
    ]);
    expect(newControl('knob', 2, { x: 1, y: 1, width: 2, height: 2 }, stage).targets).toEqual([
      target('master'),
    ]);
    expect(newControl('pad', 3, { x: 1, y: 1, width: 3, height: 3 }, stage).targets).toEqual([
      target('group', 4),
    ]);
    const sliders = newControl('slider', 4, { x: 1, y: 1, width: 4, height: 3 }, stage);
    expect(sliders.targets.map((item) => item.number)).toEqual([1, 2, 3, 4]); // one fader for each square across

    // a matrix: a square for each row's name, a row for each group
    const matrix = newControl('matrix', 5, { x: 2, y: 3, width: 4, height: 2 }, stage);
    expect(matrix.targets).toEqual([target('group', 4), target('group', 9)]);
    expect(matrix.colors.map((swatch) => swatch.name)).toEqual(['Red', 'Amber', 'White']);
    expect(matrixPlace(matrix, 3, 5)).toEqual({ x: 2, y: 3, width: 6, height: 3 });
  });

  it('stands its faders side by side while each has as much room down as across, and lays them down otherwise', () => {
    expect(slidersStand({ x: 1, y: 1, width: 1, height: 3 }, 1)).toBe(true);
    expect(slidersStand({ x: 1, y: 1, width: 4, height: 1 }, 1)).toBe(false);
    expect(slidersStand({ x: 1, y: 1, width: 4, height: 3 }, 4)).toBe(true);
    expect(slidersStand({ x: 1, y: 1, width: 6, height: 2 }, 2)).toBe(false);
  });

  it('names its keys and its faders for MIDI, OSC and the keyboard by the control', () => {
    expect(consoleKey(12)).toBe('console.12');
    expect(consoleKey(12, 2, 3)).toBe('console.12.2.3');
    expect(parseConsoleKey('console.12')).toEqual({ id: 12, row: null, column: null });
    expect(parseConsoleKey('console.12.2.3')).toEqual({ id: 12, row: 2, column: 3 });
    expect(parseConsoleKey('memory.12')).toBeNull();

    // fader 3 of slider 12; a knob's is its fader 1, a pad's pan 1 and tilt 2
    expect(consoleFaderName(12, 3)).toBe('fader.console.12.3');
    expect(parseConsoleFader('fader.console.12.3')).toEqual({ id: 12, part: 3 });
    expect(parseConsoleFader('fader.memory.12')).toBeNull();
    expect(parseConsoleFader('console.12.3')).toBeNull();
  });

  it('keeps a list of groups of buttons, renames them in every control and takes them away', () => {
    const looks = { ...button(1, 1, 1), group: 'Looks' };
    const clock = { ...newControl('clock', 2, { x: 2, y: 1, width: 3, height: 1 }, { groups: [] }), group: 'Looks' };
    const plan = { pages: [page(looks, clock, button(3, 5, 1))], groups: ['Heads'] };

    // the list first, then the groups the controls name that it lacks
    expect(groupsOf(plan)).toEqual(['Heads', 'Looks']);
    expect(groupsOf({ pages: [page(looks)] } as unknown as typeof plan)).toEqual(['Looks']); // a desk program of before the list

    expect(groupNameProblem(plan, '  ')).toBe('A group needs a name.');
    expect(groupNameProblem(plan, 'Looks')).toBe('There is a group "Looks" already.');
    expect(groupNameProblem(plan, 'Looks', 'Looks')).toBeNull(); // renamed to itself
    expect(groupNameProblem(plan, 'x'.repeat(25))).toBe('A name has 24 characters at most.');
    expect(groupNameProblem(plan, ' Songs ')).toBeNull();

    expect(withGroup(plan, ' Songs ').groups).toEqual(['Heads', 'Looks', 'Songs']);

    const renamed = withGroupRenamed(plan, 'Looks', 'Songs');
    expect(renamed.groups).toEqual(['Heads', 'Songs']);
    expect(renamed.pages[0].controls.map((control) => control.group)).toEqual(['Songs', 'Songs', '']);

    const without = withoutGroup(plan, 'Looks');
    expect(without.groups).toEqual(['Heads']);
    expect(without.pages[0].controls.map((control) => control.group)).toEqual(['', '', '']);

    // a change of a control keeps the list
    expect(withoutControl(plan, 3).groups).toEqual(['Heads']);
  });

  it('has the scales of the desk faders: a level, the rate, a speed with 1x in the middle, octaves, decibels', () => {
    expect(placeOfValue('memory', 200)).toBe(200);
    expect(valueAtPlace('rate', 0)).toBe(30);
    expect(valueAtPlace('rate', 255)).toBe(300);
    expect(placeOfValue('rate', 120)).toBe(85);
    expect(valueAtPlace('sequence', 127)).toBe(1); // 1x in the middle
    expect(valueAtPlace('effect-speed', 0)).toBe(0.5);
    expect(valueAtPlace('effect-speed', 255)).toBe(600);
    expect(valueAtPlace('effect', 255)).toBe(100); // per cent
    expect(valueAtPlace('sound-volume', 255)).toBe(0); // dB
    expect(valueAtPlace('sound-volume', 128)).toBeCloseTo(-12, 0);
    for (const kind of ['rate', 'effect-speed', 'effect-size', 'master'] as const)
      for (const place of [0, 60, 128, 255])
        expect(Math.abs(placeOfValue(kind, valueAtPlace(kind, place)) - place)).toBeLessThanOrEqual(
          1,
        );
  });

  it('tells a light that shines in the color of a key, however bright it is', () => {
    expect(sameColor([255, 42, 26], '#ff2a1a')).toBe(true);
    expect(sameColor([255, 30, 0], '#ff0000')).toBe(true); // near enough
    expect(sameColor([128, 0, 0], '#ff0000')).toBe(true); // half as bright, the same red
    expect(sameColor([255, 176, 32], '#ffb020')).toBe(true);
    expect(sameColor([0, 0, 255], '#ff0000')).toBe(false);
    expect(sameColor(null, '#ff0000')).toBe(false);
  });

  it('shows a clock in hours, minutes and seconds, or in those of them it is set to', () => {
    expect(clockText(161)).toBe('00:02:41');
    expect(clockText(0)).toBe('00:00:00');
    expect(clockText(3725)).toBe('01:02:05');
    expect(clockText(-3)).toBe('00:00:00');

    // the first unit counts all of it; one left out at the end is left out of the count
    expect(clockText(3725, 'ms')).toBe('62:05');
    expect(clockText(3725, 'hm')).toBe('01:02');
    expect(clockText(75, 's')).toBe('75');

    // the time of day, and a clock that does not run
    const evening = new Date(2026, 10, 28, 20, 43, 7);
    expect(timeOfDayText(evening)).toBe('20:43:07');
    expect(timeOfDayText(evening, 'hm')).toBe('20:43');
    expect(noClockText()).toBe('--:--:--');
    expect(noClockText('ms')).toBe('--:--');
  });
});

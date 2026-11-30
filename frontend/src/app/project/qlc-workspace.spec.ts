import { findQlcKinds, qlcKindName, qlcWorkspaceOf } from './qlc-workspace';

const FIXTURE = (manufacturer: string, model: string, mode: string, channels: number) =>
  `<Fixture><Manufacturer>${manufacturer}</Manufacturer><Model>${model}</Model><Mode>${mode}</Mode><Channels>${channels}</Channels></Fixture>`;

const QXF = (manufacturer: string, model: string, mode: string, channels: string[]) =>
  `<FixtureDefinition><Manufacturer>${manufacturer}</Manufacturer><Model>${model}</Model>` +
  channels.map((name) => `<Channel Name="${name}" Preset="IntensityDimmer"/>`).join('') +
  `<Mode Name="${mode}">${channels.map((name, index) => `<Channel Number="${index}">${name}</Channel>`).join('')}</Mode></FixtureDefinition>`;

describe('a workspace of QLC+ for Import', () => {
  it('lists the kinds of its fixtures once each, without the dimmers and panels QLC+ makes itself', () => {
    const workspace = qlcWorkspaceOf(
      `<Workspace><Engine>${FIXTURE('Eurolite', 'LED PAR56', 'Mode 1', 6)}${FIXTURE('Eurolite', 'LED PAR56', 'Mode 1', 6)}` +
        `${FIXTURE('Generic', 'Generic', '6 Channel', 6)}${FIXTURE('Generic', 'RGBPanel', 'RGB', 30)}</Engine></Workspace>`,
      'Club.qxw',
    );

    expect(workspace.fixtures).toBe(4);
    expect(workspace.kinds).toEqual([
      { manufacturer: 'Eurolite', model: 'LED PAR56', mode: 'Mode 1', channels: 6, fixtures: 2 },
    ]);
    expect(qlcKindName(workspace.kinds[0])).toBe('Eurolite LED PAR56 (Mode 1)');
  });

  it('is refused when it is no workspace', () => {
    expect(() => qlcWorkspaceOf('<FixtureDefinition/>', 'Spot.qxw')).toThrowError(
      '"Spot.qxw" is no workspace of QLC+ that can be read.',
    );
    expect(() => qlcWorkspaceOf('not XML', 'Notes.qxw')).toThrowError(
      '"Notes.qxw" is no workspace of QLC+ that can be read.',
    );
  });

  it('finds a kind in a file added whatever the case and spaces, with the mode of the workspace and its number of channels', async () => {
    const kinds = qlcWorkspaceOf(
      `<Workspace><Engine>${FIXTURE('Eurolite', 'LED PAR56', 'Mode 1', 2)}${FIXTURE('Eurolite', 'LED PAR56', 'Mode 2', 3)}</Engine></Workspace>`,
      'Club.qxw',
    ).kinds;
    const file = {
      name: 'Eurolite LED PAR 56.qxf',
      text: QXF('EUROLITE', 'Led Par 56', 'mode 1', ['Dim 1', 'Dim 2']),
    };
    const offline = async () => {
      throw new Error('offline');
    };

    const result = await findQlcKinds(kinds, [file], offline as unknown as typeof fetch);

    // "Mode 2" has no mode of that name in the file: it is looked for in the library, which cannot be reached.
    expect(result.found).toEqual([
      {
        manufacturer: 'Eurolite',
        model: 'LED PAR56',
        mode: 'Mode 1',
        type: {
          id: 0,
          maker: 'EUROLITE',
          model: 'Led Par 56',
          mode: 'mode 1',
          source: 'qxf:Eurolite-LED-PAR-56.qxf',
          channels: [
            { name: 'Dim 1', code: 'D', fine: null, ranges: [] },
            { name: 'Dim 2', code: 'D', fine: null, ranges: [] },
          ],
        },
      },
    ]);
    expect(result.missing.map(qlcKindName)).toEqual(['Eurolite LED PAR56 (Mode 2)']);
    expect(result.problems).toEqual([
      'The library of QLC+ could not be reached. Is this computer on the internet?',
    ]);
  });

  it('does not take a mode with another number of channels, and says which file it could not read', async () => {
    const kinds = qlcWorkspaceOf(
      `<Workspace><Engine>${FIXTURE('Maker', 'Bar', '4ch', 4)}</Engine></Workspace>`,
      'Bar.qxw',
    ).kinds;
    const files = [
      { name: 'Maker-Bar.qxf', text: QXF('Maker', 'Bar', '4ch', ['A', 'B', 'C']) },
      { name: 'broken.qxf', text: '<not' },
    ];
    const noLibrary = async () => ({ ok: false, status: 404, text: async () => '' });

    const result = await findQlcKinds(kinds, files, noLibrary as unknown as typeof fetch);

    expect(result.found).toEqual([]);
    expect(result.missing).toEqual(kinds);
    expect(result.problems).toContain('"broken.qxf" is no fixture file of QLC+ that can be read.');
  });
});

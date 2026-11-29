import {
  lightLamp,
  nameOf,
  namesOutput,
  sourceText,
  spectrumBars,
  type SoundInputView,
} from './sound-to-light';

describe('sound to light', () => {
  const heard = (on: boolean, state: SoundInputView['state']): SoundInputView => ({
    input: '',
    name: 'Microphone',
    on,
    state,
    problem: null,
    level: 0,
    bass: 0,
    mid: 0,
    treble: 0,
    bands: [],
    beats: 0,
    bpm: null,
  });

  it('the key Sound to light is faint with no input on, half with one on but not heard, full with one heard', () => {
    expect(lightLamp({ inputs: [] })).toBe(1);
    expect(lightLamp({ inputs: [heard(false, 'listening')] })).toBe(1);
    expect(lightLamp({ inputs: [heard(true, 'missing')] })).toBe(2);
    expect(lightLamp({ inputs: [heard(true, 'missing'), heard(true, 'listening')] })).toBe(3);
  });

  it('the 32 bands of the desk program make 8 bars, each the loudest of its four; none heard, all empty', () => {
    const bands = Array.from({ length: 32 }, (_, band) => band / 100);
    expect(spectrumBars(bands, 8)).toEqual([0.03, 0.07, 0.11, 0.15, 0.19, 0.23, 0.27, 0.31]);
    expect(spectrumBars(bands, 32)).toEqual(bands);
    expect(spectrumBars([], 16)).toEqual(new Array(16).fill(0));
  });

  it('an output is named after its mark, and said as an output', () => {
    expect([namesOutput(''), namesOutput('output:'), namesOutput('output:Speakers')]).toEqual([
      false,
      true,
      true,
    ]);
    expect([nameOf('Line In'), nameOf('output:'), nameOf('output:Speakers')]).toEqual([
      'Line In',
      '',
      'Speakers',
    ]);
    expect(sourceText('')).toBe("The PC's default input");
    expect(sourceText('Line In')).toBe('Line In');
    expect(sourceText('output:')).toBe("The PC's default output");
    expect(sourceText('output:Speakers')).toBe('Output: Speakers');
    expect(sourceText('output:', 'Speakers (Realtek(R) Audio)')).toBe(
      'Output: Speakers (Realtek(R) Audio)',
    );
  });
});

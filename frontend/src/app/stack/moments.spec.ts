import { TIMECODE, momentText, momentWords, parseMoment, parseTimecode, timecodeText } from './moments';

describe('the times of the timecode', () => {
  it('are written as hours, minutes, seconds and frames, kept with the frames as hundredths', () => {
    expect(timecodeText(3600.12)).toBe('01:00:00:12');
    expect(timecodeText(0)).toBe('00:00:00:00');
    expect(timecodeText(86399.29)).toBe('23:59:59:29');
    expect(momentWords({ sound: TIMECODE, seconds: 75.04 }, new Map())).toBe('TC 00:01:15:04');
  });

  it('are read as typed, with a colon, a dot or a semicolon before the frames', () => {
    expect(parseTimecode('01:00:00:12')).toBe(3600.12);
    expect(parseTimecode(' 1:2:3.4 ')).toBe(3723.04);
    expect(parseTimecode('23:59:59;29')).toBe(86399.29);
    expect(parseTimecode('24:00:00:00')).toBeNull();
    expect(parseTimecode('00:00:00:30')).toBeNull(); // 30 frames a second at most
    expect(parseTimecode('1:15.5')).toBeNull(); // a moment of a sound, no time of the timecode
  });
});

describe('the moments of a sound', () => {
  it('are written in minutes and seconds to the hundredth', () => {
    expect(momentText(0)).toBe('0:00.00');
    expect(momentText(31.25)).toBe('0:31.25');
    expect(momentText(75.5)).toBe('1:15.50');
    expect(momentText(59.999)).toBe('1:00.00'); // rounded first, then cut into minutes
  });

  it('are read as typed: minutes and seconds, or seconds, with a dot or a comma', () => {
    expect(parseMoment('1:15.5')).toBe(75.5);
    expect(parseMoment(' 75.5 ')).toBe(75.5);
    expect(parseMoment('1:15,25')).toBe(75.25);
    expect(parseMoment('0:31.256')).toBe(31.26);
    expect(parseMoment('2:59.99')).toBe(179.99);
    expect(parseMoment('9:99')).toBeNull(); // after minutes, seconds under 60
    expect(parseMoment('')).toBeNull();
    expect(parseMoment('soon')).toBeNull();
    expect(parseMoment('-3')).toBeNull();
  });
});

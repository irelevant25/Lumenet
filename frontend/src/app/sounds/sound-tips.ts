/**
 * What each field of the sound editor is for: the tooltip of its name and of the field itself, in the
 * words of the manual (Sounds). A slider's tooltip also says what a double click on it does.
 */
export const SOUND_TIPS = {
  name: 'What the key, the steps and the cards call it.',
  file: 'The file and how long it is. Another file… puts another file in its place and keeps the rest; a sound that plays starts again with it.',
  track:
    "A track of the mixer's USB stick, its playlist and its name: the mixer's player plays it as it is.",
  plays:
    'From where to where in its file it plays, in seconds: an empty To is the end of the file.',
  loop: 'After its end it starts again from its start, until it is stopped.',
  fades:
    'The seconds its key takes to bring it up (In) and to take it down (Out). A sound without a loop fades out before its end.',
  fadeIn: 'The seconds its key takes to bring it up.',
  fadeOut: 'The seconds its key takes to take it down.',
  level:
    'Its own level in decibels, from -100 (nothing) through 0 (the file as it is) to +10 for a file that is too quiet; a loud file over 0 can clip. The slider goes as a mixer fader: 0 dB at about three quarters, +10 dB at its end. A double click on the slider: 0 dB.',
  trackLevel:
    'Its own level in decibels, from -100 (nothing) through 0 to +10: while it plays it comes on top of PLAYER L/R on the mixer. The slider goes as a mixer fader: 0 dB at about three quarters, +10 dB at its end. A double click on the slider: 0 dB.',
  pan: 'From -100 (all left) to 100 (all right). A double click on the slider: the middle.',
  speed: '0.5 to 2 times as fast; its pitch stays. A double click on the slider: 1×.',
  pitch: '-12 to 12 semitones; its speed stays. A double click on the slider: 0.',
  echo: 'How loud its echo is, 0 for none. A double click on the slider: none.',
  repeats:
    'Every: the seconds between the repeats of the echo. Each: how much of the echo comes back for the next repeat, in per cent of the one before.',
  reverb: "How much of a room's sound it gets, 0 for none. A double click on the slider: none.",
  room: 'How big the room of the reverb is: 0 a small room, 100 a big hall, which rings longer. A double click on the slider: 50.',
} as const;

// The building blocks of every sound: noise, tones, metal and a small military orchestra.
// All times are in seconds, relative to the start of the recording.

const SILENCE = 0.0001; // exponential ramps cannot reach zero
const WORK_TIME = 3; // milliseconds of work between two frames of the game ...
const REST_TIME = 12; // ... and the pause after it
const random = (min, max) => min + Math.random() * (max - min);

const SEMITONES = { C: 0, D: 2, E: 4, F: 5, G: 7, A: 9, B: 11 };

/** The frequency of a note such as "D3", "Bb2" or "C#4". */
export function frequency(note) {
  const [, letter, sign, octave] = /^([A-G])([#b]?)(\d)$/.exec(note);
  const semitone = SEMITONES[letter] + (sign === '#' ? 1 : sign === 'b' ? -1 : 0) + 12 * (Number(octave) + 1);
  return 440 * 2 ** ((semitone - 69) / 12);
}

let noiseBuffer = null;
function getNoise() {
  if (noiseBuffer) return noiseBuffer;
  noiseBuffer = new AudioBuffer({ length: 44100 * 3, sampleRate: 44100 });
  const data = noiseBuffer.getChannelData(0);
  for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
  return noiseBuffer;
}

const rooms = new Map(); // the echo of an open field with hills around it, in mono and in stereo
function getRoom(sampleRate, numberOfChannels) {
  if (rooms.has(numberOfChannels)) return rooms.get(numberOfChannels);
  const length = Math.round(sampleRate * 1.8);
  const room = new AudioBuffer({ length, sampleRate, numberOfChannels });
  for (let channel = 0; channel < numberOfChannels; channel++) {
    const data = room.getChannelData(channel);
    let smooth = 0;
    for (let i = 0; i < length; i++) {
      const time = i / length;
      smooth += (Math.random() * 2 - 1 - smooth) * (0.65 - 0.5 * time); // the end sounds duller
      data[i] = smooth * (1 - time) * Math.exp(-4.5 * time) * Math.min(1, i / (sampleRate * 0.008));
    }
  }
  rooms.set(numberOfChannels, room);
  return room;
}

const curves = new Map();
function getDriveCurve(amount) {
  if (!curves.has(amount)) {
    curves.set(amount, Float32Array.from({ length: 1025 }, (_, i) => Math.tanh((i / 512 - 1) * amount) / Math.tanh(amount)));
  }
  return curves.get(amount);
}

/** Adds the echo to everything that is connected to it. */
export function createRoom(context, output) {
  const room = context.createConvolver();
  room.buffer = getRoom(context.sampleRate, output.channelCount);
  room.connect(output);
  return room;
}

/** Rounds off the peaks: that sounds rougher and louder. */
export function createDrive(context, amount) {
  const shaper = context.createWaveShaper();
  shaper.curve = getDriveCurve(amount);
  return shaper;
}

/**
 * Everything that can make a sound in the given offline audio context.
 * The sounds go to "output", and partly to "room" for the echo.
 */
export function createSynth(context, output, room) {
  // Making thousands of audio nodes at once would make the game stutter, so render() does it bit by bit
  const work = [];
  const later = play => options => { work.push(() => play(options)); };

  /** Makes a gain that opens and closes, and sends it to the output and partly to the room. */
  function voice({ at, attack, hold = 0, decay, gain, echo = 0.2, pan = 0, drive = 0 }) {
    const level = context.createGain();
    level.gain.setValueAtTime(SILENCE, at);
    level.gain.exponentialRampToValueAtTime(gain, at + attack);
    level.gain.setValueAtTime(gain, at + attack + hold);
    level.gain.exponentialRampToValueAtTime(SILENCE, at + attack + hold + decay);

    let last = level;
    if (drive > 0) {
      const shaper = createDrive(context, drive);
      shaper.oversample = '2x';
      last = last.connect(shaper);
    }
    if (pan !== 0) {
      const panner = context.createStereoPanner();
      panner.pan.value = pan;
      last = last.connect(panner);
    }
    last.connect(output);
    if (echo > 0) {
      const send = context.createGain();
      send.gain.value = echo;
      last.connect(send).connect(room);
    }
    return { input: level, end: at + attack + hold + decay };
  }

  function createFilter(type, value, q = 0.7) {
    const filter = context.createBiquadFilter();
    filter.type = type;
    filter.frequency.value = value;
    filter.Q.value = q;
    return filter;
  }

  function playNoise(destination, at, end) {
    const source = context.createBufferSource();
    source.buffer = getNoise();
    source.loop = true;
    source.connect(destination);
    source.start(at, random(0, 2.5));
    source.stop(end);
  }

  function playWave(destination, shape, hertz, at, end, detune = 0) {
    const oscillator = context.createOscillator();
    oscillator.type = shape;
    oscillator.frequency.setValueAtTime(hertz, at);
    oscillator.detune.value = detune;
    oscillator.connect(destination);
    oscillator.start(at);
    oscillator.stop(end);
    return oscillator;
  }

  function addVibrato(oscillators, at, end, cents, speed) {
    const depth = context.createGain();
    depth.gain.setValueAtTime(0, at);
    depth.gain.linearRampToValueAtTime(cents, at + 0.5);
    playWave(depth, 'sine', speed, at, end);
    for (const oscillator of oscillators) depth.connect(oscillator.detune);
  }

  // --- Building blocks ---

  /** Filtered noise; the filter moves from one frequency to another. */
  const noise = later(({ at = 0, type = 'lowpass', from, to = from, q, attack = 0.001, hold, decay, gain = 1, ...rest }) => {
    const { input, end } = voice({ at, attack, hold, decay, gain, ...rest });
    const filter = createFilter(type, from, q);
    filter.frequency.setValueAtTime(from, at);
    filter.frequency.exponentialRampToValueAtTime(to, end);
    filter.connect(input);
    playNoise(filter, at, end);
  });

  const tone = later(({ at = 0, shape = 'sine', from, to = from, glide, attack = 0.002, hold, decay, gain = 1, detune = 0, cutoff, ...rest }) => {
    const { input, end } = voice({ at, attack, hold, decay, gain, ...rest });
    let destination = input;
    if (cutoff) {
      destination = createFilter('lowpass', cutoff);
      destination.connect(input);
    }
    const oscillator = playWave(destination, shape, from, at, end, detune);
    oscillator.frequency.exponentialRampToValueAtTime(to, glide ? at + glide : end);
  });

  /** Something hard that is hit: tones that do not fit together, of which the high ones fade first. */
  function metal({ at = 0, pitch, ratios = [1, 1.51, 2.32, 2.76, 3.89, 5.43], decay, gain = 1, ...rest }) {
    ratios.forEach((ratio, i) => tone({
      at, from: pitch * ratio * random(0.99, 1.01), decay: decay / (1 + i * 0.35), gain: gain / (1 + i * 0.7), attack: 0.001, ...rest
    }));
  }

  /** Bits and pieces that come down after an explosion. */
  function debris({ at = 0, length, count, from = 900, to = 4500, gain = 0.2 }) {
    for (let i = 0; i < count; i++) {
      const share = (i + Math.random()) / count;
      noise({ at: at + share * length, type: 'bandpass', from: random(from, to), q: 3, decay: random(0.02, 0.07), gain: gain * random(0.3, 1) * (1 - share * 0.7), echo: 0.3 });
    }
  }

  function explosion({ at = 0, size = 1, gain = 1 }) {
    noise({ at, type: 'highpass', from: 1800, decay: 0.05, gain: 0.7 * gain });
    noise({ at, from: 6000, to: 240, attack: 0.004, decay: 0.9 * size, gain: 1.3 * gain, drive: 3.5, echo: 0.45 });
    noise({ at: at + 0.03, from: 420, to: 60, attack: 0.03, decay: 1.2 * size, gain: 0.9 * gain, echo: 0.3 });
    tone({ at, from: 130, to: 30, glide: 0.45 * size, attack: 0.004, hold: 0.04, decay: 0.75 * size, gain: 0.95 * gain, drive: 2.2, echo: 0.1 });
  }

  // --- Orchestra ---

  const brass = later(({ at = 0, note, length, gain = 0.3, bright = 1, echo = 0.35, pan }) => {
    const hertz = frequency(note);
    const release = 0.14, attack = 0.045;
    const { input, end } = voice({ at, attack, hold: Math.max(0.01, length - attack - release), decay: release * 2, gain, echo, pan, drive: 1.4 });
    const filter = createFilter('lowpass', hertz, 0.9);
    filter.frequency.setValueAtTime(hertz * 1.2, at);
    filter.frequency.exponentialRampToValueAtTime(hertz * (4 + 6 * bright), at + 0.08);
    filter.frequency.exponentialRampToValueAtTime(hertz * (3 + 3.5 * bright), at + 0.35);
    filter.connect(input);
    const players = [-8, 0, 7].map(detune => playWave(filter, 'sawtooth', hertz, at, end, detune + random(-2, 2)));
    if (length > 0.8) addVibrato(players, at + 0.25, end, 9, 5.3);
  });

  /** Short strokes of cellos and basses. */
  const strings = later(({ at = 0, note, length = 0.16, gain = 0.3, echo = 0.2, pan }) => {
    const hertz = frequency(note);
    const { input, end } = voice({ at, attack: 0.01, hold: length * 0.3, decay: length, gain, echo, pan });
    const filter = createFilter('lowpass', 700 + hertz * 5, 1.1);
    filter.frequency.setValueAtTime(2200 + hertz * 8, at);
    filter.frequency.exponentialRampToValueAtTime(800 + hertz * 3, end);
    filter.connect(input);
    for (const detune of [-10, 9]) playWave(filter, 'sawtooth', hertz, at, end, detune);
    noise({ at, type: 'bandpass', from: 2600, q: 1.2, decay: 0.025, gain: gain * 0.35, echo: 0, pan }); // the bow
  });

  /** Violins that tremble; good for tension. */
  const tremolo = later(({ at = 0, note, length, gain = 0.1, echo = 0.4, pan }) => {
    const hertz = frequency(note);
    const { input, end } = voice({ at, attack: 0.25, hold: Math.max(0.01, length - 0.35), decay: 0.3, gain, echo, pan });
    const shake = context.createGain();
    shake.gain.value = 0.6;
    const depth = context.createGain();
    depth.gain.value = 0.4;
    playWave(depth, 'triangle', 13, at, end);
    depth.connect(shake.gain);
    const filter = createFilter('lowpass', 3400);
    filter.connect(shake).connect(input);
    for (const detune of [-12, 1, 11]) playWave(filter, 'sawtooth', hertz, at, end, detune);
  });

  /** Low voices that sing "ah": the vowel comes from the bandpass filters. */
  const choir = later(({ at = 0, note, length, gain = 0.3, echo = 0.5, pan }) => {
    const hertz = frequency(note);
    const { input, end } = voice({ at, attack: 0.16, hold: Math.max(0.01, length - 0.3), decay: 0.4, gain, echo, pan });
    const formants = [[620, 4, 2.6], [1080, 6, 1.7], [2600, 8, 0.8]].map(([center, q, level]) => {
      const share = context.createGain();
      share.gain.value = level;
      const filter = createFilter('bandpass', center, q);
      filter.connect(share).connect(input);
      return filter;
    });
    const singers = [-14, -3, 5, 13].map(detune => {
      const mouth = context.createGain();
      formants.forEach(filter => mouth.connect(filter));
      return playWave(mouth, 'sawtooth', hertz, at, end, detune);
    });
    addVibrato(singers, at, end, 14, 5.6);
  });

  function snare({ at = 0, gain = 0.4, pan }) {
    noise({ at, type: 'highpass', from: 1300, decay: 0.17, gain: gain * 2, echo: 0.22, pan });
    noise({ at, type: 'bandpass', from: 3400, q: 0.8, decay: 0.09, gain: gain * 2, echo: 0.1, pan });
    tone({ at, shape: 'triangle', from: 330, to: 195, glide: 0.03, attack: 0.001, decay: 0.11, gain: gain * 1.9, echo: 0.1, pan });
  }

  /** A roll that gets louder. */
  function snareRoll({ at = 0, length, from = 0.08, to = 0.4, speed = 24, pan }) {
    const count = Math.round(length * speed);
    for (let i = 0; i < count; i++) snare({ at: at + i / speed, gain: (from + (to - from) * i / count) * random(0.85, 1.1), pan });
  }

  /** A big war drum. */
  function drum({ at = 0, pitch = 56, gain = 0.9, pan }) {
    tone({ at, from: pitch * 2.1, to: pitch, glide: 0.06, attack: 0.002, hold: 0.03, decay: 0.36, gain: gain * 0.62, drive: 2, echo: 0.25, pan });
    // The slap of the sticks and the skin; without it a small speaker would not let you hear anything
    noise({ at, type: 'bandpass', from: 1400, to: 450, q: 0.8, decay: 0.11, gain: gain * 1.5, echo: 0.35, pan });
    tone({ at, shape: 'triangle', from: pitch * 8, to: pitch * 5, glide: 0.05, attack: 0.001, decay: 0.13, gain: gain * 0.5, echo: 0.3, pan });
  }

  function timpani({ at = 0, note, gain = 0.6 }) {
    const hertz = frequency(note);
    [1, 1.5, 1.99, 2.44].forEach((ratio, i) => tone({ at, from: hertz * ratio * 1.03, to: hertz * ratio, glide: 0.05, decay: 1.3 / (1 + i * 0.6), gain: gain / (1 + i * 1.6), echo: 0.35 }));
    noise({ at, from: 1500, to: 300, decay: 0.09, gain, echo: 0.3 });
  }

  /** A crash; with a long attack it swells up instead. */
  function cymbal({ at = 0, attack = 0.002, decay = 1.6, gain = 0.25, pan }) {
    noise({ at, type: 'highpass', from: 5200, to: 7500, attack, decay, gain, echo: 0.25, pan });
    noise({ at, type: 'bandpass', from: 3400, q: 2.5, attack, decay: decay * 0.5, gain: gain * 0.6, echo: 0.2, pan });
  }

  function bell({ at = 0, note, length = 0.6, gain = 0.3, echo = 0.35 }) {
    const hertz = frequency(note);
    [1, 2, 3.01, 4.17].forEach((ratio, i) => tone({ at, from: hertz * ratio, attack: 0.003, decay: length / (1 + i * 0.6), gain: gain / (1 + i * 1.5), echo }));
  }

  /** Records everything that was played. */
  async function render() {
    let start = performance.now();
    for (const play of work) {
      play();
      if (performance.now() - start < WORK_TIME) continue;
      await new Promise(resolve => setTimeout(resolve, REST_TIME));
      start = performance.now();
    }
    return context.startRendering();
  }

  return { noise, tone, metal, debris, explosion, brass, strings, tremolo, choir, snare, snareRoll, drum, timpani, cymbal, bell, render };
}

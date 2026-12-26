// The march that plays while the player fights a boss: war drums, a snare drum, strings and brass in D minor.
// It consists of two layers. The second one is added when the boss gets angry.
import { createDrive, createRoom, createSynth } from './synth.js';

const SAMPLE_RATE = 32000;
const BEAT = 60 / 134;
const BAR_LENGTH = Math.round(4 * BEAT * SAMPLE_RATE); // in samples, so the repetition is exact
const INTRO_BARS = 2;
const TAIL = 2; // seconds; no note lasts longer after the end of its bar
const SATURATION = 2.4;
// The highest peak of each layer before the saturation, and how loud it becomes
const MIX = { march: { peak: 2.1, level: 0.8 }, anger: { peak: 1.05, level: 0.55 } };

// Per bar: the bass note, the third, the fifth and the chord for the brass and the choir
const Dm = ['D2', 'F2', 'A2', ['D3', 'F3', 'A3']];
const Gm = ['G2', 'Bb2', 'D3', ['D3', 'G3', 'Bb3']];
const Bb = ['Bb1', 'D2', 'F2', ['D3', 'F3', 'Bb3']];
const C = ['C2', 'E2', 'G2', ['E3', 'G3', 'C4']];
const F = ['F2', 'A2', 'C3', ['F3', 'A3', 'C4']];
const Eb = ['Eb2', 'G2', 'Bb2', ['Eb3', 'G3', 'Bb3']];
const A = ['A1', 'C#2', 'E2', ['C#3', 'E3', 'A3']];

const CHORDS = [
  Dm, Dm, Bb, A, Dm, Gm, C, A, // the theme
  Dm, F, Gm, A, Bb, C, Eb, A // the answer, which climbs until it starts again
];

// Per bar: beat, note and length in beats
const THEME = [
  [[0, 'D4', 1.5], [1.5, 'D4', 0.5], [2, 'F4', 1], [3, 'A4', 1]],
  [[0, 'G4', 1], [1, 'F4', 0.5], [1.5, 'E4', 0.5], [2, 'D4', 2]],
  [[0, 'D4', 1.5], [1.5, 'D4', 0.5], [2, 'F4', 1], [3, 'Bb4', 1]],
  [[0, 'A4', 3]],
  [[0, 'A4', 1.5], [1.5, 'A4', 0.5], [2, 'D5', 1], [3, 'A4', 1]],
  [[0, 'Bb4', 1], [1, 'A4', 0.5], [1.5, 'G4', 0.5], [2, 'D4', 2]],
  [[0, 'E4', 1.5], [1.5, 'E4', 0.5], [2, 'G4', 1], [3, 'E4', 1]],
  [[0, 'E4', 1], [1, 'C#4', 1], [2, 'A3', 2]],

  [[0, 'D3', 1], [1, 'F3', 0.5], [1.5, 'E3', 0.5], [2, 'D3', 1], [3, 'A2', 1]],
  [[0, 'F3', 1], [1, 'A3', 0.5], [1.5, 'G3', 0.5], [2, 'F3', 1], [3, 'C3', 1]],
  [[0, 'G3', 1], [1, 'Bb3', 0.5], [1.5, 'A3', 0.5], [2, 'G3', 1], [3, 'D3', 1]],
  [[0, 'A3', 1], [1, 'C#4', 0.5], [1.5, 'B3', 0.5], [2, 'A3', 2]],
  [[0, 'Bb3', 1.5], [1.5, 'D4', 0.5], [2, 'F4', 2]],
  [[0, 'C4', 1.5], [1.5, 'E4', 0.5], [2, 'G4', 2]],
  [[0, 'Eb4', 1], [1, 'G4', 1], [2, 'Bb4', 2]],
  [[0, 'A4', 2], [2, 'C#4', 1], [3, 'E4', 1]]
];

// Sixteenth notes: how hard each of them is played
const SNARE = [1, 0, 0, 0.35, 0.8, 0, 0.35, 0.4, 1, 0, 0, 0.35, 0.8, 0.35, 0.45, 0.55];
const DRUM = [1, 0, 0, 0, 0, 0, 0.7, 0, 0.9, 0, 0, 0, 0, 0, 0.6, 0];
const ANGRY_DRUM = [0, 0, 0.5, 0.6, 0.9, 0, 0, 0.5, 0, 0, 0.5, 0.6, 0.9, 0, 0, 0.7];
// And which note of the chord the strings play: root, third, fifth or nothing
const GALLOP = 'r.rrr.rrr.rrf.t.';

const LOOP_START = INTRO_BARS * BAR_LENGTH;
const LENGTH = LOOP_START + CHORDS.length * BAR_LENGTH;

const at = step => step * BEAT / 4;
const lower = note => note.replace(/\d/, octave => octave - 1);
const higher = note => note.replace(/\d/, octave => Number(octave) + 1);

function forEachStep(pattern, play) {
  [...pattern].forEach((value, step) => { if (value && value !== '.') play(value, at(step)); });
}

const LAYERS = {
  march(synth, bar) {
    if (bar < INTRO_BARS) {
      playIntro(synth, bar);
      return;
    }
    const position = bar - INTRO_BARS, [root, third, fifth, chord] = CHORDS[position];
    const isLastOfFour = position % 4 === 3;

    forEachStep(DRUM, (force, time) => synth.drum({ at: time, gain: 0.8 * force }));
    forEachStep(isLastOfFour ? SNARE.slice(0, 8) : SNARE, (force, time) => {
      synth.snare({ at: time, gain: 0.4 * force, pan: 0.12 });
      if (force === 1) synth.snare({ at: time + 0.028, gain: 0.18, pan: 0.12 }); // a flam
    });
    if (isLastOfFour) synth.snareRoll({ at: at(8), length: 2 * BEAT, from: 0.09, to: 0.4, pan: 0.12 });
    if (position % 4 === 0) {
      synth.timpani({ note: root, gain: 0.5 });
      synth.cymbal({ gain: position % 8 === 0 ? 0.36 : 0.2, pan: -0.2 });
    }

    const notes = { r: root, t: third, f: fifth };
    forEachStep(GALLOP, (name, time) => {
      synth.strings({ at: time, note: notes[name], gain: 0.34, pan: -0.25 });
      synth.strings({ at: time, note: higher(notes[name]), gain: 0.2, pan: 0.3 });
    });

    // Horns, and trombones an octave below them
    for (const [beat, note, length] of THEME[position]) {
      synth.brass({ at: beat * BEAT, note, length: length * BEAT * 0.92, gain: 0.2, pan: -0.15 });
      if (note.at(-1) > '3') synth.brass({ at: beat * BEAT, note: lower(note), length: length * BEAT * 0.92, gain: 0.13, bright: 0.7, pan: 0.2 });
    }
    synth.brass({ note: root, length: 3.6 * BEAT, gain: 0.1, bright: 0.8 });
    if (position >= 8) chord.forEach((note, i) => synth.choir({ note, length: 3.8 * BEAT, gain: 0.13, pan: (i - 1) * 0.5 }));
  },

  /** Faster strings, more drums, an anvil and trumpets. */
  anger(synth, bar) {
    if (bar < INTRO_BARS) return;
    const position = bar - INTRO_BARS, [root, , fifth, chord] = CHORDS[position];

    forEachStep(ANGRY_DRUM, (force, time) => synth.drum({ at: time, pitch: 78, gain: 0.55 * force, pan: time < 2 * BEAT ? -0.35 : 0.35 }));
    for (const beat of [1, 3]) synth.metal({ at: beat * BEAT, pitch: 540, decay: 0.32, gain: 0.26, echo: 0.35, pan: 0.4 });
    for (let step = 0; step < 16; step++) {
      const note = step % 4 === 3 ? fifth : root;
      synth.strings({ at: at(step), note: higher(higher(note)), length: 0.09, gain: step % 4 === 0 ? 0.2 : 0.12, pan: 0.45 });
    }
    synth.tremolo({ note: higher(chord[2]), length: 4 * BEAT, gain: 0.055, pan: -0.4 });
    synth.tremolo({ note: higher(chord[0]), length: 4 * BEAT, gain: 0.05, pan: 0.4 });

    // Trumpets answer on the off-beats
    const stabs = position % 2 === 0 ? [[2.5, 0.2], [3, 0.2], [3.5, 0.3]] : [[0.5, 0.2], [1.5, 0.2], [3.5, 0.3]];
    for (const [beat, length] of stabs) {
      chord.forEach((note, i) => synth.brass({ at: beat * BEAT, note: higher(note), length: length * BEAT * 1.6, gain: 0.1, bright: 1.5, pan: (i - 1) * 0.3 }));
    }
    if (position % 8 === 7) synth.cymbal({ at: 2 * BEAT, attack: 1.9 * BEAT, decay: 0.1, gain: 0.22 });
  }
};

/** Drums that come closer, and a low D that swells. */
function playIntro(synth, bar) {
  if (bar === 0) {
    synth.timpani({ note: 'D2', gain: 0.7 });
    synth.brass({ note: 'D2', length: 7.6 * BEAT, gain: 0.26, bright: 0.5 });
    synth.tremolo({ note: 'D4', length: 7.6 * BEAT, gain: 0.05, pan: -0.3 });
    synth.tremolo({ note: 'Eb4', length: 7.6 * BEAT, gain: 0.035, pan: 0.3 });
  }
  forEachStep(DRUM, (force, time) => synth.drum({ at: time, gain: (0.55 + 0.25 * bar) * force }));
  if (bar === 0) return;
  synth.snareRoll({ length: 4 * BEAT, from: 0.03, to: 0.32, pan: 0.12 });
  synth.cymbal({ at: 2 * BEAT, attack: 1.9 * BEAT, decay: 0.1, gain: 0.2 });
}

/** Records both layers in the background, while the game goes on. */
export async function recordMusic() {
  const layers = {};
  for (const [name, play] of Object.entries(LAYERS)) layers[name] = await finish(await recordBars(play), MIX[name]);
  return { ...layers, loopStart: LOOP_START / SAMPLE_RATE, loopEnd: LENGTH / SAMPLE_RATE };
}

/**
 * Records a layer bar by bar. The result has four channels: the sound in stereo and what goes to the echo in stereo.
 * What still sounds at the end of the last bar is added to the start of the part that is repeated.
 */
async function recordBars(play) {
  const layer = new AudioBuffer({ length: LENGTH, sampleRate: SAMPLE_RATE, numberOfChannels: 4 });
  for (let start = 0; start < LENGTH; start += BAR_LENGTH) {
    const context = new OfflineAudioContext(4, BAR_LENGTH + Math.round(TAIL * SAMPLE_RATE), SAMPLE_RATE);
    const merger = context.createChannelMerger(4);
    merger.connect(context.destination);
    const synth = createSynth(context, createStereoInput(merger, 0), createStereoInput(merger, 2));
    play(synth, start / BAR_LENGTH);
    const recording = await synth.render();
    for (let channel = 0; channel < 4; channel++) {
      addBar(layer.getChannelData(channel), recording.getChannelData(channel), start);
    }
  }
  return layer;
}

/** Something to connect to, which ends up in two channels of the merger. */
function createStereoInput(merger, firstChannel) {
  const input = new GainNode(merger.context, { channelCount: 2, channelCountMode: 'explicit' });
  const splitter = merger.context.createChannelSplitter(2);
  input.connect(splitter);
  for (const side of [0, 1]) splitter.connect(merger, side, firstChannel + side);
  return input;
}

function addBar(target, source, start) {
  for (let i = 0; i < source.length; i++) {
    let position = start + i;
    if (start < LOOP_START && position >= LOOP_START) return; // otherwise the intro would come back in every repetition
    if (position >= LENGTH) position -= LENGTH - LOOP_START;
    target[position] += source[i];
  }
}

/** Adds the echo and presses the peaks of the drums together, so the rest can be louder. */
async function finish(layer, { peak, level }) {
  // The repeated part is played twice: the second time it starts with the echo of its own end
  const context = new OfflineAudioContext(2, 2 * LENGTH - LOOP_START, SAMPLE_RATE);
  const volume = new GainNode(context, { gain: 1 / peak });
  volume.connect(createDrive(context, SATURATION)).connect(new GainNode(context, { gain: level })).connect(context.destination);

  const source = new AudioBufferSourceNode(context, { buffer: layer, loop: true, loopStart: LOOP_START / SAMPLE_RATE, loopEnd: LENGTH / SAMPLE_RATE });
  const splitter = context.createChannelSplitter(4);
  source.connect(splitter);
  [volume, createRoom(context, volume)].forEach((destination, i) => {
    const merger = context.createChannelMerger(2);
    for (const side of [0, 1]) splitter.connect(merger, 2 * i + side, side);
    merger.connect(destination);
  });
  source.start();

  const recording = await context.startRendering();
  const result = new AudioBuffer({ length: LENGTH, sampleRate: SAMPLE_RATE, numberOfChannels: 2 });
  for (const channel of [0, 1]) {
    const data = recording.getChannelData(channel);
    result.copyToChannel(data.subarray(0, LOOP_START), channel);
    result.copyToChannel(data.subarray(LENGTH), channel, LOOP_START);
  }
  return result;
}

/** Plays the recorded music and keeps track of the position, so it can go on after a pause. */
export function createMusicPlayer(context, output) {
  let recording = null;
  let playing = null;
  let position = 0;

  function start(isAngry) {
    const { march, anger, loopStart, loopEnd } = recording;
    const time = context.currentTime + 0.02;
    const volume = context.createGain();
    volume.gain.setValueAtTime(0, time);
    volume.gain.linearRampToValueAtTime(1, time + (position > 0 ? 0.3 : 0.01));
    volume.connect(output);
    const angerVolume = context.createGain();
    angerVolume.gain.value = isAngry ? 1 : 0;
    angerVolume.connect(volume);

    const sources = [[march, volume], [anger, angerVolume]].map(([buffer, destination]) => {
      const source = context.createBufferSource();
      Object.assign(source, { buffer, loop: true, loopStart, loopEnd });
      source.connect(destination);
      source.start(time, position);
      return source;
    });
    playing = { sources, volume, angerVolume, isAngry, startedAt: time - position };
  }

  /** Stops within "fade" seconds. */
  function stop(fade, isPause = false) {
    if (!playing) {
      if (!isPause) position = 0;
      return;
    }
    const { sources, volume, startedAt } = playing, time = context.currentTime;
    const { loopStart, loopEnd } = recording;
    const played = time - startedAt;
    position = !isPause ? 0 : played < loopEnd ? Math.max(0, played) : loopStart + (played - loopStart) % (loopEnd - loopStart);
    volume.gain.cancelScheduledValues(time);
    volume.gain.setTargetAtTime(0, time, fade / 4);
    sources.forEach(source => source.stop(time + fade * 1.5));
    playing = null;
  }

  function play(isAngry) {
    if (!recording) return; // it starts as soon as it is ready
    if (!playing) start(isAngry);
    if (playing.isAngry === isAngry) return;
    playing.isAngry = isAngry;
    playing.angerVolume.gain.setTargetAtTime(isAngry ? 1 : 0, context.currentTime, 0.5);
  }

  return {
    load(newRecording) { recording = newRecording; },
    play,
    pause: () => stop(0.15, true),
    stop,
    get isReady() { return recording !== null; },
    get isPlaying() { return playing !== null; },
    get isAngry() { return playing?.isAngry ?? false; }
  };
}

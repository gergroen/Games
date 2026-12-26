// What every game event sounds like. The sounds are made once, when the page opens, and then only played back.
import { createRoom, createSynth } from './synth.js';

const SAMPLE_RATE = 44100;
const FADE_OUT = 0.03;

/**
 * They are made in this order, so what you hear first comes first.
 *
 * length: in seconds, including the echo.
 * level: how loud it is; every recording is first made equally loud.
 * variants: how many different versions there are, so a sound that is often heard does not get boring.
 * gap: the shortest time between two of these sounds; otherwise a volley would become one loud noise.
 */
export const SOUNDS = {
  WaveStart: {
    length: 2, level: 0.32, variants: 1,
    make(synth) {
      synth.snareRoll({ length: 0.42, from: 0.05, to: 0.3 });
      synth.drum({ at: 0.44, gain: 0.45 });
      synth.snare({ at: 0.44, gain: 0.4 });
      playNotes(synth, 'brass', [[0.44, 'D3', 0.2], [0.66, 'D3', 0.12], [0.8, 'A3', 0.6]], 0.3);
      playNotes(synth, 'brass', [[0.44, 'D2', 0.2], [0.66, 'D2', 0.12], [0.8, 'D2', 0.6]], 0.22);
    }
  },

  // --- Shooting ---
  PlayerFire: {
    length: 0.6, level: 0.36, variants: 5, gap: 0.04,
    make(synth) {
      synth.noise({ type: 'highpass', from: 2400, decay: 0.025, gain: 0.6, echo: 0.1 });
      synth.noise({ from: 5000, to: 600, decay: 0.18, gain: 1.1, drive: 3, echo: 0.3 });
      synth.tone({ from: 260, to: 52, glide: 0.1, hold: 0.01, decay: 0.15, gain: 0.9, drive: 2.5, echo: 0.1 });
      synth.metal({ at: 0.07, pitch: 640, decay: 0.05, gain: 0.05 }); // the breech
    }
  },
  EnemyFire: {
    length: 0.6, level: 0.32, variants: 4, gap: 0.04,
    make(synth) {
      synth.noise({ from: 2600, to: 450, decay: 0.2, gain: 1.2, drive: 2.5, echo: 0.45 });
      synth.tone({ from: 170, to: 45, glide: 0.1, decay: 0.17, gain: 0.75, drive: 2.2, echo: 0.2 });
    }
  },
  MissileFire: {
    length: 1.4, level: 0.4, variants: 2, gap: 0.05,
    make(synth) {
      synth.noise({ from: 3000, to: 300, decay: 0.12, gain: 0.8, drive: 2 });
      synth.noise({ at: 0.03, type: 'bandpass', from: 700, to: 3400, q: 0.9, attack: 0.09, hold: 0.12, decay: 0.85, gain: 0.8, echo: 0.35 });
      synth.noise({ at: 0.03, from: 500, to: 160, attack: 0.05, hold: 0.2, decay: 0.7, gain: 0.8, drive: 2 });
      synth.tone({ at: 0.02, shape: 'sawtooth', from: 95, to: 240, attack: 0.04, decay: 0.6, gain: 0.2, cutoff: 900 });
    }
  },
  DroneFire: {
    length: 0.22, level: 0.2, variants: 3, gap: 0.05,
    make(synth) {
      synth.noise({ type: 'bandpass', from: 3200, to: 1500, q: 1.2, decay: 0.05, gain: 0.9 });
      synth.tone({ shape: 'square', from: 1300, to: 420, glide: 0.05, decay: 0.06, gain: 0.3, cutoff: 3000 });
    }
  },
  JetFire: {
    length: 0.3, level: 0.32, variants: 4, gap: 0.045,
    make(synth) {
      synth.noise({ from: 5200, to: 700, decay: 0.07, gain: 0.9, drive: 3, echo: 0.35 });
      synth.tone({ shape: 'triangle', from: 190, to: 75, decay: 0.07, gain: 0.9, drive: 2 });
    }
  },
  MineLaid: {
    length: 0.75, level: 0.24, variants: 1,
    make(synth) {
      synth.metal({ pitch: 310, decay: 0.09, gain: 0.5 });
      synth.noise({ from: 700, to: 150, decay: 0.09, gain: 0.8 });
      synth.metal({ at: 0.13, pitch: 420, decay: 0.07, gain: 0.35 });
      synth.tone({ at: 0.38, shape: 'square', from: 1560, attack: 0.004, hold: 0.05, decay: 0.03, gain: 0.12, cutoff: 3200 });
    }
  },

  // --- Hits ---
  Hit: {
    length: 0.45, level: 0.36, variants: 4, gap: 0.04,
    make(synth) {
      synth.noise({ type: 'highpass', from: 3000, decay: 0.04, gain: 0.6 });
      synth.noise({ from: 1500, to: 220, decay: 0.09, gain: 0.7, drive: 2 });
      synth.metal({ pitch: 380, decay: 0.16, gain: 0.4 });
    }
  },
  ArmorHit: {
    length: 0.9, level: 0.36, variants: 3, gap: 0.05,
    make(synth) {
      synth.noise({ type: 'highpass', from: 4000, decay: 0.02, gain: 0.7 });
      synth.metal({ pitch: 1150, decay: 0.4, gain: 0.35 });
      synth.tone({ at: 0.03, shape: 'triangle', from: 3300, to: 1100, attack: 0.01, decay: 0.38, gain: 0.22, echo: 0.6 }); // the shell bounces off
    }
  },
  WallHit: {
    length: 0.5, level: 0.25, variants: 4, gap: 0.05,
    make(synth) {
      synth.noise({ from: 1700, to: 180, decay: 0.12, gain: 1, drive: 2, echo: 0.3 });
      synth.tone({ from: 130, to: 60, decay: 0.09, gain: 0.6 });
      synth.debris({ at: 0.05, length: 0.25, count: 7, from: 700, to: 2600, gain: 0.35 });
    }
  },
  PlayerHit: {
    length: 1.1, level: 0.55, variants: 3, gap: 0.08,
    make(synth) {
      synth.noise({ from: 4500, to: 380, decay: 0.28, gain: 1.2, drive: 3 });
      synth.tone({ from: 140, to: 40, glide: 0.18, hold: 0.02, decay: 0.3, gain: 0.85, drive: 2.5 });
      synth.metal({ pitch: 230, decay: 0.7, gain: 0.6, echo: 0.3 }); // the hull rings
      synth.debris({ at: 0.08, length: 0.35, count: 6, gain: 0.18 });
    }
  },

  // --- Explosions ---
  Explosion: {
    length: 2.2, level: 0.6, variants: 3, gap: 0.06,
    make(synth) {
      synth.explosion({ size: 1 });
      synth.debris({ at: 0.18, length: 0.9, count: 18 });
    }
  },
  Kill: {
    length: 2.2, level: 0.52, variants: 3, gap: 0.06,
    make(synth) {
      synth.explosion({ size: 0.8 });
      synth.metal({ at: 0.02, pitch: 210, decay: 0.5, gain: 0.3 });
      synth.metal({ at: random(0.35, 0.5), pitch: 460, decay: 0.22, gain: 0.14 }); // a hatch comes down
      synth.debris({ at: 0.15, length: 1, count: 20, from: 1200, to: 6000, gain: 0.24 });
    }
  },
  BossKill: {
    length: 4.6, level: 0.85, variants: 1,
    make(synth) {
      synth.explosion({ size: 1, gain: 0.7 });
      synth.explosion({ at: 0.32, size: 0.7, gain: 0.55 });
      synth.explosion({ at: 0.62, size: 0.8, gain: 0.65 });
      synth.explosion({ at: 1.05, size: 2, gain: 1.1 });
      synth.metal({ at: 1.08, pitch: 92, decay: 2.2, gain: 0.35, echo: 0.5 });
      synth.debris({ at: 1.4, length: 2.2, count: 40, from: 600, to: 5000, gain: 0.3 });
    }
  },

  // --- Announcements ---
  Airstrike: {
    length: 5.6, level: 0.4, variants: 1,
    make(synth) {
      radio(synth, 0, [1180, 1180, 1570]);
      // Three jets come closer, are overhead after about two seconds and fly away again
      for (const [i, peak] of [2.0, 2.15, 2.3].entries()) {
        const attack = peak - 0.3, decay = 2.9;
        synth.noise({ at: 0.3, type: 'bandpass', from: 620 + i * 90, to: 300, q: 0.6, attack, decay, gain: 0.7, drive: 2, echo: 0.4 });
        synth.noise({ at: 0.3, type: 'highpass', from: 2600, to: 1500, attack: attack + 0.05, decay: 1.1, gain: 0.35, echo: 0.3 });
        synth.tone({ at: 0.3, shape: 'sawtooth', from: 1500 + i * 60, to: 620 + i * 25, glide: peak + 0.4, attack, decay: 1.4, gain: 0.06, cutoff: 2400, echo: 0.4 });
      }
      synth.noise({ at: 0.5, from: 130, to: 60, attack: 1.7, decay: 3, gain: 1, drive: 2 });
    }
  },
  Reinforcement: {
    length: 0.9, level: 0.12, variants: 1, gap: 0.2,
    make(synth) {
      radio(synth, 0, [740, 990]);
    }
  },
  BossWarning: {
    length: 1.2, level: 0.26, variants: 1,
    make(synth) {
      for (const at of [0, 0.32, 0.64]) {
        for (const detune of [-14, 14]) synth.tone({ at, shape: 'sawtooth', from: 330, to: 620, glide: 0.2, attack: 0.02, hold: 0.16, decay: 0.1, gain: 0.4, cutoff: 2300, detune, drive: 2, echo: 0.3 });
      }
    }
  },
  BossStart: {
    length: 4.6, level: 0.36, variants: 1,
    make(synth) {
      synth.explosion({ size: 1.5, gain: 0.7 });
      // An air-raid siren
      for (const [hertz, gain] of [[415, 0.2], [518, 0.15]]) {
        for (const detune of [-6, 6]) {
          synth.tone({ at: 0.15, shape: 'sawtooth', from: hertz * 0.45, to: hertz, glide: 1.5, attack: 0.5, hold: 1.5, decay: 1.9, gain, cutoff: 1500, detune, echo: 0.6 });
        }
      }
    }
  },
  WaveCleared: {
    length: 2.8, level: 0.32, variants: 1,
    make(synth) {
      playNotes(synth, 'brass', [[0, 'D4', 0.16], [0.18, 'D4', 0.1], [0.3, 'F#4', 0.16], [0.5, 'A4', 0.9]], 0.3);
      playNotes(synth, 'brass', [[0, 'A3', 0.16], [0.18, 'A3', 0.1], [0.3, 'D4', 0.16], [0.5, 'F#4', 0.9]], 0.22);
      playNotes(synth, 'brass', [[0, 'D3', 0.28], [0.3, 'A2', 0.16], [0.5, 'D3', 0.9]], 0.24);
      for (const at of [0, 0.18, 0.3]) synth.snare({ at, gain: 0.22 });
      synth.timpani({ at: 0.5, note: 'D2', gain: 0.6 });
      synth.cymbal({ at: 0.5, gain: 0.16 });
    }
  },
  /** After a boss, instead of WaveCleared; it waits for the explosion. */
  BossVictory: {
    length: 6.8, level: 0.45, variants: 1,
    make(synth) {
      const start = 1.5;
      synth.snareRoll({ at: start - 0.6, length: 0.6, from: 0.04, to: 0.35 });
      const fanfare = [
        [0, 'D4', 'A3', 'F#3', 0.3], [0.33, 'D4', 'A3', 'F#3', 0.14], [0.5, 'D4', 'A3', 'F#3', 0.14], [0.67, 'F#4', 'D4', 'A3', 0.45],
        [1.17, 'E4', 'C#4', 'A3', 0.14], [1.33, 'F#4', 'D4', 'A3', 0.45], [1.83, 'G4', 'D4', 'B3', 0.14], [2, 'A4', 'F#4', 'D4', 1.9]
      ];
      for (const [at, high, middle, low, length] of fanfare) {
        [high, middle, low].forEach((note, i) => synth.brass({ at: start + at, note, length, gain: 0.26 - i * 0.04, bright: 1.2 }));
        synth.snare({ at: start + at, gain: 0.2 });
      }
      for (const [at, note] of [[0, 'D2'], [0.67, 'D2'], [1.33, 'A2'], [2, 'D2'], [2.33, 'D2'], [2.67, 'D2']]) {
        synth.timpani({ at: start + at, note, gain: 0.55 });
        synth.brass({ at: start + at, note, length: 0.4, gain: 0.25 });
      }
      for (const at of [0, 2]) synth.cymbal({ at: start + at, gain: 0.2, decay: 2 });
    }
  },
  GameOver: {
    length: 5.4, level: 0.36, variants: 1,
    make(synth) {
      for (const [at, note, low, length] of [[0.3, 'A3', 'D3', 0.5], [0.85, 'G3', 'Bb2', 0.5], [1.4, 'F3', 'A2', 0.5], [1.95, 'E3', 'C#3', 0.7], [2.75, 'D3', 'A2', 1.6]]) {
        synth.brass({ at, note, length, gain: 0.3, bright: 0.5 });
        synth.brass({ at, note: low, length, gain: 0.24, bright: 0.4 });
      }
      for (const at of [0.3, 1.4, 2.75]) synth.timpani({ at, note: 'D2', gain: 0.6 });
      synth.snareRoll({ at: 2.2, length: 0.55, from: 0.03, to: 0.14 });
      synth.choir({ at: 2.75, note: 'D3', length: 1.5, gain: 0.3 });
    }
  },

  // --- Rewards ---
  PowerUp: {
    length: 1, level: 0.26, variants: 1,
    make(synth) {
      synth.metal({ pitch: 900, decay: 0.05, gain: 0.12 });
      playNotes(synth, 'bell', [[0.02, 'A4', 0.35], [0.1, 'D5', 0.35], [0.18, 'F#5', 0.6]], 0.3);
    }
  },
  UpgradeChosen: {
    length: 1.3, level: 0.34, variants: 1,
    make(synth) {
      for (let i = 0; i < 5; i++) synth.metal({ at: i * 0.055, pitch: 760 + i * 45, decay: 0.045, gain: 0.3 }); // a ratchet
      synth.metal({ at: 0.36, pitch: 230, decay: 0.3, gain: 0.45 });
      synth.noise({ at: 0.36, from: 1600, to: 200, decay: 0.1, gain: 0.5 });
      playNotes(synth, 'bell', [[0.4, 'D5', 0.5], [0.4, 'A5', 0.5]], 0.14);
    }
  },
  LevelUp: {
    length: 2, level: 0.3, variants: 1,
    make(synth) {
      playNotes(synth, 'bell', [[0, 'D5', 0.3], [0.09, 'F#5', 0.3], [0.18, 'A5', 0.3], [0.27, 'D6', 0.8]], 0.22);
      playNotes(synth, 'brass', [[0, 'D4', 0.2], [0.27, 'A4', 0.6]], 0.2);
      playNotes(synth, 'brass', [[0, 'F#3', 0.2], [0.27, 'D4', 0.6]], 0.16);
    }
  }
};

/** A field radio: it crackles, beeps and crackles again. */
function radio(synth, at, tones) {
  synth.noise({ at, type: 'bandpass', from: 1900, q: 1.5, attack: 0.004, hold: 0.04, decay: 0.03, gain: 0.35, echo: 0 });
  tones.forEach((hertz, i) => synth.tone({ at: at + 0.09 + i * 0.12, shape: 'square', from: hertz, attack: 0.004, hold: 0.07, decay: 0.02, gain: 0.16, cutoff: 2600, echo: 0.08 }));
  synth.noise({ at: at + 0.1 + tones.length * 0.12, type: 'bandpass', from: 1700, q: 1.5, attack: 0.004, hold: 0.05, decay: 0.05, gain: 0.35, echo: 0 });
}

function playNotes(synth, instrument, notes, gain) {
  for (const [at, note, length] of notes) synth[instrument]({ at, note, length, gain });
}

const random = (min, max) => min + Math.random() * (max - min);

/** Makes all variants of a sound, one after the other in one recording. */
export async function recordSound({ length, variants, make }) {
  const context = new OfflineAudioContext(1, Math.ceil(length * variants * SAMPLE_RATE), SAMPLE_RATE);
  const synth = createSynth(context, context.destination, createRoom(context, context.destination));
  for (let i = 0; i < variants; i++) make(delay(synth, i * length));
  const recording = await synth.render();
  const data = recording.getChannelData(0), size = data.length / variants;
  for (let i = 0; i < variants; i++) level(data.subarray(Math.round(i * size), Math.round((i + 1) * size)));
  return recording;
}

/** The same synthesizer, but everything it plays starts later. */
const delay = (synth, time) => Object.fromEntries(
  Object.entries(synth).map(([name, play]) => [name, options => play({ ...options, at: (options.at ?? 0) + time })]));

/** Makes every recording equally loud and lets it end in silence. */
function level(data) {
  let peak = 0;
  for (const value of data) peak = Math.max(peak, Math.abs(value));
  if (peak === 0) return;
  const fade = FADE_OUT * SAMPLE_RATE;
  for (let i = 0; i < data.length; i++) data[i] *= Math.min(1, (data.length - i) / fade) / peak;
}

// Sound effects, generated with the Web Audio API.

let context = null;
let master = null;
let noise = null;
let muted = false;

/** Browsers only allow sound after a click, tap or key press, so call this from one. */
export function unlock() {
  if (!context) {
    const AudioContext = window.AudioContext ?? window.webkitAudioContext;
    if (!AudioContext) return;
    context = new AudioContext();
    master = context.createGain();
    master.gain.value = muted ? 0 : 1;
    master.connect(context.destination);
    noise = context.createBuffer(1, context.sampleRate * 0.4, context.sampleRate);
    const data = noise.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
  }
  if (context.state === 'suspended') context.resume().catch(() => {});
}

export function setMuted(value) {
  muted = value;
  if (master) master.gain.value = muted ? 0 : 1;
}

/** Plays the sound of a game event; volume is 0 to 1. */
export function play(type, volume = 1) {
  if (!context || muted || volume <= 0.02) return;
  switch (type) {
    case 'PlayerFire': tone('square', 420, 150, 0.12, 0.16 * volume); break;
    case 'EnemyFire': tone('square', 260, 110, 0.14, 0.12 * volume); break;
    case 'MissileFire': burst(0.35, 0.4 * volume, 1400); tone('sawtooth', 120, 420, 0.3, 0.14 * volume); break;
    case 'DroneFire': tone('triangle', 900, 500, 0.06, 0.1 * volume); break;
    case 'JetFire': burst(0.06, 0.22 * volume, 2600); break;
    case 'Airstrike': melody('square', [1175, 1175, 1568], 0.09, 0.06); flyOver(2.1, 4.6, 0.55); break;
    case 'Explosion': burst(0.4, 0.6 * volume, 450); tone('sine', 110, 30, 0.4, 0.5 * volume); break;
    case 'MineLaid': tone('sine', 320, 170, 0.12, 0.14 * volume); break;
    case 'ArmorHit': tone('triangle', 2100, 1500, 0.08, 0.16 * volume); break;
    case 'BossStart': melody('sawtooth', [110, 104, 98, 73], 0.22, 0.16); break;
    case 'BossWarning': tone('sawtooth', 180, 520, 0.7, 0.14 * volume); break;
    case 'Reinforcement': tone('square', 330, 660, 0.18, 0.08 * volume); break;
    case 'BossKill': burst(0.4, 0.8 * volume, 420); tone('sawtooth', 190, 25, 1.2, 0.5 * volume); break;
    case 'UpgradeChosen': melody('triangle', [440, 587, 880], 0.07, 0.2); break;
    case 'Hit': burst(0.1, 0.25 * volume, 1800); break;
    case 'WallHit': burst(0.06, 0.12 * volume, 900); break;
    case 'PlayerHit': burst(0.2, 0.45 * volume, 700); tone('sawtooth', 160, 60, 0.2, 0.25 * volume); break;
    case 'Kill': burst(0.4, 0.5 * volume, 600); tone('sawtooth', 150, 35, 0.45, 0.35 * volume); break;
    case 'PowerUp': melody('triangle', [523, 784], 0.08, 0.2); break;
    case 'LevelUp': melody('triangle', [523, 659, 784, 1047], 0.09, 0.2); break;
    case 'WaveStart': melody('square', [196, 262], 0.14, 0.1); break;
    case 'WaveCleared': melody('triangle', [392, 523, 659], 0.12, 0.2); break;
    case 'GameOver': melody('square', [392, 370, 349, 330, 262, 196], 0.24, 0.12); break;
  }
}

function envelope(start, duration, volume) {
  const gain = context.createGain();
  gain.gain.setValueAtTime(volume, start);
  gain.gain.exponentialRampToValueAtTime(0.0001, start + duration);
  gain.connect(master);
  return gain;
}

function tone(shape, from, to, duration, volume, start = context.currentTime) {
  const oscillator = context.createOscillator();
  oscillator.type = shape;
  oscillator.frequency.setValueAtTime(from, start);
  oscillator.frequency.exponentialRampToValueAtTime(to, start + duration);
  oscillator.connect(envelope(start, duration, volume));
  oscillator.start(start);
  oscillator.stop(start + duration);
}

function burst(duration, volume, cutoff) {
  const start = context.currentTime;
  const source = context.createBufferSource();
  source.buffer = noise;
  const filter = context.createBiquadFilter();
  filter.type = 'lowpass';
  filter.frequency.value = cutoff;
  source.connect(filter).connect(envelope(start, duration, volume));
  source.start(start, 0, duration);
}

/** Jets that come closer, are overhead after "peak" seconds and fly away again. */
function flyOver(peak, duration, volume) {
  const start = context.currentTime, end = start + duration;
  const source = context.createBufferSource();
  source.buffer = noise;
  source.loop = true;
  const filter = context.createBiquadFilter();
  filter.type = 'lowpass';
  filter.frequency.setValueAtTime(220, start);
  filter.frequency.exponentialRampToValueAtTime(1600, start + peak);
  filter.frequency.exponentialRampToValueAtTime(180, end);
  const gain = context.createGain();
  gain.gain.setValueAtTime(0.001, start);
  gain.gain.exponentialRampToValueAtTime(volume, start + peak);
  gain.gain.exponentialRampToValueAtTime(0.001, end);
  source.connect(filter).connect(gain).connect(master);
  source.start(start);
  source.stop(end);
}

function melody(shape, notes, tempo, volume) {
  notes.forEach((note, i) => tone(shape, note, note, tempo * 1.4, volume, context.currentTime + i * tempo));
}

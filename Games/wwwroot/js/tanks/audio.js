// Plays the sounds and the music that belong to what happens in the game.
import { createMusicPlayer, recordMusic } from './music.js';
import { SOUNDS, recordSound } from './sounds.js';

const HEARING_DISTANCE = 900;
const PAN_DISTANCE = 600;
const EFFECTS_VOLUME = 0.62;
const MUSIC_VOLUME = 0.17;

let context = null;
let mixer = null;
let music = null;
let soundRecording = null; // becomes a promise as soon as it starts
let musicRecording = null;
let muted = false;
let isBossWave = false;
const recordings = new Map(); // name of a sound -> its recording
const lastPlayed = new Map();

/** Browsers only allow sound after a click, tap or key press, so call this from one. */
export function unlock() {
  if (!context) {
    if (!window.AudioContext) return;
    context = new AudioContext();
    mixer = createMixer(context);
    mixer.master.gain.value = muted ? 0 : 1;
    music = createMusicPlayer(context, mixer.music);
  }
  if (context.state !== 'running') context.resume().catch(() => {});
}

export function setMuted(value) {
  muted = value;
  mixer?.master.gain.setTargetAtTime(muted ? 0 : 1, context.currentTime, 0.02);
  if (!muted) prepareSounds();
}

/** Silences everything when the page is no longer visible. */
export function suspend() {
  music?.pause();
  context?.suspend().catch(() => {});
}

export function resume() {
  context?.resume().catch(() => {}); // refused when there was no click yet
}

/** Ends the music, for example when the player goes to another page. */
export function stop() {
  music?.stop(0.3);
}

/** Used by the browser tests. */
export const getState = () => ({
  sounds: [...recordings.keys()],
  isMusicReady: music?.isReady ?? false,
  music: music?.isPlaying ? (music.isAngry ? 'angry' : 'march') : 'silent'
});

/** Makes all sounds, once and in the background. That is allowed before the first click, so they are ready when the game starts. */
function prepareSounds() {
  soundRecording ??= (async () => {
    for (const [name, sound] of Object.entries(SOUNDS)) recordings.set(name, await recordSound(sound));
  })();
}

/** This takes longer, so it only happens when the player gets further than the first wave. */
function prepareMusic() {
  if (muted) return;
  musicRecording ??= soundRecording.then(recordMusic).then(music.load);
}

/** Everything goes through a limiter, so many sounds at once do not distort. */
function createMixer(context) {
  const master = context.createGain();
  const limiter = context.createDynamicsCompressor();
  limiter.threshold.value = -6;
  limiter.knee.value = 6;
  limiter.ratio.value = 12;
  limiter.attack.value = 0.002;
  limiter.release.value = 0.18;
  limiter.connect(master).connect(context.destination);

  const effects = context.createGain();
  effects.gain.value = EFFECTS_VOLUME;
  effects.connect(limiter);
  const music = context.createGain();
  music.gain.value = MUSIC_VOLUME;
  music.connect(limiter);
  return { master, effects, music };
}

/** Plays the sounds of a frame and starts and stops the music. */
export function update(frame) {
  if (!context) return;
  for (const { type, x, y } of frame.events) {
    if (type === 'BossStart') isBossWave = true;
    if (type === 'WaveStart') isBossWave = false;
    if (type === 'WaveCleared') prepareMusic();
    const dx = x - frame.player.x, dy = y - frame.player.y;
    const name = type === 'WaveCleared' && isBossWave ? 'BossVictory' : type;
    play(name, 1 - Math.hypot(dx, dy) / HEARING_DISTANCE, dx / PAN_DISTANCE);
  }

  const boss = frame.enemies.find(enemy => enemy.kind === 'Boss');
  if (!boss || frame.phase === 'GameOver') music.stop(boss ? 1.5 : 0.4);
  else if (frame.phase === 'Paused') music.pause();
  else {
    prepareMusic();
    music.play(boss.hp * 2 < boss.maxHp);
  }
}

/** Volume is 0 to 1 and pan -1 (left) to 1 (right). */
function play(name, volume, pan) {
  const recording = recordings.get(name), time = context.currentTime;
  const { length, variants, level, gap = 0 } = SOUNDS[name];
  if (!recording || muted || volume <= 0.02 || time - (lastPlayed.get(name) ?? -1) < gap) return;
  lastPlayed.set(name, time);
  playRecording(context, mixer.effects, recording, { time, length, variants, volume: volume * level, distance: 1 - volume, pan });
}

function playRecording(context, output, recording, { time, length, variants, volume, distance, pan }) {
  const source = context.createBufferSource();
  source.buffer = recording;
  if (variants > 1) source.playbackRate.value = 0.94 + Math.random() * 0.12;
  const gain = context.createGain();
  gain.gain.value = volume;
  let last = source.connect(gain);
  if (distance > 0.15) { // far away you hear the low tones best
    const air = context.createBiquadFilter();
    air.type = 'lowpass';
    air.frequency.value = 700 + 15000 * (1 - distance) ** 2;
    last = last.connect(air);
  }
  if (Math.abs(pan) > 0.05) {
    const panner = context.createStereoPanner();
    panner.pan.value = Math.max(-0.8, Math.min(0.8, pan));
    last = last.connect(panner);
  }
  last.connect(output);
  source.start(time, Math.floor(Math.random() * variants) * length, length);
}

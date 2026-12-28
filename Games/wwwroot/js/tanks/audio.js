// Plays the sounds and the music that belong to what happens in the game.
import { createEngine } from './engine.js';
import { createMusicPlayer } from './music.js';
import { SOUNDS, loadRecording, pickStart, recordingOf } from './sounds.js';

const HEARING_DISTANCE = 900;
const PAN_DISTANCE = 600;
const EFFECTS_VOLUME = 0.62;
const MUSIC_VOLUME = 0.24;
const ENGINE_VOLUME = 0.1;

let context = null;
let mixer = null;
let music = null;
let engine = null;
let isLoadingSounds = false;
let isLoadingMusic = false;
let muted = false;
let volumes = { music: 1, effects: 1 }; // chosen by the player
let isPreviewingMusic = false;
let isBossWave = false;
const recordings = new Map(); // by name
const lastPlayed = new Map();

/** Browsers only allow sound after a click, tap or key press, so call this from one. */
export function unlock() {
  if (!context) {
    if (!window.AudioContext) return;
    context = new AudioContext();
    mixer = createMixer(context);
    mixer.master.gain.value = muted ? 0 : 1;
    music = createMusicPlayer(context, mixer.music);
    engine = createEngine(context, mixer.engine);
  }
  if (context.state !== 'running') context.resume().catch(() => {});
}

/** The volumes are percentages. */
export function applySettings({ musicVolume, effectsVolume }, isMuted) {
  muted = isMuted;
  volumes = { music: loudness(musicVolume), effects: loudness(effectsVolume) };
  mixer?.master.gain.setTargetAtTime(muted ? 0 : 1, context.currentTime, 0.02);
  if (mixer) applyVolumes();
  if (!muted) prepareSounds();
}

/** Our ears do not hear half the signal as half as loud; a square is a lot closer. */
const loudness = percentage => (percentage / 100) ** 2;

function applyVolumes() {
  mixer.music.gain.setTargetAtTime(MUSIC_VOLUME * volumes.music, context.currentTime, 0.02);
  mixer.effects.gain.setTargetAtTime(EFFECTS_VOLUME * volumes.effects, context.currentTime, 0.02);
  mixer.engine.gain.setTargetAtTime(ENGINE_VOLUME * volumes.effects, context.currentTime, 0.02);
}

/** Plays a shot, or the music until this is called with something else. */
export function preview(sound) {
  isPreviewingMusic = sound === 'music';
  if (sound === 'effects' && context) play('PlayerFire', 1, 0);
}

/** Silences everything when the page is no longer visible. */
export function suspend() {
  music?.pause();
  engine?.stop();
  context?.suspend().catch(() => {});
}

export function resume() {
  context?.resume().catch(() => {}); // refused when there was no click yet
}

/** Ends the music and the engine, for example when the player goes to another page. */
export function stop() {
  music?.stop(0.3);
  engine?.stop();
}

/** Used by the browser tests. */
export const getState = () => ({
  sounds: [...recordings.keys()],
  isMusicReady: music?.isReady ?? false,
  music: music?.isPlaying ? (music.isAngry ? 'angry' : 'calm') : 'silent',
  isEngineRunning: engine?.isRunning ?? false,
  volumes: mixer ? { music: mixer.music.gain.value, effects: mixer.effects.gain.value, engine: mixer.engine.gain.value } : null
});

/** Loads all sounds in the background. That is allowed before the first click, so they are ready when the game starts. */
function prepareSounds() {
  if (isLoadingSounds) return;
  isLoadingSounds = true;
  for (const name of new Set([...Object.keys(SOUNDS).map(recordingOf), 'Engine'])) {
    loadRecording(name).then(recording => recordings.set(name, recording)).catch(reportMissing);
  }
}

/** The music is a lot bigger, so it is only loaded when the player gets further than the first wave. */
function prepareMusic() {
  if (muted || volumes.music === 0 || isLoadingMusic) return;
  isLoadingMusic = true;
  music.load().catch(reportMissing);
}

/** The game is still fun without a sound, so it just goes on. */
const reportMissing = error => console.warn('A sound could not be loaded.', error);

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
  effects.gain.value = EFFECTS_VOLUME * volumes.effects;
  effects.connect(limiter);
  const music = context.createGain();
  music.gain.value = MUSIC_VOLUME * volumes.music;
  music.connect(limiter);
  const engine = context.createGain();
  engine.gain.value = ENGINE_VOLUME * volumes.effects;
  engine.connect(limiter);
  return { master, effects, music, engine };
}

/** Plays the sounds of a frame and starts and stops the music and the engine. */
export function update(frame, dt = 0) {
  if (!context) return;
  for (const { type, x, y } of frame.events) {
    if (type === 'BossStart') isBossWave = true;
    if (type === 'WaveStart') isBossWave = false;
    if (type === 'WaveCleared' || type === 'MissionComplete') prepareMusic();
    const dx = x - frame.player.x, dy = y - frame.player.y;
    const name = type === 'WaveCleared' && isBossWave ? 'BossVictory' : type;
    play(name, 1 - Math.hypot(dx, dy) / HEARING_DISTANCE, dx / PAN_DISTANCE);
  }

  if (frame.phase === 'Playing' && recordings.has('Engine')) engine.run(recordings.get('Engine'), frame.player, dt);
  else engine.stop();

  const boss = frame.enemies.find(enemy => enemy.boss);
  if (isPreviewingMusic) {
    prepareMusic();
    music.play(false);
  } else if (!boss || frame.phase === 'GameOver') music.stop(boss ? 1.5 : 0.4);
  else if (frame.phase === 'Paused') music.pause();
  else {
    prepareMusic();
    music.play(boss.hp * 2 < boss.maxHp);
  }
}

/** Volume is 0 to 1 and pan -1 (left) to 1 (right). */
function play(name, volume, pan) {
  const recording = recordings.get(recordingOf(name)), time = context.currentTime;
  const { level, gap = 0 } = SOUNDS[name];
  if (!recording || muted || volume <= 0.02 || time - (lastPlayed.get(name) ?? -1) < gap) return;
  lastPlayed.set(name, time);
  playRecording(recording, SOUNDS[name], { time, volume: volume * level, distance: 1 - volume, pan });
}

function playRecording(recording, sound, { time, volume, distance, pan }) {
  const source = context.createBufferSource();
  source.buffer = recording;
  if (sound.variants > 1) source.playbackRate.value = 0.94 + Math.random() * 0.12;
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
  last.connect(mixer.effects);
  source.start(time, pickStart(sound), sound.length);
}

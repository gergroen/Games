// The music during the fight against a boss: an orchestra, with extra drums as soon as the boss gets angry.
import { loadRecording } from './sounds.js';

// Both recordings have a piece of their other end in front of and behind them. The loop runs between those
// pieces, so it has no gap, not even in a browser that shifts an mp3 a little.
const MARGIN = 0.1;
const LENGTH = 108; // 72 bars of 1.5 seconds
const DRUMS_LENGTH = 12; // 8 bars, so they fit exactly nine times
const START = 12; // the last bars before the whole orchestra joins in

export function createMusicPlayer(context, output) {
  let recordings = null;
  let playing = null;
  let position = START;

  function start(isAngry) {
    const time = context.currentTime + 0.02;
    const volume = context.createGain();
    volume.gain.setValueAtTime(0, time);
    volume.gain.linearRampToValueAtTime(1, time + 0.3);
    volume.connect(output);
    const drumsVolume = context.createGain();
    drumsVolume.gain.value = isAngry ? 1 : 0;
    drumsVolume.connect(volume);

    const sources = [
      startLoop(recordings.orchestra, LENGTH, volume, time),
      startLoop(recordings.drums, DRUMS_LENGTH, drumsVolume, time)
    ];
    playing = { sources, volume, drumsVolume, isAngry, startedAt: time - position };
  }

  function startLoop(buffer, length, destination, time) {
    const source = context.createBufferSource();
    Object.assign(source, { buffer, loop: true, loopStart: MARGIN, loopEnd: MARGIN + length });
    source.connect(destination);
    source.start(time, MARGIN + position % length);
    return source;
  }

  /** Stops within "fade" seconds. */
  function stop(fade, isPause = false) {
    if (!isPause) position = START;
    if (!playing) return;
    const { sources, volume, startedAt } = playing, time = context.currentTime;
    if (isPause) position = Math.max(0, time - startedAt) % LENGTH;
    volume.gain.cancelScheduledValues(time);
    volume.gain.setTargetAtTime(0, time, fade / 4);
    sources.forEach(source => source.stop(time + fade * 1.5));
    playing = null;
  }

  function play(isAngry) {
    if (!recordings) return; // it starts as soon as it is ready
    if (!playing) start(isAngry);
    if (playing.isAngry === isAngry) return;
    playing.isAngry = isAngry;
    playing.drumsVolume.gain.setTargetAtTime(isAngry ? 1 : 0, context.currentTime, 0.5);
  }

  return {
    async load() {
      const [orchestra, drums] = await Promise.all(['BossMusic', 'BossDrums'].map(loadRecording));
      recordings = { orchestra, drums };
    },
    play,
    pause: () => stop(0.15, true),
    stop,
    get isReady() { return recordings !== null; },
    get isPlaying() { return playing !== null; },
    get isAngry() { return playing?.isAngry ?? false; }
  };
}

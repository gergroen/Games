// The engine of your own tank: a recording that keeps repeating, faster and louder when you drive.

const MARGIN = 0.1; // see music.js
const LENGTH = 3.5;
const TOP_SPEED = 180;
const JUMP = 100; // a tank that moves further than this between two frames was put somewhere else

export function createEngine(context, output) {
  let source = null;
  let volume = null;
  let last = null;
  let speed = 0;

  /** Call for every frame in which the game runs; dt is the time since the last frame, in seconds. */
  function run(recording, { x, y }, dt) {
    if (!source) start(recording);
    const distance = last ? Math.hypot(x - last.x, y - last.y) : 0, time = context.currentTime;
    if (dt > 0 && distance < JUMP) speed = Math.min(1, distance / dt / TOP_SPEED);
    last = { x, y };
    volume.gain.setTargetAtTime(0.4 + 0.6 * speed, time, 0.15);
    source.playbackRate.setTargetAtTime(0.7 + 0.45 * speed, time, 0.2);
  }

  function start(buffer) {
    source = context.createBufferSource();
    Object.assign(source, { buffer, loop: true, loopStart: MARGIN, loopEnd: MARGIN + LENGTH });
    source.playbackRate.value = 0.7;
    volume = context.createGain();
    volume.gain.value = 0;
    source.connect(volume).connect(output);
    source.start(0, MARGIN);
  }

  function stop() {
    if (!source) return;
    volume.gain.setTargetAtTime(0, context.currentTime, 0.08);
    source.stop(context.currentTime + 0.5);
    source = last = null;
    speed = 0;
  }

  return { run, stop, get isRunning() { return source !== null; } };
}

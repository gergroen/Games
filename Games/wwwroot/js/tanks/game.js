// Runs the game loop: reads input, lets .NET simulate a frame and draws the result.
import { createInput } from './input.js';
import { createRenderer } from './renderer.js';
import * as audio from './audio.js';

let session = null;

/** Starts the loop. Returns what this browser supports. */
export function init(dotNetRef, container, muted) {
  dispose();
  session = createSession(dotNetRef, container);
  audio.setMuted(muted);
  return { fullscreen: document.fullscreenEnabled === true };
}

export function dispose() {
  session?.dispose();
  session = null;
}

export const setMuted = muted => audio.setMuted(muted);

export function toggleFullscreen() {
  if (!session) return;
  const change = document.fullscreenElement ? document.exitFullscreen() : session.container.requestFullscreen?.();
  change?.catch(() => {}); // refused, for example because there was no click
}

/** Call when a game starts: unlocks the sound and moves the focus away from the button. */
export function focusGame() {
  audio.unlock();
  session?.focus();
}

/** The last drawn frame and the state of the sound; used by the browser tests. */
export const getLastFrame = () => session?.lastFrame ?? null;
export const getAudioState = () => audio.getState();

function createSession(dotNetRef, container) {
  const canvas = container.querySelector('#tankCanvas');
  const listeners = new AbortController();
  const { signal } = listeners;
  const renderer = createRenderer(canvas, container.querySelector('#radarCanvas'));
  const input = createInput(container, canvas, signal, renderer.getPlayerPosition);

  let request = 0;
  let lastTime = null;
  let mapId = null;
  let lastFrame = null;

  const resizeObserver = new ResizeObserver(() => renderer.resize(container.clientWidth, container.clientHeight));
  resizeObserver.observe(container);
  renderer.resize(container.clientWidth, container.clientHeight);

  for (const type of ['pointerdown', 'keydown']) window.addEventListener(type, audio.unlock, { signal });
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) {
      audio.resume();
      return;
    }
    input.release();
    dotNetRef.invokeMethod('Pause');
    audio.suspend();
  }, { signal });

  function runAction(action) {
    const phase = lastFrame?.phase;
    if (action === 'mute') dotNetRef.invokeMethod('ToggleMute');
    else if (action === 'fullscreen') toggleFullscreen();
    else if (phase === 'Upgrading') runUpgradeAction(action);
    else if (action === 'pause') dotNetRef.invokeMethod('TogglePause');
    else if (action.startsWith('start')) {
      if (phase !== 'Playing') dotNetRef.invokeMethod('StartOrResume');
      else if (action === 'start-or-pause') dotNetRef.invokeMethod('Pause');
    } else if (phase === 'Ready' && !action.startsWith('choose')) {
      const worlds = [...container.querySelectorAll('.world')];
      neighbour(worlds, worlds.findIndex(w => w.getAttribute('aria-pressed') === 'true'), action)?.click();
    }
  }

  /** The keyboard and the gamepad move the focus between the cards and choose the one that has it. */
  function runUpgradeAction(action) {
    const cards = [...container.querySelectorAll('.upgrade:enabled')];
    if (cards.length === 0) return;
    const focused = cards.indexOf(document.activeElement);
    if (action.startsWith('choose-')) cards[Number(action.at(-1)) - 1]?.click();
    else if (focused < 0) cards[0].focus();
    else if (action === 'start') cards[focused].click();
    else if (action === 'next' || action === 'previous') neighbour(cards, focused, action).focus();
  }

  const neighbour = (items, index, action) => items[(index + (action === 'next' ? 1 : -1) + items.length) % items.length];

  function step(time) {
    const dt = lastTime === null ? 0 : (time - lastTime) / 1000;
    lastTime = time;

    const playerInput = input.read();
    input.takeActions().forEach(runAction);

    const frame = dotNetRef.invokeMethod('Frame', dt, playerInput);
    if (frame.mapId !== mapId) {
      renderer.setMap(dotNetRef.invokeMethod('GetMap'));
      mapId = frame.mapId;
    }
    lastFrame = frame;

    audio.update(frame, dt);
    if (frame.events.some(event => event.type === 'PlayerHit')) vibrate();
    renderer.draw(frame, Math.min(dt, 0.1));
  }

  function loop(time) {
    request = requestAnimationFrame(loop);
    try {
      step(time);
    } catch (error) {
      // Stop and show it, instead of failing silently sixty times per second
      cancelAnimationFrame(request);
      document.getElementById('blazor-error-ui').style.display = 'block';
      throw error;
    }
  }
  request = requestAnimationFrame(loop);

  return {
    container,
    get lastFrame() { return lastFrame; },
    focus() { canvas.focus({ preventScroll: true }); },
    dispose() {
      cancelAnimationFrame(request);
      resizeObserver.disconnect();
      listeners.abort();
      audio.stop();
    }
  };
}

function vibrate() {
  const actuator = [...(navigator.getGamepads?.() ?? [])].find(p => p?.vibrationActuator)?.vibrationActuator;
  if (actuator) actuator.playEffect?.('dual-rumble', { duration: 200, strongMagnitude: 0.7, weakMagnitude: 0.5 })?.catch(() => {});
  else navigator.vibrate?.(120);
}

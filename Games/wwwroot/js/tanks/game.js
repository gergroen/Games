// Runs the game loop: reads input, lets .NET simulate a frame and draws the result.
import { connect } from './bridge.js';
import { createWakeLock, keepProgress, vibrate } from './device.js';
import { createInput } from './input.js';
import { createRenderer } from './renderer.js';
import { drawTankPicture } from './shapes.js';
import * as audio from './audio.js';

// In a menu hardly anything moves. Fewer frames save the battery, but first the last explosions get their time.
const MENU_INTERVAL = 1000 / 15;
const PAUSE_INTERVAL = 1000 / 4; // everything stands still
const TIME_FOR_EFFECTS = 2500;

let session = null;

/** Starts the loop. Returns what this browser supports. */
export async function init(dotNetRef, container, settings, muted) {
  dispose();
  session = createSession(await connect(), dotNetRef, container);
  applySettings(settings, muted);
  return { fullscreen: document.fullscreenEnabled === true };
}

export function dispose() {
  session?.dispose();
  session = null;
}

export function applySettings(settings, muted) {
  audio.applySettings(settings, muted);
  session?.applySettings(settings);
}

/** Lets the player hear a changed volume: "music", "effects", or null to stop. */
export function previewSound(sound) {
  audio.unlock();
  audio.preview(sound);
}

export function toggleFullscreen() {
  if (!session) return;
  const change = document.fullscreenElement ? document.exitFullscreen() : session.container.requestFullscreen?.();
  change?.catch(() => {}); // refused, for example because there was no click
}

/** Draws the tanks in the menus; call this after the page has changed. */
export function drawTankPictures() {
  session?.container.querySelectorAll('canvas[data-tank]').forEach(drawTankPicture);
}

/** Draws the map in the menu of the campaign; call this after the page has changed. */
export function drawWorldMap() {
  const canvas = session?.container.querySelector('#mapCanvas');
  if (canvas) session.drawWorldMap(canvas);
}

/** Call when a game starts: unlocks the sound and moves the focus away from the button. */
export function focusGame() {
  audio.unlock();
  session?.focus();
}

/** The last drawn frame, how many there were and the state of the sound; used by the browser tests. */
export const getLastFrame = () => session?.lastFrame ?? null;
export const getFrameCount = () => session?.frameCount ?? 0;
export const getAudioState = () => audio.getState();

function createSession(bridge, dotNetRef, container) {
  const canvas = container.querySelector('#tankCanvas');
  const listeners = new AbortController();
  const { signal } = listeners;
  const renderer = createRenderer(canvas, container.querySelector('#radarCanvas'));
  const input = createInput(container, canvas, signal, renderer.getPlayerPosition);
  const keepScreenOn = createWakeLock();

  let request = 0;
  let lastTime = null;
  let nextTime = 0;
  let phaseStart = 0;
  let mapId = null;
  let lastFrame = null;
  let frameCount = 0;
  let canVibrate = true;

  const resizeObserver = new ResizeObserver(() => {
    renderer.resize(container.clientWidth, container.clientHeight);
    if (lastFrame) renderer.draw({ ...lastFrame, events: [] }, 0); // a new size makes the canvas empty
  });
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
    keepScreenOn(false);
    audio.suspend();
  }, { signal });

  const runActions = () => input.takeActions().forEach(runAction);
  // At once and not in the next frame: the browser does not wait either when Enter presses the button with the focus.
  // This comes after the listener of "input", which has added the action by then.
  window.addEventListener('keydown', runActions, { signal });

  function runAction(action) {
    nextTime = 0;
    const phase = lastFrame?.phase;
    if (action === 'mute') dotNetRef.invokeMethod('ToggleMute');
    else if (action === 'fullscreen') toggleFullscreen();
    else if (phase === 'Upgrading') runUpgradeAction(action);
    else if (action === 'pause') dotNetRef.invokeMethod('TogglePause');
    else if (action === 'garage') dotNetRef.invokeMethod('ToggleGarage');
    else if (action === 'map') dotNetRef.invokeMethod('ToggleMap');
    else if (runListAction('.tank', action) || runListAction('.mission', action)) return;
    else if (action.startsWith('start')) {
      if (phase !== 'Playing') dotNetRef.invokeMethod('StartOrResume');
      else if (action === 'start-or-pause') dotNetRef.invokeMethod('Pause');
    } else if (phase === 'Ready' && !action.startsWith('choose')) {
      const worlds = [...container.querySelectorAll('.world')];
      neighbour(worlds, worlds.findIndex(w => w.getAttribute('aria-pressed') === 'true'), action)?.click();
    }
  }

  /** Moves the focus between the tanks or the missions and chooses one. Returns false when the action is not about them. */
  function runListAction(selector, action) {
    const items = [...container.querySelectorAll(`${selector}:enabled`)];
    if (items.length === 0) return false;
    const focused = items.indexOf(document.activeElement);
    if (action === 'next' || action === 'previous') {
      const chosen = items.findIndex(t => t.getAttribute('aria-pressed') === 'true');
      neighbour(items, focused < 0 ? chosen : focused, action).focus();
      return true;
    }
    if (action !== 'start' || focused < 0) return false;
    items[focused].click();
    return true;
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
    const playerInput = input.read();
    runActions(); // those of the gamepad
    if (time < nextTime) return;

    const wasPaused = lastFrame?.phase === 'Paused';
    const dt = lastTime === null || wasPaused ? 0 : (time - lastTime) / 1000;
    lastTime = time;
    const frame = bridge.frame(dt, playerInput);
    if (!frame) return;
    if (frame.mapId !== mapId) {
      renderer.setMap(dotNetRef.invokeMethod('GetMap'));
      mapId = frame.mapId;
    }
    if (frame.phase !== lastFrame?.phase) {
      phaseStart = time;
      keepScreenOn(frame.phase === 'Playing');
      if (frame.phase === 'GameOver') keepProgress();
    }
    lastFrame = frame;
    frameCount++;

    audio.update(frame, dt);
    if (canVibrate && frame.events.some(event => event.type === 'PlayerHit')) vibrate();
    renderer.draw(frame, Math.min(dt, 0.1));
    nextTime = time + pauseAfter(frame.phase, time);
  }

  /** How long nothing has to be drawn. A little less, because the browser does not call at exactly the right time. */
  function pauseAfter(phase, time) {
    if (phase === 'Paused') return PAUSE_INTERVAL - 5;
    return phase === 'Playing' || time - phaseStart < TIME_FOR_EFFECTS ? 0 : MENU_INTERVAL - 5;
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
    get frameCount() { return frameCount; },
    applySettings(settings) {
      canVibrate = settings.vibration;
      renderer.setShaking(settings.screenShake);
    },
    drawWorldMap(target) {
      if (lastFrame) renderer.drawWorldMap(target, lastFrame);
    },
    focus() {
      nextTime = 0;
      canvas.focus({ preventScroll: true });
    },
    dispose() {
      cancelAnimationFrame(request);
      resizeObserver.disconnect();
      listeners.abort();
      keepScreenOn(false);
      audio.stop();
      bridge.close();
    }
  };
}

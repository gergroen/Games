// What the game asks from the phone or the computer itself. All of it is optional: without it the game works as well.

/** Keeps the screen on; someone with a gamepad does not touch it for minutes. Call the result with true or false. */
export function createWakeLock() {
  let isWanted = false;
  let lock = null;

  return async function keepScreenOn(wanted) {
    if (wanted === isWanted) return;
    isWanted = wanted;
    if (!wanted) {
      lock?.release();
      lock = null;
      return;
    }
    try {
      const newLock = await navigator.wakeLock.request('screen');
      if (isWanted && !lock) lock = newLock;
      else newLock.release(); // the game was paused in the meantime
    } catch {
      // Not supported, or refused, for example because the battery is almost empty
    }
  };
}

let hasAskedToKeep = false;

/** Asks the browser not to throw away the progress of the player when it cleans up. */
export function keepProgress() {
  if (hasAskedToKeep) return;
  hasAskedToKeep = true;
  navigator.storage?.persist?.().catch(() => {});
}

export function vibrate() {
  const actuator = [...(navigator.getGamepads?.() ?? [])].find(p => p?.vibrationActuator)?.vibrationActuator;
  if (actuator) actuator.playEffect?.('dual-rumble', { duration: 200, strongMagnitude: 0.7, weakMagnitude: 0.5 })?.catch(() => {});
  else navigator.vibrate?.(120);
}

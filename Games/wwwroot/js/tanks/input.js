// Collects keyboard, mouse, gamepad and touch input and turns it into one PlayerInput per frame.

const DEAD_ZONE = 0.2;
const TOUCH_FIRE_THRESHOLD = 0.35;

const MOVE_KEYS = {
  KeyW: [0, -1], ArrowUp: [0, -1],
  KeyS: [0, 1], ArrowDown: [0, 1],
  KeyA: [-1, 0], ArrowLeft: [-1, 0],
  KeyD: [1, 0], ArrowRight: [1, 0]
};
const ACTION_KEYS = { Enter: 'start', KeyP: 'pause', Escape: 'pause', KeyM: 'mute', KeyF: 'fullscreen', KeyG: 'garage', KeyN: 'map' };
const WEAPON_KEYS = { KeyE: 'missile', KeyQ: 'airstrike' };
const CHOICE_KEY = /^(Digit|Numpad)[1-3]$/;
const PAD = { A: 0, X: 2, Y: 3, LB: 4, RB: 5, LT: 6, RT: 7, SELECT: 8, START: 9, UP: 12, DOWN: 13, LEFT: 14, RIGHT: 15 };

/**
 * @param container the game element
 * @param canvas the battlefield canvas
 * @param signal aborts all listeners when the game is closed
 * @param getPlayerPosition returns where the player is on screen, to aim with the mouse
 */
export function createInput(container, canvas, signal, getPlayerPosition) {
  const keys = new Set();
  const mouse = { x: 0, y: 0, seen: false, down: false, right: false };
  const actions = [];
  const weapons = new Set(); // that were pressed since the previous frame
  let padButtons = [];
  let padDirection = null;

  const isButton = target => target instanceof Element && target.closest('button, a') !== null;
  const isSetting = target => target instanceof HTMLInputElement;

  window.addEventListener('keydown', e => {
    if (e.ctrlKey || e.altKey || e.metaKey) return;
    // A focused button keeps its own Space and Enter
    if (isButton(e.target) && (e.code === 'Space' || e.code === 'Enter')) return;
    if (isSetting(e.target) && e.code !== 'Escape') return; // the arrow keys move a slider
    if (e.code in ACTION_KEYS) {
      if (!e.repeat) actions.push(ACTION_KEYS[e.code]);
      e.preventDefault();
    } else if (e.code in WEAPON_KEYS) {
      if (!e.repeat) weapons.add(WEAPON_KEYS[e.code]);
      e.preventDefault();
    } else if (CHOICE_KEY.test(e.code)) {
      if (!e.repeat) actions.push(`choose-${e.code.at(-1)}`);
    } else if (e.code in MOVE_KEYS || e.code === 'Space') {
      if (e.code in MOVE_KEYS && !e.repeat) actions.push(menuAction(...MOVE_KEYS[e.code]));
      keys.add(e.code);
      e.preventDefault();
    }
  }, { signal });
  window.addEventListener('keyup', e => keys.delete(e.code), { signal });

  const release = () => { keys.clear(); mouse.down = false; };
  window.addEventListener('blur', release, { signal });

  canvas.addEventListener('pointermove', e => {
    if (e.pointerType !== 'mouse') return;
    const rect = canvas.getBoundingClientRect();
    mouse.x = e.clientX - rect.left;
    mouse.y = e.clientY - rect.top;
    mouse.seen = true;
  }, { signal });
  // While one mouse button is held, the others only show up in "buttons" of a pointermove
  const updateButtons = e => {
    if (e.pointerType !== 'mouse') return;
    const onCanvas = e.target === canvas;
    const right = (e.buttons & 2) !== 0;
    if (right && !mouse.right && onCanvas) weapons.add('missile');
    mouse.right = right;
    mouse.down = (e.buttons & 1) !== 0 && (mouse.down || onCanvas);
  };
  for (const type of ['pointerdown', 'pointermove', 'pointerup']) window.addEventListener(type, updateButtons, { signal });
  canvas.addEventListener('contextmenu', e => e.preventDefault(), { signal });

  // Not "click": that does not work while another finger holds a stick
  for (const button of container.querySelectorAll('[data-weapon]')) {
    button.addEventListener('pointerdown', e => {
      weapons.add(button.dataset.weapon);
      e.preventDefault();
    }, { signal });
  }

  // Show the joysticks as soon as someone touches the screen, also on a laptop with a touch screen
  container.addEventListener('pointerdown', e => {
    if (e.pointerType === 'touch') container.classList.add('uses-touch');
  }, { signal });

  const moveStick = createStick(container.querySelector('[data-stick="move"]'), signal);
  const aimStick = createStick(container.querySelector('[data-stick="aim"]'), signal);

  function readKeyboard() {
    let x = 0, y = 0;
    for (const code of keys) {
      const direction = MOVE_KEYS[code];
      if (direction) { x += direction[0]; y += direction[1]; }
    }
    return limit(Math.sign(x), Math.sign(y));
  }

  function readGamepad() {
    const none = { move: { x: 0, y: 0 }, aim: { x: 0, y: 0 }, fire: false };
    const pad = [...(navigator.getGamepads?.() ?? [])].find(p => p?.connected);
    if (!pad) { padButtons = []; padDirection = null; return none; }

    const pressed = pad.buttons.map(b => b.pressed);
    const justPressed = i => pressed[i] && !padButtons[i];
    if (justPressed(PAD.START)) actions.push('start-or-pause');
    if (justPressed(PAD.A)) actions.push('start');
    if (justPressed(PAD.SELECT)) actions.push('fullscreen');
    if (justPressed(PAD.X)) actions.push('map');
    if (justPressed(PAD.LB) || justPressed(PAD.RB)) weapons.add('missile');
    if (justPressed(PAD.Y)) {
      weapons.add('airstrike');
      actions.push('garage'); // does nothing during a battle
    }
    padButtons = pressed;

    const dpad = limit(
      (pressed[PAD.RIGHT] ? 1 : 0) - (pressed[PAD.LEFT] ? 1 : 0),
      (pressed[PAD.DOWN] ? 1 : 0) - (pressed[PAD.UP] ? 1 : 0));
    const stick = deadZone(pad.axes[0] ?? 0, pad.axes[1] ?? 0);
    const move = isZero(stick) ? dpad : stick;
    const direction = Math.hypot(move.x, move.y) > 0.6 ? menuAction(move.x, move.y) : null;
    if (direction && direction !== padDirection) actions.push(direction);
    padDirection = direction;

    return {
      move,
      aim: deadZone(pad.axes[2] ?? 0, pad.axes[3] ?? 0),
      fire: [PAD.A, PAD.LT, PAD.RT].some(i => pressed[i])
    };
  }

  return {
    /** The input for this frame; also polls the gamepad, so call it once per frame. */
    read() {
      const pad = readGamepad();
      const move = [pad.move, moveStick.value, readKeyboard()].find(v => !isZero(v)) ?? { x: 0, y: 0 };

      let aim = { x: 0, y: 0 };
      if (!isZero(pad.aim)) aim = pad.aim;
      else if (!isZero(aimStick.value)) aim = aimStick.value;
      else if (mouse.seen && isZero(pad.move) && !moveStick.active) {
        const player = getPlayerPosition();
        aim = { x: mouse.x - player.x, y: mouse.y - player.y };
      } else if (!mouse.seen && isZero(pad.move) && !moveStick.active) {
        aim = move; // keyboard only: shoot where you drive
      }

      const touchFire = Math.hypot(aimStick.value.x, aimStick.value.y) > TOUCH_FIRE_THRESHOLD;
      const missile = weapons.has('missile'), airstrike = weapons.has('airstrike');
      weapons.clear();
      return {
        moveX: move.x, moveY: move.y,
        aimX: aim.x, aimY: aim.y,
        fire: pad.fire || touchFire || mouse.down || keys.has('Space'),
        missile, airstrike
      };
    },
    /** Returns the one-off actions (start, pause, next, choose-1, ...) since the previous call. */
    takeActions: () => actions.splice(0),
    release
  };
}

function createStick(element, signal) {
  const knob = element.querySelector('.knob');
  const stick = { value: { x: 0, y: 0 }, active: false };
  let pointerId = null;

  const update = e => {
    const rect = element.getBoundingClientRect();
    const radius = (rect.width - knob.offsetWidth) / 2;
    stick.value = limit(
      (e.clientX - rect.left - rect.width / 2) / radius,
      (e.clientY - rect.top - rect.height / 2) / radius);
    knob.style.transform = `translate(${stick.value.x * radius}px, ${stick.value.y * radius}px)`;
    if (Math.hypot(stick.value.x, stick.value.y) < 0.12) stick.value = { x: 0, y: 0 };
  };
  const end = e => {
    if (e.pointerId !== pointerId) return;
    pointerId = null;
    stick.active = false;
    stick.value = { x: 0, y: 0 };
    knob.style.transform = '';
  };

  element.addEventListener('pointerdown', e => {
    if (pointerId !== null) return;
    pointerId = e.pointerId;
    stick.active = true;
    element.setPointerCapture(pointerId);
    update(e);
    e.preventDefault();
  }, { signal });
  element.addEventListener('pointermove', e => { if (e.pointerId === pointerId) update(e); }, { signal });
  element.addEventListener('pointerup', end, { signal });
  element.addEventListener('pointercancel', end, { signal });
  return stick;
}

/** In a menu the same keys and sticks go to the next or the previous choice. */
const menuAction = (x, y) => (x + y > 0 ? 'next' : 'previous');

const isZero = v => v.x === 0 && v.y === 0;

/** Keeps a vector within the unit circle. */
function limit(x, y) {
  const length = Math.hypot(x, y);
  return length > 1 ? { x: x / length, y: y / length } : { x, y };
}

/** Ignores small stick movement and rescales the rest, so slow driving stays possible. */
function deadZone(x, y) {
  const length = Math.hypot(x, y);
  if (length < DEAD_ZONE) return { x: 0, y: 0 };
  const scaled = Math.min(1, (length - DEAD_ZONE) / (1 - DEAD_ZONE));
  return { x: x / length * scaled, y: y / length * scaled };
}

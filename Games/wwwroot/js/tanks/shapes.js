// The shapes of tanks, missiles, mines, the drone and the jets. They are drawn around the origin and point to the right.
import { circle, roundedRect, star, turned } from './canvas.js';
import { STRONGHOLDS } from './strongholds.js';

// Every tank of the player is green, so it is always clear which one is yours
const OWN_COLORS = { hull: '#4f9d3a', turret: '#6cc04f' };
const TANK_COLORS = {
  Standard: OWN_COLORS,
  Scout: OWN_COLORS,
  Launcher: OWN_COLORS,
  Bastion: OWN_COLORS,
  Carrier: OWN_COLORS,
  Mortar: OWN_COLORS,
  Ghost: { hull: '#2c5f3c', turret: '#4a9560' },
  Friend: { hull: '#6d9b58', turret: '#a5cd8b' },
  Aggressive: { hull: '#b5382f', turret: '#dd5a4c' },
  Shy: { hull: '#a8862a', turret: '#d0ab42' },
  Circler: { hull: '#7a45a8', turret: '#9d68cc' },
  Sniper: { hull: '#2f6fa8', turret: '#4f95d2' },
  Wanderer: { hull: '#a85a28', turret: '#d07c42' },
  Flanker: { hull: '#a8327a', turret: '#d0559f' },
  Kamikaze: { hull: '#3a3b36' },
  MineLayer: { hull: '#5b6470' },
  Heavy: { hull: '#59636d', turret: '#7f8b96' },
  Commander: { hull: '#4a1414', turret: '#8c1d1d' },
  Bulldozer: { hull: '#9a6410', turret: '#d79a26' },
  Howitzer: { hull: '#434b2c', turret: '#77824a' },
  Phantom: { hull: '#1b2533', turret: '#31455e' }
};

/** Draws a tank with the size of a normal one; the caller scales it to the real size. */
export function drawTankShape(ctx, tank, time) {
  if (tank.kind in STRONGHOLDS) {
    STRONGHOLDS[tank.kind](ctx, tank, time);
    return;
  }
  const colors = TANK_COLORS[tank.kind];
  ctx.save();
  ctx.rotate(tank.angle);
  drawHull(ctx, tank, colors);
  DETAILS[tank.kind]?.(ctx, time);
  ctx.restore();

  if (!colors.turret) return;
  ctx.save();
  ctx.rotate(tank.barrelAngle);
  drawTurret(ctx, colors, tank.kind);
  ctx.restore();
  if (tank.kind === 'Friend') {
    ctx.fillStyle = 'rgba(255,255,255,0.92)';
    turned(ctx, tank.barrelAngle, () => star(ctx, 0, 0, 5.5));
  }
}

/** What makes a kind of tank look different; drawn on the hull. */
const DETAILS = {
  Kamikaze: drawExplosives,
  MineLayer: drawMineRack,
  Heavy: drawArmor,
  Commander: drawCommanderTrim,
  Bulldozer: drawBlade,
  Howitzer: drawAmmunition,
  Phantom: drawStealthPlates,
  Scout: drawRacingStripes,
  Launcher: drawMissileTubes,
  Bastion: drawRam,
  Carrier: drawLandingPad,
  Mortar: drawAmmunition,
  Ghost: drawCamouflage
};

function drawHull(ctx, tank, colors) {
  ctx.fillStyle = 'rgba(0,0,0,0.3)';
  roundedRect(ctx, -17, -13, 40, 33, 5);

  // Tracks, with links that move along while driving
  ctx.fillStyle = '#23241f';
  roundedRect(ctx, -20, -17, 40, 9, 3);
  roundedRect(ctx, -20, 8, 40, 9, 3);
  ctx.strokeStyle = '#4a4b42';
  ctx.lineWidth = 1.5;
  ctx.beginPath();
  const offset = ((tank.x * Math.cos(tank.angle) + tank.y * Math.sin(tank.angle)) % 6 + 6) % 6;
  for (let x = 18 - offset; x > -19; x -= 6) {
    ctx.moveTo(x, -16); ctx.lineTo(x, -9);
    ctx.moveTo(x, 9); ctx.lineTo(x, 16);
  }
  ctx.stroke();

  ctx.fillStyle = colors.hull;
  roundedRect(ctx, -18, -11, 36, 22, 4);
  ctx.fillStyle = 'rgba(255,255,255,0.14)';
  ctx.fillRect(-16, -10, 32, 4);
  ctx.fillStyle = 'rgba(0,0,0,0.25)';
  ctx.fillRect(-16, -5, 5, 10); // engine grille shows which side is the back
}

/** The barrels of a tank: [y, thickness, length] of each. */
const BARRELS = {
  Commander: [[-4.5, 4, 27], [4.5, 4, 27]],
  Bulldozer: [[0, 8, 34]],
  Howitzer: [[0, 9, 38]],
  Phantom: [[0, 3.5, 32]],
  Heavy: [[0, 9, 29]],
  Scout: [[0, 4.5, 26]],
  Launcher: [[0, 5, 25]],
  Bastion: [[0, 9, 27]],
  Carrier: [[0, 5, 25]],
  Mortar: [[0, 13, 22]],
  Ghost: [[0, 4, 32]]
};
const NORMAL_BARREL = [[0, 7, 29]];
const TURRET_SIZES = { Commander: 11, Howitzer: 12.5, Phantom: 9, Scout: 8, Launcher: 7.5, Carrier: 7.5, Mortar: 12, Ghost: 9 };

function drawTurret(ctx, colors, kind) {
  ctx.fillStyle = '#2b2c27';
  for (const [y, thickness, length] of BARRELS[kind] ?? NORMAL_BARREL) {
    ctx.fillRect(4, y - thickness / 2, length - 4, thickness);
    ctx.fillRect(length - 6, y - thickness / 2 - 1.5, 6, thickness + 3);
  }
  ctx.fillStyle = colors.turret;
  circle(ctx, 0, 0, TURRET_SIZES[kind] ?? 10);
  ctx.strokeStyle = { Commander: '#e0b040', Phantom: '#5fd0ff' }[kind] ?? 'rgba(0,0,0,0.4)';
  ctx.lineWidth = 1.5;
  ctx.stroke();
  if (kind === 'Commander') {
    ctx.fillStyle = '#e0b040';
    ctx.beginPath();
    for (let i = 0; i < 10; i++) {
      const angle = i * Math.PI / 5, radius = i % 2 ? 2.6 : 6.5;
      ctx.lineTo(Math.cos(angle) * radius, Math.sin(angle) * radius);
    }
    ctx.fill();
  }
}

/** Red barrels and a light that blinks: this one wants to come close. */
function drawExplosives(ctx, time) {
  for (const y of [-9, -3, 3]) {
    ctx.fillStyle = '#d8332a';
    roundedRect(ctx, -10, y, 17, 5.4, 2);
    ctx.fillStyle = '#f4d03f';
    ctx.fillRect(-4, y, 4, 5.4);
  }
  ctx.fillStyle = Math.sin(time * 16) > 0 ? '#ffefe0' : '#ff3b2e';
  circle(ctx, 12.5, 0, 3.6);
}

function drawMineRack(ctx) {
  ctx.fillStyle = '#e8c531';
  ctx.fillRect(-18, -11, 5, 22);
  ctx.fillStyle = '#23241f';
  for (const y of [-11, -3, 5]) ctx.fillRect(-18, y, 5, 4);
  for (const [x, y] of [[-5, -5], [-5, 5], [6, -5], [6, 5]]) {
    ctx.fillStyle = '#23241f';
    circle(ctx, x, y, 4.4);
    ctx.fillStyle = '#ff5b50';
    circle(ctx, x, y, 1.5);
  }
}

/** Thick plates in front and on the sides; the engine at the back glows, because that is the weak spot. */
function drawArmor(ctx, time) {
  ctx.fillStyle = '#c4ced6';
  roundedRect(ctx, 14, -17, 8, 34, 3);
  roundedRect(ctx, -12, -20, 32, 5, 2);
  roundedRect(ctx, -12, 15, 32, 5, 2);
  ctx.fillStyle = `rgba(255,${Math.round(120 + Math.sin(time * 6) * 40)},40,1)`;
  roundedRect(ctx, -21, -8, 7, 16, 2);
}

/** The blade that it rams with, with warning stripes. */
function drawBlade(ctx) {
  ctx.fillStyle = '#3a3b36';
  ctx.fillRect(16, -12, 6, 4);
  ctx.fillRect(16, 8, 6, 4);
  ctx.fillStyle = '#d8dde0';
  roundedRect(ctx, 21, -23, 6, 46, 2);
  ctx.fillStyle = '#1d1d1b';
  for (let y = -21; y < 20; y += 9) {
    ctx.beginPath();
    ctx.moveTo(21, y + 4);
    ctx.lineTo(27, y);
    ctx.lineTo(27, y + 4);
    ctx.lineTo(21, y + 8);
    ctx.fill();
  }
  for (const y of [-7, 7]) { // exhausts
    ctx.fillStyle = '#1d1d1b';
    circle(ctx, -15, y, 2.8);
    ctx.fillStyle = '#6b6c63';
    circle(ctx, -15, y, 1.4);
  }
}

/** Racks full of shells, and feet that keep it steady when it fires. */
function drawAmmunition(ctx) {
  ctx.fillStyle = '#2b2c27';
  for (const [x, y] of [[-19, -22], [-19, 17], [12, -22], [12, 17]]) roundedRect(ctx, x, y, 8, 5, 1.5);
  for (const y of [-15, 11]) {
    for (let x = -13; x < 12; x += 5) {
      ctx.fillStyle = '#c9a23c';
      ctx.fillRect(x, y, 3.4, 4);
      ctx.fillStyle = '#8c3a22';
      ctx.fillRect(x + 2, y, 1.4, 4);
    }
  }
}

/** Slanted plates with lights that glow slowly. */
function drawStealthPlates(ctx, time) {
  drawPlates(ctx, '#26354a', `rgba(95,208,255,${0.6 + Math.sin(time * 3) * 0.3})`);
}

function drawPlates(ctx, color, light) {
  ctx.fillStyle = color;
  for (const side of [-1, 1]) {
    ctx.beginPath();
    ctx.moveTo(23, side * 5);
    ctx.lineTo(12, side * 19);
    ctx.lineTo(-20, side * 19);
    ctx.lineTo(-15, side * 10);
    ctx.lineTo(10, side * 9);
    ctx.fill();
  }
  ctx.strokeStyle = light;
  ctx.lineWidth = 1.2;
  ctx.beginPath();
  for (const side of [-1, 1]) {
    ctx.moveTo(20, side * 7);
    ctx.lineTo(11, side * 16.5);
    ctx.lineTo(-16, side * 16.5);
  }
  ctx.stroke();
}

/** Two stripes, and a nose that makes it look fast. */
function drawRacingStripes(ctx) {
  ctx.fillStyle = '#4f9d3a';
  triangle(ctx, 16, -11, 25, 0, 16, 11);
  ctx.fillStyle = '#f4f1d8';
  for (const y of [-6.5, 4]) ctx.fillRect(-18, y, 36, 2.5);
}

/** A missile on each side, ready to go. */
function drawMissileTubes(ctx) {
  for (const y of [-14, 14]) {
    ctx.fillStyle = '#2f3a2a';
    roundedRect(ctx, -17, y - 6, 28, 12, 3);
    ctx.save();
    ctx.translate(1, y);
    ctx.scale(1.05, 0.9);
    drawMissileShape(ctx);
    ctx.restore();
  }
}

/** A wide blade in front and thick plates on the sides. */
function drawRam(ctx) {
  ctx.fillStyle = '#3b7a2b';
  roundedRect(ctx, -16, -20, 32, 6, 2);
  roundedRect(ctx, -16, 14, 32, 6, 2);
  ctx.fillStyle = '#d8dde0';
  ctx.beginPath();
  ctx.moveTo(17, -21);
  ctx.lineTo(26, -8);
  ctx.lineTo(26, 8);
  ctx.lineTo(17, 21);
  ctx.lineTo(14, 21);
  ctx.lineTo(19, 0);
  ctx.lineTo(14, -21);
  ctx.fill();
}

/** A platform behind the turret with a drone on it. */
function drawLandingPad(ctx) {
  ctx.fillStyle = '#39423a';
  roundedRect(ctx, -29, -14, 22, 28, 4);
  ctx.strokeStyle = '#ffe14d';
  ctx.lineWidth = 1.5;
  ctx.beginPath();
  ctx.arc(-18, 0, 9, 0, Math.PI * 2);
  ctx.stroke();
  ctx.save();
  ctx.translate(-18, 0);
  ctx.scale(0.55, 0.55);
  drawDroneShape(ctx, 0.4);
  ctx.restore();
}

/** Slanted plates, like those of the Phantom, but in green. */
function drawCamouflage(ctx, time) {
  drawPlates(ctx, '#234a30', `rgba(150,255,190,${0.55 + Math.sin(time * 3) * 0.3})`);
}

function drawCommanderTrim(ctx) {
  ctx.fillStyle = '#1d1d1b';
  roundedRect(ctx, -15, -20, 32, 5, 2);
  roundedRect(ctx, -15, 15, 32, 5, 2);
  ctx.fillStyle = '#e0b040';
  for (const y of [-9, -3, 3, 9]) triangle(ctx, 17, y - 3, 23, y, 17, y + 3);
}

/** An anti-tank missile; the flame is left out without a length. */
export function drawMissileShape(ctx, flame = 0, body = '#eceade') {
  if (flame > 0) {
    ctx.fillStyle = '#ffb13d';
    triangle(ctx, -11, -3, -11 - flame, 0, -11, 3);
  }
  ctx.fillStyle = '#3a3b36';
  triangle(ctx, -11, -8, -3, 0, -11, 8);
  ctx.fillStyle = body;
  ctx.fillRect(-11, -3.5, 18, 7);
  ctx.fillStyle = '#e5484d';
  triangle(ctx, 7, -3.5, 14, 0, 7, 3.5);
}

export function drawMineShape(ctx, isLit) {
  ctx.strokeStyle = '#1b1c19';
  ctx.lineWidth = 3;
  ctx.beginPath();
  for (let i = 0; i < 4; i++) {
    const x = Math.cos(i * Math.PI / 4) * 13, y = Math.sin(i * Math.PI / 4) * 13;
    ctx.moveTo(-x, -y);
    ctx.lineTo(x, y);
  }
  ctx.stroke();
  ctx.fillStyle = '#33352f';
  circle(ctx, 0, 0, 9.5);
  ctx.strokeStyle = '#6a6d61';
  ctx.lineWidth = 1.5;
  ctx.stroke();
  ctx.fillStyle = isLit ? '#ff3b2e' : '#6e1c17';
  circle(ctx, 0, 0, 3.8);
}

export function drawDroneShape(ctx, rotorAngle) {
  const rotors = [[10, 10], [10, -10], [-10, 10], [-10, -10]];
  ctx.lineWidth = 3;
  ctx.strokeStyle = '#2b2c27';
  ctx.beginPath();
  for (const [x, y] of rotors) { ctx.moveTo(0, 0); ctx.lineTo(x, y); }
  ctx.stroke();
  ctx.fillStyle = '#2b2c27';
  ctx.fillRect(4, -1.5, 13, 3);
  ctx.fillStyle = '#d9f7d0';
  roundedRect(ctx, -7, -5, 14, 10, 4);
  for (const [x, y] of rotors) {
    ctx.fillStyle = 'rgba(255,255,255,0.28)';
    circle(ctx, x, y, 7);
    ctx.strokeStyle = 'rgba(255,255,255,0.85)';
    ctx.lineWidth = 1.5;
    const dx = Math.cos(rotorAngle + x) * 6.5, dy = Math.sin(rotorAngle + x) * 6.5;
    ctx.beginPath();
    ctx.moveTo(x - dx, y - dy);
    ctx.lineTo(x + dx, y + dy);
    ctx.stroke();
  }
}

const JET_WINGS = new Path2D('M16 6L-16 38L-29 38L-22 6ZM16 -6L-16 -38L-29 -38L-22 -6ZM-30 5L-44 19L-51 19L-45 5ZM-30 -5L-44 -19L-51 -19L-45 -5Z');
const JET_BODY = new Path2D('M52 0L34 5L12 8L-42 8L-46 5L-46 -5L-42 -8L12 -8L34 -5Z');

/** A jet of the airstrike; the flames are left out without a length. */
export function drawJetShape(ctx, flame = 0, body = '#9aa6b0', wings = '#7c8893') {
  if (flame > 0) {
    // Trails from the wing tips
    const trail = ctx.createLinearGradient(-25, 0, -190, 0);
    trail.addColorStop(0, 'rgba(255,255,255,0.55)');
    trail.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = trail;
    ctx.fillRect(-190, 36, 165, 2.5);
    ctx.fillRect(-190, -38.5, 165, 2.5);
    for (const y of [-4, 4]) {
      ctx.fillStyle = '#ff8a2b';
      triangle(ctx, -45, y - 3.5, -45 - flame, y, -45, y + 3.5);
      ctx.fillStyle = '#fff0b8';
      triangle(ctx, -45, y - 2, -45 - flame / 2, y, -45, y + 2);
    }
  }
  ctx.fillStyle = wings;
  ctx.fill(JET_WINGS);
  ctx.fillStyle = body;
  ctx.fill(JET_BODY);
  ctx.fillStyle = 'rgba(0,0,0,0.22)';
  ctx.fillRect(-42, -0.8, 56, 1.6);
  ctx.fillStyle = '#24394d';
  ctx.beginPath();
  ctx.ellipse(25, 0, 10, 3.6, 0, 0, Math.PI * 2);
  ctx.fill();
}

export function drawJetShadow(ctx) {
  ctx.fillStyle = 'rgba(0,0,0,0.22)';
  ctx.fill(JET_WINGS);
  ctx.fill(JET_BODY);
}

/** The colour of the player, so it is clear whose jets these are. */
export function drawJetMarks(ctx) {
  ctx.fillStyle = OWN_COLORS.turret;
  for (const y of [-24, 24]) circle(ctx, -14, y, 4.2);
}

/** Draws a tank of the player in the middle of a small canvas, for the menus. */
export function drawTankPicture(canvas) {
  const ctx = canvas.getContext('2d');
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  ctx.translate(canvas.width / 2, canvas.height / 2);
  ctx.scale(canvas.width / 60, canvas.width / 60);
  drawTankShape(ctx, { kind: canvas.dataset.tank, x: 0, y: 0, angle: -Math.PI / 4, barrelAngle: -Math.PI / 4 }, 0);
}

function triangle(ctx, x1, y1, x2, y2, x3, y3) {
  ctx.beginPath();
  ctx.moveTo(x1, y1);
  ctx.lineTo(x2, y2);
  ctx.lineTo(x3, y3);
  ctx.fill();
}

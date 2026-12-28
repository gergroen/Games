// The shapes of the campaign: buildings of the enemy, the mega tank and the trucks. Like the other tanks they are
// drawn around the origin with the size of a normal tank, and the caller scales them to their real size.
import { circle, roundedRect, star, turned } from './canvas.js';

const SHADOW = 'rgba(0,0,0,0.3)';
const STEEL = '#59636d', DARK = '#23241f', CONCRETE = '#8f9088', CONCRETE_LIGHT = '#adaea5', RED = '#b5382f';

function polygon(ctx, points, color, line) {
  ctx.beginPath();
  for (const [x, y] of points) ctx.lineTo(x, y);
  ctx.closePath();
  ctx.fillStyle = color;
  ctx.fill();
  if (!line) return;
  ctx.strokeStyle = line;
  ctx.lineWidth = 0.7;
  ctx.stroke();
}

const octagon = (radius, x = 0, y = 0) => Array.from({ length: 8 }, (_, i) => {
  const angle = (i + 0.5) * Math.PI / 4;
  return [x + Math.cos(angle) * radius, y + Math.sin(angle) * radius];
});

function lamp(ctx, x, y, radius, color, isOn) {
  ctx.fillStyle = isOn ? color : '#3a2320';
  circle(ctx, x, y, radius);
  if (!isOn) return;
  ctx.fillStyle = 'rgba(255,255,255,0.8)';
  circle(ctx, x - radius * 0.3, y - radius * 0.3, radius * 0.35);
}

function barrel(ctx, y, thickness, from, to) {
  ctx.fillStyle = '#2b2c27';
  ctx.fillRect(from, y - thickness / 2, to - from, thickness);
  ctx.fillRect(to - 2.4, y - thickness / 2 - 0.6, 2.4, thickness + 1.2);
}

function drawBunker(ctx, tank, time) {
  polygon(ctx, octagon(19.5, 2.4, 3), SHADOW);
  polygon(ctx, octagon(19.5), '#6f7069', '#45463f');
  polygon(ctx, octagon(16.5), CONCRETE, '#5f6059');
  polygon(ctx, octagon(11), CONCRETE_LIGHT, '#6f7069');
  ctx.fillStyle = DARK; // slits to shoot through
  for (let i = 0; i < 8; i++) turned(ctx, i * Math.PI / 4, () => ctx.fillRect(15.6, -3.2, 1.9, 6.4));
  for (let i = 0; i < 4; i++) {
    const angle = (i + 0.5) * Math.PI / 2;
    lamp(ctx, Math.cos(angle) * 13.4, Math.sin(angle) * 13.4, 0.9, '#ff4b3e', Math.sin(time * 4 + i * 1.6) > 0);
  }
  turned(ctx, tank.barrelAngle, () => {
    barrel(ctx, -2.7, 2.6, 4, 20);
    barrel(ctx, 2.7, 2.6, 4, 20);
    ctx.fillStyle = '#6b2620';
    circle(ctx, 0, 0, 7.6);
    ctx.fillStyle = RED;
    circle(ctx, 0, 0, 6.4);
    ctx.fillStyle = 'rgba(255,255,255,0.18)';
    circle(ctx, -1.6, -1.8, 3.4);
  });
}

function drawTower(ctx, tank) {
  ctx.fillStyle = SHADOW;
  circle(ctx, 3, 4, 18);
  for (let i = 0; i < 12; i++) { // sandbags around it
    turned(ctx, i * Math.PI / 6, () => {
      ctx.fillStyle = i % 2 ? '#a8925f' : '#97834f';
      roundedRect(ctx, 11.5, -4.6, 6.5, 9.2, 3);
    });
  }
  ctx.fillStyle = CONCRETE;
  circle(ctx, 0, 0, 12.5);
  turned(ctx, tank.barrelAngle, () => {
    barrel(ctx, 0, 5, 4, 27);
    ctx.fillStyle = '#5e1f1a';
    circle(ctx, 0, 0, 8.6);
    ctx.fillStyle = RED;
    circle(ctx, -0.6, 0, 7);
  });
}

function drawGenerator(ctx, tank, time) {
  ctx.fillStyle = SHADOW;
  roundedRect(ctx, -12, -10, 30, 27, 3);
  ctx.fillStyle = '#3c454d';
  roundedRect(ctx, -16, -14, 32, 28, 3);
  ctx.fillStyle = STEEL;
  roundedRect(ctx, -14, -12, 28, 24, 2);
  ctx.fillStyle = '#e8c531'; // high voltage
  ctx.fillRect(-14, 7.5, 28, 4.5);
  ctx.fillStyle = DARK;
  for (let x = -12; x < 13; x += 5) ctx.fillRect(x, 7.5, 2.5, 4.5);

  ctx.fillStyle = '#1d2226';
  circle(ctx, -5, -3, 7.4);
  turned(ctx, 0, () => {
    ctx.translate(-5, -3);
    ctx.rotate(time * 9);
    ctx.fillStyle = '#9aa6b0';
    for (let i = 0; i < 4; i++) {
      ctx.rotate(Math.PI / 2);
      ctx.fillRect(1, -1.4, 5.6, 2.8);
    }
  });
  const glow = 0.65 + 0.35 * Math.sin(time * 7);
  ctx.fillStyle = `rgba(110,215,255,${glow})`;
  roundedRect(ctx, 5.5, -10, 6, 14, 2);
  ctx.fillStyle = 'rgba(255,255,255,0.7)';
  ctx.fillRect(7.4, -9, 1.8, 12);
}

function drawRadar(ctx, tank, time) {
  ctx.fillStyle = SHADOW;
  roundedRect(ctx, -11, -9, 27, 25, 3);
  ctx.fillStyle = '#50575e';
  roundedRect(ctx, -14, -12, 28, 25, 3);
  ctx.fillStyle = '#727b83';
  roundedRect(ctx, -12, -10, 24, 21, 2);
  lamp(ctx, 9, 8, 1.7, '#ff4b3e', Math.sin(time * 6) > 0);
  turned(ctx, time * 1.4, () => {
    ctx.fillStyle = 'rgba(0,0,0,0.25)';
    ctx.beginPath();
    ctx.ellipse(3, 3, 7, 17, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = '#cfd6da';
    ctx.beginPath();
    ctx.ellipse(0, 0, 6.5, 17, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.strokeStyle = '#7b868d';
    ctx.lineWidth = 0.8;
    ctx.stroke();
    ctx.beginPath();
    for (const y of [-10, -5, 0, 5, 10]) { ctx.moveTo(-5, y); ctx.lineTo(5, y); }
    ctx.stroke();
    ctx.fillStyle = DARK;
    ctx.fillRect(0, -1, 11, 2);
    ctx.fillStyle = '#ff7a4d';
    circle(ctx, 11.5, 0, 2);
  });
}

/** Two doors that fill the opening of a fence, which is always at the south side. */
function drawGate(ctx) {
  ctx.fillStyle = SHADOW;
  ctx.fillRect(-18, -1, 40, 8);
  for (const side of [-1, 1]) {
    ctx.save();
    ctx.scale(side, 1);
    ctx.fillStyle = '#6b4a2c';
    ctx.fillRect(0.4, -4, 19.4, 8);
    ctx.strokeStyle = '#4a321c';
    ctx.lineWidth = 0.7;
    ctx.beginPath();
    for (let x = 4; x < 19; x += 4) { ctx.moveTo(x, -4); ctx.lineTo(x, 4); }
    ctx.stroke();
    ctx.fillStyle = STEEL;
    ctx.fillRect(0.4, -2.8, 19.4, 1.4);
    ctx.fillRect(0.4, 1.6, 19.4, 1.4);
    ctx.restore();
  }
  ctx.fillStyle = '#e8c531'; // the lock
  roundedRect(ctx, -2.4, -2.6, 4.8, 5.4, 1);
  ctx.fillStyle = DARK;
  circle(ctx, 0, 0.2, 1);
}

/** The hull. Its tracks and turrets are drawn on top of it, as long as they are not destroyed. */
function drawMegaHull(ctx, tank, time) {
  turned(ctx, tank.angle, () => {
    ctx.fillStyle = SHADOW;
    roundedRect(ctx, -19, -14, 43, 35, 3);
    ctx.fillStyle = '#191a17'; // the wheels, which stay behind without the tracks
    for (const y of [-13.4, 13.4]) {
      for (let x = -17; x <= 17; x += 6.8) circle(ctx, x, y, 3);
    }
    polygon(ctx, [[-20, -11], [15, -11], [22, -5], [22, 5], [15, 11], [-20, 11]], '#3c1613', '#210b09');
    polygon(ctx, [[-18.5, -9.5], [14, -9.5], [20, -4], [20, 4], [14, 9.5], [-18.5, 9.5]], '#6e211c');
    ctx.fillStyle = 'rgba(255,255,255,0.1)';
    ctx.fillRect(-18, -9, 32, 2);
    ctx.fillStyle = DARK;
    for (let y = -6; y <= 5; y += 2.6) ctx.fillRect(-18, y, 5, 1.5);
    for (const [x, y] of [[-7.8, 0], [7.8, -6.2], [7.8, 6.2]]) { // where the turrets stand
      ctx.fillStyle = '#1b0c0a';
      circle(ctx, x, y, 4.6);
      ctx.fillStyle = `rgba(255,${Math.round(110 + Math.sin(time * 5 + x) * 50)},40,0.9)`;
      circle(ctx, x, y, 2);
    }
    ctx.fillStyle = `rgba(255,${Math.round(150 + Math.sin(time * 5) * 60)},60,1)`;
    roundedRect(ctx, -1.6, -3.4, 4.4, 6.8, 1);
    ctx.fillStyle = '#e8c531';
    for (const y of [-4.2, 2.6]) ctx.fillRect(17.4, y, 1.6, 1.6);
  });
}

function drawMegaTrack(ctx, tank) {
  turned(ctx, tank.angle, () => {
    ctx.fillStyle = '#1c1d19';
    roundedRect(ctx, -37, -8, 74, 16, 6);
    ctx.fillStyle = '#383a33';
    roundedRect(ctx, -35, -6, 70, 12, 4);
    const offset = ((tank.x * Math.cos(tank.angle) + tank.y * Math.sin(tank.angle)) / 2.4 % 6 + 6) % 6;
    ctx.fillStyle = '#565950';
    for (let x = 31 - offset; x > -35; x -= 6) ctx.fillRect(x, -7.4, 2.8, 14.8);
    ctx.fillStyle = '#7a2a24'; // a plate that protects it
    roundedRect(ctx, -22, -2.6, 44, 5.2, 1.5);
  });
}

function drawMegaTurret(ctx, tank) {
  turned(ctx, tank.barrelAngle, () => {
    barrel(ctx, -4, 4.2, 6, 30);
    barrel(ctx, 4, 4.2, 6, 30);
    polygon(ctx, octagon(15), '#5a1a16', '#2a0d0b');
    polygon(ctx, octagon(12), '#a8322a');
    ctx.fillStyle = '#e0b040';
    circle(ctx, -3, 0, 3.2);
    ctx.fillStyle = 'rgba(255,255,255,0.15)';
    circle(ctx, -3, -5.5, 4);
  });
}

function drawTruck(ctx, tank) {
  turned(ctx, tank.angle, () => {
    ctx.fillStyle = SHADOW;
    roundedRect(ctx, -19, -7, 42, 22, 3);
    ctx.fillStyle = DARK;
    for (const x of [-16, -8, 10]) for (const y of [-12, 8.6]) roundedRect(ctx, x, y, 6.5, 3.6, 1.2);
    ctx.fillStyle = '#2f4a2a';
    ctx.fillRect(-20, -9.5, 38, 19);
    ctx.fillStyle = '#6f8f52'; // canvas over the load
    roundedRect(ctx, -20, -10.4, 25, 20.8, 3);
    ctx.strokeStyle = 'rgba(30,45,22,0.45)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    for (const x of [-14, -7.5, -1]) { ctx.moveTo(x, -10); ctx.lineTo(x, 10); }
    ctx.stroke();
    ctx.fillStyle = 'rgba(255,255,255,0.13)';
    ctx.fillRect(-19, -9.4, 23, 4);
    ctx.fillStyle = '#4f7a3a';
    roundedRect(ctx, 6.5, -9, 13, 18, 3);
    ctx.fillStyle = '#bfe0ea';
    roundedRect(ctx, 11.5, -7.2, 3.4, 14.4, 1);
    ctx.fillStyle = '#fff3b0';
    for (const y of [-7.4, 5]) ctx.fillRect(18.4, y, 1.6, 2.4);
    ctx.fillStyle = 'rgba(255,255,255,0.92)'; // everyone sees who is on your side
    star(ctx, -7.5, 0, 4.6);
  });
}

export const STRONGHOLDS = {
  Bunker: drawBunker,
  Tower: drawTower,
  Generator: drawGenerator,
  Radar: drawRadar,
  Gate: drawGate,
  MegaTank: drawMegaHull,
  MegaTrack: drawMegaTrack,
  MegaTurret: drawMegaTurret,
  Truck: drawTruck
};

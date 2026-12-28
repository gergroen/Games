// Paints everything that stands or lies on the battlefield. Each thing is painted once on its own
// small canvas (see scenery.js), so these functions may take their time. The light comes from the upper left.

const TAU = Math.PI * 2;
const SHADOW = 'rgba(0,0,0,0.3)';
const SHADOW_X = 8, SHADOW_Y = 10;
const FRONT = 14; // the height of the front of a building, below its roof

/** A small random generator, so a thing looks the same every time it is painted. */
export function createRandom(seed) {
  let state = seed | 0;
  return (min = 0, max = 1) => {
    state = (state + 0x6d2b79f5) | 0;
    let t = Math.imul(state ^ (state >>> 15), 1 | state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return min + ((t ^ (t >>> 14)) >>> 0) / 4294967296 * (max - min);
  };
}

const pick = (random, items) => items[Math.floor(random(0, items.length))];

function disc(ctx, x, y, radius, color) {
  ctx.fillStyle = color;
  ctx.beginPath();
  ctx.arc(x, y, radius, 0, TAU);
  ctx.fill();
}

function lines(ctx, color, width, draw) {
  ctx.strokeStyle = color;
  ctx.lineWidth = width;
  ctx.beginPath();
  draw((x1, y1, x2, y2) => { ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); });
  ctx.stroke();
}

/** An irregular outline: how far each of its points is from the middle, as a share of the radius. */
const createOutline = (random, points, min, max) => Array.from({ length: points }, () => random(min, max));

function traceOutline(ctx, outline, radius, isSmooth, x = 0, y = 0) {
  const at = i => {
    const angle = i % outline.length / outline.length * TAU, distance = outline[i % outline.length] * radius;
    return [x + Math.cos(angle) * distance, y + Math.sin(angle) * distance];
  };
  ctx.beginPath();
  for (let i = 0; i < outline.length; i++) {
    const [x1, y1] = at(i), [x2, y2] = at(i + 1);
    if (!isSmooth) ctx.lineTo(x1, y1);
    else if (i === 0) ctx.moveTo((x1 + x2) / 2, (y1 + y2) / 2);
    if (isSmooth) {
      const [x3, y3] = at(i + 2);
      ctx.quadraticCurveTo(x2, y2, (x2 + x3) / 2, (y2 + y3) / 2);
    }
  }
  ctx.closePath();
}

// --- Buildings ---

/** A roof with two sides; the ridge runs along the longest one. */
function gableRoof(ctx, width, height, light, dark, line) {
  const isWide = width >= height;
  ctx.fillStyle = light;
  ctx.fillRect(0, 0, width, height);
  ctx.fillStyle = dark;
  if (isWide) ctx.fillRect(0, height / 2, width, height / 2);
  else ctx.fillRect(width / 2, 0, width / 2, height);
  lines(ctx, line, 1, add => {
    for (let i = 7; i < (isWide ? height : width); i += 7) {
      if (isWide) add(0, i, width, i);
      else add(i, 0, i, height);
    }
  });
  lines(ctx, 'rgba(255,255,255,0.45)', 2.5, add => isWide ? add(0, height / 2, width, height / 2) : add(width / 2, 0, width / 2, height));
}

function flatRoof(ctx, width, height, world, random) {
  ctx.fillStyle = '#e6c793';
  ctx.fillRect(0, 0, width, height);
  ctx.fillStyle = '#c9a26b';
  ctx.fillRect(7, 7, width - 14, height - 14);
  ctx.fillStyle = 'rgba(90,58,26,0.3)'; // the shadow of the edge
  ctx.fillRect(7, 7, width - 14, 5);
  ctx.fillRect(7, 7, 5, height - 14);
  const x = random(0.3, 0.5) * width, y = random(0.42, 0.58) * height;
  if (random() < 0.5) {
    disc(ctx, x + 3, y + 4, 19, 'rgba(90,58,26,0.35)');
    disc(ctx, x, y, 19, '#dcb77f');
    disc(ctx, x - 5, y - 6, 9, '#f0d6a8');
  } else {
    ctx.fillStyle = '#6d4a2a';
    ctx.fillRect(x - 10, y - 9, 20, 18);
    ctx.fillStyle = pick(random, ['#b0473a', '#2f7d86', '#8a5aa0']); // a carpet that hangs out to dry
    ctx.fillRect(x + 16, y - 12, 14, 24);
    ctx.fillStyle = 'rgba(255,255,255,0.35)';
    ctx.fillRect(x + 16, y - 6, 14, 3);
    ctx.fillRect(x + 16, y + 4, 14, 3);
  }
}

function drawFront(ctx, width, height, color, world, random) {
  const y = height - FRONT;
  ctx.fillStyle = color;
  ctx.fillRect(0, y, width, FRONT);
  ctx.fillStyle = 'rgba(0,0,0,0.3)'; // the shadow of the roof
  ctx.fillRect(0, y, width, 3);
  const door = width * random(0.35, 0.6);
  ctx.fillStyle = '#4a3120';
  ctx.fillRect(door, y + 3, 10, FRONT - 3);
  ctx.fillStyle = world.isDark ? '#ffd873' : '#3f5563';
  for (let x = 10; x < width - 16; x += 22) {
    if (Math.abs(x - door) > 13) ctx.fillRect(x, y + 4, 9, 6);
  }
}

/** Where the smoke comes out, relative to the upper left corner. */
export const chimneyOf = ({ width, height }) =>
  width >= height ? { x: width * 0.76, y: (height - FRONT) / 2 - 4 } : { x: width / 2 - 4, y: height * 0.24 };

function house(ctx, width, height, world, random) {
  ctx.fillStyle = SHADOW;
  ctx.fillRect(SHADOW_X, SHADOW_Y, width, height);
  drawFront(ctx, width, height, world.house.front, world, random);
  const roof = height - FRONT;
  if (world.house.isFlat) {
    flatRoof(ctx, width, roof, world, random);
  } else {
    const [light, dark] = pick(random, world.house.roofs);
    gableRoof(ctx, width, roof, light, dark, 'rgba(0,0,0,0.13)');
    if (world.house.hasSnow) snowOnRoof(ctx, width, roof, random);
    const chimney = chimneyOf({ width, height });
    ctx.fillStyle = 'rgba(0,0,0,0.3)';
    ctx.fillRect(chimney.x - 3, chimney.y - 2, 16, 16);
    ctx.fillStyle = '#7c5a4c';
    ctx.fillRect(chimney.x - 7, chimney.y - 7, 14, 14);
    ctx.fillStyle = '#231a17';
    ctx.fillRect(chimney.x - 4, chimney.y - 4, 8, 8);
  }
  outlineBox(ctx, width, height);
}

/** A thick layer of snow that leaves the edge of the roof free. */
function snowOnRoof(ctx, width, height, random) {
  ctx.fillStyle = '#eef5f9';
  ctx.beginPath();
  const inset = () => random(2, 9);
  for (let x = 4; x < width - 8; x += 14) ctx.lineTo(x, inset());
  for (let y = 4; y < height - 8; y += 14) ctx.lineTo(width - inset(), y);
  for (let x = width - 4; x > 8; x -= 14) ctx.lineTo(x, height - inset());
  for (let y = height - 4; y > 8; y -= 14) ctx.lineTo(inset(), y);
  ctx.closePath();
  ctx.fill();
  ctx.save();
  ctx.clip();
  ctx.fillStyle = 'rgba(120,150,175,0.35)';
  if (width >= height) ctx.fillRect(0, height / 2, width, height / 2);
  else ctx.fillRect(width / 2, 0, width / 2, height);
  ctx.restore();
}

function outlineBox(ctx, width, height) {
  ctx.strokeStyle = 'rgba(30,22,14,0.75)';
  ctx.lineWidth = 2;
  ctx.strokeRect(0, 0, width, height);
}

function barn(ctx, width, height, world) {
  ctx.fillStyle = SHADOW;
  ctx.fillRect(SHADOW_X, SHADOW_Y, width, height);
  const front = FRONT + 6, roof = height - front;
  ctx.fillStyle = '#a03426';
  ctx.fillRect(0, roof, width, front);
  ctx.fillStyle = 'rgba(0,0,0,0.3)';
  ctx.fillRect(0, roof, width, 3);
  const door = width / 2 - 17;
  ctx.fillStyle = '#7e2519';
  ctx.fillRect(door, roof + 3, 34, front - 3);
  ctx.strokeStyle = '#efe6d6';
  ctx.lineWidth = 2;
  ctx.strokeRect(door, roof + 4, 34, front - 4);
  lines(ctx, '#efe6d6', 1.5, add => {
    for (const x of [door, door + 17]) {
      add(x, roof + 4, x + 17, height);
      add(x + 17, roof + 4, x, height);
    }
  });
  gableRoof(ctx, width, roof, '#8d959b', '#69727a', 'rgba(0,0,0,0.12)');
  ctx.fillStyle = world.isDark ? '#ffd873' : '#c9d6dd'; // skylights
  for (const share of [0.2, 0.7]) {
    if (width >= roof) ctx.fillRect(width * share, roof * 0.68, 16, 10);
    else ctx.fillRect(width * 0.68, roof * share, 10, 16);
  }
  outlineBox(ctx, width, height);
}

function wall(ctx, width, height, world, random) {
  const top = height - 10;
  ctx.fillStyle = SHADOW;
  ctx.fillRect(SHADOW_X, SHADOW_Y, width, height);
  ctx.fillStyle = world.wall.side;
  ctx.fillRect(0, 0, width, height);
  ctx.fillStyle = world.wall.top;
  ctx.fillRect(0, 0, width, top);

  // Bricks, each with its own shade
  const rows = Math.max(1, Math.round(top / 18)), rowHeight = top / rows;
  for (let row = 0; row < rows; row++) {
    for (let x = row % 2 ? -18 : 0; x < width; x += 36) {
      const left = Math.max(x, 0), right = Math.min(x + 36, width);
      ctx.fillStyle = random() < 0.5 ? `rgba(0,0,0,${random(0, 0.14)})` : `rgba(255,255,255,${random(0, 0.12)})`;
      ctx.fillRect(left, row * rowHeight, right - left, rowHeight);
      ctx.strokeStyle = world.wall.line;
      ctx.lineWidth = 1.5;
      ctx.strokeRect(left, row * rowHeight, right - left, rowHeight);
    }
  }
  ctx.strokeStyle = world.wall.edge;
  ctx.lineWidth = 2;
  ctx.strokeRect(0, 0, width, height);
}

function silo(ctx, radius) {
  disc(ctx, SHADOW_X, SHADOW_Y, radius, SHADOW);
  const metal = ctx.createRadialGradient(-radius * 0.4, -radius * 0.4, 2, 0, 0, radius);
  metal.addColorStop(0, '#eef2f4');
  metal.addColorStop(0.6, '#aab4ba');
  metal.addColorStop(1, '#6d777e');
  disc(ctx, 0, 0, radius, metal);
  lines(ctx, 'rgba(50,60,68,0.35)', 1.5, add => {
    for (let i = 0; i < 10; i++) add(0, 0, Math.cos(i / 10 * TAU) * radius, Math.sin(i / 10 * TAU) * radius);
  });
  disc(ctx, 0, 0, radius * 0.16, '#5b656c');
  ring(ctx, radius, 'rgba(30,36,40,0.8)', 2);
}

function ring(ctx, radius, color, width) {
  ctx.strokeStyle = color;
  ctx.lineWidth = width;
  ctx.beginPath();
  ctx.arc(0, 0, radius, 0, TAU);
  ctx.stroke();
}

function hayBale(ctx, radius) {
  disc(ctx, 5, 7, radius, SHADOW);
  disc(ctx, 0, 0, radius, '#c79f3f');
  ctx.strokeStyle = '#8f6d22';
  ctx.lineWidth = 1.8;
  ctx.beginPath();
  for (let angle = 0; angle < TAU * 3.6; angle += 0.3) {
    const distance = angle / (TAU * 3.6) * (radius - 2);
    ctx.lineTo(Math.cos(angle) * distance, Math.sin(angle) * distance);
  }
  ctx.stroke();
  ring(ctx, radius, '#6f5418', 2);
}

function igloo(ctx, radius) {
  disc(ctx, SHADOW_X, SHADOW_Y, radius, 'rgba(40,70,95,0.3)');
  ctx.fillStyle = '#c3d8e5'; // the entrance
  ctx.fillRect(-13, radius * 0.5, 26, radius * 0.5 + 4);
  ctx.fillStyle = '#26394a';
  ctx.beginPath();
  ctx.arc(0, radius + 4, 9, Math.PI, 0);
  ctx.fill();

  const dome = radius * 0.94;
  const snow = ctx.createRadialGradient(-dome * 0.4, -dome * 0.45, 3, 0, 0, dome);
  snow.addColorStop(0, '#ffffff');
  snow.addColorStop(0.65, '#dfeaf2');
  snow.addColorStop(1, '#a9c1d2');
  disc(ctx, 0, -2, dome, snow);
  ctx.save();
  ctx.translate(0, -2);
  for (const [i, share] of [0.38, 0.7, 1].entries()) {
    ring(ctx, dome * share, 'rgba(95,130,155,0.55)', 1.5);
    const blocks = 6 + i * 4, inner = i === 0 ? 0 : [0.38, 0.7][i - 1];
    lines(ctx, 'rgba(95,130,155,0.55)', 1.5, add => {
      for (let b = 0; b < blocks; b++) {
        const cos = Math.cos((b + i / 2) / blocks * TAU) * dome, sin = Math.sin((b + i / 2) / blocks * TAU) * dome;
        add(cos * inner, sin * inner, cos * share, sin * share);
      }
    });
  }
  ctx.restore();
}

// --- Plants ---

const LARGE_TREE = 32; // from this radius on it is a group of trees

function tree(ctx, radius, world, random) {
  const single = { Oak: oak, Palm: palm, Pine: pine }[world.tree];
  if (radius <= LARGE_TREE) {
    single(ctx, 0, 0, radius, random);
    return;
  }
  const size = world.tree === 'Palm' ? 13 : radius * 0.46;
  const count = world.tree === 'Palm' ? 3 : 6;
  const start = random(0, TAU);
  const spots = Array.from({ length: count }, (_, i) => {
    const angle = start + i / count * TAU, distance = radius - size;
    return { x: Math.cos(angle) * distance, y: Math.sin(angle) * distance };
  });
  if (world.tree === 'Palm') undergrowth(ctx, radius, random);
  else spots.push({ x: 0, y: 0 });
  // The lowest ones stand in front
  spots.sort((a, b) => a.y - b.y).forEach(({ x, y }) => single(ctx, x, y, size * random(0.92, 1.08), random));
}

function oak(ctx, x, y, radius, random) {
  const size = radius * 1.22; // the leaves hang over
  const [dark, middle, light] = pick(random, [
    ['#28421d', '#3b5e2a', '#5c8440'], ['#2f4719', '#4b6a26', '#759640'], ['#23402a', '#34603c', '#558758']
  ]);
  const isFruitTree = random() < 0.16;
  disc(ctx, x + 7, y + 9, size * 0.95, 'rgba(0,0,0,0.28)');
  const leaves = (count, distance, leaf, color, shift) => {
    const start = random(0, TAU);
    for (let i = 0; i < count; i++) {
      const angle = start + i / count * TAU;
      disc(ctx, x + Math.cos(angle) * size * distance - shift, y + Math.sin(angle) * size * distance - shift, size * leaf * random(0.85, 1.1), color);
    }
  };
  disc(ctx, x, y, size * 0.7, dark);
  leaves(9, 0.62, 0.4, dark, 0);
  leaves(8, 0.44, 0.34, middle, size * 0.06);
  leaves(5, 0.24, 0.22, light, size * 0.2);
  if (isFruitTree) {
    for (let i = 0; i < 9; i++) disc(ctx, x + random(-0.65, 0.65) * size, y + random(-0.65, 0.65) * size, 2.4, '#d8402f');
  }
}

function palm(ctx, x, y, radius, random) {
  const start = random(0, TAU), count = 8;
  const fronds = Array.from({ length: count }, (_, i) => ({
    angle: start + (i + random(-0.2, 0.2)) / count * TAU, length: radius * random(2.5, 3.1), bend: random(-0.35, 0.35)
  }));
  const drawFronds = (leaf, rib) => {
    for (const { angle, length, bend } of fronds) {
      const at = share => {
        const direction = angle + bend * share * share;
        return [Math.cos(direction) * length * share, Math.sin(direction) * length * share, direction];
      };
      lines(ctx, leaf, 2.6, add => {
        for (let share = 0.14; share < 1; share += 0.075) {
          const [fx, fy, direction] = at(share);
          const size = 10.5 * Math.sin(Math.PI * (0.15 + 0.8 * share)) + 2;
          for (const side of [-0.85, 0.85]) add(fx, fy, fx + Math.cos(direction + side) * size, fy + Math.sin(direction + side) * size);
        }
      });
      lines(ctx, rib, 2, add => {
        for (let share = 0; share < 1; share += 0.2) add(...at(share).slice(0, 2), ...at(share + 0.2).slice(0, 2));
      });
    }
  };
  ctx.save();
  ctx.translate(x + 9, y + 12);
  drawFronds('rgba(40,24,8,0.16)', 'rgba(40,24,8,0.16)');
  ctx.restore();
  disc(ctx, x, y, radius * 0.85, '#6b4d2c');
  ctx.save();
  ctx.translate(x, y);
  drawFronds('#3f7a35', '#a3bf5a');
  for (let i = 0; i < 3; i++) disc(ctx, Math.cos(start + i * 2.1) * 5, Math.sin(start + i * 2.1) * 5, 4, '#5a3a1e');
  ctx.restore();
}

function undergrowth(ctx, radius, random) {
  for (let i = 0; i < 16; i++) {
    const angle = random(0, TAU), distance = random(0, radius * 0.85);
    disc(ctx, Math.cos(angle) * distance, Math.sin(angle) * distance, random(5, 9), pick(random, ['#5d7a35', '#4c6a30', '#78904a']));
  }
}

function pine(ctx, x, y, radius, random) {
  const size = radius * 1.28, start = random(0, TAU), points = 11;
  const layer = (cx, cy, reach, color) => {
    ctx.fillStyle = color;
    ctx.beginPath();
    for (let i = 0; i < points * 2; i++) {
      const angle = start + i / (points * 2) * TAU, distance = i % 2 ? reach * 0.68 : reach;
      ctx.lineTo(cx + Math.cos(angle) * distance, cy + Math.sin(angle) * distance);
    }
    ctx.fill();
  };
  layer(x + 8, y + 10, size, 'rgba(30,55,80,0.28)');
  [['#1d4034', 1], ['#e4eef4', 0.82], ['#2b5a47', 0.72], ['#f4f9fc', 0.5], ['#39705a', 0.4], ['#ffffff', 0.2]].forEach(([color, share], i) => {
    layer(x - i * 0.7, y - i * 0.9, size * share, color);
  });
}

/** Bags in rows on top of each other. */
function sandbags(ctx, width, height, world, random) {
  ctx.fillStyle = SHADOW;
  ctx.beginPath();
  ctx.roundRect(5, 6, width, height, 6);
  ctx.fill();
  const isWide = width >= height, length = isWide ? width : height, depth = isWide ? height : width;
  const bag = (along, across, size, thickness, color) => {
    const [x, y, w, h] = isWide ? [along, across, size, thickness] : [across, along, thickness, size];
    ctx.fillStyle = color;
    ctx.strokeStyle = 'rgba(70,54,26,0.55)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.roundRect(x, y, w, h, 4);
    ctx.fill();
    ctx.stroke();
  };
  const colors = world.house.hasSnow ? ['#c9cdc8', '#dfe4e4', '#b9bcb2'] : ['#b19a63', '#a58d56', '#bda670'];
  const count = Math.max(2, Math.round(length / 20)), size = length / count, half = depth / 2;
  for (const across of [0, half]) for (let i = 0; i < count; i++) bag(i * size, across, size, half, pick(random, colors));
  for (let i = 0; i < count - 1; i++) bag((i + 0.5) * size, depth * 0.22, size, depth * 0.56, pick(random, colors));
}

/** Posts with barbed wire. A shell goes through it, a tank does not. */
function fence(ctx, width, height) {
  const isWide = width >= height, length = isWide ? width : height, middle = (isWide ? height : width) / 2;
  const at = (along, across) => isWide ? [along, across] : [across, along];
  lines(ctx, 'rgba(0,0,0,0.25)', 3, add => add(...at(4, middle + 6), ...at(length, middle + 6)));
  for (const offset of [-3.5, 0, 3.5]) {
    lines(ctx, '#aab2b6', 1.1, add => {
      add(...at(0, middle + offset), ...at(length, middle + offset));
      for (let i = 5 + offset; i < length; i += 9) add(...at(Math.max(0, i - 1.5), middle + offset - 2), ...at(i + 1.5, middle + offset + 2));
    });
  }
  const posts = Math.max(1, Math.round(length / 44));
  for (let i = 0; i <= posts; i++) {
    const [x, y] = at(5 + i * (length - 10) / posts, middle);
    disc(ctx, x + 3, y + 4, 5, 'rgba(0,0,0,0.3)');
    disc(ctx, x, y, 5, '#5b4630');
    disc(ctx, x - 1, y - 1, 3, '#8a6d4b');
  }
}

function hedge(ctx, width, height, world, random) {
  ctx.fillStyle = SHADOW;
  ctx.fillRect(SHADOW_X - 2, SHADOW_Y - 1, width, height);
  ctx.fillStyle = '#26401c';
  ctx.fillRect(0, 0, width, height);
  const leaves = (color, count, shift) => {
    for (let i = 0; i < count; i++) disc(ctx, random(3, width - 3) - shift, random(3, height - 3) - shift, random(3.5, 7), color);
  };
  const count = width * height / 55;
  leaves('#2d4c21', count, 0);
  leaves('#40682d', count * 0.7, 1);
  leaves('#5b8840', count * 0.3, 2);
}

function cactus(ctx, radius, world, random) {
  const start = random(0, TAU);
  const parts = [[0, 0, 0.78], [start, 0.62, 0.45], [start + random(2, 4), 0.62, 0.4]];
  for (const [angle, distance, size] of parts) disc(ctx, Math.cos(angle) * distance * radius + 6, Math.sin(angle) * distance * radius + 8, size * radius, 'rgba(60,36,10,0.3)');
  for (const [angle, distance, size] of parts.reverse()) {
    ctx.save();
    ctx.translate(Math.cos(angle) * distance * radius, Math.sin(angle) * distance * radius);
    disc(ctx, 0, 0, size * radius, '#2f6b3c');
    disc(ctx, -1.5, -1.5, size * radius * 0.72, '#4a8f52');
    lines(ctx, 'rgba(20,58,30,0.7)', 1.2, add => {
      for (let i = 0; i < 8; i++) add(0, 0, Math.cos(i / 8 * TAU) * size * radius, Math.sin(i / 8 * TAU) * size * radius);
    });
    lines(ctx, 'rgba(244,238,205,0.9)', 1, add => {
      for (let i = 0; i < 8; i++) {
        const cos = Math.cos((i + 0.5) / 8 * TAU), sin = Math.sin((i + 0.5) / 8 * TAU);
        add(cos * size * radius * 0.85, sin * size * radius * 0.85, cos * (size * radius + 3), sin * (size * radius + 3));
      }
    });
    ctx.restore();
  }
  if (random() < 0.5) disc(ctx, -1, -1, 3.2, '#e8628e');
}

// --- Rock and ice ---

function rock(ctx, radius, world, random) {
  const outline = createOutline(random, 10, 0.86, 1.04);
  ctx.fillStyle = SHADOW;
  traceOutline(ctx, outline, radius, false, SHADOW_X, SHADOW_Y);
  ctx.fill();
  ctx.fillStyle = world.rock.side;
  traceOutline(ctx, outline, radius, false);
  ctx.fill();
  ctx.strokeStyle = world.rock.edge;
  ctx.lineWidth = 2;
  ctx.stroke();

  const top = outline.map(share => share * random(0.66, 0.78)), shift = -radius * 0.1;
  lines(ctx, world.rock.line, 1.5, add => {
    outline.forEach((share, i) => {
      const cos = Math.cos(i / outline.length * TAU) * radius, sin = Math.sin(i / outline.length * TAU) * radius;
      add(cos * share, sin * share, cos * top[i] + shift, sin * top[i] + shift);
    });
  });
  ctx.fillStyle = world.rock.top;
  traceOutline(ctx, top, radius, false, shift, shift);
  ctx.fill();
  ctx.fillStyle = world.rock.light; // the part that catches the most light, or snow
  const cap = world.rock.cap ?? 0.55;
  traceOutline(ctx, top, radius * cap, false, shift * (2.8 - 1.5 * cap), shift * (3 - 1.5 * cap));
  ctx.fill();
  lines(ctx, world.rock.line, 1.5, add => {
    const x = random(-0.1, 0.2) * radius, y = random(0, 0.2) * radius;
    add(x, y, x + radius * 0.2, y + radius * 0.16);
    add(x + radius * 0.2, y + radius * 0.16, x + radius * 0.24, y + radius * 0.36);
  });
}

function iceBlock(ctx, width, height, world, random) {
  // Corners that are broken off, each by a different amount
  const cut = Array.from({ length: 4 }, () => [random(5, 16), random(5, 14)]);
  const trace = (inset, dx, dy) => {
    const right = width - inset + dx, bottom = height - inset + dy, left = inset + dx, top = inset + dy;
    ctx.beginPath();
    ctx.moveTo(left + cut[0][0], top); ctx.lineTo(right - cut[1][0], top);
    ctx.lineTo(right, top + cut[1][1]); ctx.lineTo(right, bottom - cut[2][1]);
    ctx.lineTo(right - cut[2][0], bottom); ctx.lineTo(left + cut[3][0], bottom);
    ctx.lineTo(left, bottom - cut[3][1]); ctx.lineTo(left, top + cut[0][1]);
    ctx.closePath();
  };
  ctx.fillStyle = 'rgba(40,80,110,0.3)';
  trace(0, SHADOW_X, SHADOW_Y);
  ctx.fill();
  ctx.fillStyle = '#6fb0d0';
  trace(0, 0, 0);
  ctx.fill();
  ctx.strokeStyle = '#3f7c9c';
  ctx.lineWidth = 2;
  ctx.stroke();
  const shine = ctx.createLinearGradient(0, 0, width, height);
  shine.addColorStop(0, '#f2fbff');
  shine.addColorStop(0.5, '#c2e6f5');
  shine.addColorStop(1, '#a0d3e9');
  ctx.fillStyle = shine;
  trace(7, -2, -4);
  ctx.fill();
  lines(ctx, 'rgba(255,255,255,0.9)', 2, add => {
    for (let i = 0; i < 3; i++) {
      const x = random(0.15, 0.7) * width, y = random(0.25, 0.6) * height;
      add(x, y, x + 16, y - 12);
    }
  });
  lines(ctx, 'rgba(63,124,156,0.5)', 1.2, add => {
    const x = random(0.3, 0.6) * width;
    add(x, 8, x + 9, height * 0.45);
    add(x + 9, height * 0.45, x - 4, height * 0.75);
  });
}

/** Frozen water; the snow is blown off it. */
function ice(ctx, radius, world, random) {
  const outline = createOutline(random, 18, 0.95, 1.03);
  ctx.fillStyle = '#f4f9fc';
  traceOutline(ctx, outline, radius + 7, true);
  ctx.fill();
  const shine = ctx.createLinearGradient(-radius, -radius, radius, radius);
  shine.addColorStop(0, '#d2eef9');
  shine.addColorStop(0.5, '#9fd0e6');
  shine.addColorStop(1, '#7dbad6');
  ctx.fillStyle = shine;
  traceOutline(ctx, outline, radius, true);
  ctx.fill();
  ctx.save();
  ctx.clip();
  ctx.fillStyle = 'rgba(255,255,255,0.28)'; // reflections
  for (let i = 0; i < 4; i++) {
    const x = random(-0.8, 0.6) * radius, size = random(8, 26);
    ctx.beginPath();
    ctx.moveTo(x, radius); ctx.lineTo(x + size, radius);
    ctx.lineTo(x + size + radius, -radius); ctx.lineTo(x + radius, -radius);
    ctx.fill();
  }
  ctx.strokeStyle = 'rgba(255,255,255,0.85)';
  for (let i = 0; i < 7; i++) crack(ctx, random(0, TAU), radius, random);
  for (let i = 0; i < 9; i++) { // thin patches of snow
    ctx.fillStyle = 'rgba(244,249,252,0.5)';
    ctx.beginPath();
    ctx.ellipse(random(-1, 1) * radius, random(-1, 1) * radius, random(12, 34), random(4, 10), 0.3, 0, TAU);
    ctx.fill();
  }
  ctx.restore();
}

function crack(ctx, direction, radius, random) {
  let x = Math.cos(direction) * radius, y = Math.sin(direction) * radius;
  direction += Math.PI + random(-0.5, 0.5);
  ctx.lineWidth = random(1, 2.2);
  ctx.beginPath();
  ctx.moveTo(x, y);
  for (let i = 0; i < 7; i++) {
    direction += random(-0.5, 0.5);
    x += Math.cos(direction) * radius * 0.13;
    y += Math.sin(direction) * radius * 0.13;
    ctx.lineTo(x, y);
  }
  ctx.stroke();
}

// --- Water ---

function water(ctx, radius, world, random) {
  const outline = createOutline(random, 14, 0.95, 1.04);
  const { bank, shallow, deep } = world.water;
  ctx.fillStyle = bank;
  traceOutline(ctx, outline, radius + 7, true);
  ctx.fill();
  const depth = ctx.createRadialGradient(0, 0, radius * 0.2, 0, 0, radius);
  depth.addColorStop(0, deep);
  depth.addColorStop(0.75, deep);
  depth.addColorStop(1, shallow);
  ctx.fillStyle = depth;
  traceOutline(ctx, outline, radius, true);
  ctx.fill();
  if (world.tree !== 'Oak') return;

  for (let i = 0; i < 5; i++) { // water lilies
    const angle = random(0, TAU), distance = radius * random(0.45, 0.78), size = random(5, 8);
    ctx.fillStyle = '#5f9444';
    ctx.beginPath();
    ctx.moveTo(Math.cos(angle) * distance, Math.sin(angle) * distance);
    ctx.arc(Math.cos(angle) * distance, Math.sin(angle) * distance, size, angle, angle + TAU * 0.88);
    ctx.fill();
    if (i < 2) disc(ctx, Math.cos(angle) * distance + 2, Math.sin(angle) * distance - 2, 2.6, '#f6dbe6');
  }
  lines(ctx, '#7d9a4a', 2, add => { // reeds
    for (let i = 0; i < 26; i++) {
      const angle = 2.2 + random(-0.5, 0.5) + (i % 2) * 2.4, x = Math.cos(angle) * radius * random(0.92, 1.03), y = Math.sin(angle) * radius * random(0.92, 1.03);
      add(x, y, x + random(-4, 4), y - random(8, 15));
    }
  });
}

/** Flat pieces of ice that drift around in open water; drawn on every frame. */
export function createFloes(radius, random) {
  const spots = [{ angle: 0, distance: 0 }, ...Array.from({ length: 5 }, (_, i) => ({ angle: (i + random(-0.15, 0.15)) / 5 * TAU, distance: radius * 0.63 }))];
  return spots.map(spot => {
    const outline = createOutline(random, 7, 0.75, 1.05), size = radius * random(0.2, 0.27);
    const path = new Path2D();
    outline.forEach((share, i) => path.lineTo(Math.cos(i / 7 * TAU) * share * size, Math.sin(i / 7 * TAU) * share * size));
    path.closePath();
    return { ...spot, path, turn: random(0, TAU), phase: random(0, TAU) };
  });
}

// --- Ground ---

function sand(ctx, radius) {
  const shade = ctx.createRadialGradient(0, 0, radius * 0.2, 0, 0, radius);
  shade.addColorStop(0, 'rgba(120,82,36,0.6)');
  shade.addColorStop(0.85, 'rgba(140,100,50,0.45)');
  shade.addColorStop(1, 'rgba(140,100,50,0)');
  disc(ctx, 0, 0, radius, shade);
  for (let distance = radius * 0.18; distance < radius * 0.9; distance += radius * 0.16) ring(ctx, distance, 'rgba(92,60,24,0.35)', 2.4);
}

function grass(ctx, radius, world, random) {
  const outline = createOutline(random, 16, 0.9, 1.04);
  ctx.fillStyle = 'rgba(122,140,62,0.55)';
  traceOutline(ctx, outline, radius, true);
  ctx.fill();
  ctx.fillStyle = 'rgba(92,124,50,0.75)';
  traceOutline(ctx, outline, radius * 0.86, true);
  ctx.fill();
  lines(ctx, '#7fa046', 1.6, add => {
    for (let i = 0; i < 90; i++) {
      const angle = random(0, TAU), distance = radius * random(0.6, 0.94), x = Math.cos(angle) * distance, y = Math.sin(angle) * distance;
      add(x, y, x - 2, y - 6);
      add(x, y, x + 2, y - 7);
    }
  });
}

function field(ctx, width, height, world, random) {
  const [soil, crop, light] = pick(random, [
    ['#94752f', '#c4a03c', '#e2c768'], ['#53401f', '#4f7a2e', '#7da546'], ['#4a3622', '#6b4f31', '#80613f']
  ]);
  ctx.fillStyle = soil;
  ctx.fillRect(0, 0, width, height);
  const isWide = width >= height, length = isWide ? width : height, rows = isWide ? height : width;
  for (let row = 6; row < rows - 3; row += 11) {
    for (let at = 3; at < length - 5; at += 7) {
      const shift = random(-1.5, 1.5), size = random(5, 8);
      ctx.fillStyle = random() < 0.35 ? light : crop;
      if (isWide) ctx.fillRect(at, row + shift, size, 5);
      else ctx.fillRect(row + shift, at, 5, size);
    }
  }
  ctx.strokeStyle = 'rgba(40,28,12,0.4)';
  ctx.lineWidth = 3;
  ctx.strokeRect(0, 0, width, height);
}

function road(ctx, width, height, world, random) {
  const isWide = width >= height, length = isWide ? width : height, size = isWide ? height : width;
  if (!isWide) ctx.transform(0, 1, 1, 0, 0, 0);
  ctx.fillStyle = world.road.edge;
  roughStrip(ctx, 0, length, 0, size, random);
  ctx.fillStyle = world.road.middle;
  roughStrip(ctx, 5, length - 5, 5, size - 5, random);
  ctx.fillStyle = world.road.edge; // ruts
  roughStrip(ctx, 12, length - 12, size * 0.28, size * 0.36, random, 1);
  roughStrip(ctx, 12, length - 12, size * 0.64, size * 0.72, random, 1);
  for (let i = 0; i < length / 14; i++) disc(ctx, random(8, length - 8), random(6, size - 6), random(1, 2.4), world.road.stone);
}

function roughStrip(ctx, left, right, top, bottom, random, rough = 3) {
  ctx.beginPath();
  for (let x = left; x < right; x += 16) ctx.lineTo(x, top + random(0, rough));
  ctx.lineTo(right, top);
  for (let x = right; x > left; x -= 16) ctx.lineTo(x, bottom - random(0, rough));
  ctx.lineTo(left, bottom);
  ctx.closePath();
  ctx.fill();
}

// --- Small things that do nothing ---

function flowers(ctx, random) {
  const color = pick(random, ['#f3f0e2', '#efcf4a', '#d98ab8', '#9fb2ec']);
  for (let i = 0; i < 6; i++) {
    const x = random(-14, 14), y = random(-11, 11);
    disc(ctx, x, y, 2.6, color);
    disc(ctx, x, y, 1.1, '#8a6a1f');
  }
}

const tuft = color => (ctx, random) => lines(ctx, color, 1.7, add => {
  for (let i = 0; i < 8; i++) {
    const x = random(-9, 9), y = random(-5, 5);
    add(x, y, x + random(-4, 4), y - random(6, 11));
  }
});

const pebbles = (color, light) => (ctx, random) => {
  for (let i = 0; i < 4; i++) {
    const x = random(-13, 13), y = random(-9, 9), size = random(1.8, 4);
    disc(ctx, x + 1, y + 1.5, size, 'rgba(0,0,0,0.25)');
    disc(ctx, x, y, size, color);
    disc(ctx, x - size * 0.3, y - size * 0.3, size * 0.45, light);
  }
};

function ripples(ctx, random) {
  ctx.strokeStyle = 'rgba(128,92,46,0.45)';
  ctx.lineWidth = 2;
  for (let i = 0; i < 4; i++) {
    ctx.beginPath();
    ctx.arc(random(-3, 3), i * 8 + 14, 34 - i * 3, Math.PI * 1.25, Math.PI * 1.75);
    ctx.stroke();
  }
}

function drift(ctx, random) {
  const outline = createOutline(random, 9, 0.7, 1.05), size = random(24, 36);
  ctx.save();
  ctx.scale(1, 0.4);
  ctx.fillStyle = 'rgba(140,165,186,0.3)';
  traceOutline(ctx, outline, size, true, 3, 10);
  ctx.fill();
  ctx.fillStyle = 'rgba(255,255,255,0.5)';
  traceOutline(ctx, outline, size, true);
  ctx.fill();
  traceOutline(ctx, outline, size * 0.65, true, -3, -5);
  ctx.fill();
  ctx.restore();
}

/** A spot where the ground has a slightly different colour. */
const shade = color => (ctx, random) => {
  const outline = createOutline(random, 11, 0.65, 1), size = random(60, 74);
  ctx.fillStyle = color;
  for (const share of [1, 0.84, 0.66]) {
    traceOutline(ctx, outline, size * share, true);
    ctx.fill();
  }
};

function mushrooms(ctx, random) {
  for (let i = 0; i < 4; i++) {
    const x = i * 9 - 14 + random(-2, 2), y = random(-6, 6), size = random(3.5, 5.5);
    disc(ctx, x + 2, y + 3, size, 'rgba(0,0,0,0.3)');
    disc(ctx, x, y, size, '#c23a2c');
    for (const [dx, dy] of [[-0.4, -0.3], [0.35, -0.1], [-0.05, 0.45]]) disc(ctx, x + dx * size, y + dy * size, 1, '#f6efe2');
  }
}

function footprints(ctx) {
  ctx.fillStyle = 'rgba(110,138,162,0.6)';
  for (let i = 0; i < 9; i++) {
    ctx.beginPath();
    ctx.ellipse(-60 + i * 15, i % 2 * 9 - 4 + Math.sin(i / 2) * 9, 4.5, 2.6, 0.15, 0, TAU);
    ctx.fill();
  }
}

function skull(ctx) {
  ctx.fillStyle = '#efe6cf';
  ctx.beginPath();
  ctx.ellipse(0, 0, 7, 6, 0, 0, TAU);
  ctx.ellipse(0, 7, 3.6, 6, 0, 0, TAU);
  ctx.fill();
  ctx.strokeStyle = '#efe6cf';
  ctx.lineWidth = 2.6;
  ctx.beginPath();
  ctx.moveTo(-5, -3); ctx.quadraticCurveTo(-14, -3, -13, -11);
  ctx.moveTo(5, -3); ctx.quadraticCurveTo(14, -3, 13, -11);
  ctx.stroke();
  disc(ctx, -3, 0, 1.6, '#4a3a22');
  disc(ctx, 3, 0, 1.6, '#4a3a22');
}

/** Per kind of tree, because that says the most about a world. */
export const DECORATIONS = {
  Oak: {
    common: [shade('rgba(116,136,66,0.05)'), tuft('#6d8445'), flowers, shade('rgba(24,34,14,0.05)'), tuft('#5c7539'), flowers, pebbles('#7d7a6c', '#a5a294')],
    rare: mushrooms
  },
  Palm: {
    common: [shade('rgba(236,204,146,0.07)'), ripples, tuft('#8c7a3c'), shade('rgba(128,92,46,0.04)'), ripples, pebbles('#a37a4a', '#d0a873'), pebbles('#8c6338', '#bb9160')],
    rare: skull
  },
  Pine: {
    common: [shade('rgba(255,255,255,0.09)'), drift, tuft('#8a8f7c'), shade('rgba(140,168,192,0.06)'), drift, drift, pebbles('#7e8d99', '#f3f8fb')],
    rare: footprints
  }
};

/** Painted from the upper left corner, with a width and a height. */
export const BOXES = {
  Wall: wall, House: house, Barn: barn, Hedge: hedge, IceBlock: iceBlock, Sandbags: sandbags, Fence: fence, Field: field, Road: road
};

/** Painted around the middle, with a radius. */
export const ROUND = {
  Silo: silo, HayBale: hayBale, Tree: tree, Rock: rock, Cactus: cactus, Igloo: igloo, Water: water, Sand: sand, Ice: ice, Grass: grass
};

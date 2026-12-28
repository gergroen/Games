// How every world looks.

const GRASS = {
  tree: 'Oak',
  rock: { side: '#5c5b54', top: '#87867c', light: '#a5a499', line: 'rgba(40,40,34,0.45)', edge: '#3a3a34' },
  water: { bank: '#5a5232', shallow: '#4f8f9f', deep: '#2f6484' },
  road: { edge: '#64583a', middle: '#85754e', stone: '#a5966e' },
  house: { front: '#d9cbae', roofs: [['#b0503f', '#8a3a2d'], ['#6d7a88', '#525d69'], ['#9a6a45', '#784f31'], ['#bb9a58', '#977a41']] }
};
const GRASS_WALL = { side: '#5d564a', top: '#8d8473', line: 'rgba(60,54,44,0.55)', edge: '#3c362c' };
const DARK_SHOTS = { Player: ['#fff0a8', 'rgba(255,230,120,0.4)'], Enemy: ['#ff9a70', 'rgba(255,120,80,0.4)'] };
const LIGHT_SHOTS = { Player: ['#1d5fb4', 'rgba(29,95,180,0.35)'], Enemy: ['#c8200c', 'rgba(200,32,12,0.35)'] };

export const WORLDS = {
  Grassland: {
    ...GRASS,
    ground: '#46532f', specks: ['rgba(98,116,62,0.35)', 'rgba(38,46,26,0.3)'],
    outside: '#1b2016', track: '#1e2417', wall: GRASS_WALL, shots: DARK_SHOTS
  },
  Desert: {
    ground: '#bf9c63', specks: ['rgba(232,202,146,0.45)', 'rgba(128,96,54,0.25)'],
    outside: '#4a3a22', track: '#6b4f2a', shots: LIGHT_SHOTS,
    wall: { side: '#7d4f2e', top: '#b87c4c', line: 'rgba(96,58,32,0.6)', edge: '#5e3a20' },
    tree: 'Palm',
    rock: { side: '#8a5532', top: '#b97b4b', light: '#d49b66', line: 'rgba(84,46,20,0.5)', edge: '#5e3a20' },
    water: { bank: '#8f7a42', shallow: '#5cc3b4', deep: '#23879a' },
    road: { edge: '#a8834f', middle: '#cfac73', stone: '#93703f' },
    house: { front: '#b98d57', isFlat: true }
  },
  Snow: {
    ground: '#d3dde4', specks: ['rgba(255,255,255,0.8)', 'rgba(140,165,186,0.25)'],
    outside: '#8397a6', track: '#74899a', shots: LIGHT_SHOTS, hasSnowfall: true,
    wall: { side: '#59656f', top: '#f3f8fb', line: 'rgba(140,162,180,0.55)', edge: '#46525c' },
    tree: 'Pine',
    rock: { side: '#66737e', top: '#8d9aa5', light: '#f1f6fa', cap: 0.9, line: 'rgba(50,62,72,0.45)', edge: '#46525c' },
    water: { bank: '#f4f9fc', shallow: '#4f93b3', deep: '#1f5577' },
    road: { edge: '#b3c1cc', middle: '#c3ced7', stone: '#98a8b5' },
    house: { front: '#7a5236', hasSnow: true, roofs: [['#7a4a34', '#5e3626'], ['#56636f', '#404b55']] }
  },
  Night: {
    ...GRASS,
    ground: '#3c4a33', specks: ['rgba(98,116,72,0.3)', 'rgba(26,34,24,0.35)'],
    outside: '#0a0d0a', track: '#171c13', wall: GRASS_WALL, shots: DARK_SHOTS, isDark: true
  }
};

/** Finds out how a map looks at every spot: a map of the campaign has snow in the north and desert in the south. */
export function createRegions({ world, regions }) {
  if (!regions) return { worldAt: () => WORLDS[world], worlds: [WORLDS[world]] };
  const { step, snowBorder, desertBorder } = regions;
  const borderAt = (border, x) => {
    const position = Math.min(Math.max(x / step, 0), border.length - 1.001), index = Math.floor(position);
    return border[index] + (border[index + 1] - border[index]) * (position - index);
  };
  return {
    worldAt: (x, y) => y < borderAt(snowBorder, x) ? WORLDS.Snow : y > borderAt(desertBorder, x) ? WORLDS.Desert : WORLDS.Grassland,
    worlds: [WORLDS.Grassland, WORLDS.Snow, WORLDS.Desert],
    snowAt: x => borderAt(snowBorder, x),
    desertAt: x => borderAt(desertBorder, x),
    step
  };
}

const random = (min, max) => min + Math.random() * (max - min);

function createCanvas(size, paint) {
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = size;
  paint(canvas.getContext('2d'), size);
  return canvas;
}

/** A small tile that is repeated over the whole field. */
export const createGroundTile = world => createCanvas(256, (ctx, size) => {
  ctx.fillStyle = world.ground;
  ctx.fillRect(0, 0, size, size);
  for (let i = 0; i < 260; i++) {
    ctx.fillStyle = world.specks[i % 2];
    const length = random(2, 7);
    ctx.fillRect(random(0, size - length), random(0, size - 3), length, random(1, 3));
  }
});

/** Light around something; used to cut holes in the darkness. */
export const createGlowSprite = () => createCanvas(128, (ctx, size) => {
  const half = size / 2;
  const light = ctx.createRadialGradient(half, half, 0, half, half, half);
  light.addColorStop(0, 'rgba(0,0,0,1)');
  light.addColorStop(0.45, 'rgba(0,0,0,0.75)');
  light.addColorStop(1, 'rgba(0,0,0,0)');
  ctx.fillStyle = light;
  ctx.fillRect(0, 0, size, size);
});

/** A headlight beam that starts in the middle of the left side and points to the right. */
export const createBeamSprite = () => createCanvas(256, (ctx, size) => {
  const light = ctx.createRadialGradient(0, size / 2, 0, 0, size / 2, size);
  light.addColorStop(0, 'rgba(0,0,0,0.3)');
  light.addColorStop(0.7, 'rgba(0,0,0,0.2)');
  light.addColorStop(1, 'rgba(0,0,0,0)');
  ctx.fillStyle = light;
  // Beams of different widths on top of each other give a soft edge
  for (let halfAngle = 0.44; halfAngle > 0.1; halfAngle -= 0.04) {
    ctx.beginPath();
    ctx.moveTo(0, size / 2);
    ctx.arc(0, size / 2, size, -halfAngle, halfAngle);
    ctx.fill();
  }
});

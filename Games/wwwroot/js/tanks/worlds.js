// How every world looks.

const GRASS_WALL = { side: '#5d564a', top: '#8d8473', line: 'rgba(60,54,44,0.55)', edge: '#3c362c' };
const DARK_SHOTS = { Player: ['#fff0a8', 'rgba(255,230,120,0.4)'], Enemy: ['#ff9a70', 'rgba(255,120,80,0.4)'] };
const LIGHT_SHOTS = { Player: ['#1d5fb4', 'rgba(29,95,180,0.35)'], Enemy: ['#c8200c', 'rgba(200,32,12,0.35)'] };

export const WORLDS = {
  Grassland: {
    ground: '#46532f', specks: ['rgba(98,116,62,0.35)', 'rgba(38,46,26,0.3)'],
    outside: '#1b2016', track: '#1e2417', wall: GRASS_WALL, shots: DARK_SHOTS
  },
  Desert: {
    ground: '#bf9c63', specks: ['rgba(232,202,146,0.45)', 'rgba(128,96,54,0.25)'],
    outside: '#4a3a22', track: '#6b4f2a', shots: LIGHT_SHOTS,
    wall: { side: '#7d4f2e', top: '#b87c4c', line: 'rgba(96,58,32,0.6)', edge: '#5e3a20' }
  },
  Snow: {
    ground: '#d3dde4', specks: ['rgba(255,255,255,0.8)', 'rgba(140,165,186,0.25)'],
    outside: '#8397a6', track: '#74899a', shots: LIGHT_SHOTS, hasSnowfall: true,
    wall: { side: '#59656f', top: '#f3f8fb', line: 'rgba(140,162,180,0.55)', edge: '#46525c' }
  },
  Night: {
    ground: '#3c4a33', specks: ['rgba(98,116,72,0.3)', 'rgba(26,34,24,0.35)'],
    outside: '#0a0d0a', track: '#171c13', wall: GRASS_WALL, shots: DARK_SHOTS, isDark: true
  }
};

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

/** A pit of soft sand, with ripples. */
export const createSandSprite = () => createCanvas(256, (ctx, size) => {
  const half = size / 2;
  const shade = ctx.createRadialGradient(half, half, half * 0.2, half, half, half);
  shade.addColorStop(0, 'rgba(120,82,36,0.6)');
  shade.addColorStop(0.85, 'rgba(140,100,50,0.45)');
  shade.addColorStop(1, 'rgba(140,100,50,0)');
  ctx.fillStyle = shade;
  ctx.fillRect(0, 0, size, size);
  ctx.lineWidth = 3;
  for (let radius = 22; radius < half - 12; radius += 20) {
    ctx.strokeStyle = 'rgba(92,60,24,0.35)';
    ctx.beginPath();
    ctx.arc(half, half, radius, 0, Math.PI * 2);
    ctx.stroke();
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

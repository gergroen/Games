// Everything on the battlefield that does not move by itself: buildings, plants, rocks, water and special ground.
import { BOXES, DECORATIONS, ROUND, chimneyOf, createFloes, createRandom } from './props.js';

const MAX_SPRITE_SCALE = 2;
const DECORATION_COUNT = 200;
const DECORATION_VARIANTS = 14; // two of each common kind
const RARE_DECORATIONS = 4;
const DECORATION_SIZE = 150;

/** How far a thing is painted outside its own size: its shadow, or leaves that hang over. */
const margin = kind => kind === 'Tree' ? 46 : 20;

const RADAR_COLORS = {
  Water: 'rgba(74,160,222,0.75)', Ice: 'rgba(190,228,245,0.28)', IceBlock: 'rgba(190,228,245,0.65)', Igloo: 'rgba(235,245,250,0.6)',
  Tree: 'rgba(86,132,78,0.65)', Hedge: 'rgba(86,132,78,0.65)', Cactus: 'rgba(86,132,78,0.65)',
  House: 'rgba(206,146,112,0.65)', Barn: 'rgba(206,146,112,0.65)', Sand: null, Grass: null, Field: null, Road: null
};
const RADAR_DEFAULT = 'rgba(190,180,155,0.5)';

/** The colour of what flies off when a shot hits something. */
const DEBRIS_COLORS = {
  Tree: '96,140,64', Hedge: '96,140,64', Cactus: '96,160,84', HayBale: '214,176,80', IceBlock: '214,240,250', Igloo: '240,247,252', Barn: '170,70,52'
};
const DEBRIS_DEFAULT = '190,180,160';

export function createScenery(ctx, isVisible) {
  let world = null;
  let ground = [];
  let waters = [];
  let buildings = []; // and trees and rocks: everything that is higher than a tank
  let decorations = [];
  let scale = 1;
  const sprites = new Map();

  function setMap(map, newWorld) {
    world = newWorld;
    const obstacles = map.obstacles.map(createItem);
    ground = map.ground.map(createItem);
    waters = obstacles.filter(o => o.kind === 'Water');
    buildings = obstacles.filter(o => o.kind !== 'Water').sort((a, b) => a.y + a.height - b.y - b.height);
    if (world.tree === 'Pine') waters.forEach(w => { w.floes = createFloes(w.radius, createRandom(w.seed)); });
    sprites.clear();
    createDecorations(map);
  }

  /** Adds to a part of the map what is needed to draw it. */
  function createItem(part) {
    const isRound = part.kind in ROUND;
    return {
      ...part, isRound, radius: part.width / 2, margin: margin(part.kind), seed: part.x * 7919 + part.y,
      centerX: part.x + part.width / 2, centerY: part.y + part.height / 2,
      paint(target) {
        const random = createRandom(this.seed);
        if (!isRound) return BOXES[part.kind](target, part.width, part.height, world, random);
        target.translate(part.width / 2, part.height / 2);
        ROUND[part.kind](target, part.width / 2, world, random);
      }
    };
  }

  function createDecorations(map) {
    const random = createRandom(map.id * 131 + map.obstacles.length);
    const { common, rare } = DECORATIONS[world.tree];
    const createVariant = (paint, seed) => ({ width: 0, height: 0, margin: DECORATION_SIZE / 2, paint: target => paint(target, createRandom(seed)) });
    const variants = Array.from({ length: DECORATION_VARIANTS }, (_, i) => createVariant(common[i % common.length], map.id * 17 + i));
    const rareVariant = createVariant(rare, map.id);
    const isInTheWay = (x, y) => [...ground, ...waters].some(g => x > g.x - 25 && x < g.x + g.width + 25 && y > g.y - 25 && y < g.y + g.height + 25);
    decorations = [];
    for (let i = 0; i < DECORATION_COUNT; i++) {
      const x = random(30, map.size - 30), y = random(30, map.size - 30);
      if (!isInTheWay(x, y)) decorations.push({ x, y, variant: i < RARE_DECORATIONS ? rareVariant : variants[i % DECORATION_VARIANTS] });
    }
  }

  /** Sprites are painted when they are needed for the first time, and again when the screen gets another size. */
  function setScale(newScale) {
    scale = Math.min(newScale, MAX_SPRITE_SCALE);
    sprites.clear();
  }

  function drawSprite(item, x, y) {
    const width = item.width + 2 * item.margin, height = item.height + 2 * item.margin;
    let sprite = sprites.get(item);
    if (!sprite) {
      sprite = document.createElement('canvas');
      sprite.width = Math.ceil(width * scale);
      sprite.height = Math.ceil(height * scale);
      const target = sprite.getContext('2d');
      target.setTransform(scale, 0, 0, scale, item.margin * scale, item.margin * scale);
      item.paint(target);
      sprites.set(item, sprite);
    }
    ctx.drawImage(sprite, x - item.margin, y - item.margin, width, height);
  }

  function drawItem(item) {
    if (isVisible(item.centerX, item.centerY, Math.max(item.width, item.height) / 2 + item.margin)) drawSprite(item, item.x, item.y);
  }

  /** What tanks drive over, and water. */
  function drawGround(time) {
    for (const { x, y, variant } of decorations) {
      if (isVisible(x, y, DECORATION_SIZE / 2)) drawSprite(variant, x, y);
    }
    ground.forEach(drawItem);
    for (const water of waters) {
      if (!isVisible(water.centerX, water.centerY, water.radius + water.margin)) continue;
      drawSprite(water, water.x, water.y);
      drawWaves(water, time);
      if (water.floes) drawFloes(water, time);
    }
  }

  function drawWaves({ centerX, centerY, radius, seed }, time) {
    ctx.strokeStyle = 'rgba(255,255,255,0.3)';
    ctx.lineWidth = 1.8;
    ctx.beginPath();
    for (let i = 0; i < 5; i++) {
      const angle = seed + i * 2.4, distance = radius * (0.2 + 0.13 * i);
      const x = centerX + Math.cos(angle) * distance + Math.sin(time * 0.7 + i) * 6, y = centerY + Math.sin(angle) * distance;
      const size = 9 + Math.sin(time * 1.1 + i * 2) * 2;
      ctx.moveTo(x + Math.cos(Math.PI * 1.2) * size, y + Math.sin(Math.PI * 1.2) * size);
      ctx.arc(x, y, size, Math.PI * 1.2, Math.PI * 1.8);
    }
    ctx.stroke();
  }

  function drawFloes({ centerX, centerY, floes }, time) {
    for (const { angle, distance, path, turn, phase } of floes) {
      const direction = angle + time * 0.05, bob = Math.sin(time * 0.8 + phase) * 2;
      const x = centerX + Math.cos(direction) * distance, y = centerY + Math.sin(direction) * distance + bob;
      ctx.save();
      ctx.translate(x, y + 4);
      ctx.rotate(turn + time * 0.05);
      ctx.fillStyle = '#7fb6d0';
      ctx.fill(path);
      ctx.restore();
      ctx.save();
      ctx.translate(x, y);
      ctx.rotate(turn + time * 0.05);
      ctx.fillStyle = '#f1f9fd';
      ctx.fill(path);
      ctx.restore();
    }
  }

  /** What stands higher than a tank. */
  const drawBuildings = () => buildings.forEach(drawItem);

  /** Calls back for every spot where smoke comes out of a house. */
  function forEachChimney(callback) {
    if (world.house.isFlat) return;
    for (const item of buildings) {
      if (item.kind !== 'House' || !isVisible(item.centerX, item.centerY, item.width)) continue;
      const chimney = chimneyOf(item);
      callback(item.x + chimney.x, item.y + chimney.y);
    }
  }

  /** Calls back for the light that falls out of every building at night. */
  function forEachLight(callback) {
    for (const item of buildings) {
      if (item.kind === 'House' || item.kind === 'Barn') callback(item.centerX, item.y + item.height + 12, item.width / 2 + 30);
    }
  }

  function debrisColor(x, y) {
    const hit = buildings.find(o => x > o.x - 12 && x < o.x + o.width + 12 && y > o.y - 12 && y < o.y + o.height + 12);
    return DEBRIS_COLORS[hit?.kind] ?? DEBRIS_DEFAULT;
  }

  function drawOnRadar(radar, radarScale) {
    for (const item of [...ground, ...waters, ...buildings]) {
      const color = item.kind in RADAR_COLORS ? RADAR_COLORS[item.kind] : RADAR_DEFAULT;
      if (!color) continue;
      radar.fillStyle = color;
      radar.beginPath();
      if (item.isRound) radar.arc(item.centerX * radarScale, item.centerY * radarScale, item.radius * radarScale, 0, Math.PI * 2);
      else radar.rect(item.x * radarScale, item.y * radarScale, item.width * radarScale, item.height * radarScale);
      radar.fill();
    }
  }

  return { setMap, setScale, drawGround, drawBuildings, forEachChimney, forEachLight, debrisColor, drawOnRadar };
}

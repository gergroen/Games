// Everything on the battlefield that does not move by itself: buildings, plants, rocks, water, roads and special ground.
import { BOXES, DECORATIONS, ROUND, chimneyOf, createFloes, createRandom } from './props.js';

const MAX_SPRITE_SCALE = 2;
const DECORATION_COUNT = 200; // on a map with the size of a survival map
const NORMAL_MAP_SIZE = 2500;
const DECORATION_VARIANTS = 14; // two of each common kind
const RARE_DECORATIONS = 4;
const DECORATION_SIZE = 150;
const MAX_SPRITE_PIXELS = 4.5e6; // 18 MB: enough for a whole survival map, also on a big screen

const ROAD_WIDTH = 74;
const ROAD_PIECE = 16; // points; only the pieces near the player are drawn

/** How far a thing is painted outside its own size: its shadow, or leaves that hang over. */
const margin = kind => kind === 'Tree' ? 46 : 20;

const RADAR_COLORS = {
  Water: 'rgba(74,160,222,0.75)', Ice: 'rgba(190,228,245,0.28)', IceBlock: 'rgba(190,228,245,0.65)', Igloo: 'rgba(235,245,250,0.6)',
  Tree: 'rgba(86,132,78,0.65)', Hedge: 'rgba(86,132,78,0.65)', Cactus: 'rgba(86,132,78,0.65)',
  House: 'rgba(206,146,112,0.65)', Barn: 'rgba(206,146,112,0.65)', Sandbags: 'rgba(214,190,130,0.8)', Fence: 'rgba(220,225,228,0.8)', Sand: null, Grass: null, Field: null, Road: null
};
const RADAR_DEFAULT = 'rgba(190,180,155,0.5)';

/** The colour of what flies off when a shot hits something. */
const DEBRIS_COLORS = {
  Tree: '96,140,64', Hedge: '96,140,64', Cactus: '96,160,84', HayBale: '214,176,80', IceBlock: '214,240,250', Igloo: '240,247,252', Barn: '170,70,52', Sandbags: '206,180,120'
};
const DEBRIS_DEFAULT = '190,180,160';

export function createScenery(ctx, isVisible) {
  let worldAt = null;
  let roads = []; // in pieces, each with the colours of the region it is in
  let ground = [];
  let waters = [];
  let buildings = []; // and trees and rocks: everything that is higher than a tank
  let decorations = [];
  let scale = 1;
  let frame = 0;
  let spritePixels = 0;
  const sprites = new Map(); // item -> its canvas and the last frame in which it was drawn

  function setMap(map, regions) {
    worldAt = regions.worldAt;
    const obstacles = map.obstacles.map(createItem);
    ground = map.ground.map(createItem);
    waters = obstacles.filter(o => o.kind === 'Water');
    buildings = obstacles.filter(o => o.kind !== 'Water').sort((a, b) => a.y + a.height - b.y - b.height);
    waters.filter(w => w.world.tree === 'Pine').forEach(w => { w.floes = createFloes(w.radius, createRandom(w.seed)); });
    roads = map.roads.flatMap(createRoad);
    clearSprites();
    createDecorations(map, regions.worlds);
  }

  function clearSprites() {
    sprites.clear();
    spritePixels = 0;
  }

  /** Cuts a road into pieces. */
  function createRoad(points) {
    const pieces = [];
    for (let start = 0; start < points.length - 1; start += ROAD_PIECE) {
      const part = points.slice(start, start + ROAD_PIECE + 1), middle = part[part.length >> 1];
      const path = new Path2D();
      part.forEach(({ x, y }) => path.lineTo(x, y));
      const reach = Math.max(...part.map(p => Math.hypot(p.x - middle.x, p.y - middle.y))) + ROAD_WIDTH;
      pieces.push({ path, points: part, middle, reach, colors: worldAt(middle.x, middle.y).road });
    }
    return pieces;
  }

  /** Adds to a part of the map what is needed to draw it. */
  function createItem(part) {
    const isRound = part.kind in ROUND, world = worldAt(part.x + part.width / 2, part.y + part.height / 2);
    return {
      ...part, isRound, world, radius: part.width / 2, margin: margin(part.kind), seed: part.x * 7919 + part.y,
      centerX: part.x + part.width / 2, centerY: part.y + part.height / 2,
      paint(target) {
        const random = createRandom(this.seed);
        if (!isRound) return BOXES[part.kind](target, part.width, part.height, world, random);
        target.translate(part.width / 2, part.height / 2);
        ROUND[part.kind](target, part.width / 2, world, random);
      }
    };
  }

  function createDecorations(map, worlds) {
    const random = createRandom(map.id * 131 + map.obstacles.length);
    const createVariant = (paint, seed) => ({ width: 0, height: 0, margin: DECORATION_SIZE / 2, paint: target => paint(target, createRandom(seed)) });
    const variants = new Map(worlds.map(world => {
      const { common, rare } = DECORATIONS[world.tree];
      return [world, {
        common: Array.from({ length: DECORATION_VARIANTS }, (_, i) => createVariant(common[i % common.length], map.id * 17 + i)),
        rare: createVariant(rare, map.id)
      }];
    }));
    const flat = [...ground, ...waters], roadPoints = map.roads.flat();
    const isInTheWay = (x, y) =>
      flat.some(g => x > g.x - 25 && x < g.x + g.width + 25 && y > g.y - 25 && y < g.y + g.height + 25) ||
      roadPoints.some(p => Math.abs(p.x - x) < 65 && Math.abs(p.y - y) < 65);
    const areas = (map.size / NORMAL_MAP_SIZE) ** 2;
    decorations = [];
    for (let i = 0; i < DECORATION_COUNT * areas; i++) {
      const x = random(30, map.size - 30), y = random(30, map.size - 30);
      if (isInTheWay(x, y)) continue;
      const { common, rare } = variants.get(worldAt(x, y));
      decorations.push({ x, y, variant: i < RARE_DECORATIONS * areas ? rare : common[i % DECORATION_VARIANTS] });
    }
  }

  /** Sprites are painted when they are needed for the first time, and again when the screen gets another size. */
  function setScale(newScale) {
    scale = Math.min(newScale, MAX_SPRITE_SCALE);
    clearSprites();
  }

  /** Forgets the sprites that were not needed for the longest time, because the campaign has far too many to keep them all. */
  function makeRoom() {
    const oldest = [...sprites].filter(([, s]) => s.usedIn < frame - 1).sort(([, a], [, b]) => a.usedIn - b.usedIn);
    for (const [item, { canvas }] of oldest) {
      if (spritePixels < MAX_SPRITE_PIXELS * 0.7) return;
      sprites.delete(item);
      spritePixels -= canvas.width * canvas.height;
    }
  }

  function drawSprite(item, x, y) {
    const width = item.width + 2 * item.margin, height = item.height + 2 * item.margin;
    let sprite = sprites.get(item);
    if (!sprite) {
      const canvas = document.createElement('canvas');
      canvas.width = Math.ceil(width * scale);
      canvas.height = Math.ceil(height * scale);
      const target = canvas.getContext('2d');
      target.setTransform(scale, 0, 0, scale, item.margin * scale, item.margin * scale);
      item.paint(target);
      sprite = { canvas };
      sprites.set(item, sprite);
      spritePixels += canvas.width * canvas.height;
      if (spritePixels > MAX_SPRITE_PIXELS) makeRoom();
    }
    sprite.usedIn = frame;
    ctx.drawImage(sprite.canvas, x - item.margin, y - item.margin, width, height);
  }

  function drawItem(item) {
    if (isVisible(item.centerX, item.centerY, Math.max(item.width, item.height) / 2 + item.margin)) drawSprite(item, item.x, item.y);
  }

  /** What tanks drive over, and water. */
  function drawGround(time) {
    frame++;
    drawRoads();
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

  function drawRoads() {
    const visible = roads.filter(r => isVisible(r.middle.x, r.middle.y, r.reach));
    ctx.lineCap = ctx.lineJoin = 'round';
    const layer = (color, width) => {
      ctx.lineWidth = width;
      for (const road of visible) {
        ctx.strokeStyle = road.colors[color];
        ctx.stroke(road.path);
      }
    };
    layer('edge', ROAD_WIDTH);
    layer('middle', ROAD_WIDTH - 12);
    ctx.globalAlpha = 0.45; // where the wheels went
    ctx.setLineDash([26, 34]);
    ctx.lineCap = 'butt';
    layer('stone', 5);
    ctx.setLineDash([]);
    ctx.lineJoin = 'miter';
    ctx.globalAlpha = 1;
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
    for (const item of buildings) {
      if (item.kind !== 'House' || item.world.house.isFlat || !isVisible(item.centerX, item.centerY, item.width)) continue;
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
    radar.lineCap = radar.lineJoin = 'round';
    radar.lineWidth = Math.max(1.5, ROAD_WIDTH * radarScale);
    radar.strokeStyle = 'rgba(226,206,160,0.5)';
    for (const { points } of roads) {
      radar.beginPath();
      points.forEach(({ x, y }) => radar.lineTo(x * radarScale, y * radarScale));
      radar.stroke();
    }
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

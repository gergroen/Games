// Draws the battlefield, the radar and the map of the campaign on canvas.
import { circle as fillCircle, star } from './canvas.js';
import {
  drawDroneShape, drawJetMarks, drawJetShadow, drawJetShape, drawMineShape, drawMissileShape, drawTankShape
} from './shapes.js';
import { createScenery } from './scenery.js';
import { WORLDS, createBeamSprite, createGlowSprite, createGroundTile, createRegions } from './worlds.js';

// The shortest side of the screen always shows this much of the world, so a phone and a large
// monitor play the same game. Enemies open fire within half of this (see EnemyAi.EngagementRange).
const VIEW_SIZE = 700;

const TRACK_SPACING = 9;
const TRACK_LIFETIME = 6;
const MAX_TRACKS = 900;
const MAX_PARTICLES = 400;
const NORMAL_RADIUS = 18; // the size of the drawn tank shape
const SNOWFLAKES = 90;
const RADAR_RANGE = 2500; // the width of what the radar shows
const ARROW_DISTANCE = 0.33; // from the player to the arrow, as a share of the shortest side of the screen
const UNITS_PER_METER = 5;
const BORDER_LAYERS = [[70, 0.25], [45, 0.35], [20, 0.5], [0, 1]]; // [width, opacity] of a soft border between two regions

const MARKER_COLORS = { Base: '#7fe05f', Outpost: '#7fe05f', Mission: '#ffd84d', Goal: '#ff9a3d' };
const UNMARKED_KINDS = new Set(['MegaTrack', 'MegaTurret']); // parts of something else

const POWER_UPS = {
  Health: { color: '#e5484d', symbol: '✚' },
  Shield: { color: '#4f95d2', symbol: '⛨' },
  FirePower: { color: '#f08c2e', symbol: '✹' },
  Speed: { color: '#e8c531', symbol: '⚡\uFE0E' },
  Missiles: { color: '#7d55c7', draw: ctx => { ctx.rotate(-Math.PI / 4); ctx.scale(0.85, 0.85); drawMissileShape(ctx); } },
  Drone: { color: '#2a9d90', draw: ctx => { ctx.rotate(-Math.PI / 2); ctx.scale(0.72, 0.72); drawDroneShape(ctx, 0.4); } },
  Airstrike: { color: '#46627f', draw: ctx => { ctx.rotate(-Math.PI / 4); ctx.scale(0.24, 0.24); drawJetShape(ctx, 0, '#fff', '#fff'); } }
};

export function createRenderer(canvas, radarCanvas) {
  const ctx = canvas.getContext('2d');
  const radar = radarCanvas.getContext('2d');
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  const glow = createGlowSprite();
  const beam = createBeamSprite();
  const darkness = document.createElement('canvas');
  const dark = darkness.getContext('2d');
  const radarMap = document.createElement('canvas');

  const view = { width: 1, height: 1, scale: 1, zoom: 1, x: 0, y: 0 };
  let map = { size: 2500 };
  let regions = null;
  let world = null; // where the player is
  const grounds = new Map(); // world -> its pattern
  let borders = [];
  let snowfall = 0; // from 0 to 1
  let curtain = 0; // black after a jump to another place
  let time = 0;
  let shake = 0;
  let canShake = true;
  let tracks = [];
  let particles = [];
  const lastTrack = new Map(); // tank id -> position of its last track mark
  let playerPosition = { x: 0, y: 0 };
  let currentPlayer = null;
  let currentDarkness = 0;
  let lastPosition = null; // of the player

  const isVisible = (x, y, margin) =>
    x > view.x - margin && x < view.x + view.width + margin &&
    y > view.y - margin && y < view.y + view.height + margin;
  const scenery = createScenery(ctx, isVisible);

  function resize(width, height) {
    if (width === 0 || height === 0) return;
    const ratio = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.round(width * ratio);
    canvas.height = Math.round(height * ratio);
    view.zoom = Math.min(width, height) / VIEW_SIZE;
    view.scale = view.zoom * ratio;
    view.width = width / view.zoom;
    view.height = height / view.zoom;

    // Light has no sharp edges, so a small canvas is enough and much faster
    darkness.width = Math.ceil(canvas.width / 4);
    darkness.height = Math.ceil(canvas.height / 4);

    radarCanvas.width = Math.round(radarCanvas.clientWidth * ratio);
    radarCanvas.height = Math.round(radarCanvas.clientHeight * ratio);

    scenery.setScale(view.scale);
    if (regions) drawRadarMap();
  }

  function setMap(newMap) {
    map = newMap;
    regions = createRegions(map);
    world = regions.worlds[0];
    for (const w of regions.worlds) if (!grounds.has(w)) grounds.set(w, ctx.createPattern(createGroundTile(w), 'repeat'));
    borders = regions.snowAt ? [createBorder(regions.snowAt, WORLDS.Snow, -1), createBorder(regions.desertAt, WORLDS.Desert, 1)] : [];
    lastPosition = null;
    tracks = [];
    particles = [];
    lastTrack.clear();
    scenery.setMap(map, regions);
    drawRadarMap();
  }

  /** The area of a region: from its border to the edge of the world, which is above it (-1) or below it (1). */
  function createBorder(at, region, side) {
    const layers = BORDER_LAYERS.map(([width, opacity]) => {
      const path = new Path2D();
      path.moveTo(0, side < 0 ? 0 : map.size);
      for (let x = 0; x <= map.size; x += 50) path.lineTo(x, at(x) - side * (width + 9 * Math.sin(x * 0.021 + width)));
      path.lineTo(map.size, side < 0 ? 0 : map.size);
      return { path, opacity };
    });
    return { at, region, side, layers };
  }

  /** Someone who asked the system for less motion never gets a shaking screen. */
  function shakeScreen(strength) {
    if (canShake && !reducedMotion.matches) shake = Math.max(shake, strength);
  }

  function draw(frame, dt) {
    const running = frame.phase !== 'Paused';
    if (running) {
      time += dt;
      shake = Math.max(0, shake - dt * 30);
      if (frame.phase === 'Playing') {
        [frame.player, ...frame.allies, ...frame.enemies].forEach(leaveTrack);
        frame.enemies.filter(e => e.stunned).forEach(e => leaveChimneySmoke(e.x, e.y, 6 * dt));
        frame.shots.filter(s => s.missile).forEach(leaveSmoke);
      }
      if (!reducedMotion.matches) scenery.forEachChimney((x, y) => leaveChimneySmoke(x, y, dt));
      frame.events.forEach(addEffects);
      updateParticles(dt);
      curtain = Math.max(0, curtain - dt * 2);
      if (lastTrack.size > 200) lastTrack.clear();
    }

    currentPlayer = frame.player;
    currentDarkness = frame.darkness;
    world = regions.worldAt(frame.player.x, frame.player.y);
    snowfall = lastPosition ? Math.min(1, Math.max(0, snowfall + (world.hasSnowfall ? dt : -dt))) : world.hasSnowfall ? 1 : 0;
    if (lastPosition && Math.hypot(frame.player.x - lastPosition.x, frame.player.y - lastPosition.y) > 400) curtain = 1;
    lastPosition = { x: frame.player.x, y: frame.player.y };
    view.x = cameraOffset(frame.player.x, view.width);
    view.y = cameraOffset(frame.player.y, view.height);
    playerPosition = { x: (frame.player.x - view.x) * view.zoom, y: (frame.player.y - view.y) * view.zoom };

    const shakeX = (Math.random() - 0.5) * shake, shakeY = (Math.random() - 0.5) * shake;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.fillStyle = world.outside; // outside the world, on screens that show more than the map
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.setTransform(view.scale, 0, 0, view.scale, (shakeX - view.x) * view.scale, (shakeY - view.y) * view.scale);

    drawGround();
    drawTracks();
    frame.markers.forEach(drawRing);
    frame.strikes.forEach(drawStrike);
    frame.mines.forEach(drawMine);
    frame.powerUps.forEach(drawPowerUp);
    frame.allies.forEach(drawTank);
    if (frame.phase !== 'GameOver' && frame.player.hp > 0) drawTank(frame.player);
    frame.enemies.filter(e => e.kind === 'MegaTank').forEach(drawTank); // below its own tracks and turrets
    frame.enemies.filter(e => e.kind !== 'MegaTank').forEach(drawTank);
    frame.shots.filter(s => !s.fromAir).forEach(drawShot);
    scenery.drawBuildings();
    if (frame.phase !== 'GameOver') frame.drones.forEach(drawDrone);
    frame.jets.forEach(drawShadowOfJet);
    frame.shots.filter(s => s.fromAir).forEach(drawShot);
    frame.strikes.forEach(drawFallingShell);
    drawParticles();
    [frame.player, ...frame.allies, ...frame.enemies].forEach(drawHealthBar);
    frame.jets.forEach(drawJet);
    if (snowfall > 0 && !reducedMotion.matches) drawSnowfall();
    if (frame.darkness > 0) drawDarkness(frame);
    if (frame.phase === 'Playing') frame.markers.filter(m => m.isTracked).forEach(drawPointer);
    if (curtain > 0) drawCurtain();
    drawRadar(frame);
  }

  /** Follows the player, but does not look past the edge of the world. */
  function cameraOffset(player, visible) {
    if (visible >= map.size) return (map.size - visible) / 2;
    return Math.min(Math.max(player - visible / 2, 0), map.size - visible);
  }

  // --- World ---

  function drawGround() {
    ctx.fillStyle = grounds.get(regions.worlds[0]);
    ctx.fillRect(0, 0, map.size, map.size);
    borders.forEach(drawRegion);
    ctx.strokeStyle = world.outside;
    ctx.lineWidth = 8;
    ctx.strokeRect(0, 0, map.size, map.size);
    scenery.drawGround(reducedMotion.matches ? 0 : time);
  }

  function drawRegion({ at, region, side, layers }) {
    // How far the screen reaches into the region, at its three most important places
    const edge = side < 0 ? view.y : view.y + view.height;
    const middle = view.x + view.width / 2;
    if ([view.x, middle, view.x + view.width].every(x => (edge - at(x)) * side < -130)) return;
    ctx.fillStyle = grounds.get(region);
    const isInside = [view.x, middle, view.x + view.width].every(x => ((side < 0 ? view.y + view.height : view.y) - at(x)) * side > 130);
    if (isInside) {
      ctx.fillRect(Math.max(0, view.x - 20), Math.max(0, view.y - 20), Math.min(view.width + 40, map.size), Math.min(view.height + 40, map.size));
      return;
    }
    for (const { path, opacity } of layers) {
      ctx.globalAlpha = opacity;
      ctx.fill(path);
    }
    ctx.globalAlpha = 1;
  }

  /** Flakes that drift over the screen and come back on the other side. */
  function drawSnowfall() {
    ctx.fillStyle = 'rgba(255,255,255,0.9)';
    for (let i = 0; i < SNOWFLAKES * snowfall; i++) {
      const size = 2 + i % 3;
      const x = view.x + modulo(i * 137.5 + Math.sin(time + i) * 14 - time * 22 - view.x, view.width);
      const y = view.y + modulo(i * 91.7 + time * (35 + size * 14) - view.y, view.height);
      ctx.fillRect(x, y, size, size);
    }
  }

  /** Covers everything with darkness, except where there is light. */
  function drawDarkness(frame) {
    const scale = darkness.width / view.width;
    dark.setTransform(1, 0, 0, 1, 0, 0);
    dark.globalCompositeOperation = 'source-over';
    dark.clearRect(0, 0, darkness.width, darkness.height);
    dark.fillStyle = `rgba(3,6,16,${0.9 * frame.darkness})`;
    dark.fillRect(0, 0, darkness.width, darkness.height);
    dark.globalCompositeOperation = 'destination-out';

    const shine = (x, y, radius) => {
      if (!isVisible(x, y, radius)) return;
      dark.setTransform(scale, 0, 0, scale, (x - view.x) * scale, (y - view.y) * scale);
      dark.drawImage(glow, -radius, -radius, radius * 2, radius * 2);
    };
    const headlight = (tank, angle, length) => {
      if (!isVisible(tank.x, tank.y, length)) return;
      dark.setTransform(scale, 0, 0, scale, (tank.x - view.x) * scale, (tank.y - view.y) * scale);
      dark.rotate(angle);
      dark.drawImage(beam, 0, -length / 2, length, length);
    };

    shine(frame.player.x, frame.player.y, 130);
    headlight(frame.player, frame.player.barrelAngle, 430);
    for (const ally of frame.allies) {
      shine(ally.x, ally.y, 80);
      headlight(ally, ally.angle, 190);
    }
    for (const enemy of frame.enemies) {
      if (enemy.cloaked || UNMARKED_KINDS.has(enemy.kind)) continue;
      shine(enemy.x, enemy.y, enemy.radius * 3);
      headlight(enemy, enemy.angle, 190);
    }
    for (const shot of frame.shots) shine(shot.x, shot.y, shot.missile ? 75 : 42);
    for (const strike of frame.strikes) shine(strike.x, strike.y, strike.radius * 1.3);
    for (const mine of frame.mines) if (isLit(mine)) shine(mine.x, mine.y, 34);
    for (const powerUp of frame.powerUps) shine(powerUp.x, powerUp.y, 48);
    scenery.forEachLight(shine);
    for (const drone of frame.drones) shine(drone.x, drone.y, 60);
    for (const jet of frame.jets) {
      shine(jet.x, jet.y, 130);
      headlight(jet, jet.angle, 460);
    }
    for (const p of particles) if (p.isLight) shine(p.x, p.y, p.size * 2.5);

    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.drawImage(darkness, 0, 0, canvas.width, canvas.height);
  }

  function leaveTrack(tank) {
    if (UNMARKED_KINDS.has(tank.kind)) return;
    const last = lastTrack.get(tank.id);
    const moved = last ? Math.hypot(tank.x - last.x, tank.y - last.y) : Infinity;
    if (moved < TRACK_SPACING) return;
    lastTrack.set(tank.id, { x: tank.x, y: tank.y });
    const color = regions.worldAt(tank.x, tank.y).track;
    if (moved < 60) tracks.push({ x: tank.x, y: tank.y, angle: tank.angle, scale: tank.radius / NORMAL_RADIUS, color, born: time });
    if (tracks.length > MAX_TRACKS) tracks.shift();
  }

  function drawTracks() {
    tracks = tracks.filter(t => time - t.born < TRACK_LIFETIME);
    for (const track of tracks) {
      if (!isVisible(track.x, track.y, 20)) continue;
      ctx.fillStyle = track.color;
      ctx.save();
      ctx.globalAlpha = 0.38 * (1 - (time - track.born) / TRACK_LIFETIME);
      ctx.translate(track.x, track.y);
      ctx.rotate(track.angle);
      ctx.scale(track.scale, track.scale);
      ctx.fillRect(-14, -15, 5, 7);
      ctx.fillRect(-14, 8, 5, 7);
      ctx.restore();
    }
  }

  // --- Missions ---

  /** The ring in which a mission starts, or the place where the tank is repaired. */
  function drawRing({ x, y, kind, radius }) {
    if (radius === 0 || !isVisible(x, y, radius + 20)) return;
    ctx.save();
    ctx.translate(x, y);
    ctx.strokeStyle = ctx.fillStyle = MARKER_COLORS[kind];
    if (kind === 'Mission') {
      const pulse = reducedMotion.matches ? 0.5 : (time * 0.7) % 1;
      ctx.globalAlpha = 0.16;
      circleAt(radius);
      ctx.globalAlpha = 0.9;
      ctx.lineWidth = 5;
      ctx.stroke();
      ctx.globalAlpha = 0.7 * (1 - pulse);
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.arc(0, 0, radius + 26 * pulse, 0, Math.PI * 2);
      ctx.stroke();
      ctx.globalAlpha = 0.95;
      star(ctx, 0, 0, 26);
    } else {
      ctx.globalAlpha = 0.4;
      ctx.lineWidth = 4;
      ctx.setLineDash([24, 16]);
      ctx.beginPath();
      ctx.arc(0, 0, radius, 0, Math.PI * 2);
      ctx.stroke();
      ctx.setLineDash([]);
      ctx.fillRect(-26, -8, 52, 16); // a cross: this is where the tank is repaired
      ctx.fillRect(-8, -26, 16, 52);
    }
    ctx.restore();
  }

  const circleAt = radius => fillCircle(ctx, 0, 0, radius);

  /** Points to where the player has to go. It stays near the player, so no thumb is in front of it. */
  function drawPointer({ x, y, kind, radius }) {
    const size = Math.min(1.6, Math.max(1, 1 / view.zoom)); // readable on a small screen too, where everything else gets smaller
    const bounce = reducedMotion.matches ? 0 : Math.sin(time * 5) * 5;
    ctx.setTransform(view.scale, 0, 0, view.scale, -view.x * view.scale, -view.y * view.scale);
    ctx.save();
    ctx.fillStyle = MARKER_COLORS[kind];
    ctx.strokeStyle = 'rgba(0,0,0,0.75)';
    ctx.lineWidth = 3;
    ctx.lineJoin = 'round';
    if (isVisible(x, y, -60)) {
      ctx.translate(x, y - Math.max(radius, 45) - 22 * size + bounce);
      ctx.scale(size, size);
      ctx.rotate(Math.PI / 2);
      arrowHead();
    } else {
      const { x: startX, y: startY } = currentPlayer;
      const distance = Math.min(view.width, view.height) * ARROW_DISTANCE + bounce, angle = Math.atan2(y - startY, x - startX);
      ctx.translate(startX + Math.cos(angle) * distance, startY + Math.sin(angle) * distance);
      ctx.scale(size, size);
      ctx.globalAlpha = 0.9;
      ctx.save();
      ctx.rotate(angle);
      arrowHead();
      ctx.restore();
      ctx.font = 'bold 17px system-ui, sans-serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      const text = `${Math.round(Math.hypot(x - startX, y - startY) / UNITS_PER_METER / 10) * 10} m`;
      const textX = -Math.cos(angle) * 40, textY = -Math.sin(angle) * 28;
      ctx.lineWidth = 4;
      ctx.strokeText(text, textX, textY);
      ctx.fillText(text, textX, textY);
    }
    ctx.restore();
  }

  function arrowHead() {
    ctx.beginPath();
    ctx.moveTo(20, 0);
    ctx.lineTo(-12, 17);
    ctx.lineTo(-5, 0);
    ctx.lineTo(-12, -17);
    ctx.closePath();
    ctx.stroke();
    ctx.fill();
  }

  function drawCurtain() {
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.fillStyle = `rgba(0,0,0,${curtain})`;
    ctx.fillRect(0, 0, canvas.width, canvas.height);
  }

  // --- Tanks, shots and power-ups ---

  function drawTank(tank) {
    if (!isVisible(tank.x, tank.y, tank.radius * 2.2)) return;
    ctx.save();
    ctx.translate(tank.x, tank.y);
    ctx.scale(tank.radius / NORMAL_RADIUS, tank.radius / NORMAL_RADIUS);
    // An invisible enemy is only a shimmer, for who looks closely; your own tank stays easy to see
    if (tank.cloaked) ctx.globalAlpha = tank === currentPlayer ? 0.4 : 0.07 + 0.05 * Math.sin(time * 7);
    drawTankShape(ctx, tank, time);

    if (tank.stunned) {
      // Stars around its turret
      ctx.fillStyle = '#ffe14d';
      for (let i = 0; i < 4; i++) {
        const angle = time * 5 + i * Math.PI / 2;
        ctx.fillRect(Math.cos(angle) * 14 - 1.5, Math.sin(angle) * 14 - 1.5, 3, 3);
      }
    }
    if (tank.warning) {
      ctx.strokeStyle = `rgba(255,70,50,${0.55 + Math.sin(time * 25) * 0.4})`;
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.arc(0, 0, 27, 0, Math.PI * 2);
      ctx.stroke();
    }
    // The armor of a mega tank is part of its shape
    if (tank.shielded && !tank.kind.startsWith('Mega')) {
      const pulse = 28 + Math.sin(time * 5) * 1.5;
      ctx.strokeStyle = 'rgba(120,195,255,0.9)';
      ctx.fillStyle = 'rgba(120,195,255,0.16)';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(0, 0, pulse, 0, Math.PI * 2);
      ctx.fill();
      ctx.stroke();
    }
    ctx.restore();

    if (tank.hp / tank.maxHp < 0.35 && !tank.cloaked && Math.random() < 0.15) {
      addParticle({ x: tank.x, y: tank.y, vx: 8, vy: -26, life: 0.9, size: 5 * Math.min(3, tank.radius / NORMAL_RADIUS), grow: 10, color: '90,90,90', alpha: 0.5 });
    }
  }

  function drawHealthBar(tank) {
    // The bar of a boss is at the top of the screen
    if (tank.hp <= 0 || tank.boss || !isVisible(tank.x, tank.y, 40)) return;
    if (tank.shielded && tank !== currentPlayer) return; // a shot does nothing now
    const ratio = Math.min(1, tank.hp / tank.maxHp);
    const width = Math.min(2 * tank.radius + 2, 90), x = tank.x - width / 2, y = tank.y - tank.radius - Math.min(tank.radius, 24);
    ctx.fillStyle = 'rgba(0,0,0,0.65)';
    ctx.fillRect(x - 1.5, y - 1.5, width + 3, 8);
    ctx.fillStyle = ratio > 0.6 ? '#58c13f' : ratio > 0.3 ? '#e0b62f' : '#e5484d';
    ctx.fillRect(x, y, width * ratio, 5);
  }

  function drawShot(shot) {
    if (!isVisible(shot.x, shot.y, 20)) return;
    if (shot.missile) {
      ctx.save();
      ctx.translate(shot.x, shot.y);
      ctx.rotate(shot.angle);
      drawMissileShape(ctx, random(8, 15), shot.team === 'Player' ? undefined : '#4a4b42');
      ctx.restore();
      return;
    }
    const dx = Math.cos(shot.angle), dy = Math.sin(shot.angle);
    ctx.lineCap = 'round';
    const [color, trail] = (currentDarkness > 0.5 ? WORLDS.Night : regions.worldAt(shot.x, shot.y)).shots[shot.team];
    ctx.strokeStyle = trail;
    ctx.lineWidth = 4;
    line(shot.x - dx * 16, shot.y - dy * 16, shot.x, shot.y);
    ctx.strokeStyle = color;
    ctx.lineWidth = 5;
    line(shot.x - dx * 4, shot.y - dy * 4, shot.x, shot.y);
    ctx.lineCap = 'butt';
  }

  function leaveSmoke(missile) {
    const x = missile.x - Math.cos(missile.angle) * 16, y = missile.y - Math.sin(missile.angle) * 16;
    addParticle({ x, y, vx: random(-8, 8), vy: random(-8, 8), life: random(0.5, 0.9), size: 3, grow: 12, color: '215,215,205', alpha: 0.5 });
  }

  function leaveChimneySmoke(x, y, dt) {
    if (Math.random() > dt * 2.2) return;
    addParticle({ x, y, vx: random(6, 14), vy: random(-20, -12), life: random(1.8, 2.8), size: 3, grow: 4, color: '225,225,225', alpha: 0.4 });
  }

  const isLit = mine => mine.armed && Math.sin(time * 9 + mine.x) > 0;

  function drawMine(mine) {
    if (!isVisible(mine.x, mine.y, 20)) return;
    ctx.save();
    ctx.translate(mine.x, mine.y);
    drawMineShape(ctx, isLit(mine));
    ctx.restore();
  }

  /** Where a shell of a barrage comes down: a circle that fills up. */
  function drawStrike({ x, y, radius, progress }) {
    if (!isVisible(x, y, radius)) return;
    ctx.fillStyle = 'rgba(229,72,77,0.18)';
    circle(x, y, radius);
    ctx.fillStyle = 'rgba(229,72,77,0.38)';
    circle(x, y, radius * progress);
    ctx.strokeStyle = 'rgba(255,90,80,0.95)';
    ctx.lineWidth = 3;
    ctx.beginPath();
    ctx.arc(x, y, radius, 0, Math.PI * 2);
    ctx.stroke();
    line(x - 9, y, x + 9, y);
    line(x, y - 9, x, y + 9);
  }

  /** In the last moment you see the shell itself. */
  function drawFallingShell({ x, y, progress }) {
    const height = (1 - progress) * 900;
    if (progress < 0.75 || !isVisible(x, y - height, 40)) return;
    ctx.fillStyle = 'rgba(255,220,150,0.5)';
    ctx.fillRect(x - 2, y - height - 46, 4, 40);
    ctx.fillStyle = '#2b2c27';
    ctx.beginPath();
    ctx.ellipse(x, y - height, 5, 11, 0, 0, Math.PI * 2);
    ctx.fill();
  }

  /** A drone flies, so it is drawn above the buildings with its shadow further away. */
  function drawDrone(drone) {
    ctx.fillStyle = 'rgba(0,0,0,0.22)';
    circle(drone.x + 12, drone.y + 18, 12);
    ctx.save();
    ctx.translate(drone.x, drone.y);
    ctx.rotate(drone.angle);
    drawDroneShape(ctx, time * 40);
    ctx.restore();
  }

  /** Jets fly much higher than a drone, so their shadow is far away. */
  function drawShadowOfJet(jet) {
    drawJetPart(jet, 55, 75, drawJetShadow);
  }

  function drawJet(jet) {
    drawJetPart(jet, 0, 0, () => {
      drawJetShape(ctx, random(20, 34));
      drawJetMarks(ctx);
    });
  }

  function drawJetPart(jet, offsetX, offsetY, drawShape) {
    if (!isVisible(jet.x, jet.y, 200)) return;
    ctx.save();
    ctx.translate(jet.x + offsetX, jet.y + offsetY);
    ctx.rotate(jet.angle);
    drawShape(ctx);
    ctx.restore();
  }

  function drawPowerUp(powerUp) {
    if (!isVisible(powerUp.x, powerUp.y, 30)) return;
    if (powerUp.remainingTime < 5 && Math.sin(time * 12) < -0.2) return; // blinks before it disappears
    const { color, symbol, draw: drawIcon } = POWER_UPS[powerUp.type];
    const radius = 15 + Math.sin(time * 3) * 1.5;
    ctx.fillStyle = 'rgba(0,0,0,0.3)';
    circle(powerUp.x + 3, powerUp.y + 4, radius);
    ctx.fillStyle = color;
    circle(powerUp.x, powerUp.y, radius);
    ctx.strokeStyle = '#fff';
    ctx.lineWidth = 2;
    ctx.stroke();
    if (drawIcon) {
      ctx.save();
      ctx.translate(powerUp.x, powerUp.y);
      drawIcon(ctx);
      ctx.restore();
      return;
    }
    ctx.fillStyle = '#fff';
    ctx.font = 'bold 17px system-ui, sans-serif';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(symbol, powerUp.x, powerUp.y + 1);
  }

  // --- Effects ---

  function addEffects(event) {
    switch (event.type) {
      case 'PlayerFire':
      case 'EnemyFire':
      case 'MissileFire':
      case 'JetFire':
        addParticle({ ...event, life: 0.08, size: 9, color: '255,220,120', alpha: 0.9 });
        break;
      case 'Explosion':
        addParticle({ ...event, life: 0.35, size: 20, grow: 190, color: '255,200,90', alpha: 0.7 });
        explode(event, 22, 260, '255,170,60', 0.6);
        shakeScreen(6);
        break;
      case 'Blast':
        addParticle({ ...event, life: 0.25, size: 14, grow: 170, color: '255,200,90', alpha: 0.55 });
        explode(event, 12, 190, '255,170,60', 0.45);
        break;
      case 'BossKill':
        addParticle({ ...event, life: 0.9, size: 30, grow: 330, color: '255,190,80', alpha: 0.7 });
        explode(event, 70, 380, '255,160,50', 1.2);
        explode(event, 30, 200, '224,176,64', 1.5);
        shakeScreen(16);
        break;
      case 'Crash':
        explode(event, 30, 260, '225,225,215', 0.7);
        shakeScreen(12);
        break;
      case 'Barrage':
        for (let i = 0; i < 6; i++) {
          addParticle({ ...event, vx: random(-40, 40), vy: random(-220, -120), life: random(0.4, 0.8), size: 7, grow: 24, color: '235,225,200', alpha: 0.6 });
        }
        break;
      case 'Cloak':
        for (let i = 0; i < 16; i++) {
          addParticle({ ...event, vx: random(-90, 90), vy: random(-90, 90), life: random(0.5, 1), size: random(8, 16), grow: 18, color: '150,190,225', alpha: 0.35 });
        }
        break;
      case 'MissionComplete':
        explode(event, 40, 260, '255,225,90', 1.1);
        explode(event, 24, 190, '140,220,255', 1);
        break;
      case 'ArmorHit': explode(event, 6, 160, '235,240,245', 0.25); break;
      case 'Reinforcement': addParticle({ ...event, life: 0.5, size: 12, grow: 90, color: '255,90,70', alpha: 0.6 }); break;
      case 'UpgradeChosen': explode(event, 24, 170, '140,220,255', 0.8); break;
      case 'WallHit': explode(event, 6, 90, scenery.debrisColor(event.x, event.y), 0.35); break;
      case 'Hit': explode(event, 8, 130, '255,190,90', 0.35); break;
      case 'PlayerHit':
        explode(event, 10, 140, '255,120,80', 0.4);
        shakeScreen(9);
        break;
      case 'Kill':
      case 'GameOver':
        addParticle({ ...event, life: 0.45, size: 14, grow: 110, color: '255,170,60', alpha: 0.65 });
        explode(event, 26, 220, '255,150,50', 0.7);
        for (let i = 0; i < 6; i++) {
          addParticle({ x: event.x, y: event.y, vx: random(-30, 30), vy: random(-50, -10), life: random(0.7, 1.3), size: 9, grow: 16, color: '70,70,70', alpha: 0.5 });
        }
        break;
      case 'PowerUp': explode(event, 12, 120, '255,255,200', 0.45); break;
      case 'LevelUp': explode(event, 24, 170, '255,225,90', 0.8); break;
    }
  }

  function explode({ x, y }, count, speed, color, life) {
    if (reducedMotion.matches) count = Math.ceil(count / 3);
    for (let i = 0; i < count; i++) {
      const angle = random(0, Math.PI * 2), velocity = random(speed * 0.3, speed);
      addParticle({ x, y, vx: Math.cos(angle) * velocity, vy: Math.sin(angle) * velocity, life: random(life * 0.5, life), size: random(1.5, 4), color, alpha: 1 });
    }
  }

  function addParticle({ x, y, vx = 0, vy = 0, life, size, grow = 0, color, alpha }) {
    if (particles.length >= MAX_PARTICLES) return;
    const isLight = grow > 20 || life < 0.1; // explosions and muzzle flashes light up the night
    particles.push({ x, y, vx, vy, life, age: 0, size, grow, color, alpha, isLight });
  }

  function updateParticles(dt) {
    for (const p of particles) {
      p.age += dt;
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.size += p.grow * dt;
    }
    particles = particles.filter(p => p.age < p.life);
  }

  function drawParticles() {
    for (const p of particles) {
      if (!isVisible(p.x, p.y, 60)) continue;
      ctx.fillStyle = `rgba(${p.color},${p.alpha * (1 - p.age / p.life)})`;
      circle(p.x, p.y, p.size);
    }
  }

  // --- Radar ---

  /** The part of the radar that stays the same, for the whole map. */
  function drawRadarMap() {
    radarMap.width = radarMap.height = Math.round(radarCanvas.width * map.size / radarRange());
    if (radarMap.width > 0) drawMapGround(radarMap.getContext('2d'), radarMap.width / map.size, 0.3);
  }

  const radarRange = () => Math.min(RADAR_RANGE, map.size);

  /** The regions, the roads and everything that is in the way. */
  function drawMapGround(target, scale, opacity) {
    target.globalAlpha = opacity;
    if (borders.length > 0) {
      target.fillStyle = '#6f8a4a';
      target.fillRect(0, 0, map.size * scale, map.size * scale);
    }
    for (const { at, region, side } of borders) {
      target.fillStyle = region.ground;
      target.beginPath();
      target.moveTo(0, side < 0 ? 0 : map.size * scale);
      for (let x = 0; x <= map.size; x += 125) target.lineTo(x * scale, at(x) * scale);
      target.lineTo(map.size * scale, side < 0 ? 0 : map.size * scale);
      target.fill();
    }
    target.globalAlpha = 1;
    scenery.drawOnRadar(target, scale);
  }

  /** Shows what is around the player; in survival that is the whole map. */
  function drawRadar(frame) {
    const range = radarRange(), scale = radarCanvas.width / range;
    const dot = radarCanvas.width / 42;
    const left = cameraOffset(frame.player.x, range), top = cameraOffset(frame.player.y, range);
    radar.setTransform(1, 0, 0, 1, 0, 0);
    radar.clearRect(0, 0, radarCanvas.width, radarCanvas.height);

    radar.setTransform(1, 0, 0, 1, -left * scale, -top * scale);
    if (radarMap.width > 0) radar.drawImage(radarMap, 0, 0);
    radar.strokeStyle = 'rgba(255,255,255,0.35)';
    radar.strokeRect(view.x * scale, view.y * scale, view.width * scale, view.height * scale);

    const mark = (item, color, size) => {
      radar.fillStyle = color;
      radar.beginPath();
      radar.arc(item.x * scale, item.y * scale, size, 0, Math.PI * 2);
      radar.fill();
    };
    for (const marker of frame.markers) {
      // The one with the arrow is at the edge when it is further away
      const inside = value => value + dot * 1.8 / scale, last = value => value + range - dot * 1.8 / scale;
      const x = marker.isTracked ? Math.min(Math.max(marker.x, inside(left)), last(left)) : marker.x;
      const y = marker.isTracked ? Math.min(Math.max(marker.y, inside(top)), last(top)) : marker.y;
      radar.fillStyle = MARKER_COLORS[marker.kind];
      star(radar, x * scale, y * scale, dot * (marker.isTracked ? 2.6 : 2));
    }
    frame.powerUps.forEach(p => mark(p, '#ffe14d', dot * 0.8));
    frame.mines.forEach(m => mark(m, '#ff9a3d', dot * 0.5));
    frame.enemies.filter(e => !e.cloaked && !UNMARKED_KINDS.has(e.kind)).forEach(e => mark(e, '#ff5b50', dot * Math.min(e.radius / NORMAL_RADIUS, 2.6)));
    frame.allies.forEach(a => mark(a, '#c9f7a8', dot));
    frame.jets.forEach(j => mark(j, '#fff', dot));
    mark(frame.player, '#7fe05f', dot * 1.2);
  }

  /** The map of the campaign, with the names of all places. */
  function drawWorldMap(target, frame) {
    const ratio = Math.min(window.devicePixelRatio || 1, 2);
    target.width = target.height = Math.round(target.clientWidth * ratio);
    if (target.width === 0) return;
    const paper = target.getContext('2d'), scale = target.width / map.size;
    drawMapGround(paper, scale, 0.85);

    paper.textAlign = 'center';
    paper.lineJoin = 'round';
    const write = (text, x, y, color) => {
      paper.strokeStyle = 'rgba(12,16,8,0.85)';
      paper.lineWidth = 3 * ratio;
      paper.strokeText(text, x, y);
      paper.fillStyle = color;
      paper.fillText(text, x, y);
    };
    paper.font = `600 ${11 * ratio}px system-ui, sans-serif`;
    for (const { name, x, y } of map.places) write(name, x * scale, y * scale + 19 * ratio, '#fff');

    for (const { x, y, kind, isTracked } of frame.markers) {
      const size = (isTracked ? 11 : 8) * ratio;
      paper.strokeStyle = 'rgba(12,16,8,0.85)';
      paper.lineWidth = 3 * ratio;
      paper.fillStyle = MARKER_COLORS[kind];
      star(paper, x * scale, y * scale, size);
      paper.stroke();
      paper.fill();
    }

    const { x, y, angle } = frame.player;
    paper.translate(x * scale, y * scale);
    paper.rotate(angle);
    paper.scale(ratio, ratio);
    paper.beginPath();
    for (const [pointX, pointY] of [[11, 0], [-7, 7], [-3, 0], [-7, -7]]) paper.lineTo(pointX, pointY);
    paper.closePath();
    paper.lineWidth = 3;
    paper.stroke();
    paper.fillStyle = '#7fe05f';
    paper.fill();
  }

  // --- Canvas helpers ---

  const circle = (x, y, radius) => fillCircle(ctx, x, y, radius);

  function line(x1, y1, x2, y2) {
    ctx.beginPath();
    ctx.moveTo(x1, y1);
    ctx.lineTo(x2, y2);
    ctx.stroke();
  }

  return {
    resize,
    setMap,
    draw,
    drawWorldMap,
    setShaking(value) {
      canShake = value;
      if (!value) shake = 0;
    },
    getPlayerPosition: () => playerPosition
  };
}

const modulo = (value, size) => ((value % size) + size) % size;
const random = (min, max) => min + Math.random() * (max - min);

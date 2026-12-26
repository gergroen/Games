// Draws the battlefield and the radar on canvas.

// The shortest side of the screen always shows this much of the world, so a phone and a large
// monitor play the same game. Enemies open fire within half of this (see EnemyAi.EngagementRange).
const VIEW_SIZE = 700;

const TRACK_SPACING = 9;
const TRACK_LIFETIME = 6;
const MAX_TRACKS = 900;
const MAX_PARTICLES = 400;

const TANK_COLORS = {
  Player: { hull: '#4f9d3a', turret: '#6cc04f' },
  Aggressive: { hull: '#b5382f', turret: '#dd5a4c' },
  Shy: { hull: '#a8862a', turret: '#d0ab42' },
  Circler: { hull: '#7a45a8', turret: '#9d68cc' },
  Sniper: { hull: '#2f6fa8', turret: '#4f95d2' },
  Wanderer: { hull: '#a85a28', turret: '#d07c42' },
  Flanker: { hull: '#a8327a', turret: '#d0559f' }
};
const POWER_UPS = {
  Health: { color: '#e5484d', symbol: '✚' },
  Shield: { color: '#4f95d2', symbol: '⛨' },
  FirePower: { color: '#f08c2e', symbol: '✹' },
  Speed: { color: '#e8c531', symbol: '⚡\uFE0E' },
  Missiles: { color: '#7d55c7', draw: ctx => { ctx.rotate(-Math.PI / 4); ctx.scale(0.85, 0.85); drawMissileShape(ctx); } },
  Drone: { color: '#2a9d90', draw: ctx => { ctx.rotate(-Math.PI / 2); ctx.scale(0.72, 0.72); drawDroneShape(ctx, 0.4); } }
};

export function createRenderer(canvas, radarCanvas) {
  const ctx = canvas.getContext('2d');
  const radar = radarCanvas.getContext('2d');
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  const ground = ctx.createPattern(createGroundTile(), 'repeat');

  const view = { width: 1, height: 1, scale: 1, zoom: 1, x: 0, y: 0 };
  let map = { size: 2500, obstacles: [] };
  let time = 0;
  let shake = 0;
  let tracks = [];
  let particles = [];
  const lastTrack = new Map(); // tank id -> position of its last track mark
  let playerPosition = { x: 0, y: 0 };

  function resize(width, height) {
    if (width === 0 || height === 0) return;
    const ratio = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.round(width * ratio);
    canvas.height = Math.round(height * ratio);
    view.zoom = Math.min(width, height) / VIEW_SIZE;
    view.scale = view.zoom * ratio;
    view.width = width / view.zoom;
    view.height = height / view.zoom;

    radarCanvas.width = Math.round(radarCanvas.clientWidth * ratio);
    radarCanvas.height = Math.round(radarCanvas.clientHeight * ratio);
  }

  function setMap(newMap) {
    map = newMap;
    tracks = [];
    particles = [];
    lastTrack.clear();
  }

  function draw(frame, dt) {
    const running = frame.phase !== 'Paused';
    if (running) {
      time += dt;
      shake = Math.max(0, shake - dt * 30);
      if (frame.phase === 'Playing') {
        [frame.player, ...frame.enemies].forEach(leaveTrack);
        frame.shots.filter(s => s.missile).forEach(leaveSmoke);
      }
      frame.events.forEach(addEffects);
      updateParticles(dt);
      if (lastTrack.size > 200) lastTrack.clear();
    }

    view.x = cameraOffset(frame.player.x, view.width);
    view.y = cameraOffset(frame.player.y, view.height);
    playerPosition = { x: (frame.player.x - view.x) * view.zoom, y: (frame.player.y - view.y) * view.zoom };

    const shakeX = (Math.random() - 0.5) * shake, shakeY = (Math.random() - 0.5) * shake;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.fillStyle = '#1b2016'; // outside the world, on screens that show more than the map
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.setTransform(view.scale, 0, 0, view.scale, (shakeX - view.x) * view.scale, (shakeY - view.y) * view.scale);

    drawGround();
    drawTracks();
    frame.powerUps.forEach(drawPowerUp);
    if (frame.phase !== 'GameOver') drawTank(frame.player);
    frame.enemies.forEach(drawTank);
    frame.shots.forEach(drawShot);
    map.obstacles.forEach(drawWall);
    if (frame.drone && frame.phase !== 'GameOver') drawDrone(frame.drone);
    drawParticles();
    [frame.player, ...frame.enemies].forEach(drawHealthBar);
    drawRadar(frame);
  }

  /** Follows the player, but does not look past the edge of the world. */
  function cameraOffset(player, visible) {
    if (visible >= map.size) return (map.size - visible) / 2;
    return Math.min(Math.max(player - visible / 2, 0), map.size - visible);
  }

  const isVisible = (x, y, margin) =>
    x > view.x - margin && x < view.x + view.width + margin &&
    y > view.y - margin && y < view.y + view.height + margin;

  // --- World ---

  function drawGround() {
    ctx.fillStyle = ground;
    ctx.fillRect(0, 0, map.size, map.size);
    ctx.strokeStyle = '#1b2016';
    ctx.lineWidth = 8;
    ctx.strokeRect(0, 0, map.size, map.size);
  }

  function drawWall({ x, y, width, height }) {
    if (!isVisible(x + width / 2, y + height / 2, Math.max(width, height))) return;
    const depth = 10;
    ctx.fillStyle = 'rgba(0,0,0,0.3)';
    ctx.fillRect(x + 8, y + 10, width, height);
    ctx.fillStyle = '#5d564a';
    ctx.fillRect(x, y, width, height);
    ctx.fillStyle = '#8d8473';
    ctx.fillRect(x, y, width, height - depth);

    // Brick pattern on top
    ctx.strokeStyle = 'rgba(60,54,44,0.55)';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    const rows = Math.max(1, Math.round((height - depth) / 18));
    const rowHeight = (height - depth) / rows;
    for (let row = 0; row < rows; row++) {
      const top = y + row * rowHeight;
      if (row > 0) { ctx.moveTo(x, top); ctx.lineTo(x + width, top); }
      for (let bx = x + (row % 2 ? 18 : 36); bx < x + width - 4; bx += 36) {
        ctx.moveTo(bx, top);
        ctx.lineTo(bx, top + rowHeight);
      }
    }
    ctx.stroke();
    ctx.strokeStyle = '#3c362c';
    ctx.lineWidth = 2;
    ctx.strokeRect(x, y, width, height);
  }

  function leaveTrack(tank) {
    const last = lastTrack.get(tank.id);
    const moved = last ? Math.hypot(tank.x - last.x, tank.y - last.y) : Infinity;
    if (moved < TRACK_SPACING) return;
    lastTrack.set(tank.id, { x: tank.x, y: tank.y });
    if (moved < 60) tracks.push({ x: tank.x, y: tank.y, angle: tank.angle, born: time });
    if (tracks.length > MAX_TRACKS) tracks.shift();
  }

  function drawTracks() {
    tracks = tracks.filter(t => time - t.born < TRACK_LIFETIME);
    ctx.fillStyle = '#1e2417';
    for (const track of tracks) {
      if (!isVisible(track.x, track.y, 20)) continue;
      ctx.save();
      ctx.globalAlpha = 0.38 * (1 - (time - track.born) / TRACK_LIFETIME);
      ctx.translate(track.x, track.y);
      ctx.rotate(track.angle);
      ctx.fillRect(-14, -15, 5, 7);
      ctx.fillRect(-14, 8, 5, 7);
      ctx.restore();
    }
  }

  // --- Tanks, shots and power-ups ---

  function drawTank(tank) {
    if (!isVisible(tank.x, tank.y, 40)) return;
    const colors = TANK_COLORS[tank.kind];
    ctx.save();
    ctx.translate(tank.x, tank.y);

    ctx.save();
    ctx.rotate(tank.angle);
    ctx.fillStyle = 'rgba(0,0,0,0.3)';
    roundedRect(-17, -13, 40, 33, 5);

    // Tracks, with links that move along while driving
    ctx.fillStyle = '#23241f';
    roundedRect(-20, -17, 40, 9, 3);
    roundedRect(-20, 8, 40, 9, 3);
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
    roundedRect(-18, -11, 36, 22, 4);
    ctx.fillStyle = 'rgba(255,255,255,0.14)';
    ctx.fillRect(-16, -10, 32, 4);
    ctx.fillStyle = 'rgba(0,0,0,0.25)';
    ctx.fillRect(-16, -5, 5, 10); // engine grille shows which side is the back
    ctx.restore();

    ctx.save();
    ctx.rotate(tank.barrelAngle);
    ctx.fillStyle = '#2b2c27';
    ctx.fillRect(4, -3.5, 23, 7);
    ctx.fillRect(23, -5, 6, 10);
    ctx.fillStyle = colors.turret;
    ctx.beginPath();
    ctx.arc(0, 0, 10, 0, Math.PI * 2);
    ctx.fill();
    ctx.strokeStyle = 'rgba(0,0,0,0.4)';
    ctx.lineWidth = 1.5;
    ctx.stroke();
    ctx.restore();

    if (tank.shielded) {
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

    if (tank.hp / tank.maxHp < 0.35 && Math.random() < 0.15) {
      addParticle({ x: tank.x, y: tank.y, vx: 8, vy: -26, life: 0.9, size: 5, grow: 10, color: '90,90,90', alpha: 0.5 });
    }
  }

  function drawHealthBar(tank) {
    if (tank.hp <= 0 || !isVisible(tank.x, tank.y, 40)) return;
    const ratio = Math.min(1, tank.hp / tank.maxHp);
    const width = 38, x = tank.x - width / 2, y = tank.y - 36;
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
      drawMissileShape(ctx, random(8, 15));
      ctx.restore();
      return;
    }
    const dx = Math.cos(shot.angle), dy = Math.sin(shot.angle);
    ctx.lineCap = 'round';
    ctx.strokeStyle = shot.team === 'Player' ? 'rgba(255,230,120,0.4)' : 'rgba(255,120,80,0.4)';
    ctx.lineWidth = 4;
    line(shot.x - dx * 16, shot.y - dy * 16, shot.x, shot.y);
    ctx.strokeStyle = shot.team === 'Player' ? '#fff0a8' : '#ff9a70';
    ctx.lineWidth = 5;
    line(shot.x - dx * 4, shot.y - dy * 4, shot.x, shot.y);
    ctx.lineCap = 'butt';
  }

  function leaveSmoke(missile) {
    const x = missile.x - Math.cos(missile.angle) * 16, y = missile.y - Math.sin(missile.angle) * 16;
    addParticle({ x, y, vx: random(-8, 8), vy: random(-8, 8), life: random(0.5, 0.9), size: 3, grow: 12, color: '215,215,205', alpha: 0.5 });
  }

  /** The drone flies, so it is drawn above the walls with its shadow further away. */
  function drawDrone(drone) {
    ctx.fillStyle = 'rgba(0,0,0,0.22)';
    circle(drone.x + 12, drone.y + 18, 12);
    ctx.save();
    ctx.translate(drone.x, drone.y);
    ctx.rotate(drone.angle);
    drawDroneShape(ctx, time * 40);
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
        addParticle({ ...event, life: 0.08, size: 9, color: '255,220,120', alpha: 0.9 });
        break;
      case 'Explosion':
        addParticle({ ...event, life: 0.35, size: 20, grow: 190, color: '255,200,90', alpha: 0.7 });
        explode(event, 22, 260, '255,170,60', 0.6);
        if (!reducedMotion.matches) shake = Math.max(shake, 6);
        break;
      case 'WallHit': explode(event, 5, 90, '190,180,160', 0.3); break;
      case 'Hit': explode(event, 8, 130, '255,190,90', 0.35); break;
      case 'PlayerHit':
        explode(event, 10, 140, '255,120,80', 0.4);
        if (!reducedMotion.matches) shake = 9;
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
    if (particles.length < MAX_PARTICLES) particles.push({ x, y, vx, vy, life, age: 0, size, grow, color, alpha });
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

  function drawRadar(frame) {
    const scale = radarCanvas.width / map.size;
    const dot = radarCanvas.width / 42;
    radar.setTransform(1, 0, 0, 1, 0, 0);
    radar.clearRect(0, 0, radarCanvas.width, radarCanvas.height);

    radar.fillStyle = 'rgba(190,180,155,0.45)';
    for (const o of map.obstacles) radar.fillRect(o.x * scale, o.y * scale, o.width * scale, o.height * scale);
    radar.strokeStyle = 'rgba(255,255,255,0.35)';
    radar.strokeRect(view.x * scale, view.y * scale, view.width * scale, view.height * scale);

    const mark = (item, color, size) => {
      radar.fillStyle = color;
      radar.beginPath();
      radar.arc(item.x * scale, item.y * scale, size, 0, Math.PI * 2);
      radar.fill();
    };
    frame.powerUps.forEach(p => mark(p, '#ffe14d', dot * 0.8));
    frame.enemies.forEach(e => mark(e, '#ff5b50', dot));
    mark(frame.player, '#7fe05f', dot * 1.2);
  }

  // --- Canvas helpers ---

  function circle(x, y, radius) {
    ctx.beginPath();
    ctx.arc(x, y, radius, 0, Math.PI * 2);
    ctx.fill();
  }

  function line(x1, y1, x2, y2) {
    ctx.beginPath();
    ctx.moveTo(x1, y1);
    ctx.lineTo(x2, y2);
    ctx.stroke();
  }

  function roundedRect(x, y, width, height, radius) {
    ctx.beginPath();
    ctx.roundRect(x, y, width, height, radius);
    ctx.fill();
  }

  return { resize, setMap, draw, getPlayerPosition: () => playerPosition };
}

/** An anti-tank missile that points to the right; the flame is left out without a length. */
function drawMissileShape(ctx, flame = 0) {
  if (flame > 0) {
    ctx.fillStyle = '#ffb13d';
    triangle(ctx, -11, -3, -11 - flame, 0, -11, 3);
  }
  ctx.fillStyle = '#3a3b36';
  triangle(ctx, -11, -8, -3, 0, -11, 8);
  ctx.fillStyle = '#eceade';
  ctx.fillRect(-11, -3.5, 18, 7);
  ctx.fillStyle = '#e5484d';
  triangle(ctx, 7, -3.5, 14, 0, 7, 3.5);
}

/** The attack drone that points to the right. */
function drawDroneShape(ctx, rotorAngle) {
  ctx.lineWidth = 3;
  ctx.strokeStyle = '#2b2c27';
  ctx.beginPath();
  for (const [x, y] of [[10, 10], [10, -10], [-10, 10], [-10, -10]]) { ctx.moveTo(0, 0); ctx.lineTo(x, y); }
  ctx.stroke();
  ctx.fillStyle = '#2b2c27';
  ctx.fillRect(4, -1.5, 13, 3);
  ctx.fillStyle = '#d9f7d0';
  ctx.beginPath();
  ctx.roundRect(-7, -5, 14, 10, 4);
  ctx.fill();
  for (const [x, y] of [[10, 10], [10, -10], [-10, 10], [-10, -10]]) {
    ctx.fillStyle = 'rgba(255,255,255,0.28)';
    ctx.beginPath();
    ctx.arc(x, y, 7, 0, Math.PI * 2);
    ctx.fill();
    ctx.strokeStyle = 'rgba(255,255,255,0.85)';
    ctx.lineWidth = 1.5;
    const dx = Math.cos(rotorAngle + x) * 6.5, dy = Math.sin(rotorAngle + x) * 6.5;
    ctx.beginPath();
    ctx.moveTo(x - dx, y - dy);
    ctx.lineTo(x + dx, y + dy);
    ctx.stroke();
  }
}

function triangle(ctx, x1, y1, x2, y2, x3, y3) {
  ctx.beginPath();
  ctx.moveTo(x1, y1);
  ctx.lineTo(x2, y2);
  ctx.lineTo(x3, y3);
  ctx.fill();
}

const random = (min, max) => min + Math.random() * (max - min);

/** A small tile of grass that is repeated over the whole field. */
function createGroundTile() {
  const size = 256;
  const tile = document.createElement('canvas');
  tile.width = tile.height = size;
  const ctx = tile.getContext('2d');
  ctx.fillStyle = '#46532f';
  ctx.fillRect(0, 0, size, size);
  for (let i = 0; i < 260; i++) {
    ctx.fillStyle = i % 2 ? 'rgba(98,116,62,0.35)' : 'rgba(38,46,26,0.3)';
    const length = random(2, 7);
    ctx.fillRect(random(0, size - length), random(0, size - 3), length, random(1, 3));
  }
  return tile;
}

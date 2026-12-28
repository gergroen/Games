// Small helpers to draw on a canvas.

export function circle(ctx, x, y, radius) {
  ctx.beginPath();
  ctx.arc(x, y, radius, 0, Math.PI * 2);
  ctx.fill();
}

export function roundedRect(ctx, x, y, width, height, radius) {
  ctx.beginPath();
  ctx.roundRect(x, y, width, height, radius);
  ctx.fill();
}

/** Draws in the direction in which a tank stands or aims. */
export function turned(ctx, angle, draw) {
  ctx.save();
  ctx.rotate(angle);
  draw(ctx);
  ctx.restore();
}

export function star(ctx, x, y, size) {
  ctx.beginPath();
  for (let i = 0; i < 10; i++) {
    const direction = i * Math.PI / 5, radius = i % 2 ? size * 0.42 : size;
    ctx.lineTo(x + Math.cos(direction) * radius, y + Math.sin(direction) * radius);
  }
  ctx.fill();
}

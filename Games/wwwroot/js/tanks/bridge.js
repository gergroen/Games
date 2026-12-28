// The fast road to .NET, see Games/Pages/FrameBridge.cs. A frame arrives as a row of numbers in shared memory;
// that is several times faster than JSON. The order must be the same as in Games/Services/FrameWriter.cs.

export async function connect() {
  const { getAssemblyExports } = globalThis.getDotnetRuntime(0);
  const { FrameBridge } = (await getAssemblyExports('Games.dll')).Games.Pages;
  const [phases, kinds, teams, powerUps, markers, events] =
    ['phases', 'kinds', 'teams', 'powerUps', 'markers', 'events'].map(list => FrameBridge.GetNames(list));

  let buffer = FrameBridge.GetBuffer();
  let values = null;
  let position = 0;

  const number = () => values[position++];
  const flag = () => number() === 1;
  const list = read => Array.from({ length: number() }, () => read());

  // The properties are read from top to bottom, so their order matters
  const readTank = () => ({
    id: number(), x: number(), y: number(), angle: number(), barrelAngle: number(), radius: number(), hp: number(), maxHp: number(),
    kind: kinds[number()], boss: flag(), shielded: flag(), warning: flag(), cloaked: flag(), stunned: flag()
  });
  const readFlyer = () => ({ x: number(), y: number(), angle: number() });
  const readFrame = () => ({
    phase: phases[number()],
    mapId: number(),
    darkness: number(),
    player: readTank(),
    enemies: list(readTank),
    allies: list(readTank),
    shots: list(() => ({ x: number(), y: number(), angle: number(), team: teams[number()], missile: flag(), fromAir: flag() })),
    powerUps: list(() => ({ x: number(), y: number(), type: powerUps[number()], remainingTime: number() })),
    mines: list(() => ({ x: number(), y: number(), armed: flag() })),
    strikes: list(() => ({ x: number(), y: number(), radius: number(), progress: number() })),
    drones: list(readFlyer),
    jets: list(readFlyer),
    markers: list(() => ({ x: number(), y: number(), kind: markers[number()], radius: number(), isTracked: flag() })),
    events: list(() => ({ type: events[number()], x: number(), y: number() }))
  });

  return {
    /** Lets .NET simulate "dt" seconds. Returns what there is to draw, or null when the page is already closed. */
    frame(dt, { moveX, moveY, aimX, aimY, fire, missile, airstrike }) {
      const length = FrameBridge.Frame(dt, moveX, moveY, aimX, aimY, fire, missile, airstrike);
      if (length === 0) return null;
      if (length > buffer.length) {
        buffer.dispose(); // .NET needed more room
        buffer = FrameBridge.GetBuffer();
      }
      values = buffer.slice(0, length);
      position = 0;
      return readFrame();
    },
    close: () => buffer.dispose()
  };
}

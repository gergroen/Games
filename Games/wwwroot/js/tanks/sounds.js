// What every game event sounds like: a recording in wwwroot/audio with the same name, or with the name in "recording".

// Silence around every version: an mp3 smears a bang out a little, and some browsers shift it a little
const SILENCE = 0.05;

/**
 * length: of one version, in seconds, including the echo.
 * level: how loud it is; every recording itself is as loud as possible.
 * variants: how many different versions the recording has one after the other, so a sound that is often heard does not get boring.
 * gap: the shortest time between two of these sounds; otherwise a volley would become one loud noise.
 */
export const SOUNDS = {
  // Shooting
  PlayerFire: { length: 0.9, level: 0.17, variants: 5, gap: 0.04 },
  EnemyFire: { length: 0.8, level: 0.16, variants: 4, gap: 0.04 },
  MissileFire: { length: 1.7, level: 0.24, variants: 2, gap: 0.05 },
  DroneFire: { length: 0.28, level: 0.12, variants: 3, gap: 0.05 },
  JetFire: { length: 0.45, level: 0.15, variants: 4, gap: 0.045 },
  MineLaid: { length: 0.85, level: 0.09, variants: 1 },

  // Hits
  Hit: { length: 0.55, level: 0.15, variants: 4, gap: 0.04 },
  ArmorHit: { length: 0.95, level: 0.16, variants: 3, gap: 0.05 },
  WallHit: { length: 0.6, level: 0.11, variants: 4, gap: 0.05 },
  PlayerHit: { length: 1.1, level: 0.24, variants: 3, gap: 0.08 },

  // Explosions
  Blast: { recording: 'Explosion', length: 2.2, level: 0.15, variants: 3, gap: 0.06 }, // a small one
  Explosion: { length: 2.2, level: 0.41, variants: 3, gap: 0.06 },
  Kill: { length: 2.4, level: 0.33, variants: 3, gap: 0.06 },
  BossKill: { length: 5, level: 0.62, variants: 1 },

  // Radio and alarm
  Airstrike: { length: 6, level: 0.28, variants: 1 },
  Radio: { length: 0.9, level: 0.1, variants: 1 },
  Alarm: { length: 2.6, level: 0.16, variants: 1 },
  Reinforcement: { length: 1.6, level: 0.11, variants: 1, gap: 0.2 },
  BossWarning: { length: 1.4, level: 0.15, variants: 1 },
  Charge: { length: 1.8, level: 0.3, variants: 1 },
  Crash: { length: 1.8, level: 0.35, variants: 1 },
  Barrage: { length: 2.2, level: 0.26, variants: 1 },
  Cloak: { length: 1.3, level: 0.2, variants: 1 },
  BossStart: { length: 4.6, level: 0.35, variants: 1 },

  // Signals
  WaveStart: { length: 2.4, level: 0.2, variants: 1 },
  WaveCleared: { length: 3, level: 0.18, variants: 1 },
  BossVictory: { length: 7, level: 0.28, variants: 1 },
  GameOver: { length: 5, level: 0.28, variants: 1 },
  MissionStart: { recording: 'WaveStart', length: 2.4, level: 0.2, variants: 1 },
  MissionComplete: { recording: 'BossVictory', length: 7, level: 0.28, variants: 1 },
  MissionFailed: { recording: 'GameOver', length: 5, level: 0.24, variants: 1 },
  PowerUp: { length: 1.1, level: 0.15, variants: 1 },
  UpgradeChosen: { length: 1.4, level: 0.17, variants: 1 },
  LevelUp: { length: 2.2, level: 0.17, variants: 1 }
};

/** The name of the recording of a sound. */
export const recordingOf = name => SOUNDS[name].recording ?? name;

/** Where a random version of a sound starts in its recording. */
export const pickStart = ({ length, variants }) => SILENCE + Math.floor(Math.random() * variants) * (length + SILENCE);

/** Reads a recording from wwwroot/audio. This is allowed before the first click. */
export async function loadRecording(name) {
  const response = await fetch(new URL(`../../audio/${name}.mp3`, import.meta.url));
  if (!response.ok) throw new Error(`${name}.mp3: ${response.status}`);
  return new OfflineAudioContext(1, 1, 44100).decodeAudioData(await response.arrayBuffer());
}

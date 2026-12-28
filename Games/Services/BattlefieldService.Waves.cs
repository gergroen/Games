using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Survival: wave after wave of enemies, with an upgrade in between and another world after every boss.</summary>
public partial class BattlefieldService
{
    /// <summary>The pause before the player chooses an upgrade, and again before the next wave.</summary>
    private const double IntermissionDuration = 1.5;
    private const double WaveHealFactor = 0.3;

    public int Wave { get; private set; }

    /// <summary>The highest wave that the player ever reached.</summary>
    public int BestWave { get; private set; }

    /// <summary>Time until the next wave or upgrade; zero while a wave is being fought.</summary>
    public double IntermissionTime { get; private set; }

    internal void Start(ObstacleMap map)
    {
        Begin(map);
        Wave = 0;
        IntermissionTime = IntermissionDuration;
        ShowBanner("Get ready!", 1.5, WorldHint(map.World));
    }

    private void UpdateWave(double dt)
    {
        if (Enemies.Count > 0) return;

        if (IntermissionTime <= 0)
        {
            ClearWave();
            return;
        }

        IntermissionTime -= dt;
        if (IntermissionTime > 0) return;
        IntermissionTime = 0;
        if (_choicesLeft > 0) OfferUpgrades();
        else StartWave(Wave + 1);
    }

    private void ClearWave()
    {
        bool wasBoss = Waves.IsBossWave(Wave);
        Score += 100 * Wave;
        HealPlayer(wasBoss ? Player.MaxHp : (int)(Player.MaxHp * WaveHealFactor));
        if (wasBoss) AddMissiles(MissileCapacity);

        // Nobody is defeated by an enemy that is already gone
        Projectiles.RemoveAll(p => p.OwnerTeam == Team.Enemy);
        Mines.Clear();
        Strikes.Clear();

        _choicesLeft = wasBoss ? 2 : 1;
        IntermissionTime = IntermissionDuration;
        ShowBanner(wasBoss ? "Boss defeated!" : $"Wave {Wave} cleared!", IntermissionDuration);
        AddEvent(GameEventType.WaveCleared, Player.X, Player.Y);
    }

    private void StartWave(int wave)
    {
        Wave = wave;
        BestWave = Math.Max(BestWave, wave);
        Resupply();

        foreach (var behavior in Waves.Compose(wave, _random))
        {
            var (x, y) = FindFreeSpot(600, 1050, 120, EnemyType.Of(behavior).Radius);
            AddEnemy(behavior, x, y);
        }

        bool isBoss = Waves.IsBossWave(wave);
        string hint = Waves.Hint(wave);
        ShowBanner(isBoss ? $"Wave {wave}: the {Waves.BossOf(wave)}" : $"Wave {wave}", hint == "" ? 2 : 4, hint);
        AddEvent(isBoss ? GameEventType.BossStart : GameEventType.WaveStart, Player.X, Player.Y);
        UnlockTanks();
    }

    /// <summary>Continues with the next wave; after a boss that is in another world.</summary>
    private void PrepareNextWave()
    {
        IntermissionTime = IntermissionDuration;
        if (!Waves.IsBossWave(Wave)) return;

        var worlds = Enum.GetValues<World>();
        var world = worlds[((int)Map.World + 1) % worlds.Length];
        SetMap(MapGenerator.Generate(_random, WorldSize, world));
        (Player.X, Player.Y) = (WorldSize / 2, WorldSize / 2);
        (Player.VelocityX, Player.VelocityY) = (0, 0);
        IntermissionTime = 2 * IntermissionDuration;
        ShowBanner(world.ToString(), IntermissionTime, WorldHint(world));
    }
}

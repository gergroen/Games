using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Which enemies a wave has. The first waves introduce them one by one, so the player can get to know them.</summary>
public static class Waves
{
    public const int BossInterval = 5;
    public const int KamikazeWave = 3;
    public const int MineLayerWave = 4;
    public const int HeavyWave = 6;

    /// <summary>From this wave on there is nothing new; the same enemies just keep getting stronger.</summary>
    public const int EndlessWave = 21;

    // Damage grows faster than health, so that late waves become more dangerous instead of only longer
    private const double HealthGrowth = 1.035;
    private const double DamageGrowth = 1.055;

    private static readonly EnemyBehavior[] Bosses =
        [EnemyBehavior.Commander, EnemyBehavior.Bulldozer, EnemyBehavior.Howitzer, EnemyBehavior.Phantom];

    public static bool IsBossWave(int wave) => wave > 0 && wave % BossInterval == 0;

    /// <summary>The bosses take turns.</summary>
    public static EnemyBehavior BossOf(int wave) => Bosses[(wave / BossInterval - 1) % Bosses.Length];

    /// <summary>True when the player has already beaten this boss in an earlier wave of the same game.</summary>
    public static bool IsVeteranBoss(int wave) => wave / BossInterval > Bosses.Length;

    /// <summary>The number of enemies at the start of a wave. A boss only has a few helpers.</summary>
    public static int EnemyCount(int wave) => IsBossWave(wave)
        ? 2 + Math.Min(wave / BossInterval, Bosses.Length)
        : Math.Min(2 + wave - wave / BossInterval, 12);

    public static int EnemyHp(int wave) => (int)(Math.Min(40 + 10 * (wave - 1), 240) * Growth(HealthGrowth, wave));

    /// <summary>The health of a bunker or a mega tank in the campaign.</summary>
    public static int StrongholdHp(int threat) => (int)((200 + 80 * threat) * Growth(HealthGrowth, threat));

    public static int BossHp(int wave) => (int)((200 + 400 * (wave / BossInterval)) * Growth(HealthGrowth, wave));

    /// <summary>How much more damage the enemies do than in the first waves.</summary>
    public static double DamageFactor(int wave) => Growth(DamageGrowth, wave);

    /// <summary>In the long run this grows faster than the endless upgrades, so every game ends some day.</summary>
    private static double Growth(double perWave, int wave) => Math.Min(Math.Pow(perWave, Math.Max(0, wave - EndlessWave + 1)), 100_000);

    public static List<EnemyBehavior> Compose(int wave, Random random)
    {
        var enemies = new List<EnemyBehavior>();
        if (IsBossWave(wave))
        {
            enemies.Add(BossOf(wave));
        }
        else
        {
            int variety = Math.Min(wave, EndlessWave - 1); // there must be room for normal enemies as well
            Add(EnemyBehavior.Kamikaze, KamikazeWave, 1 + variety / 4);
            Add(EnemyBehavior.MineLayer, MineLayerWave, 1 + variety / 8);
            Add(EnemyBehavior.Heavy, HeavyWave, variety / 6);
        }

        var normal = NormalBehaviors(wave);
        while (enemies.Count < EnemyCount(wave)) enemies.Add(normal[random.Next(normal.Length)]);
        return enemies;

        void Add(EnemyBehavior behavior, int firstWave, int max)
        {
            int count = wave < firstWave ? 0 : wave == firstWave ? 1 : random.Next(0, max + 1);
            for (int i = 0; i < count; i++) enemies.Add(behavior);
        }
    }

    /// <summary>Picks an enemy for the campaign: the same kinds as in this wave, and most of them normal ones.</summary>
    public static EnemyBehavior PickEnemy(int wave, Random random)
    {
        double special = random.NextDouble();
        if (wave >= HeavyWave && special < 0.12) return EnemyBehavior.Heavy;
        if (wave >= MineLayerWave && special < 0.2) return EnemyBehavior.MineLayer;
        if (wave >= KamikazeWave && special < 0.35) return EnemyBehavior.Kamikaze;
        var normal = NormalBehaviors(wave);
        return normal[random.Next(normal.Length)];
    }

    /// <summary>Explains what is new in a wave, or returns nothing.</summary>
    public static string Hint(int wave) => wave switch
    {
        KamikazeWave => "New: kamikaze tank. Destroy it before it reaches you",
        MineLayerWave => "New: minelayer. Shoot the mines or drive around them",
        HeavyWave => "New: heavy tank. Only its back is vulnerable",
        EndlessWave => "From here on every wave is stronger than the last",
        _ when !IsBossWave(wave) => "",
        _ => BossOf(wave) switch
        {
            EnemyBehavior.Bulldozer => "Step aside when it charges. Hitting a wall stuns it",
            EnemyBehavior.Howitzer => "Stay out of the red circles. Walls do not stop its barrage",
            EnemyBehavior.Phantom => "It can become invisible, but it still leaves tracks",
            _ => "Shoot down its missiles or take cover"
        }
    };

    private static EnemyBehavior[] NormalBehaviors(int wave) => wave switch
    {
        1 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer],
        2 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler],
        3 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler, EnemyBehavior.Flanker, EnemyBehavior.Shy],
        _ => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler, EnemyBehavior.Flanker, EnemyBehavior.Shy, EnemyBehavior.Sniper]
    };
}

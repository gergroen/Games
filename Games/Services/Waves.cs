using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Which enemies a wave has. The first waves introduce them one by one, so the player can get to know them.</summary>
public static class Waves
{
    public const int BossInterval = 5;
    public const int KamikazeWave = 3;
    public const int MineLayerWave = 4;
    public const int HeavyWave = 6;

    public static bool IsBossWave(int wave) => wave > 0 && wave % BossInterval == 0;

    /// <summary>The number of enemies at the start of a wave. A boss only has a few helpers.</summary>
    public static int EnemyCount(int wave) =>
        IsBossWave(wave) ? 2 + wave / BossInterval : Math.Min(2 + wave - wave / BossInterval, 12);

    public static int EnemyHp(int wave) => Math.Min(40 + 10 * (wave - 1), 240);

    public static int BossHp(int wave) => 200 + 400 * (wave / BossInterval);

    public static List<EnemyBehavior> Compose(int wave, Random random)
    {
        var enemies = new List<EnemyBehavior>();
        if (IsBossWave(wave))
        {
            enemies.Add(EnemyBehavior.Boss);
        }
        else
        {
            Add(EnemyBehavior.Kamikaze, KamikazeWave, 1 + wave / 4);
            Add(EnemyBehavior.MineLayer, MineLayerWave, 1 + wave / 8);
            Add(EnemyBehavior.Heavy, HeavyWave, wave / 6);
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

    /// <summary>Explains what is new in a wave, or returns nothing.</summary>
    public static string Hint(int wave) => wave switch
    {
        KamikazeWave => "New: kamikaze tank. Destroy it before it reaches you",
        MineLayerWave => "New: minelayer. Shoot the mines or drive around them",
        HeavyWave => "New: heavy tank. Only its back is vulnerable",
        BossInterval => "Shoot down its missiles or take cover",
        _ => ""
    };

    private static EnemyBehavior[] NormalBehaviors(int wave) => wave switch
    {
        1 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer],
        2 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler],
        3 => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler, EnemyBehavior.Flanker, EnemyBehavior.Shy],
        _ => [EnemyBehavior.Aggressive, EnemyBehavior.Wanderer, EnemyBehavior.Circler, EnemyBehavior.Flanker, EnemyBehavior.Shy, EnemyBehavior.Sniper]
    };
}

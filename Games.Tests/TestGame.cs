using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

/// <summary>Helpers to set up a battle and let time pass.</summary>
internal static class TestGame
{
    public const double FrameTime = 1 / 60.0;

    public static BattlefieldService Start(params Obstacle[] walls) => Start(new ObstacleMap(BattlefieldService.WorldSize, walls));

    public static BattlefieldService Start(ObstacleMap map)
    {
        var game = new BattlefieldService(new Random(1));
        game.Start(map);
        return game;
    }

    public static void Run(this BattlefieldService game, double seconds, PlayerInput input = default)
    {
        for (double time = 0; time < seconds; time += FrameTime) game.Update(FrameTime, input);
    }

    /// <summary>Adds an enemy, relative to the player, that stands still and does not attack by itself.</summary>
    public static EnemyTank AddTarget(this BattlefieldService game, double dx, double dy, EnemyBehavior behavior = EnemyBehavior.Aggressive, int hp = 100)
    {
        var enemy = new EnemyTank
        {
            Id = 1000 + game.Enemies.Count,
            X = game.Player.X + dx,
            Y = game.Player.Y + dy,
            Behavior = behavior,
            Hp = hp,
            MaxHp = hp,
            Speed = 0,
            FireTimer = 1000,
            AttackTimer = 1000
        };
        game.Enemies.Add(enemy);
        return enemy;
    }

    public static Projectile AddShot(this BattlefieldService game, Team owner, double x, double y, double angle = 0, double speed = 0)
    {
        var shot = new Projectile { X = x, Y = y, Angle = angle, Speed = speed, OwnerTeam = owner, RemainingRange = 1000 };
        game.Projectiles.Add(shot);
        return shot;
    }

    /// <summary>Clears waves and chooses the first upgrade until the given wave starts.</summary>
    public static void SkipToWave(this BattlefieldService game, int wave)
    {
        for (int i = 0; i < 60 * 200 && game.Wave < wave; i++)
        {
            game.Enemies.Clear();
            game.Update(FrameTime, default);
            game.ChooseUpgrade(0);
        }
        Assert.AreEqual(wave, game.Wave);
    }

    public static bool HasEvent(this BattlefieldService game, GameEventType type) => game.TakeFrame().Events.Any(e => e.Type == type);
}

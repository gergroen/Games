using Games.Models.Tanks;

namespace Games.Services;

/// <summary>Lets a boss alternate normal shots with special attacks, which it always announces.</summary>
public static class BossAi
{
    /// <summary>How long the player can see a special attack coming.</summary>
    public const double WarningTime = 0.9;

    private const double AttackInterval = 4.5;
    private const double FireInterval = 1.2;
    private const double AngryPace = 1.4;

    private static readonly EnemyAction[] Attacks = [EnemyAction.MissileSalvo, EnemyAction.ShellRing, EnemyAction.CallReinforcements];

    public static EnemyAction Update(EnemyTank boss, bool inRange, bool canHit, double dt)
    {
        double pace = boss.Hp * 2 < boss.MaxHp ? AngryPace : 1;
        boss.FireTimer -= dt * pace;
        boss.AttackTimer -= dt * pace;

        // The warning only makes sense when the player can see it
        if (!inRange) boss.AttackTimer = Math.Max(boss.AttackTimer, WarningTime);
        boss.IsWarning = boss.AttackTimer < WarningTime;

        if (boss.AttackTimer <= 0)
        {
            boss.AttackTimer = AttackInterval;
            boss.IsWarning = false;
            return Attacks[boss.AttackCount++ % Attacks.Length];
        }

        if (boss.FireTimer > 0 || boss.IsWarning || !canHit) return EnemyAction.None;
        boss.FireTimer = FireInterval;
        return EnemyAction.Fire;
    }
}

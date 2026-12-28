using Games.Models.Tanks;

namespace Games.Services;

/// <summary>
/// Lets a boss alternate normal shots with special attacks, which it always announces. Every kind of boss has its own attacks.
/// </summary>
public static class BossAi
{
    /// <summary>How long the player can see a special attack coming.</summary>
    public const double WarningTime = 0.9;

    public const double StunDuration = 2;
    public const double CloakDuration = 2.6;

    private const double AttackInterval = 4.5;
    private const double FireInterval = 1.2;
    private const double AngryPace = 1.4;
    private const double ChargeSpeed = 430;
    private const double MaxChargeTime = 1.3;

    private const int SpiralVolleys = 26;
    private const double SpiralInterval = 0.09;
    private const int FanVolleys = 3;
    private const double FanInterval = 0.4;

    private static EnemyAction[] AttacksOf(EnemyBehavior boss) => boss switch
    {
        EnemyBehavior.Bulldozer => [EnemyAction.Charge, EnemyAction.ScatterMines, EnemyAction.Charge, EnemyAction.ShellRing],
        EnemyBehavior.Howitzer => [EnemyAction.Barrage, EnemyAction.ShellSpiral],
        EnemyBehavior.Phantom => [EnemyAction.Cloak, EnemyAction.ShellFan, EnemyAction.MissileSalvo],
        EnemyBehavior.Bunker => [EnemyAction.Barrage, EnemyAction.ShellFan],
        EnemyBehavior.MegaTank => [EnemyAction.MissileSalvo, EnemyAction.ShellSpiral, EnemyAction.Barrage, EnemyAction.CallReinforcements],
        _ => [EnemyAction.MissileSalvo, EnemyAction.ShellRing, EnemyAction.CallReinforcements]
    };

    /// <summary>The attack that the boss announces or is about to announce.</summary>
    public static EnemyAction NextAttack(EnemyTank boss)
    {
        var attacks = AttacksOf(boss.Behavior);
        int turn = boss.AttackCount % (boss.IsVeteran ? attacks.Length + 1 : attacks.Length);
        if (turn < attacks.Length) return attacks[turn];
        return boss.Behavior == EnemyBehavior.Commander ? EnemyAction.Barrage : EnemyAction.CallReinforcements;
    }

    /// <summary>Moves a boss that is not free to drive around, for example during a charge. Returns false when it is.</summary>
    public static bool TryMove(EnemyTank boss, double toTarget, ObstacleMap map, double dt)
    {
        if (boss.ChargeTime > 0)
        {
            boss.ChargeTime -= dt;
            double step = ChargeSpeed * dt;
            if (!map.Move(boss, Math.Cos(boss.Angle) * step, Math.Sin(boss.Angle) * step)) (boss.ChargeTime, boss.StunTime) = (0, StunDuration);
            return true;
        }

        bool takesAim = boss.IsWarning && NextAttack(boss) == EnemyAction.Charge;
        if (takesAim) boss.Angle = EnemyAi.RotateTowards(boss.Angle, toTarget, 5 * dt);
        if (!takesAim && boss.StunTime <= 0 && (boss.BurstsLeft == 0 || boss.Burst != EnemyAction.ShellSpiral)) return false;
        map.Drive(boss, 0, 0, dt);
        return true;
    }

    public static EnemyAction Update(EnemyTank boss, bool inRange, bool canHit, double dt)
    {
        // It finishes one thing before it starts another
        boss.StunTime = Math.Max(0, boss.StunTime - dt);
        boss.CloakTime = Math.Max(0, boss.CloakTime - dt);
        if (boss.ChargeTime > 0 || boss.StunTime > 0 || boss.IsCloaked) return EnemyAction.None;
        if (boss.BurstsLeft > 0) return ContinueBurst(boss, dt);

        double pace = boss.Hp * 2 < boss.MaxHp ? AngryPace : 1;
        boss.FireTimer -= dt * pace;
        boss.AttackTimer -= dt * pace;

        // The warning only makes sense when the player can see it
        if (!inRange) boss.AttackTimer = Math.Max(boss.AttackTimer, WarningTime);
        boss.IsWarning = boss.AttackTimer < WarningTime;
        if (boss.AttackTimer <= 0) return StartAttack(boss);

        if (boss.FireTimer > 0 || boss.IsWarning || !canHit) return EnemyAction.None;
        boss.FireTimer = FireInterval;
        return EnemyAction.Fire;
    }

    private static EnemyAction StartAttack(EnemyTank boss)
    {
        var attack = NextAttack(boss);
        boss.AttackCount++;
        boss.AttackTimer = AttackInterval;
        boss.IsWarning = false;
        switch (attack)
        {
            case EnemyAction.Charge:
                boss.ChargeTime = MaxChargeTime;
                break;
            case EnemyAction.Cloak:
                boss.CloakTime = CloakDuration;
                boss.Side = -boss.Side;
                boss.AttackTimer = WarningTime; // it attacks as soon as it is back
                break;
            case EnemyAction.ShellSpiral:
                (boss.Burst, boss.BurstsLeft, boss.BurstTimer) = (attack, SpiralVolleys - 1, SpiralInterval);
                break;
            case EnemyAction.ShellFan:
                (boss.Burst, boss.BurstsLeft, boss.BurstTimer) = (attack, FanVolleys - 1, FanInterval);
                break;
        }
        return attack;
    }

    private static EnemyAction ContinueBurst(EnemyTank boss, double dt)
    {
        boss.BurstTimer -= dt;
        if (boss.BurstTimer > 0) return EnemyAction.None;
        boss.BurstTimer += boss.Burst == EnemyAction.ShellSpiral ? SpiralInterval : FanInterval;
        boss.BurstsLeft--;
        return boss.Burst;
    }
}

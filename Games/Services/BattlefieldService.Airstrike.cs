using Games.Models.Tanks;

namespace Games.Services;

/// <summary>The airstrike: jets that fly over the battlefield in formation and attack everything in front of them.</summary>
public partial class BattlefieldService
{
    public const int MaxAirstrikes = 2;

    private const double JetSpeed = 600;

    /// <summary>They appear this far behind the player and disappear this far after the target: outside the screen.</summary>
    private const double JetDistance = 1250;

    private const int JetGunDamage = 6;
    private const double JetGunSpeed = 880;
    private const double JetGunRange = 420;
    private const double JetGunAngle = 0.35; // how far the gun turns, in radians
    private const double JetGunInterval = 0.1;

    private const int JetMissiles = 2;
    private const int JetMissileDamage = 60;
    private const double JetMissileSpeed = 760;
    private const double JetMissileRange = 1000;
    private const double JetMissileTurnSpeed = 8;
    private const double JetMissileInterval = 0.35;
    private const double JetTargetRange = 520;
    private const double JetTargetAngle = 0.8;

    /// <summary>The place of each jet: how far behind and beside the leader.</summary>
    private static readonly (double Back, double Side)[] Formation = [(0, 0), (75, -90), (75, 90)];

    public List<Jet> Jets { get; } = [];

    /// <summary>The jets fly over the player to the enemy that fits the aim best. Without enemies the airstrike is not wasted.</summary>
    private void CallAirstrike()
    {
        if (Player.Airstrikes == 0 || Jets.Count > 0 || FindTarget(double.MaxValue) is not { } target) return;

        double dx = target.X - Player.X, dy = target.Y - Player.Y;
        double angle = Math.Atan2(dy, dx), cos = Math.Cos(angle), sin = Math.Sin(angle);
        foreach (var (back, side) in Formation)
        {
            double behind = JetDistance + back;
            Jets.Add(new Jet
            {
                X = Player.X - cos * behind - sin * side,
                Y = Player.Y - sin * behind + cos * side,
                Angle = angle,
                RemainingRange = behind + Math.Sqrt(dx * dx + dy * dy) + JetDistance,
                Missiles = JetMissiles,
                MissileTimer = JetMissileInterval * Jets.Count / Formation.Length // one after the other
            });
        }

        Player.Airstrikes--;
        ShowBanner("Airstrike!", 2);
        AddEvent(GameEventType.Airstrike, Player.X, Player.Y);
    }

    private void UpdateJets(double dt)
    {
        foreach (var jet in Jets)
        {
            double distance = JetSpeed * dt;
            jet.X += Math.Cos(jet.Angle) * distance;
            jet.Y += Math.Sin(jet.Angle) * distance;
            jet.RemainingRange -= distance;

            jet.MissileTimer -= dt;
            if (jet.Missiles > 0 && jet.MissileTimer <= 0) FireJetMissile(jet);

            jet.GunTimer -= dt;
            if (jet.GunTimer <= 0) FireJetGun(jet);
        }
        Jets.RemoveAll(j => j.RemainingRange <= 0);
    }

    private void FireJetMissile(Jet jet)
    {
        // Rather an enemy that no other missile is flying to
        var target = InFrontOf(jet, JetTargetRange, JetTargetAngle)
            .MinBy(e => (Projectiles.Count(p => p.IsFromAir && p.Target == e), DistanceSquared(jet, e)));
        if (target is null) return;

        jet.Missiles--;
        jet.MissileTimer = JetMissileInterval;
        var missile = FireFromAir(jet, jet.Angle, JetMissileSpeed, JetMissileRange, Player.WeaponDamage(JetMissileDamage));
        missile.IsMissile = true;
        missile.Target = target;
        missile.TurnSpeed = JetMissileTurnSpeed;
        AddEvent(GameEventType.MissileFire, jet.X, jet.Y);
    }

    private void FireJetGun(Jet jet)
    {
        if (InFrontOf(jet, JetGunRange, JetGunAngle).MinBy(e => DistanceSquared(jet, e)) is not { } target) return;

        jet.GunTimer = JetGunInterval;
        double angle = Math.Atan2(target.Y - jet.Y, target.X - jet.X) + (_random.NextDouble() - 0.5) * 0.1;
        FireFromAir(jet, angle, JetGunSpeed, JetGunRange, Player.WeaponDamage(JetGunDamage));
        AddEvent(GameEventType.JetFire, jet.X, jet.Y);
    }

    private Projectile FireFromAir(Jet jet, double angle, double speed, double range, int damage)
    {
        var projectile = new Projectile
        {
            X = jet.X,
            Y = jet.Y,
            Angle = angle,
            Speed = speed,
            RemainingRange = range,
            OwnerTeam = Team.Player,
            Damage = damage,
            IsFromAir = true
        };
        Projectiles.Add(projectile);
        return projectile;
    }

    private IEnumerable<EnemyTank> InFrontOf(Jet jet, double range, double angle) => Enemies.Where(e =>
        e.IsAlive && !e.IsCloaked && DistanceSquared(jet, e) < range * range
        && Math.Abs(EnemyAi.AngleDifference(jet.Angle, Math.Atan2(e.Y - jet.Y, e.X - jet.X))) < angle);

    private static double DistanceSquared(Jet jet, EnemyTank enemy) =>
        (enemy.X - jet.X) * (enemy.X - jet.X) + (enemy.Y - jet.Y) * (enemy.Y - jet.Y);
}

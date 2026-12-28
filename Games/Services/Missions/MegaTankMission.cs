using Games.Models.Tanks;

namespace Games.Services.Missions;

/// <summary>A tank as big as a house. The player destroys its tracks, then its turrets and then what is left of it.</summary>
public sealed class MegaTankMission(MissionPlan plan, BattlefieldService battle, Campaign campaign) : Mission(plan, battle, campaign)
{
    private readonly List<EnemyTank> _tracks = [], _turrets = [];
    private EnemyTank? _hull;

    private IEnumerable<EnemyTank> Parts => _hull is null ? [] : [.. _tracks, .. _turrets, _hull];
    private bool HasTracks => _tracks.Any(t => t.IsAlive);
    private bool HasTurrets => _turrets.Any(t => t.IsAlive);

    public override double? BossHealth => _hull is null ? null : (double)Parts.Sum(p => p.Hp) / Parts.Sum(p => p.MaxHp);

    public override string Objective =>
        HasTracks ? $"Destroy its tracks · {_tracks.Count(t => t.IsAlive)} left"
        : HasTurrets ? $"Destroy its turrets · {_turrets.Count(t => t.IsAlive)} left"
        : "Destroy the mega tank";

    public override IEnumerable<Point> Goals => _hull is null ? [Place.Center] : [new(_hull.X, _hull.Y)];

    protected override void SetUp()
    {
        _hull = AddFoe(EnemyBehavior.MegaTank, Place.Center);
        _hull.IsProtected = true;
        foreach (int side in new[] { -1, 1 }) _tracks.Add(AddPart(EnemyBehavior.MegaTrack, 0, side * 58));
        foreach (var (x, y) in new[] { (-34, 0), (34, -27), (34, 27) }) _turrets.Add(AddPart(EnemyBehavior.MegaTurret, x, y));
        foreach (var turret in _turrets) turret.IsProtected = true;
        AddGuards(3, Place.Center, 200, 420);
    }

    private EnemyTank AddPart(EnemyBehavior behavior, double x, double y)
    {
        var part = Battle.AddPart(behavior, _hull!, x, y);
        Foes.Add(part);
        return part;
    }

    protected override void Proceed(double dt)
    {
        if (!_hull!.IsAlive)
        {
            Win();
        }
        else if (_turrets.Exists(t => t.IsProtected) && !HasTracks)
        {
            foreach (var turret in _turrets) turret.IsProtected = false;
            _hull.IsProtected = false;
            _hull.IsOutOfReach = true; // the shots go over the hull to the turrets
            _hull.Speed = 0;
            NextStep("Its tracks are broken", "Now its turrets", "It cannot move any more. Take out those turrets, one by one.");
        }
        else if (_hull.IsOutOfReach && !HasTurrets)
        {
            _hull.IsOutOfReach = false;
            NextStep("Its turrets are gone", "Now finish it", "Its armor is open. This is it, commander: finish it!");
        }
    }

    private void NextStep(string banner, string hint, string message)
    {
        Battle.ShowBanner(banner, 3, hint);
        Battle.AddEvent(GameEventType.Crash, _hull!.X, _hull.Y);
        Campaign.Say(message);
    }
}

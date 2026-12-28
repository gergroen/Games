using Games.Models.Tanks;

namespace Games.Services.Missions;

/// <summary>Destroy all radar stations. When that takes too long, more and more enemies come.</summary>
public sealed class SabotageMission(MissionPlan plan, BattlefieldService battle, Campaign campaign) : Mission(plan, battle, campaign)
{
    private const double TimeUntilAlarm = 75;
    private const double TimeBetweenAttacks = 22;
    private const int MaxAttackers = 6;

    private readonly List<EnemyTank> _stations = [];
    private double _timer = TimeUntilAlarm;
    private bool _isAlarmed;

    private IEnumerable<EnemyTank> StationsLeft => _stations.Where(s => s.IsAlive);

    public override IEnumerable<Point> Goals => StationsLeft.Select(s => new Point(s.X, s.Y));

    public override string Objective =>
        $"Radar stations · {StationsLeft.Count()} left · {(_isAlarmed ? "alarm!" : $"alarm in {Math.Ceiling(_timer)}")}";

    protected override void SetUp()
    {
        foreach (var offset in CampaignWorld.RadarSpots)
        {
            var spot = Spot(offset);
            _stations.Add(AddFoe(EnemyBehavior.Radar, spot));
            AddGuards(Math.Min(1 + Threat / 5, 3), spot, 80, 220);
        }
    }

    protected override void Proceed(double dt)
    {
        if (!StationsLeft.Any())
        {
            Win();
            return;
        }

        _timer -= dt;
        if (_timer > 0) return;
        _timer = TimeBetweenAttacks;
        if (!_isAlarmed)
        {
            _isAlarmed = true;
            Battle.ShowBanner("Alarm!", 3, "Reinforcements are coming");
            Campaign.Say("They have raised the alarm. Finish those stations and get out!");
        }
        Battle.AddEvent(GameEventType.Alarm, Battle.Player.X, Battle.Player.Y);
        if (Foes.Count(f => f.IsAlive && f.Post is null) < MaxAttackers) SendAttackers(Math.Min(3 + Threat / 5, 6));
    }
}

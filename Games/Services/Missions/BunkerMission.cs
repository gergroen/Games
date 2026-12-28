using Games.Models.Tanks;

namespace Games.Services.Missions;

/// <summary>Nothing hurts the bunker as long as one of its generators works.</summary>
public sealed class BunkerMission(MissionPlan plan, BattlefieldService battle, Campaign campaign) : Mission(plan, battle, campaign)
{
    private readonly List<EnemyTank> _generators = [];
    private EnemyTank? _bunker;

    private bool IsFortress => Plan.IsFinale;
    private IEnumerable<EnemyTank> GeneratorsLeft => _generators.Where(g => g.IsAlive);

    public override double? BossHealth => _bunker is null ? null : (double)_bunker.Hp / _bunker.MaxHp;

    public override string Objective => GeneratorsLeft.Any()
        ? $"Destroy the generators · {GeneratorsLeft.Count()} left"
        : $"Destroy the {(IsFortress ? "fortress" : "bunker")}";

    public override IEnumerable<Point> Goals =>
        GeneratorsLeft.Any() ? GeneratorsLeft.Select(g => new Point(g.X, g.Y)) : [Place.Center];

    protected override void SetUp()
    {
        _bunker = AddFoe(EnemyBehavior.Bunker, Place.Center);
        _bunker.IsProtected = true;
        foreach (var spot in CampaignWorld.GeneratorSpots.Take(IsFortress ? 4 : 3)) _generators.Add(AddFoe(EnemyBehavior.Generator, Spot(spot)));
        if (IsFortress) foreach (var spot in CampaignWorld.TowerSpots.Skip(1).Take(2)) AddFoe(EnemyBehavior.Tower, Spot(spot));
        AddGuards(Math.Min(3 + Threat / 3, 7), Place.Center, 120, 400);
    }

    protected override void Proceed(double dt)
    {
        if (!_bunker!.IsAlive)
        {
            Win();
            return;
        }
        if (!_bunker.IsProtected || GeneratorsLeft.Any()) return;
        _bunker.IsProtected = false;
        Battle.ShowBanner("The shield is down", 3, "Now destroy the " + (IsFortress ? "fortress" : "bunker"));
        Battle.AddEvent(GameEventType.Cloak, _bunker.X, _bunker.Y);
        Campaign.Say("The generators are gone. Give it everything you have!");
    }
}

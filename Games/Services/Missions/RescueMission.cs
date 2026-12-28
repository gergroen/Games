using Games.Models.Tanks;

namespace Games.Services.Missions;

/// <summary>Break open the gate of a prison camp. The freed tanks follow the player to the base, with enemies behind them.</summary>
public sealed class RescueMission(MissionPlan plan, BattlefieldService battle, Campaign campaign) : Mission(plan, battle, campaign)
{
    private const double PatrolDistance = 290; // around the fence
    private const double HomeRadius = 330;
    private const double GroupRadius = 700; // who is this close to the player when that is home, is home too
    private const double SearchInterval = 0.4;
    private const double FirstAttack = 2;
    private const double PursuitDistance = 600; // nobody is safe while an enemy is this close
    private const double MaxTimeAtHome = 25; // then the base takes care of who is left
    private const int TowerThreat = 5;

    private readonly PathFinder _path = new(battle.Map);
    private EnemyTank? _gate;
    private double _timer = FirstAttack;
    private double _searchTimer;
    private double _timeAtHome;
    private double _distanceHome; // when the gate was opened; zero before that
    private int _attacks;

    private bool IsOpen => _gate is { IsAlive: false };
    private bool IsHome => Home.DistanceTo(Battle.Player.X, Battle.Player.Y) < HomeRadius;
    private bool IsPursued => Foes.Exists(f => f.IsAlive && f.IsAwake && BattlefieldService.Distance(f, Battle.Player) < PursuitDistance);
    private Point Home => Campaign.World[PlaceId.Base].Center;

    public override string Objective => IsOpen
        ? IsPursued && IsHome ? "Defeat the enemies that followed you" : $"Bring them to the base · {Friends.Count(f => f.IsAlive)} left"
        : "Break open the gate of the camp";

    public override IEnumerable<Point> Goals => [IsOpen ? Home : new Point(_gate!.X, _gate.Y)];

    protected override void SetUp()
    {
        _gate = AddFoe(EnemyBehavior.Gate, Spot(CampaignWorld.GateSpot));
        foreach (var spot in CampaignWorld.PrisonerSpots)
        {
            AddFriend(AllyKind.Friend, Spot(spot), Math.PI / 2, 100 + 18 * Threat);
        }

        // Two of them drive around the camp
        (double, double)[] corners = [.. new Point[] { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) }
            .Select(c => (Place.Center.X + c.X * PatrolDistance, Place.Center.Y + c.Y * PatrolDistance))];
        for (int i = 0; i < 2; i++)
        {
            var guard = AddFoe(Campaign.PickEnemy(), new Point(corners[2 * i].Item1, corners[2 * i].Item2));
            guard.Post = corners;
            guard.PostIndex = 2 * i + 1;
        }
        AddGuards(Math.Min(2 + Threat / 3, 6), Place.Center, 240, 390);
        if (Threat < TowerThreat) return;
        foreach (var spot in CampaignWorld.TowerSpots.Skip(1).Take(2)) AddFoe(EnemyBehavior.Tower, Spot(spot));
    }

    protected override void Proceed(double dt)
    {
        if (!IsOpen) return;
        var player = Battle.Player;
        double distanceHome = Home.DistanceTo(player.X, player.Y);
        if (_distanceHome == 0) OpenGate(distanceHome);

        var followers = Friends.FindAll(f => f.IsAlive);
        _searchTimer -= dt;
        if (_searchTimer <= 0)
        {
            _searchTimer = SearchInterval;
            _path.Search(new Point(player.X, player.Y), followers, Battle.Enemies.Where(e => e.Type.IsBuilding));
        }
        for (int i = 0; i < followers.Count; i++) AllyAi.Follow(followers[i], i, player, _path, Battle.Map, dt);

        if (followers.Count == 0) Lose("Nobody made it home");
        else if (IsHome && (!IsPursued || (_timeAtHome += dt) > MaxTimeAtHome) && followers.Exists(f => BattlefieldService.Distance(f, player) < GroupRadius)) Win();
        else Chase(distanceHome, dt);
    }

    private void OpenGate(double distanceHome)
    {
        _distanceHome = distanceHome;
        foreach (var friend in Friends) friend.IsPassive = false;
        Battle.ShowBanner("The gate is open", 3, "They follow you. Bring them to the base");
        Campaign.Say("Well done! They will follow you. Watch your back on the way home.");
    }

    /// <summary>One group comes soon after the alarm, another one halfway home.</summary>
    private void Chase(double distanceHome, double dt)
    {
        _timer -= dt;
        if (_attacks == 0 ? _timer > 0 : _attacks > 1 || distanceHome > _distanceHome * 0.55) return;
        _attacks++;
        SendAttackers(Math.Min(2 + Threat / 4, 6));
        Battle.AddEvent(GameEventType.Reinforcement, Battle.Player.X, Battle.Player.Y);
    }
}

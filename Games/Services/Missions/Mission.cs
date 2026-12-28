using Games.Models.Tanks;

namespace Games.Services.Missions;

public enum MissionState { Waiting, Ready, Active, Won, Lost }

/// <summary>
/// A mission of the campaign. First its place is filled, while the player cannot see that; then it starts in the ring,
/// or as soon as a guard sees the player. A mission that was lost starts again with a new object.
/// </summary>
public abstract class Mission(MissionPlan plan, BattlefieldService battle, Campaign campaign)
{
    /// <summary>Attackers appear this far away: outside the screen.</summary>
    private const double AttackDistance = 780;
    private const double MaxAttackDistance = 1000;

    /// <summary>An attacker that is this far away, or that stands still while it cannot shoot, got stuck somewhere.</summary>
    private const double LostDistance = 1150;
    private const double FightDistance = 450;
    private const double StandStillDistance = 40;
    private const double LostTime = 7;

    private readonly Dictionary<EnemyTank, Point> _positions = []; // where the attackers were at the last check
    private double _lostTimer;

    public MissionPlan Plan => plan;
    public MissionState State { get; private set; }

    /// <summary>Why the player lost.</summary>
    public string Failure { get; private set; } = "";

    /// <summary>The middle of the ring in which it starts.</summary>
    public virtual Point Entrance => Place.Entrance;

    /// <summary>Where the first things of the mission are.</summary>
    public virtual Point Location => Place.Center;

    /// <summary>What the player has to do now, for the top of the screen.</summary>
    public abstract string Objective { get; }

    /// <summary>Where the player has to go now.</summary>
    public abstract IEnumerable<Point> Goals { get; }

    /// <summary>What is left of the building or tank that this is about, from 0 to 1. Null when there is none.</summary>
    public virtual double? BossHealth => null;

    public List<EnemyTank> Foes { get; } = [];
    public List<AllyTank> Friends { get; } = [];

    /// <summary>A guard has seen the player, or was hit.</summary>
    public virtual bool IsDisturbed => State == MissionState.Ready && Foes.Any(f => f.IsAwake || f.Hp < f.MaxHp);

    protected BattlefieldService Battle => battle;
    protected Campaign Campaign => campaign;
    protected Place Place => campaign.World[plan.Place];
    protected int Threat => campaign.Threat;
    protected int FoesLeft => Foes.Count(f => f.IsAlive);

    internal static Mission Create(MissionPlan plan, BattlefieldService battle, Campaign campaign) => plan.Kind switch
    {
        MissionKind.Outpost => new OutpostMission(plan, battle, campaign),
        MissionKind.Escort => new EscortMission(plan, battle, campaign),
        MissionKind.Bunker => new BunkerMission(plan, battle, campaign),
        MissionKind.Rescue => new RescueMission(plan, battle, campaign),
        MissionKind.Sabotage => new SabotageMission(plan, battle, campaign),
        _ => new MegaTankMission(plan, battle, campaign)
    };

    internal void Prepare()
    {
        State = MissionState.Ready;
        SetUp();
    }

    internal void Begin()
    {
        State = MissionState.Active;
        OnBegin();
    }

    internal void Update(double dt)
    {
        BringBackTheLost(dt);
        Proceed(dt);
    }

    /// <summary>Puts the enemies and the friends in their place.</summary>
    protected abstract void SetUp();

    protected virtual void OnBegin() { }

    /// <summary>Lets the mission go on until it calls <see cref="Win"/> or <see cref="Lose"/>.</summary>
    protected abstract void Proceed(double dt);

    protected void Win() => State = MissionState.Won;

    protected void Lose(string reason)
    {
        Failure = reason;
        State = MissionState.Lost;
    }

    // --- Who is there ---

    /// <summary>A position relative to the middle of the place.</summary>
    protected Point Spot(Point offset) => new(Place.Center.X + offset.X, Place.Center.Y + offset.Y);

    protected EnemyTank AddFoe(EnemyBehavior behavior, Point spot, bool isGuard = true)
    {
        var foe = battle.AddEnemy(behavior, spot);
        if (isGuard) foe.Post = [(spot.X, spot.Y)];
        Foes.Add(foe);
        return foe;
    }

    /// <summary>Adds guards that wait somewhere around a spot.</summary>
    protected void AddGuards(int count, Point around, double minDistance, double maxDistance)
    {
        for (int i = 0; i < count; i++)
        {
            var behavior = campaign.PickEnemy();
            var (x, y) = battle.FindFreeSpot(around, minDistance, maxDistance, 70, EnemyType.Of(behavior).Radius);
            AddFoe(behavior, new Point(x, y));
        }
    }

    /// <summary>Sends enemies that come for the player from outside the screen.</summary>
    protected void SendAttackers(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var behavior = campaign.PickEnemy();
            AddFoe(behavior, AttackSpot(EnemyType.Of(behavior).Radius), isGuard: false);
        }
    }

    private Point AttackSpot(double radius)
    {
        var (x, y) = battle.FindFreeSpot(new Point(battle.Player.X, battle.Player.Y), AttackDistance, MaxAttackDistance, 90, radius);
        return new Point(x, y);
    }

    protected AllyTank AddFriend(AllyKind kind, Point spot, double angle, int hp)
    {
        var friend = battle.AddAlly(kind, spot.X, spot.Y, angle, hp);
        Friends.Add(friend);
        return friend;
    }

    /// <summary>Lets attackers that got stuck start again. Otherwise one tank behind a village could keep a mission from ending.</summary>
    private void BringBackTheLost(double dt)
    {
        _lostTimer += dt;
        if (_lostTimer < LostTime) return;
        _lostTimer = 0;
        foreach (var foe in Foes.Where(f => f.IsAlive && f.Post is null && f.Carrier is null))
        {
            double distance = BattlefieldService.Distance(foe, battle.Player);
            bool standsStill = _positions.TryGetValue(foe, out var last) && last.DistanceTo(foe.X, foe.Y) < StandStillDistance;
            if (distance > LostDistance || standsStill && distance > FightDistance) (foe.X, foe.Y) = AttackSpot(foe.Radius);
            _positions[foe] = new Point(foe.X, foe.Y);
        }
    }
}

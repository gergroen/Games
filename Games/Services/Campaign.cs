using Games.Models.Tanks;
using Games.Services.Missions;

namespace Games.Services;

/// <summary>
/// The campaign in the open world: which missions there are now, what the radio says, the patrols on the roads and
/// what the player has reached. What happens during a mission is up to the <see cref="Mission"/>.
/// </summary>
public sealed class Campaign
{
    public const double RingRadius = 70;
    public const double RepairRadius = 130;
    private const double SafeDistance = 550;

    private const int SideMissionChoices = 3;
    private const int MissionXp = 100;
    private const double RadioTime = 7;
    private const double RewardDelay = 3;
    private const double NightfallTime = 2.5;

    /// <summary>Outside the screen, so the player does not see how things appear or disappear.</summary>
    private const double OutOfSight = 1000;

    private const double PatrolDelay = 80;
    private const double PatrolDistance = 1500;

    /// <summary>The convoys use the other roads.</summary>
    private static readonly PlaceId[][] ConvoyRoads = [[PlaceId.Base, PlaceId.Eastbridge], [PlaceId.Base, PlaceId.PalmOasis], [PlaceId.PalmOasis, PlaceId.DuneHarbor]];

    private readonly BattlefieldService _battle;
    private readonly Random _random;
    private readonly List<Patrol> _patrols;
    private readonly Queue<string> _messages = [];
    private readonly HashSet<EnemyTank> _strays = []; // of a mission that is over
    private double _radioTimer;
    private double _rewardTimer;
    private double _repair;
    private double _missileTimer;
    private PlaceId? _chosen;

    /// <summary>This mission ended while the player was in its ring; it does not start again before the player has left it.</summary>
    private PlaceId? _leaveFirst;

    internal Campaign(BattlefieldService battle, CampaignWorld world, CampaignProgress progress, Random random)
    {
        _battle = battle;
        _random = random;
        World = world;
        Progress = progress;
        _patrols = [.. world.Roads.Where(r => !ConvoyRoads.Any(c => c[0] == r.From && c[1] == r.To)).Select(r => new Patrol(new Route(r.Points)))];
        _rewardTimer = progress.Choices > 0 ? RewardDelay : 0;
        RefreshMissions();
    }

    public CampaignWorld World { get; }
    public CampaignProgress Progress { get; private set; }

    /// <summary>How strong the enemies are; the same scale as the waves of survival.</summary>
    public int Threat => 2 + Progress.Completed.Count + Progress.SideMissions;

    /// <summary>The chapter of the story, or zero when the story is over.</summary>
    public int Chapter => ChapterOf(Progress);

    /// <summary>The missions that the player can start now.</summary>
    public IReadOnlyList<Mission> Missions { get; private set; } = [];

    /// <summary>The mission that is going on.</summary>
    public Mission? Active { get; private set; }

    /// <summary>The mission that the arrow points to while none is going on.</summary>
    public Mission Tracked => Missions.FirstOrDefault(m => m.Plan.Place == _chosen) ?? Missions[0];

    /// <summary>What headquarters are saying now.</summary>
    public string Radio { get; private set; } = "";

    /// <summary>From 0, a clear day, to 1, the middle of the night.</summary>
    public double Darkness { get; private set; }

    /// <summary>Where the player gets repairs and comes back after a defeat.</summary>
    public IReadOnlyList<Place> Havens { get; private set; } = [];

    public IEnumerable<MarkerView> Markers
    {
        get
        {
            foreach (var place in Havens)
            {
                yield return new(place.Center.X, place.Center.Y, place.Id == PlaceId.Base ? MarkerKind.Base : MarkerKind.Outpost, RepairRadius, false);
            }
            if (Active is null)
            {
                foreach (var mission in Missions)
                {
                    yield return new(mission.Entrance.X, mission.Entrance.Y, MarkerKind.Mission, RingRadius, mission == Tracked && _battle.UpgradesLeft == 0);
                }
                yield break;
            }

            // The arrow points to the nearest goal
            var goals = Active.Goals.OrderBy(g => g.DistanceTo(_battle.Player.X, _battle.Player.Y)).ToArray();
            for (int i = 0; i < goals.Length; i++) yield return new(goals[i].X, goals[i].Y, MarkerKind.Goal, 0, i == 0);
        }
    }

    public static int ChapterOf(CampaignProgress progress) =>
        MissionPlan.Story.Where(m => !progress.Completed.Contains(m.Place)).Select(m => m.Chapter).DefaultIfEmpty(0).Min();

    /// <summary>Lets the arrow point to this mission.</summary>
    public void Track(PlaceId place) => _chosen = place;

    internal void Update(double dt)
    {
        UpdateRadio(dt);
        double darkness = Active?.Plan.IsAtNight == true ? 1 : 0;
        Darkness += Math.Clamp(darkness - Darkness, -dt / NightfallTime, dt / NightfallTime);
        foreach (var patrol in _patrols) Update(patrol, dt);
        RemoveStrays(IsOutOfSight);
        Repair(dt);

        if (_rewardTimer > 0)
        {
            _rewardTimer -= dt;
            if (_rewardTimer <= 0) _battle.OfferRewards(Progress.Choices);
            return;
        }
        if (Active is null) LookForStart();
        else UpdateMission(Active, dt);
    }

    // --- Missions ---

    /// <summary>Three missions of the chapter in any order, and then its finale. After the story there are always a few to choose from.</summary>
    private void RefreshMissions()
    {
        var plans = MissionPlan.Story.Where(m => m.Chapter == Chapter && !Progress.Completed.Contains(m.Place)).ToArray();
        if (plans.Length > 1) plans = [.. plans.Where(m => !m.IsFinale)];
        if (plans.Length == 0)
        {
            plans = [.. MissionPlan.Story];
            new Random(Progress.Seed ^ (Progress.SideMissions + 1) * 7919).Shuffle(plans);
            plans = plans[..SideMissionChoices];
        }
        var usable = Missions.Where(m => plans.Contains(m.Plan) && m.State is MissionState.Waiting or MissionState.Ready).ToArray();
        _strays.UnionWith(Missions.Except(usable).SelectMany(m => m.Foes).Where(f => f.IsAlive));
        Missions = [.. plans.Select(p => Array.Find(usable, m => m.Plan == p) ?? Mission.Create(p, _battle, this))];
        Havens = [.. World.Places.Where(p => p.Id == PlaceId.Base
            || MissionPlan.At(p.Id).Kind == MissionKind.Outpost && Progress.Completed.Contains(p.Id) && Missions.All(m => m.Plan.Place != p.Id))];
    }

    /// <summary>Takes away who is left of a mission that is over.</summary>
    private void RemoveStrays(Func<double, double, bool> isAllowed)
    {
        _battle.Allies.RemoveAll(a => a.IsPassive && isAllowed(a.X, a.Y) && !Missions.Any(m => m.Friends.Contains(a)));
        if (_strays.Count == 0) return;
        _strays.RemoveWhere(s => !s.IsAlive);
        _battle.Enemies.RemoveAll(e => isAllowed(e.X, e.Y) && _strays.Remove(e));
    }

    private void LookForStart()
    {
        foreach (var mission in Missions)
        {
            bool isInRing = _battle.Player.IsAlive && mission.Entrance.DistanceTo(_battle.Player.X, _battle.Player.Y) < RingRadius;
            if (mission.State == MissionState.Waiting && (isInRing || IsOutOfSight(mission.Location.X, mission.Location.Y)))
            {
                RemoveStrays((x, y) => mission.Location.DistanceTo(x, y) < CampaignWorld.PlaceRadius);
                mission.Prepare();
            }
            if (mission.Plan.Place == _leaveFirst)
            {
                if (isInRing) continue;
                _leaveFirst = null;
            }
            if (!isInRing && !mission.IsDisturbed) continue;
            Start(mission);
            return;
        }
    }

    private void Start(Mission mission)
    {
        Active = mission;
        _chosen = null;
        _battle.Resupply();
        _battle.ShowBanner(mission.Plan.Name, 4, mission.Plan.Description);
        _battle.AddEvent(GameEventType.MissionStart, _battle.Player.X, _battle.Player.Y);
        SayNow(mission.Plan.Briefing);
        mission.Begin();
    }

    private void UpdateMission(Mission mission, double dt)
    {
        mission.Update(dt);
        if (mission.State == MissionState.Won) Complete(mission);
        else if (mission.State == MissionState.Lost) Fail(mission.Failure);
    }

    private void Complete(Mission mission)
    {
        var plan = mission.Plan;
        bool isStory = !Progress.Completed.Contains(plan.Place);
        Progress = Progress with
        {
            Completed = isStory ? [.. Progress.Completed, plan.Place] : Progress.Completed,
            SideMissions = Progress.SideMissions + (isStory ? 0 : 1),
            Choices = Progress.Choices + (plan.IsFinale ? 2 : 1)
        };
        Active = null;
        _battle.DestroyHelpers(mission.Foes);
        foreach (var ally in _battle.Allies) ally.IsPassive = true; // they are home
        RefreshMissions();

        _battle.HealPlayer(_battle.Player.MaxHp);
        _battle.AddMissiles(_battle.MissileCapacity);
        _battle.AddXp(MissionXp);
        _battle.ShowBanner(isStory && Chapter == 0 ? "You won the war!" : "Mission complete", RewardDelay, plan.Name);
        _battle.AddEvent(GameEventType.MissionComplete, _battle.Player.X, _battle.Player.Y);
        SayNow(isStory ? plan.Debriefing : "Good work, commander. There is always more to do.");
        _rewardTimer = RewardDelay;
    }

    private void Fail(string reason)
    {
        var mission = Active!;
        Active = null;
        _leaveFirst = mission.Plan.Place;
        foreach (var friend in mission.Friends) friend.IsPassive = true;
        RefreshMissions();
        _battle.ShowBanner("Mission failed", 5, reason);
        _battle.AddEvent(GameEventType.MissionFailed, _battle.Player.X, _battle.Player.Y);
        SayNow("Come back to the ring when you want to try again.");
    }

    /// <summary>The player stops the mission.</summary>
    internal void GiveUp()
    {
        if (Active is not null) Fail("You can try it again");
    }

    // --- The tank of the player ---

    internal Place NearestHaven(double x, double y) => Havens.MinBy(p => p.Center.DistanceTo(x, y))!;

    /// <summary>The player is back in another place after a defeat, so nothing of the mission has to stay.</summary>
    internal void StartAgain()
    {
        if (Active is null) return;
        foreach (var friend in Active.Friends) friend.IsPassive = true;
        Active = null;
        RefreshMissions();
        RemoveStrays((_, _) => true);
        foreach (var mission in Missions) if (mission.State == MissionState.Waiting) mission.Prepare();
    }

    /// <summary>Adds an upgrade that the player has chosen.</summary>
    internal void Keep(UpgradeType upgrade) =>
        Progress = Progress with { Upgrades = [.. Progress.Upgrades, upgrade], Choices = Math.Max(0, Progress.Choices - 1) };

    /// <summary>In the base and in an outpost the tank is repaired and gets missiles, but not during a fight.</summary>
    private void Repair(double dt)
    {
        var player = _battle.Player;
        if (!player.IsAlive || Havens.All(h => h.Center.DistanceTo(player.X, player.Y) > RepairRadius)
            || _battle.Enemies.Exists(e => e.IsAwake && BattlefieldService.Distance(e, player) < SafeDistance)) return;

        _repair += 0.15 * player.MaxHp * dt;
        _battle.HealPlayer((int)_repair);
        _repair -= (int)_repair;
        _missileTimer += dt;
        if (_missileTimer < 1.5) return;
        _missileTimer = 0;
        _battle.AddMissiles(1);
    }

    internal EnemyBehavior PickEnemy() => Waves.PickEnemy(Threat, _random);

    // --- Radio ---

    internal void Say(string message) => _messages.Enqueue(message);

    /// <summary>What was said before is not important any more.</summary>
    private void SayNow(string message)
    {
        _messages.Clear();
        _radioTimer = 0;
        Say(message);
    }

    private void UpdateRadio(double dt)
    {
        _radioTimer -= dt;
        if (_radioTimer > 0 || Radio == "" && _messages.Count == 0) return;
        Radio = _messages.TryDequeue(out var next) ? next : "";
        if (Radio == "") return;
        _radioTimer = RadioTime;
        _battle.AddEvent(GameEventType.Radio, _battle.Player.X, _battle.Player.Y);
    }

    // --- Patrols ---

    private sealed class Patrol(Route road)
    {
        public Route Road => road;
        public List<EnemyTank> Tanks { get; } = [];
        public double Timer { get; set; }
    }

    /// <summary>Enemies that drive up and down a road. When they are gone, others take their place after a while.</summary>
    private void Update(Patrol patrol, double dt)
    {
        patrol.Tanks.RemoveAll(t => !t.IsAlive);
        if (patrol.Tanks.Count > 0)
        {
            patrol.Timer = PatrolDelay;
            return;
        }
        patrol.Timer -= dt;
        var player = _battle.Player;
        var middle = patrol.Road.At(patrol.Road.Length / 2).Position;
        if (patrol.Timer > 0 || patrol.Timer > -PatrolDelay && middle.DistanceTo(player.X, player.Y) < PatrolDistance) return;

        double start = patrol.Road.Length * 0.36, end = patrol.Road.Length * 0.64;
        int count = Math.Min(2 + Threat / 6, 4);
        for (int i = 0; i < count; i++)
        {
            var (x, y) = patrol.Road.At(start + i * 55).Position;
            if (!IsOutOfSight(x, y)) return;
            var tank = _battle.AddEnemy(PickEnemy(), new Point(x, y));
            tank.Post = [.. Enumerable.Range(0, 5).Select(step => At(start + (end - start) * step / 4)), .. Enumerable.Range(1, 3).Select(step => At(end - (end - start) * step / 4))];
            patrol.Tanks.Add(tank);
        }

        (double, double) At(double distance)
        {
            var (x, y) = patrol.Road.At(distance).Position;
            return (x, y);
        }
    }

    private bool IsOutOfSight(double x, double y) => new Point(x, y).DistanceTo(_battle.Player.X, _battle.Player.Y) > OutOfSight;
}

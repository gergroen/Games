using Games.Models.Tanks;

namespace Games.Services;

/// <summary>The campaign: allies, guards that do not hunt the player, and coming back after a defeat.</summary>
public partial class BattlefieldService
{
    /// <summary>How long a guard remembers that it saw someone or was hit.</summary>
    private const double GuardMemory = 6;

    /// <summary>From this distance a guard sees someone by day; that is before it can shoot.</summary>
    private const double NoticeDistance = 480;
    private const double NoticeDistanceAtNight = 370;

    /// <summary>Just outside the radar, see RADAR_RANGE in renderer.js.</summary>
    private const double SleepDistance = 1300;

    /// <summary>How far a guard goes from its post. A mega tank stays in its arena.</summary>
    private const double Leash = 900;
    private const double MegaTankLeash = 380;

    private const double ComeBackTime = 3;

    private CampaignWorld? _world;
    private CampaignProgress? _campaignProgress; // while the campaign is not open
    private double _comeBackTimer;

    /// <summary>The campaign that is going on; null in survival.</summary>
    public Campaign? Campaign { get; private set; }

    /// <summary>What the player has reached in the campaign; null when it was never started.</summary>
    public CampaignProgress? CampaignProgress => Campaign?.Progress ?? _campaignProgress;

    /// <summary>Erases the campaign and makes a new one, on another map.</summary>
    public void StartCampaignOver()
    {
        if (Phase != GamePhase.Ready || Mode != GameMode.Campaign) return;
        Campaign = null;
        _campaignProgress = null;
        OpenCampaign();
    }

    /// <summary>Shows the world of the campaign, before the game starts.</summary>
    private void OpenCampaign()
    {
        var progress = CampaignProgress ?? new CampaignProgress(_random.Next());
        if (_world?.Seed != progress.Seed) _world = new CampaignWorld(progress.Seed);
        Campaign = new Campaign(this, _world, progress, _random);
        if (Map != _world.Map) SetMap(_world.Map);
        Player = CreatePlayer(Player.Xp, StartTank);
    }

    private void CloseCampaign()
    {
        _campaignProgress = CampaignProgress;
        Campaign = null;
        SetMap(MapGenerator.Generate(_random, WorldSize, StartWorld));
        Player = CreatePlayer(Player.Xp, StartTank);
    }

    private void StartCampaign()
    {
        OpenCampaign();
        Begin(Map);
        bool isNew = CampaignProgress!.Completed.Count == 0;
        ShowBanner(isNew ? "Welcome, commander" : "Welcome back, commander", 3, "Follow the arrow to a mission");
        Campaign!.Say(isNew
            ? "This is headquarters. The enemy holds the whole country, from the snow to the desert. We start in the grassland."
            : "This is headquarters. Good to have you back. Your missions are on the map.");
    }

    /// <summary>Ends the mission that is going on, without a tank being lost.</summary>
    public void GiveUpMission() => Campaign?.GiveUp();

    internal void OfferRewards(int count)
    {
        _choicesLeft = count;
        OfferUpgrades();
    }

    private void UpdateCampaign(double dt)
    {
        if (Player.IsAlive)
        {
            Campaign!.Update(dt);
            return;
        }

        _comeBackTimer -= dt;
        if (_comeBackTimer > 0) return;
        var haven = Campaign!.NearestHaven(Player.X, Player.Y).Center;
        (Player.X, Player.Y) = (haven.X, haven.Y);
        (Player.VelocityX, Player.VelocityY) = (0, 0);
        Player.HideTime = 0;
        Player.Hp = Player.MaxHp;
        Projectiles.Clear();
        Strikes.Clear();
        Mines.Clear();
        Campaign.StartAgain();
    }

    /// <summary>In the campaign a defeat only costs the mission.</summary>
    private void LoseTank()
    {
        _comeBackTimer = ComeBackTime;
        Drones.Clear();
        Player.Hide(ComeBackTime + 1);
        AddEvent(GameEventType.Kill, Player.X, Player.Y);
        AddEvent(GameEventType.MissionFailed, Player.X, Player.Y);
        ShowBanner("Your tank is destroyed", ComeBackTime, $"A new one is waiting at {(Campaign!.NearestHaven(Player.X, Player.Y) is { Id: not PlaceId.Base } place ? place.Name : "the base")}");
    }

    // --- Allies ---

    internal AllyTank AddAlly(AllyKind kind, double x, double y, double angle, int hp)
    {
        var ally = new AllyTank { Id = _nextId++, Kind = kind, X = x, Y = y, Angle = angle, BarrelAngle = angle, Speed = AllyAi.Speed, Hp = hp, MaxHp = hp, IsPassive = true };
        Allies.Add(ally);
        return ally;
    }

    /// <summary>The mission drives them; here they only shoot.</summary>
    private void UpdateAllies(double dt)
    {
        foreach (var ally in Allies)
        {
            if (ally.IsPassive || ally.Kind != AllyKind.Friend || !AllyAi.Aim(ally, Enemies, Map, dt)) continue;
            var shell = Fire(ally, Team.Player, ally.BarrelAngle, AllyAi.Damage(Threat));
            AddEvent(GameEventType.DroneFire, shell.X, shell.Y);
        }
    }

    // --- Guards ---

    internal EnemyTank AddEnemy(EnemyBehavior behavior, Point spot) => AddEnemy(behavior, spot.X, spot.Y);

    /// <summary>Adds a part of a mega tank. The parts have to come before their carrier, because a shot hits the first one.</summary>
    internal EnemyTank AddPart(EnemyBehavior behavior, EnemyTank carrier, double offsetX, double offsetY)
    {
        var part = AddEnemy(behavior, carrier.X, carrier.Y, carrier, offsetX, offsetY);
        MoveWithCarrier(part);
        Enemies.Remove(carrier);
        Enemies.Add(carrier);
        return part;
    }

    /// <summary>Lets an enemy with a post wait there until it sees someone. Returns false when it fights.</summary>
    private bool IsOnGuard(EnemyTank enemy, Tank target, double dt)
    {
        if (enemy.Carrier is { } carrier)
        {
            enemy.IsAsleep = carrier.IsAsleep;
            return !carrier.IsAwake;
        }
        if (enemy.Post is null)
        {
            enemy.IsAsleep = false;
            return false;
        }

        double distance = Distance(enemy, target);
        enemy.IsAsleep = distance > SleepDistance;
        if (enemy.IsAsleep) return true;

        double notice = NoticeDistance + (NoticeDistanceAtNight - NoticeDistance) * Campaign!.Darkness;
        bool seesTarget = distance < notice && !target.IsHidden && Map.HasLineOfSight(enemy.X, enemy.Y, target.X, target.Y);
        enemy.AlertTime = seesTarget ? GuardMemory : Math.Max(0, enemy.AlertTime - dt);

        var (postX, postY) = enemy.Post[enemy.PostIndex % enemy.Post.Count];
        if (enemy.IsAwake && IsNear(enemy.X, enemy.Y, postX, postY, enemy.Behavior == EnemyBehavior.MegaTank ? MegaTankLeash : Leash)) return false;
        EnemyAi.Guard(enemy, Map, dt);
        return true;
    }

    internal static double Distance(Tank a, Tank b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}

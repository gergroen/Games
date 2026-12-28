using Games.Models.Tanks;

namespace Games.Services.Missions;

/// <summary>
/// Trucks drive along the road and enemies wait for them on the way. The trucks do not go on without the player, and one
/// that arrives is enough.
/// </summary>
public sealed class EscortMission : Mission
{
    private const int Trucks = 3;
    private const double Speed = 72;
    private const double SpeedInBattle = 36;
    private const double Spacing = 76;
    private const double RingPosition = 205; // distances along the road
    private const double StartPosition = 480;
    private const double BattleDistance = 380;
    private const double AmbushDistance = 720; // between two ambushes

    /// <summary>The player is too far away to protect them.</summary>
    private const double WaitDistance = 420;

    private readonly Route _route;
    private readonly double[] _positions = [.. Enumerable.Range(0, Trucks).Select(i => StartPosition - i * Spacing)];

    public EscortMission(MissionPlan plan, BattlefieldService battle, Campaign campaign) : base(plan, battle, campaign)
    {
        _route = plan.Place == PlaceId.Eastbridge
            ? campaign.World.RouteAlong(PlaceId.Base, PlaceId.Eastbridge)
            : campaign.World.RouteAlong(PlaceId.Base, PlaceId.PalmOasis, PlaceId.DuneHarbor);
    }

    public override Point Entrance => _route.At(RingPosition).Position;
    public override Point Location => _route.At(StartPosition).Position;

    /// <summary>The enemies along the road do not start it: that is up to the player.</summary>
    public override bool IsDisturbed => false;

    public bool IsWaiting { get; private set; }

    public override string Objective => IsWaiting
        ? "The trucks are waiting for you"
        : $"Protect the trucks · {Friends.Count(t => t.IsAlive)} left · {Math.Min(100, (_positions.Max() - StartPosition) / (_route.Length - StartPosition) * 100):F0}%";

    public override IEnumerable<Point> Goals
    {
        get
        {
            var player = Battle.Player;
            return Friends.Find(t => t.IsAlive) is { } first && BattlefieldService.Distance(first, player) > WaitDistance * 0.8
                ? [new(first.X, first.Y)]
                : [Place.Center];
        }
    }

    protected override void SetUp()
    {
        for (int i = 0; i < Trucks; i++)
        {
            var (position, angle) = _route.At(_positions[i]);
            AddFriend(AllyKind.Truck, position, angle, 100 + 20 * Threat);
        }

        int ambushes = (int)((_route.Length - StartPosition) / AmbushDistance) + 1;
        for (int i = 0; i < ambushes; i++)
        {
            double distance = StartPosition + (_route.Length - StartPosition - 250) * (i + 0.75) / ambushes;
            AddGuards(Math.Min(3 + Threat / 3, 6), _route.At(distance).Position, 130, 340);
        }
    }

    protected override void OnBegin()
    {
        foreach (var truck in Friends) truck.IsPassive = false;
    }

    protected override void Proceed(double dt)
    {
        foreach (var foe in Foes) if (foe.IsAwake) foe.Post = null; // from now on it does not let the trucks go

        int first = Friends.FindIndex(t => t.IsAlive);
        if (first < 0)
        {
            Lose("The convoy is lost");
            return;
        }

        IsWaiting = Friends.Where(t => t.IsAlive).Min(t => BattlefieldService.Distance(t, Battle.Player)) > WaitDistance;
        bool isAttacked = Foes.Any(f => f.IsAlive && f.IsAwake && BattlefieldService.Distance(f, Friends[first]) < BattleDistance);
        double speed = IsWaiting ? 0 : isAttacked ? SpeedInBattle : Speed;
        double limit = _route.Length;
        for (int i = first; i < Friends.Count; i++)
        {
            var truck = Friends[i];
            if (!truck.IsAlive) continue;
            // The ones behind close the gap when one is lost
            double step = i == first ? speed : speed * 1.4;
            _positions[i] = Math.Max(_positions[i], Math.Min(_positions[i] + step * dt, limit));
            limit = _positions[i] - Spacing;
            var (position, angle) = _route.At(_positions[i]);
            if (dt > 0) (truck.VelocityX, truck.VelocityY) = ((position.X - truck.X) / dt, (position.Y - truck.Y) / dt);
            (truck.X, truck.Y) = (position.X, position.Y);
            truck.Angle = EnemyAi.RotateTowards(truck.Angle, angle, 3 * dt);
            truck.BarrelAngle = truck.Angle;
        }
        if (_positions[first] >= _route.Length - 20) Win();
    }
}

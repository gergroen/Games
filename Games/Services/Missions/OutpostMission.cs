using Games.Models.Tanks;

namespace Games.Services.Missions;

/// <summary>Defeat the guards of an outpost, and then hold it against the enemies that want it back.</summary>
public sealed class OutpostMission(MissionPlan plan, BattlefieldService battle, Campaign campaign) : Mission(plan, battle, campaign)
{
    private const double TimeBetweenAttacks = 4;
    private const int TowerThreat = 5;

    private int _attack; // zero until the outpost is captured
    private double _timer = TimeBetweenAttacks;

    private int Attacks => Threat < 8 ? 2 : 3;

    public override IEnumerable<Point> Goals => [Place.Center];

    public override string Objective => _attack == 0
        ? $"Defeat the guards · {FoesLeft} left"
        : $"Hold {Place.Name} · attack {_attack} of {Attacks}";

    protected override void SetUp()
    {
        AddGuards(Math.Min(4 + Threat / 3, 8), Place.Center, 90, 240);
        if (Threat < TowerThreat) return;
        AddFoe(EnemyBehavior.Tower, Spot(new(110, -110)));
        AddFoe(EnemyBehavior.Tower, Spot(new(-110, 110)));
    }

    protected override void Proceed(double dt)
    {
        if (FoesLeft > 0)
        {
            _timer = TimeBetweenAttacks;
            return;
        }
        if (_attack == Attacks)
        {
            Win();
            return;
        }
        if (_attack == 0)
        {
            _attack = 1;
            Battle.ShowBanner($"{Place.Name} captured", TimeBetweenAttacks, "Now hold it");
            Campaign.Say("They want it back. Use the sandbags as cover.");
        }

        _timer -= dt;
        if (_timer > 0) return;
        if (Foes.Any(f => f.Post is null)) _attack++; // the attackers before these
        SendAttackers(Math.Min(3 + Threat / 4, 7));
        Battle.AddEvent(GameEventType.Reinforcement, Battle.Player.X, Battle.Player.Y);
    }
}

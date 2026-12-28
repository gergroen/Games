using Games.Models.Tanks;
using Games.Services;
using Games.Services.Missions;

namespace Games.Tests;

[TestClass]
public class CampaignTests
{
    private static readonly PlaceId[] FirstChapter = [.. MissionPlan.Story.Where(m => m.Chapter == 1).Select(m => m.Place)];

    private static BattlefieldService Start(params PlaceId[] completed) => Start(new CampaignProgress(5) { Completed = completed });

    private static BattlefieldService Start(CampaignProgress progress, int xp = 0)
    {
        var game = new BattlefieldService(new Random(1));
        game.LoadProgress(xp, campaign: progress);
        game.SelectMode(GameMode.Campaign);
        game.Start();
        return game;
    }

    /// <summary>Starts a campaign in which the only mission left of the chapter is this one, and drives into its ring.</summary>
    private static T StartMission<T>(PlaceId place, out BattlefieldService game) where T : Mission
    {
        var plan = MissionPlan.At(place);
        game = Start([.. MissionPlan.Story.Where(m => m.Chapter < plan.Chapter || m.Chapter == plan.Chapter && m.Place != place && !m.IsFinale).Select(m => m.Place)]);
        var mission = game.Campaign!.Missions.Single(m => m.Plan == plan);
        MovePlayer(game, mission.Entrance);
        game.Update(TestGame.FrameTime, default);
        Assert.AreSame(mission, game.Campaign.Active);
        return (T)mission;
    }

    private static void MovePlayer(BattlefieldService game, Point to) => (game.Player.X, game.Player.Y) = (to.X, to.Y);

    /// <summary>Destroys them as a shot of the player would do.</summary>
    private static void Destroy(BattlefieldService game, IEnumerable<EnemyTank> enemies)
    {
        foreach (var enemy in enemies.ToArray()) enemy.Hp = 0;
        game.Update(TestGame.FrameTime, default);
    }

    private static EnemyTank[] FoesOf(Mission mission, EnemyBehavior behavior) => [.. mission.Foes.Where(f => f.Behavior == behavior)];

    /// <summary>Lets time pass while nothing can happen to the player.</summary>
    private static void RunSafely(BattlefieldService game, double seconds, Action? eachFrame = null)
    {
        for (double time = 0; time < seconds; time += TestGame.FrameTime)
        {
            game.Player.Hp = game.Player.MaxHp;
            eachFrame?.Invoke();
            game.Update(TestGame.FrameTime, default);
        }
    }

    // --- The story ---

    [TestMethod]
    public void Story_HasTwelveMissions_InDifferentPlaces()
    {
        Assert.HasCount(12, MissionPlan.Story.Select(m => m.Place).Distinct());
        Assert.HasCount(6, MissionPlan.Story.Select(m => m.Kind).Distinct());
        for (int chapter = 1; chapter <= MissionPlan.Chapters; chapter++)
        {
            var missions = MissionPlan.Story.Where(m => m.Chapter == chapter).ToArray();
            Assert.HasCount(4, missions);
            Assert.IsTrue(missions[^1].IsFinale);
        }
        Assert.AreEqual(MissionKind.MegaTank, MissionPlan.Story[^1].Kind);
    }

    [TestMethod]
    public void Chapter_OffersThreeMissions_AndThenItsFinale()
    {
        CollectionAssert.AreEquivalent(FirstChapter[..3], Start().Campaign!.Missions.Select(m => m.Plan.Place).ToArray());
        CollectionAssert.AreEqual(FirstChapter[3..], Start(FirstChapter[..3]).Campaign!.Missions.Select(m => m.Plan.Place).ToArray());
        Assert.AreEqual(2, Start(FirstChapter).Campaign!.Chapter);
    }

    [TestMethod]
    public void AfterTheStory_ThereAreAlwaysSideMissions()
    {
        PlaceId[] all = [.. MissionPlan.Story.Select(m => m.Place)];
        var offers = Enumerable.Range(0, 20).Select(done => Start(new CampaignProgress(5, SideMissions: done) { Completed = all }).Campaign!).ToArray();

        foreach (var campaign in offers) Assert.HasCount(3, campaign.Missions.Select(m => m.Plan.Place).Distinct());
        Assert.HasCount(12, offers.SelectMany(c => c.Missions).Select(m => m.Plan.Place).Distinct(), "All of them come back sometime");
        Assert.IsGreaterThan(offers[0].Threat, offers[^1].Threat);
    }

    [TestMethod]
    public void Mission_StartsInItsRing()
    {
        var game = Start();
        var campaign = game.Campaign!;
        game.Run(1);
        Assert.IsNull(campaign.Active);

        var mission = campaign.Missions.First(m => m.Plan.Kind == MissionKind.Outpost);
        MovePlayer(game, mission.Entrance);
        game.Update(TestGame.FrameTime, default);

        Assert.AreSame(mission, campaign.Active);
        Assert.IsTrue(game.HasEvent(GameEventType.MissionStart));
        Assert.AreEqual(mission.Plan.Name, game.Banner);
        Assert.IsNotEmpty(mission.Foes);
        Assert.IsTrue(mission.Foes.All(f => !f.IsAwake), "The guards have not seen anyone yet");
    }

    [TestMethod]
    public void Mission_AlsoStarts_WhenAGuardIsHit()
    {
        var game = Start();
        game.Run(0.1); // everything gets its place
        var mission = game.Campaign!.Missions.First(m => m.Plan.Kind == MissionKind.Bunker);

        mission.Foes[^1].Hp--;
        game.Update(TestGame.FrameTime, default);

        Assert.AreSame(mission, game.Campaign.Active);
    }

    [TestMethod]
    public void Arrow_PointsToTheChosenMission_AndThenToItsGoal()
    {
        var game = Start();
        var campaign = game.Campaign!;
        var chosen = campaign.Missions[^1];

        campaign.Track(chosen.Plan.Place);

        var tracked = game.TakeFrame().Markers.Single(m => m.IsTracked);
        Assert.AreEqual((MarkerKind.Mission, chosen.Entrance), (tracked.Kind, new Point(tracked.X, tracked.Y)));
        Assert.HasCount(3, game.TakeFrame().Markers.Where(m => m.Kind == MarkerKind.Mission));

        MovePlayer(game, chosen.Entrance);
        game.Update(TestGame.FrameTime, default);
        Assert.AreEqual(MarkerKind.Goal, game.TakeFrame().Markers.Single(m => m.IsTracked).Kind);
    }

    // --- Winning, losing and saving ---

    private static BattlefieldService WinTheOutpost(out OutpostMission mission)
    {
        mission = StartMission<OutpostMission>(PlaceId.Westfield, out var game);
        for (int attack = 0; attack < 10 && game.Campaign!.Active is not null; attack++)
        {
            Destroy(game, mission.Foes);
            RunSafely(game, 5);
        }
        Assert.AreEqual(MissionState.Won, mission.State);
        return game;
    }

    [TestMethod]
    public void Outpost_HasToBeHeld_AfterItIsCaptured()
    {
        var mission = StartMission<OutpostMission>(PlaceId.Westfield, out var game);
        Assert.StartsWith("Defeat the guards", mission.Objective);

        Destroy(game, mission.Foes);
        Assert.StartsWith("Hold Westfield · attack 1 of 2", mission.Objective);
        RunSafely(game, 4.5);
        var attackers = mission.Foes.Where(f => f.IsAlive).ToArray();

        Assert.IsNotEmpty(attackers);
        foreach (var attacker in attackers) Assert.IsGreaterThan(400, BattlefieldService.Distance(attacker, game.Player), "Not inside the screen");
        Destroy(game, attackers);
        RunSafely(game, 4.5);
        Assert.StartsWith("Hold Westfield · attack 2 of 2", mission.Objective);
        Destroy(game, mission.Foes);
        Assert.AreEqual(MissionState.Won, mission.State);
    }

    [TestMethod]
    public void WonMission_GivesAnUpgrade_ThatIsKept()
    {
        var game = WinTheOutpost(out _);
        var campaign = game.Campaign!;

        CollectionAssert.Contains(campaign.Progress.Completed.ToArray(), PlaceId.Westfield);
        Assert.AreEqual(GamePhase.Upgrading, game.Phase);
        Assert.AreEqual(1, campaign.Progress.Choices);
        var upgrade = game.UpgradeChoices[1].Type;
        game.ChooseUpgrade(1);

        Assert.AreEqual(GamePhase.Playing, game.Phase);
        Assert.AreEqual(0, campaign.Progress.Choices);
        var later = Start(PlayerProgressStore.Parse(System.Text.Json.JsonSerializer.Serialize(new PlayerProgress { Campaign = campaign.Progress })).Campaign!);
        Assert.AreEqual(1, later.Player.UpgradeLevel(upgrade));
        CollectionAssert.AreEqual(campaign.Progress.Completed.ToArray(), later.Campaign!.Progress.Completed.ToArray());
    }

    [TestMethod]
    public void UpgradeThatWasNotChosen_IsOfferedAgain()
    {
        var game = Start(new CampaignProgress(5, Choices: 2) { Completed = [PlaceId.Westfield] });

        game.Run(3.5);
        Assert.AreEqual(GamePhase.Upgrading, game.Phase);
        game.ChooseUpgrade(0);
        Assert.AreEqual(GamePhase.Upgrading, game.Phase, "There were two");
        game.ChooseUpgrade(0);

        Assert.AreEqual(GamePhase.Playing, game.Phase);
        Assert.HasCount(2, game.Campaign!.Progress.Upgrades);
    }

    [TestMethod]
    public void Defeat_OnlyCostsTheMission()
    {
        var mission = StartMission<BunkerMission>(PlaceId.Stonehill, out var game); // Westfield is an outpost now
        var westfield = game.Campaign!.World[PlaceId.Westfield].Center;
        MovePlayer(game, new Point(westfield.X + 1000, westfield.Y));

        for (int i = 0; i < 100 && game.Player.IsAlive; i++)
        {
            game.AddShot(Team.Enemy, game.Player.X, game.Player.Y);
            game.Update(TestGame.FrameTime, default);
        }
        Assert.IsFalse(game.Player.IsAlive);
        Assert.AreEqual(GamePhase.Playing, game.Phase);
        game.Run(3.5);

        Assert.AreEqual(game.Player.MaxHp, game.Player.Hp);
        Assert.IsLessThan(5, westfield.DistanceTo(game.Player.X, game.Player.Y), "The nearest place that is ours");
        Assert.IsNull(game.Campaign.Active);
        var again = game.Campaign.Missions.Single();
        Assert.AreNotSame(mission, again);
        Assert.AreEqual(MissionState.Ready, again.State);
        Assert.IsFalse(game.Enemies.Intersect(mission.Foes).Any(), "Nothing is left of the first attempt");
        Assert.HasCount(2, game.Campaign.Progress.Completed);
    }

    [TestMethod]
    public void MissionCanBeStopped()
    {
        var mission = StartMission<SabotageMission>(PlaceId.SandRidge, out var game);

        game.GiveUpMission();
        game.Update(TestGame.FrameTime, default);

        Assert.AreNotSame(mission, game.Campaign!.Active);
        Assert.HasCount(1, game.Campaign.Missions);
    }

    [TestMethod]
    public void StoppedMission_OnlyStartsAgain_AfterLeavingTheRing()
    {
        var mission = StartMission<EscortMission>(PlaceId.Eastbridge, out var game);
        game.GiveUpMission();
        RunSafely(game, 1);
        Assert.IsNull(game.Campaign!.Active, "The player is still in the ring");

        MovePlayer(game, game.Campaign.World[PlaceId.Base].Center);
        game.Update(TestGame.FrameTime, default);
        MovePlayer(game, mission.Entrance);
        game.Update(TestGame.FrameTime, default);

        Assert.AreEqual(PlaceId.Eastbridge, game.Campaign.Active?.Plan.Place);
        Assert.AreNotSame(mission, game.Campaign.Active);
    }

    [TestMethod]
    public void BaseRepairsTheTank_ButNotDuringAFight()
    {
        var game = Start();
        game.Player.Hp = 20;
        game.Player.Missiles = 0;
        var enemy = game.AddTarget(300, 0, hp: 100_000);

        game.Run(3);
        Assert.IsLessThanOrEqualTo(20, game.Player.Hp);
        game.Enemies.Remove(enemy);
        game.Run(8);

        Assert.AreEqual(game.Player.MaxHp, game.Player.Hp);
        Assert.IsGreaterThan(0, game.Player.Missiles);
    }

    [TestMethod]
    public void Survival_StaysTheSame_AfterTheCampaign()
    {
        var game = Start();
        game.Run(2);
        game.Quit();
        Assert.AreEqual(GamePhase.Ready, game.Phase);

        game.SelectMode(GameMode.Survival);
        game.Start();
        game.Run(2);

        Assert.IsNull(game.Campaign);
        Assert.IsNotNull(game.CampaignProgress, "It is remembered");
        Assert.AreEqual(1, game.Wave);
        Assert.AreEqual(BattlefieldService.WorldSize, game.Map.Size);
        Assert.IsEmpty(game.TakeFrame().Markers);
    }

    [TestMethod]
    public void Campaign_CanStartOver_OnAnotherMap()
    {
        var game = Start(FirstChapter);
        game.Quit();
        var oldMap = game.Map;

        game.StartCampaignOver();

        Assert.IsEmpty(game.Campaign!.Progress.Completed);
        Assert.AreNotSame(oldMap, game.Map);
    }

    // --- Escort ---

    [TestMethod]
    public void Trucks_FollowTheRoad_AndWaitForThePlayer()
    {
        var mission = StartMission<EscortMission>(PlaceId.Eastbridge, out var game);
        game.Enemies.Clear();
        var truck = mission.Friends[0];
        var start = new Point(truck.X, truck.Y);

        RunSafely(game, 3);
        double driven = start.DistanceTo(truck.X, truck.Y);
        Assert.IsGreaterThan(100, driven);

        MovePlayer(game, game.Campaign!.World[PlaceId.Westfield].Center);
        game.Update(TestGame.FrameTime, default);
        Assert.IsTrue(mission.IsWaiting);
        var waiting = new Point(truck.X, truck.Y);
        RunSafely(game, 3);
        Assert.AreEqual(waiting, new Point(truck.X, truck.Y));
    }

    [TestMethod]
    [DataRow(PlaceId.Eastbridge)]
    [DataRow(PlaceId.DuneHarbor)]
    public void OneTruck_IsEnoughToWin(PlaceId place)
    {
        var mission = StartMission<EscortMission>(place, out var game);
        game.Enemies.Clear();
        mission.Friends[0].Hp = 0;
        mission.Friends[1].Hp = 0;
        var truck = mission.Friends[2];

        RunSafely(game, 90, () => { if (truck.IsAlive && !truck.IsPassive) MovePlayer(game, new Point(truck.X, truck.Y - 60)); });

        Assert.AreEqual(MissionState.Won, mission.State);
        Assert.IsLessThan(60, game.Campaign!.World[place].Center.DistanceTo(truck.X, truck.Y));
    }

    [TestMethod]
    public void Escort_IsLost_WithoutTrucks()
    {
        var mission = StartMission<EscortMission>(PlaceId.Eastbridge, out var game);
        foreach (var truck in mission.Friends) truck.Hp = 0;

        game.Update(TestGame.FrameTime, default);

        Assert.AreEqual(MissionState.Lost, mission.State);
        Assert.AreEqual("The convoy is lost", game.BannerHint);
        Assert.IsTrue(game.HasEvent(GameEventType.MissionFailed));
    }

    [TestMethod]
    public void Enemies_ShootAtTheTrucks()
    {
        var mission = StartMission<EscortMission>(PlaceId.Eastbridge, out var game);
        game.Enemies.Clear();
        var truck = mission.Friends[0];
        var enemy = game.AddTarget(truck.X - game.Player.X, truck.Y - game.Player.Y - 150);
        enemy.FireTimer = 0;

        RunSafely(game, 4, () => enemy.FireTimer = Math.Min(enemy.FireTimer, 0.5));

        Assert.IsLessThan(truck.MaxHp, truck.Hp);
    }

    // --- Bunker ---

    [TestMethod]
    [DataRow(PlaceId.Stonehill, 3)]
    [DataRow(PlaceId.RedRock, 4)]
    public void Bunker_IsProtected_UntilItsGeneratorsAreGone(PlaceId place, int generators)
    {
        var mission = StartMission<BunkerMission>(place, out var game);
        var bunker = FoesOf(mission, EnemyBehavior.Bunker).Single();
        game.AddShot(Team.Player, bunker.X, bunker.Y);
        game.Update(TestGame.FrameTime, default);
        Assert.AreEqual(bunker.MaxHp, bunker.Hp);
        Assert.IsTrue(game.HasEvent(GameEventType.ArmorHit));

        Assert.HasCount(generators, FoesOf(mission, EnemyBehavior.Generator));
        Destroy(game, FoesOf(mission, EnemyBehavior.Generator));
        game.AddShot(Team.Player, bunker.X, bunker.Y);
        game.Update(TestGame.FrameTime, default);
        Assert.IsLessThan(bunker.MaxHp, bunker.Hp);
        Assert.IsLessThan(1, mission.BossHealth!.Value);

        Destroy(game, [bunker]);
        Assert.AreEqual(MissionState.Won, mission.State);
        Assert.IsTrue(mission.Foes.All(f => !f.IsAlive), "The guards give up");
    }

    // --- Rescue ---

    [TestMethod]
    [DataRow(PlaceId.OldMill)]
    [DataRow(PlaceId.Frostgate)]
    public void FreedTanks_FollowThePlayerHome(PlaceId place)
    {
        var mission = StartMission<RescueMission>(place, out var game);
        var home = game.Campaign!.World[PlaceId.Base].Center;
        var camp = game.Campaign.World[place].Center;
        RunSafely(game, 1);
        Assert.IsTrue(mission.Friends.All(f => camp.DistanceTo(f.X, f.Y) < 150), "They are locked up");
        Assert.IsTrue(game.TakeFrame().Darkness > 0.2, "It gets dark");

        // The player is on the other side of the camp when the gate breaks
        MovePlayer(game, new Point(camp.X, camp.Y - 330));
        Destroy(game, FoesOf(mission, EnemyBehavior.Gate));
        var path = new PathFinder(game.Map);
        RunSafely(game, 80, () =>
        {
            game.Enemies.Clear();
            if (game.Campaign.Active is null) return;
            path.Search(home, [game.Player], []);
            var next = path.NextPoint(game.Player);
            double distance = next.DistanceTo(game.Player.X, game.Player.Y), step = Math.Min(distance, 2.2);
            if (distance > 0.1) MovePlayer(game, new Point(game.Player.X + (next.X - game.Player.X) / distance * step, game.Player.Y + (next.Y - game.Player.Y) / distance * step));
        });

        Assert.AreEqual(MissionState.Won, mission.State);
        foreach (var friend in mission.Friends) Assert.IsLessThan(450, home.DistanceTo(friend.X, friend.Y));
    }

    [TestMethod]
    public void FreedTanks_FightAlongside()
    {
        var mission = StartMission<RescueMission>(PlaceId.OldMill, out var game);
        MovePlayer(game, game.Campaign!.World[PlaceId.OldMill].Center);
        Destroy(game, mission.Foes);
        var friend = mission.Friends[0];
        var enemy = game.AddTarget(friend.X - game.Player.X, friend.Y - game.Player.Y - 200, hp: 1000);

        RunSafely(game, 3);

        Assert.IsLessThan(1000, enemy.Hp);
    }

    // --- Sabotage ---

    [TestMethod]
    public void Sabotage_RaisesTheAlarm_WhenItTakesTooLong()
    {
        var mission = StartMission<SabotageMission>(PlaceId.SandRidge, out var game);
        int guards = mission.Foes.Count;

        RunSafely(game, 74);
        Assert.HasCount(guards, mission.Foes);
        RunSafely(game, 2);
        Assert.IsGreaterThan(guards, mission.Foes.Count);

        Destroy(game, FoesOf(mission, EnemyBehavior.Radar));
        Assert.AreEqual(MissionState.Won, mission.State);
    }

    // --- Mega tank ---

    [TestMethod]
    public void MegaTank_IsTakenApart_InThreeSteps()
    {
        var mission = StartMission<MegaTankMission>(PlaceId.WhiteValley, out var game);
        var hull = FoesOf(mission, EnemyBehavior.MegaTank).Single();
        var tracks = FoesOf(mission, EnemyBehavior.MegaTrack);
        var turrets = FoesOf(mission, EnemyBehavior.MegaTurret);
        Assert.IsTrue(tracks.All(t => t.IsTarget));
        Assert.IsFalse(hull.IsTarget || turrets.Any(t => t.IsTarget));

        Destroy(game, tracks);
        Assert.IsTrue(turrets.All(t => t.IsTarget));
        Assert.IsFalse(hull.IsTarget);
        game.AddShot(Team.Player, turrets[0].X, turrets[0].Y);
        game.Update(TestGame.FrameTime, default);
        Assert.IsLessThan(turrets[0].MaxHp, turrets[0].Hp, "The shot goes over the hull");

        Destroy(game, turrets);
        Assert.IsTrue(hull.IsTarget);
        Assert.AreEqual("Destroy the mega tank", mission.Objective);
        Destroy(game, [hull]);
        Assert.AreEqual(MissionState.Won, mission.State);
        Assert.AreEqual(0, game.Campaign!.Chapter, "The story is over");
        Assert.AreEqual("You won the war!", game.Banner);
    }

    [TestMethod]
    public void MegaTank_StaysInItsArena_WithItsParts()
    {
        var mission = StartMission<MegaTankMission>(PlaceId.WhiteValley, out var game);
        var hull = FoesOf(mission, EnemyBehavior.MegaTank).Single();
        var center = game.Campaign!.World[PlaceId.WhiteValley].Center;
        MovePlayer(game, new Point(center.X + 300, center.Y + 60));

        RunSafely(game, 20, () =>
        {
            Assert.IsLessThan(500, center.DistanceTo(hull.X, hull.Y));
            foreach (var part in mission.Foes.Where(f => f.Carrier == hull)) Assert.IsLessThan(80, BattlefieldService.Distance(part, hull));
        });
        Assert.IsTrue(hull.IsAwake);
    }

    // --- Guards ---

    [TestMethod]
    public void Guard_WaitsUntilItSeesThePlayer()
    {
        var game = Start();
        var guard = game.AddTarget(700, 0);
        guard.Speed = 100;
        guard.Post = [(guard.X, guard.Y)];
        double x = guard.X;

        game.Run(3);
        Assert.IsFalse(guard.IsAwake);
        Assert.AreEqual(x, guard.X, 1);

        game.Player.X += 300;
        game.Run(0.5);
        Assert.IsTrue(guard.IsAwake);
    }

    [TestMethod]
    public void FarAwayEnemies_AreNotDrawn()
    {
        var game = Start();
        game.Run(0.1);

        Assert.IsGreaterThan(20, game.Enemies.Count);
        Assert.IsLessThan(game.Enemies.Count / 2, game.TakeFrame().Enemies.Length);
    }
}

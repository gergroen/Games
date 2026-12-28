using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

[TestClass]
public class ProgressTests
{
    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(49, 1)]
    [DataRow(50, 2)]
    [DataRow(149, 2)]
    [DataRow(150, 3)]
    [DataRow(2250, 10)]
    public void LevelForXp_FollowsTheCurve(int xp, int level) => Assert.AreEqual(level, PlayerProgression.LevelForXp(xp));

    [TestMethod]
    public void HigherLevels_AreNeverWorse()
    {
        for (int level = 1; level < 60; level++)
        {
            Assert.IsGreaterThanOrEqualTo(PlayerProgression.MaxHp(level), PlayerProgression.MaxHp(level + 1));
            Assert.IsGreaterThanOrEqualTo(PlayerProgression.Speed(level), PlayerProgression.Speed(level + 1));
            Assert.IsLessThanOrEqualTo(PlayerProgression.FireInterval(level), PlayerProgression.FireInterval(level + 1));
            Assert.IsGreaterThan(0.1, PlayerProgression.FireInterval(level));
        }
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("null")]
    [DataRow("{ broken")]
    [DataRow("[1,2]")]
    [DataRow("{\"Xp\":\"many\"}")]
    public void Parse_StartsFresh_WhenTheStoredValueIsUnusable(string? json) =>
        Assert.AreEqual(new PlayerProgress(), PlayerProgressStore.Parse(json));

    [TestMethod]
    public void Parse_ReadsStoredProgress_AndIgnoresImpossibleValues()
    {
        Assert.AreEqual(new PlayerProgress(120, 900, 4, true), PlayerProgressStore.Parse("""{"Xp":120,"HighScore":900,"BestWave":4,"Muted":true}"""));
        Assert.AreEqual(World.Night, PlayerProgressStore.Parse("""{"World":"Night"}""").World);
        Assert.AreEqual(World.Grassland, PlayerProgressStore.Parse("""{"Xp":120,"World":99}""").World);
        Assert.AreEqual(TankKind.Mortar, PlayerProgressStore.Parse("""{"Tank":"Mortar"}""").Tank);
        Assert.AreEqual(TankKind.Standard, PlayerProgressStore.Parse("""{"Xp":120}""").Tank); // from before there were more tanks
        Assert.AreEqual(TankKind.Standard, PlayerProgressStore.Parse("""{"Xp":120,"Tank":99}""").Tank);
        Assert.AreEqual(0, PlayerProgressStore.Parse("""{"Xp":-5}""").Xp);
        Assert.AreEqual(1_000_000, PlayerProgressStore.Parse("""{"Xp":2147483647}""").Xp);
    }

    [TestMethod]
    public void Campaign_IsStoredWithNames_AndRead()
    {
        var progress = new PlayerProgress(120)
        {
            Mode = GameMode.Campaign,
            Campaign = new CampaignProgress(Seed: 7, SideMissions: 3, Choices: 1) { Completed = [PlaceId.Westfield, PlaceId.OldMill], Upgrades = [UpgradeType.Armor, UpgradeType.Armor] }
        };

        string json = System.Text.Json.JsonSerializer.Serialize(progress);
        var read = PlayerProgressStore.Parse(json);

        Assert.Contains("\"Mode\":\"Campaign\"", json); // numbers would get another meaning when something is added in between
        Assert.Contains("[\"Westfield\",\"OldMill\"]", json);
        Assert.Contains("[\"Armor\",\"Armor\"]", json);
        Assert.AreEqual(GameMode.Campaign, read.Mode);
        Assert.AreEqual((7, 3, 1), (read.Campaign!.Seed, read.Campaign.SideMissions, read.Campaign.Choices));
        CollectionAssert.AreEqual(progress.Campaign.Completed.ToArray(), read.Campaign.Completed.ToArray());
        CollectionAssert.AreEqual(progress.Campaign.Upgrades.ToArray(), read.Campaign.Upgrades.ToArray());
    }

    [TestMethod]
    public void Campaign_IgnoresImpossibleValues()
    {
        Assert.IsNull(PlayerProgressStore.Parse("""{"Xp":120}""").Campaign); // from before there was a campaign
        Assert.AreEqual(GameMode.Survival, PlayerProgressStore.Parse("""{"Xp":120,"Mode":9}""").Mode);

        var campaign = PlayerProgressStore.Parse("""{"Campaign":{"Seed":7,"SideMissions":-4,"Choices":900,"Completed":["Westfield","Westfield","Base"],"Upgrades":null}}""").Campaign!;

        Assert.AreEqual((0, 10), (campaign.SideMissions, campaign.Choices));
        Assert.AreEqual(PlaceId.Westfield, campaign.Completed.Single());
        Assert.IsEmpty(campaign.Upgrades);
    }

    [TestMethod]
    [DataRow("""{"Xp":120}""")] // from before there were settings
    [DataRow("""{"Xp":120,"Settings":null}""")]
    [DataRow("""{"Xp":120,"Settings":{}}""")]
    public void Settings_AreOn_WhenNothingIsStored(string json) =>
        Assert.AreEqual(new GameSettings(100, 100, true, true), PlayerProgressStore.Parse(json).Settings);

    [TestMethod]
    public void Settings_AreStoredAndRead()
    {
        var progress = new PlayerProgress(120) { Settings = new GameSettings(30, 0, false, false) };

        Assert.AreEqual(progress, PlayerProgressStore.Parse(System.Text.Json.JsonSerializer.Serialize(progress)));
        Assert.AreEqual(new GameSettings(100, 0), PlayerProgressStore.Parse("""{"Settings":{"MusicVolume":900,"EffectsVolume":-1}}""").Settings);
    }
}

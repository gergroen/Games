using Games.Models.Tanks;
using Games.Services;

namespace Games.Tests;

/// <summary>The order of the numbers is also in wwwroot/js/tanks/bridge.js; a browser test checks that both sides agree.</summary>
[TestClass]
public class FrameWriterTests
{
    private static readonly TankView Player = new(1, 2.5, 3.5, 4.5, 5.5, 18, 90, 100, null, Shielded: true, OwnKind: TankKind.Bastion);

    [TestMethod]
    public void Frame_IsWrittenInAFixedOrder()
    {
        var frame = new FrameState(GamePhase.Paused, 7, 0.25, Player,
            [new(2, 10, 11, 12, 13, 43, 5, 6, EnemyBehavior.Bulldozer, Boss: true, Warning: true, Stunned: true)],
            [new(3, 14, 15, 16, 17, 21, 8, 9, null, Ally: AllyKind.Friend)],
            [new(20, 21, 22, Team.Enemy, true, false)], [new(30, 31, PowerUpType.Drone, 32)], [new(40, 41, true)],
            [new(50, 51, 52, 0.5)], [new(60, 61, 62), new(63, 64, 65)], [new(70, 71, 72)],
            [new(90, 91, MarkerKind.Mission, 92, true)], [new(GameEventType.Hit, 80, 81)]);
        var writer = new FrameWriter();

        int length = writer.Write(frame);

        CollectionAssert.AreEqual(new double[]
        {
            2, 7, 0.25,
            1, 2.5, 3.5, 4.5, 5.5, 18, 90, 100, 3, 0, 1, 0, 0, 0,
            1, 2, 10, 11, 12, 13, 43, 5, 6, 17, 1, 0, 1, 0, 1,
            1, 3, 14, 15, 16, 17, 21, 8, 9, Array.IndexOf(FrameWriter.KindNames, "Friend"), 0, 0, 0, 0, 0,
            1, 20, 21, 22, 1, 1, 0,
            1, 30, 31, 5, 32,
            1, 40, 41, 1,
            1, 50, 51, 52, 0.5,
            2, 60, 61, 62, 63, 64, 65,
            1, 70, 71, 72,
            1, 90, 91, 2, 92, 1,
            1, 7, 80, 81
        }, writer.Buffer[..length].ToArray());
    }

    [TestMethod]
    public void LargeFrame_GetsMoreRoom()
    {
        var shots = Enumerable.Range(0, 3000).Select(i => new ShotView(i, 0, 0, Team.Player, false, false)).ToArray();
        var writer = new FrameWriter();

        int length = writer.Write(new FrameState(GamePhase.Playing, 1, 0, Player, [], [], shots, [], [], [], [], [], [], []));

        Assert.IsGreaterThan(18_000, length);
        Assert.IsGreaterThanOrEqualTo(length, writer.Buffer.Count);
        Assert.AreEqual(2999, writer.Buffer[length - 7 - 6]); // seven empty lists after the x of the last shot
    }
}

using Games.Models.Tanks;

namespace Games.Tests;

[TestClass]
public class SoundTests
{
    [TestMethod]
    public void EveryEvent_HasASound()
    {
        string script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../Games/wwwroot/js/tanks/sounds.js"));

        foreach (var type in Enum.GetNames<GameEventType>()) Assert.Contains($"\n  {type}: {{", script.ReplaceLineEndings("\n"));
    }
}

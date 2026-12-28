using System.Text.RegularExpressions;
using Games.Models.Tanks;

namespace Games.Tests;

[TestClass]
public class SoundTests
{
    [TestMethod]
    public void EveryEvent_HasASound()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "../../../../Games/wwwroot");
        string script = File.ReadAllText(Path.Combine(root, "js/tanks/sounds.js")).ReplaceLineEndings("\n");

        foreach (var type in Enum.GetNames<GameEventType>())
        {
            var sound = Regex.Match(script, $"\n  {type}: {{( recording: '(\\w+)',)?");
            Assert.IsTrue(sound.Success, type);
            string recording = sound.Groups[2].Success ? sound.Groups[2].Value : type;
            Assert.IsTrue(File.Exists(Path.Combine(root, "audio", $"{recording}.mp3")), recording);
        }
    }
}

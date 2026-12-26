namespace Games.E2ETests;

/// <summary>Nobody listens during a test, so these check the recordings and what the music does.</summary>
[TestClass]
public class SoundTests : BaseE2ETest
{
    [TestMethod, Timeout(120_000)]
    public async Task EverySound_ShouldBeAudible()
    {
        await Page.GotoAsync($"{BaseUrl}about");

        var problems = await Page.EvaluateAsync<string[]>("""
            async () => {
                const { SOUNDS, recordSound } = await import(new URL('js/tanks/sounds.js', document.baseURI).href);
                const problems = [];
                for (const [name, sound] of Object.entries(SOUNDS)) {
                    const data = (await recordSound(sound)).getChannelData(0), size = Math.floor(data.length / sound.variants);
                    for (let i = 0; i < sound.variants; i++) {
                        const peak = data.subarray(i * size, (i + 1) * size).reduce((max, value) => Math.max(max, Math.abs(value)), 0);
                        if (!(peak > 0.9 && peak <= 1.001)) problems.push(`${name} ${i}: ${peak}`);
                    }
                }
                return problems;
            }
            """);

        Assert.IsEmpty(problems, string.Join(", ", problems));
    }

    [TestMethod, Timeout(180_000)]
    public async Task BossFight_ShouldHaveMusic_ThatGetsFiercer_AndStopsAfterwards()
    {
        await Page.GotoAsync($"{BaseUrl}about");
        await Page.Locator("h1").First.ClickAsync(); // browsers do not allow sound before that

        var states = await Page.EvaluateAsync<string[]>("""
            async () => {
                const audio = await import(new URL('js/tanks/audio.js', document.baseURI).href);
                const player = { x: 0, y: 0 }, events = [];
                const show = (phase, ...enemies) => {
                    audio.update({ phase, player, events, enemies });
                    return audio.getState().music;
                };
                const boss = hp => ({ kind: 'Boss', hp, maxHp: 100 });

                audio.setMuted(false);
                audio.unlock();
                show('Playing', boss(100));
                while (!audio.getState().isMusicReady) await new Promise(resolve => setTimeout(resolve, 100));
                return [
                    show('Playing', { kind: 'Scout', hp: 10, maxHp: 10 }),
                    show('Playing', boss(100)),
                    show('Playing', boss(40)),
                    show('Paused', boss(40)),
                    show('Playing', boss(40)),
                    show('Upgrading'),
                    show('Playing', boss(100)),
                    show('GameOver', boss(100))
                ];
            }
            """);

        CollectionAssert.AreEqual(new[] { "silent", "march", "angry", "silent", "angry", "silent", "march", "silent" }, states);
    }

    [TestMethod, Timeout(120_000)]
    public async Task Game_ShouldMakeItsSounds_BeforeItStarts()
    {
        await OpenGame();

        await Page.EvaluateAsync("""
            async () => {
                const game = await import(new URL('js/tanks/game.js', document.baseURI).href);
                while (!game.getAudioState().sounds.includes('LevelUp')) await new Promise(resolve => setTimeout(resolve, 100));
            }
            """);
    }
}

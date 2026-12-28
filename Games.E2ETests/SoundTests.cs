namespace Games.E2ETests;

/// <summary>Nobody listens during a test, so these check the recordings and what the music and the engine do.</summary>
[TestClass]
public class SoundTests : BaseE2ETest
{
    [TestMethod, Timeout(120_000)]
    public async Task EverySound_ShouldBeAudible()
    {
        await Page.GotoAsync($"{BaseUrl}about");

        var problems = await Page.EvaluateAsync<string[]>("""
            async () => {
                const { SOUNDS, loadRecording, recordingOf } = await import(new URL('js/tanks/sounds.js', document.baseURI).href);
                const problems = [], silence = 0.05, closeTo = (value, expected) => Math.abs(value - expected) < 0.06;
                const peak = (data, from, to) => data.subarray(from * 44100, to * 44100).reduce((max, value) => Math.max(max, Math.abs(value)), 0);
                for (const [name, { length, variants }] of Object.entries(SOUNDS)) {
                    const recording = await loadRecording(recordingOf(name)), data = recording.getChannelData(0);
                    if (!closeTo(recording.duration, variants * (length + silence) + silence)) problems.push(`${name} takes ${recording.duration} s`);
                    for (let i = 0; i < variants; i++) {
                        const start = silence + i * (length + silence);
                        const loudest = peak(data, start, start + length), end = peak(data, start + length - 0.01, start + length);
                        if (loudest < 0.5 || loudest > 1.4 || end > 0.05) problems.push(`${name} ${i}: ${loudest}, at the end ${end}`);
                    }
                }
                for (const [name, length] of [['BossMusic', 108], ['BossDrums', 12], ['Engine', 3.5]]) { // these repeat
                    const recording = await loadRecording(name);
                    if (!closeTo(recording.duration, length + 0.2)) problems.push(`${name} takes ${recording.duration} s`);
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
                const boss = hp => ({ boss: true, hp, maxHp: 100 });

                audio.applySettings({ musicVolume: 100, effectsVolume: 100 }, false);
                audio.unlock();
                show('Playing', boss(100));
                while (!audio.getState().isMusicReady) await new Promise(resolve => setTimeout(resolve, 100));
                return [
                    show('Playing', { boss: false, hp: 10, maxHp: 10 }),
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

        CollectionAssert.AreEqual(new[] { "silent", "calm", "angry", "silent", "angry", "silent", "calm", "silent" }, states);
    }

    [TestMethod, Timeout(120_000)]
    public async Task Game_ShouldLoadItsSounds_BeforeItStarts()
    {
        await OpenGame();

        await Page.EvaluateAsync("""
            async () => {
                const game = await import(new URL('js/tanks/game.js', document.baseURI).href);
                while (game.getAudioState().sounds.length < 30) await new Promise(resolve => setTimeout(resolve, 100));
            }
            """);
    }

    [TestMethod, Timeout(120_000)]
    public async Task Engine_ShouldOnlyRun_WhilePlaying()
    {
        await Page.GotoAsync($"{BaseUrl}about");
        await Page.Locator("h1").First.ClickAsync();

        var states = await Page.EvaluateAsync<bool[]>("""
            async () => {
                const audio = await import(new URL('js/tanks/audio.js', document.baseURI).href);
                const show = (phase, x) => {
                    audio.update({ phase, player: { x, y: 0 }, events: [], enemies: [] }, 0.016);
                    return audio.getState().isEngineRunning;
                };

                audio.applySettings({ musicVolume: 100, effectsVolume: 100 }, false);
                audio.unlock();
                while (!audio.getState().sounds.includes('Engine')) await new Promise(resolve => setTimeout(resolve, 100));
                return [show('Ready', 0), show('Playing', 0), show('Playing', 2), show('Paused', 2), show('Playing', 2), show('GameOver', 2)];
            }
            """);

        CollectionAssert.AreEqual(new[] { false, true, true, false, true, false }, states);
    }
}

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Games.E2ETests;

[TestClass]
[TestCategory("RequiresBrowser")]
public class PWATests : BaseE2ETest
{
    [TestMethod]
    public async Task Manifest_ShouldStayWithinTheSite()
    {
        await OpenGame();

        var problem = await Page.EvaluateAsync<string>("""
            async () => {
                const url = document.querySelector('link[rel=manifest]').href;
                const manifest = await (await fetch(url)).json();
                for (const key of ['start_url', 'scope'])
                    if (new URL(manifest[key], url).href !== document.baseURI) return `${key}: ${manifest[key]}`;
                for (const icon of manifest.icons)
                    if (!(await fetch(new URL(icon.src, url))).ok) return `icon: ${icon.src}`;
                return '';
            }
            """);

        Assert.AreEqual("", problem);
    }

    [TestMethod]
    public async Task Game_ShouldWork_WithoutAConnection()
    {
        var site = await TestSite.StartAsync(TestSite.PublishedFiles);
        await using (site) await InstallServiceWorker(site);

        // The server is gone now
        await Page.GotoAsync(site.Url + "tanks");
        await Expect(StartButton).ToBeEnabledAsync();
        await StartButton.ClickAsync();
        await WaitForPhase("Playing");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("[...document.styleSheets].every(s => s.cssRules.length > 0)"));
    }

    [TestMethod]
    public async Task NewVersion_ShouldReach_ReturningPlayers()
    {
        var folder = Directory.CreateTempSubdirectory("games-e2e-").FullName;
        try
        {
            CopyFolder(TestSite.PublishedFiles, folder);
            await using var site = await TestSite.StartAsync(folder);
            await InstallServiceWorker(site);

            await PublishNewVersion(folder);
            await Page.ReloadAsync();
            await Page.GetByRole(AriaRole.Button, new() { Name = "Update now" }).ClickAsync();

            await Page.WaitForFunctionAsync("() => getComputedStyle(document.documentElement).getPropertyValue('--test-version').trim() === '2'");
            await Expect(StartButton).ToBeEnabledAsync();
            Assert.AreEqual(1, await Page.EvaluateAsync<int>("caches.keys().then(keys => keys.length)"), "The old files must be removed");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private async Task InstallServiceWorker(TestSite site)
    {
        await Page.GotoAsync(site.Url);
        await Page.EvaluateAsync("() => navigator.serviceWorker.ready");
        await Page.ReloadAsync();
        await Expect(StartButton).ToBeEnabledAsync();
        Assert.IsTrue(await Page.EvaluateAsync<bool>("navigator.serviceWorker.controller !== null"));
    }

    /// <summary>Changes a stylesheet and the list of files, just like a new release does.</summary>
    private static async Task PublishNewVersion(string folder)
    {
        const string changedFile = "css/app.css";
        var path = Path.Combine(folder, changedFile);
        await File.AppendAllTextAsync(path, "\n:root { --test-version: 2; }\n");
        var hash = "sha256-" + Convert.ToBase64String(SHA256.HashData(await File.ReadAllBytesAsync(path)));

        var listPath = Path.Combine(folder, "service-worker-assets.js");
        var script = await File.ReadAllTextAsync(listPath);
        int start = script.IndexOf('{'), end = script.LastIndexOf('}') + 1;
        var list = JsonNode.Parse(script[start..end])!;
        list["version"] = "test-version-2";
        list["assets"]!.AsArray().Single(a => (string?)a!["url"] == changedFile)!["hash"] = hash;
        await File.WriteAllTextAsync(listPath, script[..start] + list.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + script[end..]);
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}

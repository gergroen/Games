using System.Net;
using System.Text.RegularExpressions;

namespace Games.E2ETests;

/// <summary>Checks the published files without a browser.</summary>
[TestClass]
public partial class SmokeTests
{
    private static readonly HttpClient Http = new();
    private static string BaseUrl => TestRun.Site.Url;

    [TestMethod]
    public async Task IndexPage_ShouldOnlyReferToExistingFiles()
    {
        var index = await Http.GetStringAsync(BaseUrl);
        var links = Links().Matches(index).Select(m => m.Groups[1].Value).Where(l => l != "." && !l.StartsWith('/')).ToList();

        Assert.IsGreaterThan(5, links.Count);
        foreach (var link in links)
        {
            var response = await Http.GetAsync(BaseUrl + link);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, link);
        }
    }

    [TestMethod]
    [DataRow("tanks")]
    [DataRow("about")]
    public async Task DeepLink_ShouldServeTheApp(string path)
    {
        // GitHub Pages answers with status 404 here, but with a page that starts the app
        var response = await Http.GetAsync(BaseUrl + path);

        Assert.Contains("_framework/blazor.webassembly", await response.Content.ReadAsStringAsync());
    }

    [GeneratedRegex("(?:src|href)=\"([^\"#]+)\"")]
    private static partial Regex Links();
}

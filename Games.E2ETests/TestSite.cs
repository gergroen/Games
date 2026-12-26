using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace Games.E2ETests;

/// <summary>
/// Serves the published game the way GitHub Pages does: in the subfolder from the base tag, with
/// 404.html for unknown addresses and with files that browsers may cache for ten minutes.
/// </summary>
public sealed partial class TestSite : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TestSite(WebApplication app, string url) => (_app, Url) = (app, url);

    /// <summary>The address of the game, ending with a slash.</summary>
    public string Url { get; }

    /// <summary>The output of "dotnet publish Games -c Release -o publish".</summary>
    public static string PublishedFiles
    {
        get
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Games.sln"))) folder = folder.Parent;
            var published = Path.Combine(folder?.FullName ?? "", "publish", "wwwroot");
            if (!File.Exists(Path.Combine(published, "index.html")))
            {
                throw new InvalidOperationException("Publish the game first: dotnet publish Games -c Release -o publish");
            }
            return published;
        }
    }

    public static async Task<TestSite> StartAsync(string folder)
    {
        var index = await File.ReadAllTextAsync(Path.Combine(folder, "index.html"));
        var basePath = BaseTag().Match(index).Groups[1].Value.TrimEnd('/');

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();

        var files = new PhysicalFileProvider(folder);
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings[".dat"] = "application/octet-stream";
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files, RequestPath = basePath });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            RequestPath = basePath,
            ContentTypeProvider = contentTypes,
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "max-age=600"
        });
        app.Run(async context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.SendFileAsync(Path.Combine(folder, "404.html"));
        });

        await app.StartAsync();
        return new TestSite(app, $"{app.Urls.Single()}{basePath}/");
    }

    public async ValueTask DisposeAsync()
    {
        using var noWaiting = new CancellationTokenSource(TimeSpan.Zero);
        await _app.StopAsync(noWaiting.Token);
        await _app.DisposeAsync();
    }

    [GeneratedRegex("<base href=\"([^\"]*)\"")]
    private static partial Regex BaseTag();
}

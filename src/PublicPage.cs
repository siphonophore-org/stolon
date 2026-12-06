using System;
using System.IO;
using MediaBrowser.Controller;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Siphonophore.Stolon;

/// <summary>
/// Response helpers for the standalone pages a plugin serves outside the dashboard, such as invite links and public download pages.
/// Such a page renders through <see cref="StatusPage"/>.
/// </summary>
public static class PublicPage
{
    private static readonly object FaviconGate = new();
    private static string? _faviconKey;
    private static (byte[] Bytes, string ContentType)? _favicon;

    /// <summary>
    /// Sets headers that keep a page, and any token in its URL, out of referrers, caches, and search indexes.
    /// The plugin sets them itself, so they do not depend on a reverse proxy.
    /// </summary>
    /// <param name="response">The response to set the headers on.</param>
    public static void ApplyHardeningHeaders(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["Cache-Control"] = "no-store";
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }

    /// <summary>
    /// Serves the web client's favicon for a sibling <c>favicon.ico</c> route, which the status page template links relatively.
    /// The browser may cache it for a day.
    /// </summary>
    /// <remarks>The icon is read once for each build of the web client, so an anonymous caller cannot make every request read the disk.</remarks>
    /// <param name="paths">The server application paths, used to locate the web client.</param>
    /// <param name="response">The response that receives the cache header.</param>
    /// <returns>The favicon file, or a 404 result when the web client has none.</returns>
    public static IActionResult Favicon(IServerApplicationPaths paths, HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        var favicon = CachedFavicon(paths);
        if (favicon is null)
        {
            return new NotFoundResult();
        }

        response.Headers["Cache-Control"] = "public, max-age=86400";
        return new FileContentResult(favicon.Value.Bytes, favicon.Value.ContentType);
    }

    // The web folder and its index.html change on every web client build, so their times name the build.
    private static (byte[] Bytes, string ContentType)? CachedFavicon(IServerApplicationPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var web = paths.WebPath;
        string? key = null;
        try
        {
            if (!string.IsNullOrEmpty(web) && Directory.Exists(web))
            {
                key = web + "|" + Directory.GetLastWriteTimeUtc(web).Ticks + "|" + File.GetLastWriteTimeUtc(Path.Join(web, "index.html")).Ticks;
            }
        }
        catch (IOException)
        {
            key = null;
        }
        catch (UnauthorizedAccessException)
        {
            key = null;
        }

        if (key is null)
        {
            return FaviconResolver.Resolve(paths);
        }

        lock (FaviconGate)
        {
            if (string.Equals(_faviconKey, key, StringComparison.Ordinal))
            {
                return _favicon;
            }
        }

        var favicon = FaviconResolver.Resolve(paths);
        lock (FaviconGate)
        {
            _faviconKey = key;
            _favicon = favicon;
        }

        return favicon;
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Authentication;
using System.Threading.Tasks;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="HostedPage"/> and <see cref="HostedPageContent"/> render a page whose links work from any path, with its content encoded and its headers set.</summary>
public sealed class HostedPageTests : IDisposable
{
    private readonly string _dir = Path.Join(Path.GetTempPath(), "stolon-hosted-" + Guid.NewGuid().ToString("N"));

    public HostedPageTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    /// <summary>
    /// The base address climbs from the request path back to the server root.
    /// True: the page's links reach the web client under a base path or a proxy that strips a prefix.
    /// False: a page one level deep would load its CSS from inside its own route.
    /// </summary>
    [Theory]
    [InlineData("", "./")]
    [InlineData("/wireguard", "./")]
    [InlineData("/requests/", "../")]
    [InlineData("/invites/abc", "../")]
    [InlineData("/invites/abc/", "../../")]
    [InlineData("/a/b/c", "../../")]
    public void RootFor_ClimbsToTheServerRoot(string path, string expected)
    {
        Assert.Equal(expected, HostedPage.RootFor(new PathString(path.Length == 0 ? null : path)));
    }

    /// <summary>
    /// The page links the plugin's shared CSS and JS and the web client under the base address, and starts the page script.
    /// True: a page served at /invites/abc loads the kit from the server root.
    /// False: the page would render with no styles or check no viewer.
    /// </summary>
    [Fact]
    public void Render_LinksSharedAssetsUnderTheBase()
    {
        var page = Content(HostedPageAccess.User);

        var values = new Dictionary<string, string>(StringComparer.Ordinal) { ["NAME"] = "Ana", ["CODE"] = "abc", ["MISSING"] = string.Empty };

        var html = page.Render(new PathString("/invites/abc"), "Home", "de", "favicon.1.ico", string.Empty, values);

        Assert.Contains("<base href=\"../\" />", html, StringComparison.Ordinal);
        Assert.Contains("<html lang=\"de\">", html, StringComparison.Ordinal);
        Assert.Contains("href=\"./web/configurationpage?name=myplugin_stolon.css\"", html, StringComparison.Ordinal);
        Assert.Contains("import { startUserPage } from './web/configurationpage?name=myplugin_stolon.js';", html, StringComparison.Ordinal);
        Assert.Contains("<link rel=\"icon\" href=\"web/favicon.1.ico\" />", html, StringComparison.Ordinal);
        Assert.Contains("data-stolon-access=\"user\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Each access writes its own name for the page script.
    /// True: the script checks the viewer the page declares.
    /// False: an administrator page would open for anyone signed in.
    /// </summary>
    [Theory]
    [InlineData(HostedPageAccess.Anyone, "anyone")]
    [InlineData(HostedPageAccess.User, "user")]
    [InlineData(HostedPageAccess.Administrator, "administrator")]
    [InlineData(HostedPageAccess.SelectedUsers, "selected")]
    public void Render_WritesTheAccess(HostedPageAccess access, string expected)
    {
        var html = Content(access).Render(new PathString("/x"), null, "en-us", null, string.Empty, null);

        Assert.Contains("data-stolon-access=\"" + expected + "\"", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Content values are HTML encoded and a token with no value stays as written.
    /// True: an invite code from the address cannot inject markup.
    /// False: a crafted code would run script on the server's origin.
    /// </summary>
    [Fact]
    public void Render_EncodesContentValues()
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal) { ["NAME"] = "<b>Ana</b>", ["CODE"] = "a\"b" };

        var html = Content(HostedPageAccess.Anyone).Render(new PathString("/x"), null, "en-us", null, string.Empty, values);

        Assert.Contains("Hello &lt;b&gt;Ana&lt;/b&gt;", html, StringComparison.Ordinal);
        Assert.Contains("data-code=\"a&quot;b\"", html, StringComparison.Ordinal);
        Assert.Contains("{{MISSING}}", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// The server's name, the title, and the mark are encoded, and the title falls back to the server's name.
    /// True: a server named with markup shows as text.
    /// False: the header would break or inject markup.
    /// </summary>
    [Fact]
    public void Render_EncodesTheHeader()
    {
        var html = Content(HostedPageAccess.Anyone).Render(new PathString("/x"), "<Home>", "en-us", null, string.Empty, null);

        Assert.Contains("<title>&lt;Home&gt;</title>", html, StringComparison.Ordinal);
        Assert.Contains(">&lt;Home&gt;</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("stolon-user-page-mark", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// The title, the mark, its icon, the wide column, and the translations reach the page.
    /// True: a plugin's declaration shapes its page.
    /// False: a set option would be dropped.
    /// </summary>
    [Fact]
    public void Render_AppliesTheDeclaration()
    {
        var page = new HostedPage("myplugin", HostedPageAccess.Anyone, Fragment())
        {
            Title = "Set up & go",
            Mark = "WireGuard",
            MarkIcon = "vpn_key",
            Wide = true,
            Translations = "MyPlugin/Translations"
        };

        var html = page.Render(new PathString("/wireguard"), null, "en-us", null, string.Empty, null);

        Assert.Contains("<title>Set up &amp; go</title>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"material-icons\" aria-hidden=\"true\">vpn_key</span><span>WireGuard</span>", html, StringComparison.Ordinal);
        Assert.Contains("class=\"stolon-user-page stolon-wide\"", html, StringComparison.Ordinal);
        Assert.Contains("startUserPage({ translations: 'MyPlugin/Translations' });", html, StringComparison.Ordinal);
        Assert.Contains(">Jellyfin</a>", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// True: a page with its own icon and color signs people in with them, under its own name.
    /// False: the sign in screen would show the server's logo and the accent color.
    /// </summary>
    [Fact]
    public void Render_GivesTheSignInScreenTheIconNameAndColor()
    {
        var page = new HostedPage("myplugin", HostedPageAccess.User, Fragment())
        {
            Title = "Ana's requests",
            TouchIcon = "things/icon-180.png",
            SignInColor = "#c62828"
        };

        var html = page.Render(new PathString("/things"), null, "en-us", null, string.Empty, null);

        Assert.Contains("signInIcon: 'things/icon-180.png'", html, StringComparison.Ordinal);
        Assert.Contains("signInTitle: '" + StringUtilities.EscapeJsString("Ana's requests") + "'", html, StringComparison.Ordinal);
        Assert.Contains("signInColor: '#c62828'", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon face is placed in a style block, with any closing tag neutralized.
    /// True: the page shows the web client's icons.
    /// False: a crafted stylesheet could close the style block.
    /// </summary>
    [Fact]
    public void Render_PlacesTheIconFace()
    {
        var html = Content(HostedPageAccess.Anyone).Render(new PathString("/x"), null, "en-us", null, "@font-face{src:url(web/a.woff2)}</style>", null);

        Assert.Contains("<style>@font-face{src:url(web/a.woff2)}<\\/style></style>", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// A Stolon template can be the content.
    /// True: a plugin can serve a template it fills with values.
    /// False: a template page would be empty.
    /// </summary>
    [Fact]
    public void Template_IsTheContent()
    {
        var html = new HostedPage("myplugin", HostedPageAccess.Anyone, HostedPageContent.Template("status"))
            .Render(new PathString("/x"), null, "en-us", null, string.Empty, new Dictionary<string, string>(StringComparer.Ordinal) { ["HEADING"] = "Hi & bye" });

        Assert.Contains("<h1>Hi &amp; bye</h1>", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Content that is not embedded fails with the name it looked for.
    /// True: a typo in a resource name shows at once.
    /// False: the page would render empty.
    /// </summary>
    [Fact]
    public void Resource_MissingThrowsOnRender()
    {
        var page = new HostedPage("myplugin", HostedPageAccess.Anyone, HostedPageContent.Resource(typeof(HostedPageTests).Assembly, "Web.missing.html"));

        var error = Assert.Throws<InvalidOperationException>(() => page.Render(new PathString("/x"), null, "en-us", null, string.Empty, null));
        Assert.Contains("Web.missing.html", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Serve answers with the page as HTML, the hardening headers, and the server's name and favicon from the request's services.
    /// True: a controller action serves the page in one line.
    /// False: a header or the server's name would be missing.
    /// </summary>
    [Fact]
    public void Serve_AnswersWithHeadersAndServerName()
    {
        File.WriteAllText(Path.Join(_dir, "favicon.9.ico"), "x");
        File.WriteAllText(Path.Join(_dir, "index.html"), "<link rel=\"shortcut icon\" href=\"favicon.9.ico\">");
        var host = Substitute.For<IServerApplicationHost>();
        host.FriendlyName.Returns("Den");
        var paths = Substitute.For<IServerApplicationPaths>();
        paths.WebPath.Returns(_dir);
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(IServerApplicationHost)).Returns(host);
        services.GetService(typeof(IServerApplicationPaths)).Returns(paths);
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = "/invites/abc";
        var controller = new PageController { ControllerContext = new ControllerContext { HttpContext = context } };

        var result = Content(HostedPageAccess.Anyone).Serve(controller);

        Assert.Equal("text/html; charset=utf-8", result.ContentType);
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.Contains(">Den</a>", result.Content, StringComparison.Ordinal);
        Assert.Contains("href=\"web/favicon.9.ico\"", result.Content, StringComparison.Ordinal);
        Assert.Equal("no-store", context.Response.Headers["Cache-Control"]);
        Assert.Equal("no-referrer", context.Response.Headers["Referrer-Policy"]);
        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("frame-ancestors 'self'", context.Response.Headers["Content-Security-Policy"]);
    }

    /// <summary>
    /// A selected users page writes its access check address, encoded, for the page script.
    /// True: the script asks the plugin whether the viewer is on the list.
    /// False: a viewer who is not listed would see the page until its first API call fails.
    /// </summary>
    [Fact]
    public void Render_WritesTheAccessCheck()
    {
        var page = new HostedPage("myplugin", HostedPageAccess.SelectedUsers, HostedPageContent.Template("status")) { AccessCheck = "MyPlugin/Access?a=1&b=2" };

        var html = page.Render(new PathString("/x"), null, "en-us", null, string.Empty, null);

        Assert.Contains("data-stolon-access-check=\"MyPlugin/Access?a=1&amp;b=2\"", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Each access admits the users it names, and no one else. Administrators are always in a selected users list, a caller with no user
    /// is admitted only by an Anyone page, and a selected users page with no list admits administrators only.
    /// True: a page and its API turn away everyone the plugin did not pick.
    /// False: a selected users page would open to any signed in user, or shut out an administrator.
    /// </summary>
    [Fact]
    public void Allows_FollowsTheAccess()
    {
        var listed = Guid.NewGuid();
        var other = Guid.NewGuid();
        var selected = new HostedPage("p", HostedPageAccess.SelectedUsers, HostedPageContent.Template("status")) { AllowedUsers = () => new[] { listed } };
        var unlisted = new HostedPage("p", HostedPageAccess.SelectedUsers, HostedPageContent.Template("status"));

        Assert.True(Content(HostedPageAccess.Anyone).Allows(Guid.Empty, false));
        Assert.True(Content(HostedPageAccess.User).Allows(other, false));
        Assert.False(Content(HostedPageAccess.User).Allows(Guid.Empty, false));
        Assert.False(Content(HostedPageAccess.Administrator).Allows(other, false));
        Assert.True(Content(HostedPageAccess.Administrator).Allows(other, true));
        Assert.True(selected.Allows(listed, false));
        Assert.False(selected.Allows(other, false));
        Assert.True(selected.Allows(other, true));
        Assert.False(selected.Allows(Guid.Empty, true));
        Assert.False(unlisted.Allows(listed, false));
        Assert.True(unlisted.Allows(listed, true));
    }

    /// <summary>
    /// A selected users page reads its list on every check.
    /// True: adding or removing someone in the plugin's settings applies at once.
    /// False: a change would wait for a restart.
    /// </summary>
    [Fact]
    public void Allows_ReadsTheListEachTime()
    {
        var user = Guid.NewGuid();
        var list = new List<Guid>();
        var page = new HostedPage("p", HostedPageAccess.SelectedUsers, HostedPageContent.Template("status")) { AllowedUsers = () => list };

        Assert.False(page.Allows(user, false));
        list.Add(user);
        Assert.True(page.Allows(user, false));
    }

    /// <summary>
    /// The API check refuses a caller Jellyfin cannot name: an API key, or a token Jellyfin rejects. An Anyone page asks nothing.
    /// True: a selected users page's API serves only the people on its list.
    /// False: an API key or a revoked token would pass the list.
    /// </summary>
    [Fact]
    public async Task AllowsAsync_RefusesCallersWithNoUser()
    {
        var listed = Guid.NewGuid();
        var page = new HostedPage("p", HostedPageAccess.SelectedUsers, HostedPageContent.Template("status")) { AllowedUsers = () => new[] { listed } };
        var controller = new PageController { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var apiKey = Substitute.For<IAuthorizationContext>();
        apiKey.GetAuthorizationInfo(Arg.Any<HttpRequest>()).Returns(new AuthorizationInfo { IsApiKey = true });
        var rejected = Substitute.For<IAuthorizationContext>();
        rejected.GetAuthorizationInfo(Arg.Any<HttpRequest>()).Returns<AuthorizationInfo>(_ => throw new AuthenticationException("revoked"));

        Assert.False(await page.AllowsAsync(controller, apiKey));
        Assert.False(await page.AllowsAsync(controller, rejected));
        Assert.True(await Content(HostedPageAccess.Anyone).AllowsAsync(controller, rejected));
        var answer = await page.CheckAccessAsync(controller, apiKey);
        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<StatusCodeResult>(answer).StatusCode);
    }

    /// <summary>
    /// The not found answer is the page's frame with status 404, the not found screen marked for the page script, and no content.
    /// True: a missing invite or item reads as Jellyfin's own not found page, and nothing of the page's content is sent.
    /// False: a missing item would answer 200, or show the page's content around an empty result.
    /// </summary>
    [Fact]
    public void NotFound_AnswersWith404AndTheScreen()
    {
        var controller = new PageController { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        controller.HttpContext.Request.Path = "/invites/missing";
        var page = new HostedPage("myplugin", HostedPageAccess.Anyone, HostedPageContent.Template("status"));

        var found = page.Serve(controller);
        var missing = page.NotFound(controller);

        Assert.Equal(StatusCodes.Status200OK, found.StatusCode);
        Assert.Contains("data-stolon-screen=\"\"", found.Content, StringComparison.Ordinal);
        Assert.Equal(StatusCodes.Status404NotFound, missing.StatusCode);
        Assert.Contains("data-stolon-screen=\"not-found\"", missing.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("stolon-status-page-card", missing.Content, StringComparison.Ordinal);
        Assert.Equal("no-store", controller.HttpContext.Response.Headers["Cache-Control"]);
    }

    /// <summary>
    /// The user page frame names the server logo for its screens, under web/, and names none when there is none.
    /// True: the sign in screen shows the server's own logo.
    /// False: it would show no logo, or Stolon's own.
    /// </summary>
    [Fact]
    public void Render_NamesTheServerLogo()
    {
        var page = Content(HostedPageAccess.User);

        Assert.Contains("data-stolon-logo=\"web/banner-light.1.png\"", page.Render(new PathString("/x"), null, "en-us", null, string.Empty, null, false, "banner-light.1.png"), StringComparison.Ordinal);
        Assert.Contains("data-stolon-logo=\"\"", page.Render(new PathString("/x"), null, "en-us", null, string.Empty, null), StringComparison.Ordinal);
    }

    /// <summary>
    /// The administrator policy names Jellyfin's own.
    /// True: an administrator page's API refuses anyone else.
    /// False: the attribute would name a policy Jellyfin does not have and fail every call.
    /// </summary>
    [Fact]
    public void AdministratorPolicy_IsJellyfinsElevationPolicy()
    {
        Assert.Equal("RequiresElevation", HostedPage.AdministratorPolicy);
    }

    /// <summary>
    /// Missing arguments are rejected.
    /// True: a misuse fails where it is written.
    /// False: it would fail on the first request.
    /// </summary>
    [Fact]
    public void Members_RejectMissingArguments()
    {
        Assert.Throws<ArgumentException>(() => new HostedPage(string.Empty, HostedPageAccess.Anyone, Fragment()));
        Assert.Throws<ArgumentNullException>(() => new HostedPage("myplugin", HostedPageAccess.Anyone, null!));
        Assert.Throws<ArgumentException>(() => HostedPageContent.Template(string.Empty));
        Assert.Throws<ArgumentNullException>(() => HostedPageContent.Resource(null!, "x"));
        Assert.Throws<ArgumentNullException>(() => Content(HostedPageAccess.Anyone).Serve(null!));
    }

    private static HostedPageContent Fragment() =>
        HostedPageContent.Resource(typeof(HostedPageTests).Assembly, "Web.hosted-content.html");

    private static HostedPage Content(HostedPageAccess access) => new("myplugin", access, Fragment());

    private sealed class PageController : ControllerBase
    {
    }
}

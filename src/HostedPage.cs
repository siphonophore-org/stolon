using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Threading.Tasks;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Siphonophore.Stolon;

/// <summary>
/// Who may open a hosted page. The page script checks it in the browser, and the plugin's API enforces it.
/// </summary>
public enum HostedPageAccess
{
    /// <summary>Anyone with the link, signed in or not, such as an invite page.</summary>
    Anyone,

    /// <summary>Any signed in user. The page's API calls carry <c>[Authorize]</c>.</summary>
    User,

    /// <summary>Administrators only. The page's API calls carry <c>[Authorize(Policy = HostedPage.AdministratorPolicy)]</c>.</summary>
    Administrator,

    /// <summary>
    /// The signed in users the plugin names in <see cref="HostedPage.AllowedUsers"/>, and every administrator. The page's API calls carry
    /// <c>[Authorize]</c> and check <see cref="HostedPage.AllowsAsync"/>.
    /// </summary>
    SelectedUsers
}

/// <summary>
/// The frame a hosted page is drawn in.
/// </summary>
public enum HostedPageFrame
{
    /// <summary>The user page frame from the <c>page</c> template, Stolon's own look, which needs no signed in viewer.</summary>
    UserPage,

    /// <summary>
    /// The web client shell from the <c>webclient</c> template, which loads the installed web client's stylesheets and fonts and draws its
    /// app bar, user menu, and drawer, so the page looks like Jellyfin itself.
    /// </summary>
    WebClient,

    /// <summary>
    /// The web client shell signed out, as the web client's login page: its header with the server's logo and its form column, with no
    /// user menu or libraries. It suits a page anyone with a link opens, such as an invite sign up.
    /// </summary>
    WebClientSignedOut
}

/// <summary>
/// A page a plugin serves at a root path of the server, such as <c>/invites/{code}</c>, in the user page frame from the <c>page</c> template,
/// or in the web client shell from the <c>webclient</c> template. It is declared once, with the plugin's prefix, who may open it, and its
/// content, and a controller action serves it.
/// </summary>
/// <remarks>
/// The page links the plugin's shared Stolon CSS and JS, the web client's favicon and icon font, and a base address
/// relative to the request path, so every link works under a base path or a reverse proxy.
/// </remarks>
public sealed class HostedPage
{
    /// <summary>
    /// The name of Jellyfin's policy for administrators, for an <c>[Authorize]</c> attribute on an administrator page's API calls.
    /// </summary>
    public const string AdministratorPolicy = "RequiresElevation";

    // The signed out frame's classes, the web client login page's: its body, its page's padding, and its form's width. The page
    // script reads the same lists from web-client-shell.ts when it moves a status page into the signed in shell.
    private const string SignedOutClass = "stolon-shell-signed-out";
    private const string SignedOutColumnClasses = "standalonePage padded-left padded-right padded-bottom-page";
    private const string SignedOutFormClasses = "readOnlyContent margin-auto-x";

    // The bar color the web client's page gives the browser, for a web client that sets none.
    private const string DefaultThemeColor = "#202020";

    private readonly HostedPageContent _content;

    /// <summary>
    /// Initializes a new instance of the <see cref="HostedPage"/> class.
    /// </summary>
    /// <param name="prefix">The plugin's prefix for its shared pages, the same one it passes to <c>GetSharedPages</c>.</param>
    /// <param name="access">Who may open the page.</param>
    /// <param name="content">What the page serves inside its frame.</param>
    public HostedPage(string prefix, HostedPageAccess access, HostedPageContent content)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        ArgumentNullException.ThrowIfNull(content);
        Prefix = prefix;
        Access = access;
        _content = content;
    }

    /// <summary>Gets the plugin's prefix for its shared pages, the same one it passes to <c>GetSharedPages</c>.</summary>
    public string Prefix { get; }

    /// <summary>Gets who may open the page.</summary>
    public HostedPageAccess Access { get; }

    /// <summary>Gets the document title. The server's name is used when it is <c>null</c>.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the plugin's mark, a short name shown in the header beside the server's name, or <c>null</c> for none.</summary>
    public string? Mark { get; init; }

    /// <summary>Gets the Material icon shown before the mark, such as <c>vpn_key</c>, or <c>null</c> for none.</summary>
    public string? MarkIcon { get; init; }

    /// <summary>
    /// Gets the address of the plugin's translations, relative to the server root, such as <c>MyPlugin/Translations</c>, or <c>null</c> for US English.
    /// The page script loads them before it builds anything, so Stolon's default text follows the viewer's language.
    /// </summary>
    public string? Translations { get; init; }

    /// <summary>Gets a value indicating whether the page uses the wide column, for content set side by side such as a QR code beside its steps.</summary>
    public bool Wide { get; init; }

    /// <summary>
    /// Gets the frame the page is drawn in. <see cref="HostedPageFrame.UserPage"/> is the default. <see cref="HostedPageFrame.WebClient"/>
    /// suits a page for signed in viewers, since its bar shows their libraries and user menu. In the shell the mark and its icon name
    /// the page's own entry among the libraries. <see cref="HostedPageFrame.WebClientSignedOut"/> suits a page anyone with a link opens.
    /// </summary>
    public HostedPageFrame Frame { get; init; }

    /// <summary>
    /// Gets a value indicating whether a web client shell page carries the web client's details page template, for
    /// <c>adoptDetailsTemplate</c>. It is the installed web client's own when it has every part, and Stolon's copy otherwise.
    /// </summary>
    public bool DetailsTemplate { get; init; }

    /// <summary>
    /// Gets the address of the page's web app manifest, relative to the server root, such as <c>myplugin/manifest.webmanifest</c>, or
    /// <c>null</c> for none. A web client shell page links it, so a browser offers to install the page as an app.
    /// </summary>
    public string? Manifest { get; init; }

    /// <summary>
    /// Gets the address of the icon a phone shows for a web client shell page on its home screen, relative to the server root, such as
    /// <c>myplugin/icon-180.png</c>, or <c>null</c> for the web client's own touch icon. The sign in screen shows it too, with
    /// <see cref="Title"/> as its heading.
    /// </summary>
    public string? TouchIcon { get; init; }

    /// <summary>Gets the color of the sign in screen's button, as a hex code such as <c>#c62828</c>, or <c>null</c> for the accent color.</summary>
    public string? SignInColor { get; init; }

    /// <summary>
    /// Gets the users a <see cref="HostedPageAccess.SelectedUsers"/> page admits, read again on every check so a change to the plugin's
    /// settings applies at once, such as <c>() =&gt; Plugin.Instance.Configuration.InviteManagers</c>. Administrators are always admitted.
    /// With no list, the page admits administrators only.
    /// </summary>
    public Func<IEnumerable<Guid>>? AllowedUsers { get; init; }

    /// <summary>
    /// Gets the address of the plugin's access check, relative to the server root, such as <c>MyPlugin/Invites/Access</c>, or <c>null</c> for none.
    /// The action answers with <see cref="CheckAccessAsync"/>. On a <see cref="HostedPageAccess.SelectedUsers"/> page the script asks it after
    /// sign in, and shows a viewer who is not on the list a message in place of the content.
    /// </summary>
    public string? AccessCheck { get; init; }

    /// <summary>
    /// Says whether a user may open the page and use its API. Anyone admits everyone, User any signed in user, Administrator administrators,
    /// and SelectedUsers administrators and the users in <see cref="AllowedUsers"/>.
    /// </summary>
    /// <param name="userId">The user, or <see cref="Guid.Empty"/> for a caller who is not signed in or signed in with an API key.</param>
    /// <param name="isAdministrator">Whether the user is an administrator.</param>
    /// <returns><c>true</c> when the user is admitted.</returns>
    public bool Allows(Guid userId, bool isAdministrator)
    {
        if (Access == HostedPageAccess.Anyone)
        {
            return true;
        }

        if (userId == Guid.Empty)
        {
            return false;
        }

        return Access switch
        {
            HostedPageAccess.User => true,
            HostedPageAccess.Administrator => isAdministrator,
            _ => isAdministrator || Listed(userId)
        };
    }

    /// <summary>
    /// Says whether the caller of a controller action may use the page's API, from Jellyfin's own reading of the request's token.
    /// An API key names no user, so it is admitted only on an Anyone page.
    /// </summary>
    /// <param name="controller">The controller whose request is checked.</param>
    /// <param name="authorization">Jellyfin's authorization context.</param>
    /// <returns><c>true</c> when the caller is admitted.</returns>
    public async Task<bool> AllowsAsync(ControllerBase controller, IAuthorizationContext authorization)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(authorization);
        if (Access == HostedPageAccess.Anyone)
        {
            return true;
        }

        AuthorizationInfo info;
        try
        {
            info = await authorization.GetAuthorizationInfo(controller.Request).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is AuthenticationException or SecurityException)
        {
            return false;
        }

        if (info.IsApiKey || info.User is null)
        {
            return false;
        }

        return Allows(info.UserId, info.User.HasPermission(PermissionKind.IsAdministrator));
    }

    /// <summary>
    /// Answers the page's access check: 204 for a caller the page admits, and 403 for anyone else. The action carries <c>[Authorize]</c>,
    /// so a caller who is not signed in gets Jellyfin's own 401 first.
    /// </summary>
    /// <param name="controller">The controller whose request is checked.</param>
    /// <param name="authorization">Jellyfin's authorization context.</param>
    /// <returns>The answer.</returns>
    public async Task<IActionResult> CheckAccessAsync(ControllerBase controller, IAuthorizationContext authorization)
    {
        ArgumentNullException.ThrowIfNull(controller);
        return await AllowsAsync(controller, authorization).ConfigureAwait(false)
            ? controller.NoContent()
            : controller.StatusCode(StatusCodes.Status403Forbidden);
    }

    /// <summary>
    /// Serves the page from a controller action, with the hardening headers, in the language the request asks for.
    /// </summary>
    /// <remarks>
    /// The action carries <c>[AllowAnonymous]</c> for every access, since a browser opening a link sends no Jellyfin token.
    /// The page holds no private data, and its script checks the viewer before it shows the content.
    /// </remarks>
    /// <param name="controller">The controller whose request is answered.</param>
    /// <param name="values">Values for the content's <c>{{KEY}}</c> tokens. Each is HTML encoded, so pass text, never markup.</param>
    /// <returns>The page.</returns>
    public ContentResult Serve(ControllerBase controller, IReadOnlyDictionary<string, string>? values = null)
        => Answer(controller, values, notFound: false);

    /// <summary>
    /// Answers with the not found screen in the page's frame and status code 404, such as for an invite code or an item that does not
    /// exist. The page's content is left out, and the screen shows to every viewer without a sign in.
    /// </summary>
    /// <param name="controller">The controller whose request is answered.</param>
    /// <returns>The not found page.</returns>
    public ContentResult NotFound(ControllerBase controller) => Answer(controller, null, notFound: true);

    /// <summary>
    /// Answers with the page in the web client shell, signed out until the page script finds the viewer's sign-in, with a screen in
    /// its gate in place of the content. <see cref="StatusPage"/> serves its web client screens through it.
    /// </summary>
    /// <param name="controller">The controller whose request is answered.</param>
    /// <param name="gate">The screen's markup, which the caller has encoded.</param>
    /// <param name="statusCode">The status code.</param>
    /// <returns>The page.</returns>
    internal ContentResult Status(ControllerBase controller, string gate, int statusCode) => Answer(controller, null, notFound: false, gate, statusCode);

    private ContentResult Answer(ControllerBase controller, IReadOnlyDictionary<string, string>? values, bool notFound, string? gate = null, int? statusCode = null)
    {
        ArgumentNullException.ThrowIfNull(controller);
        var context = controller.HttpContext;
        var services = context.RequestServices;
        var host = services?.GetService(typeof(IServerApplicationHost)) as IServerApplicationHost;
        var paths = services?.GetService(typeof(IServerApplicationPaths)) as IServerApplicationPaths;

        PublicPage.ApplyHardeningHeaders(context.Response);
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Content-Security-Policy"] = "frame-ancestors 'self'";

        var assets = WebClientAssets.For(paths?.WebPath);
        var language = StolonTranslations.RequestLanguage(context.Request);
        var html = Frame != HostedPageFrame.UserPage || gate is not null
            ? RenderShell(
                context.Request.Path,
                host?.FriendlyName,
                host?.SystemId,
                language,
                assets.FaviconHref,
                WebClientAssets.Shell(paths?.WebPath),
                DetailsTemplate && !notFound ? WebClientDetailsTemplate.Load(paths?.WebPath) : null,
                values,
                notFound,
                gate)
            : Render(context.Request.Path, host?.FriendlyName, language, assets.FaviconHref, assets.IconFace, values, notFound, WebClientAssets.BannerHref(paths?.WebPath), NotoFaces(paths?.WebPath));
        return new ContentResult { Content = html, ContentType = "text/html; charset=utf-8", StatusCode = statusCode ?? (notFound ? StatusCodes.Status404NotFound : StatusCodes.Status200OK) };
    }

    /// <summary>
    /// Writes the server root as an address relative to a request path, such as <c>../</c> for <c>/invites/abc</c> and <c>./</c> for <c>/wireguard</c>.
    /// </summary>
    /// <param name="path">The request path, without the server's base path.</param>
    /// <returns>The relative address, ending in a slash.</returns>
    internal static string RootFor(PathString path)
    {
        var value = path.Value ?? string.Empty;
        var depth = value.Count(c => c == '/');

        if (depth <= 1)
        {
            return "./";
        }

        var root = new StringBuilder();
        for (var i = 1; i < depth; i++)
        {
            root.Append("../");
        }

        return root.ToString();
    }

    /// <summary>
    /// Renders the whole document.
    /// </summary>
    /// <param name="path">The request path, without the server's base path.</param>
    /// <param name="serverName">The server's name, or <c>null</c> when it is not known.</param>
    /// <param name="language">The page's language.</param>
    /// <param name="faviconHref">The web client's favicon, relative to the web folder, or <c>null</c>.</param>
    /// <param name="iconFace">The icon face CSS, or empty.</param>
    /// <param name="values">Values for the content's tokens, encoded here.</param>
    /// <param name="notFound">True to draw the not found screen in place of the content.</param>
    /// <param name="bannerHref">The server logo the web client's login page shows, relative to the web folder, or <c>null</c>.</param>
    /// <param name="fonts">The web client's Noto Sans faces, or empty.</param>
    /// <returns>The document.</returns>
    internal string Render(PathString path, string? serverName, string language, string? faviconHref, string iconFace, IReadOnlyDictionary<string, string>? values, bool notFound = false, string? bannerHref = null, string fonts = "")
    {
        if (Frame != HostedPageFrame.UserPage)
        {
            return RenderShell(path, serverName, null, language, faviconHref, WebClientAssets.Shell(null), null, values, notFound);
        }

        var server = string.IsNullOrWhiteSpace(serverName) ? "Jellyfin" : serverName;
        var mark = string.IsNullOrEmpty(Mark)
            ? string.Empty
            : "<span class=\"stolon-user-page-mark stolon-icon-text\">"
                + (string.IsNullOrEmpty(MarkIcon) ? string.Empty : "<span class=\"material-icons\" aria-hidden=\"true\">" + WebUtility.HtmlEncode(MarkIcon) + "</span>")
                + "<span>" + WebUtility.HtmlEncode(Mark) + "</span></span>";

        return TemplateLoader.Fill("page", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LANGUAGE"] = WebUtility.HtmlEncode(language),
            ["ROOT"] = RootFor(path),
            ["ACCESS"] = AccessName(Access),
            ["ACCESS_CHECK"] = WebUtility.HtmlEncode(AccessCheck ?? string.Empty),
            ["SCREEN"] = notFound ? "not-found" : string.Empty,
            ["TITLE"] = WebUtility.HtmlEncode(Title ?? server),
            ["FAVICON"] = faviconHref is null ? string.Empty : "<link rel=\"icon\" href=\"web/" + WebUtility.HtmlEncode(faviconHref) + "\" />",
            ["ICONS"] = iconFace.Length == 0 ? string.Empty : "<style>" + iconFace.Replace("</", "<\\/", StringComparison.Ordinal) + "</style>",
            ["FONTS"] = fonts.Length == 0 ? string.Empty : "<style>" + fonts.Replace("</", "<\\/", StringComparison.Ordinal) + "</style>",
            ["STYLESHEET"] = WebUtility.HtmlEncode(SharedPage("css")),
            ["SCRIPT"] = StringUtilities.EscapeJsString(SharedPage("js")),
            ["SERVER"] = WebUtility.HtmlEncode(server),
            ["MARK"] = mark,
            ["COLUMN"] = Wide ? " stolon-wide" : string.Empty,
            ["LOGO_HREF"] = bannerHref is null ? string.Empty : WebUtility.HtmlEncode("web/" + bannerHref),
            ["OPTIONS"] = ScriptOptions(),
            ["CONTENT"] = notFound ? string.Empty : TemplateLoader.FillText(_content.Html, Encode(values))
        });
    }

    /// <summary>
    /// Renders the whole document in the web client shell.
    /// </summary>
    /// <param name="path">The request path, without the server's base path.</param>
    /// <param name="serverName">The server's name, or <c>null</c> when it is not known.</param>
    /// <param name="serverId">The server's id, whose stored sign-in and theme the page reads, or <c>null</c>.</param>
    /// <param name="language">The page's language.</param>
    /// <param name="faviconHref">The web client's favicon, relative to the web folder, or <c>null</c>.</param>
    /// <param name="shell">What the shell links from the web client.</param>
    /// <param name="details">The details page template, or <c>null</c> for none.</param>
    /// <param name="values">Values for the content's tokens, encoded here.</param>
    /// <param name="notFound">True to draw the not found screen in place of the content.</param>
    /// <param name="gate">A screen for the gate in place of the content, which the caller has encoded, or <c>null</c> for none. The page
    /// starts signed out, and the page script moves it into the signed in shell when it finds the viewer's sign-in.</param>
    /// <returns>The document.</returns>
    internal string RenderShell(PathString path, string? serverName, string? serverId, string language, string? faviconHref, WebClientShellAssets shell, string? details, IReadOnlyDictionary<string, string>? values, bool notFound = false, string? gate = null)
    {
        ArgumentNullException.ThrowIfNull(shell);
        var signedOut = Frame == HostedPageFrame.WebClientSignedOut || gate is not null;
        var server = string.IsNullOrWhiteSpace(serverName) ? "Jellyfin" : serverName;
        var web = new StringBuilder();
        if (shell.IndexStyle.Length > 0)
        {
            web.Append("<style>").Append(shell.IndexStyle.Replace("</", "<\\/", StringComparison.Ordinal)).Append("</style>\n");
        }

        foreach (var href in shell.Stylesheets)
        {
            web.Append("<link rel=\"stylesheet\" href=\"web/").Append(WebUtility.HtmlEncode(href)).Append("\" />\n");
        }

        return TemplateLoader.Fill("webclient", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LANGUAGE"] = WebUtility.HtmlEncode(language),
            ["ROOT"] = RootFor(path),
            ["SERVER_ID"] = WebUtility.HtmlEncode(serverId ?? string.Empty),
            ["ACCESS"] = AccessName(Access),
            ["ACCESS_CHECK"] = WebUtility.HtmlEncode(AccessCheck ?? string.Empty),
            ["SCREEN"] = notFound ? "not-found" : string.Empty,
            ["FRAME"] = signedOut ? " " + SignedOutClass : string.Empty,
            ["SESSION"] = gate is null ? string.Empty : "follow",
            ["COLUMN"] = signedOut ? " " + SignedOutColumnClasses : string.Empty,
            ["FORM"] = signedOut ? " " + SignedOutFormClasses : string.Empty,
            ["GATE_HIDDEN"] = gate is null ? " hidden" : string.Empty,
            ["GATE"] = gate ?? string.Empty,
            ["TITLE"] = WebUtility.HtmlEncode(Title ?? server),
            ["FAVICON"] = faviconHref is null ? string.Empty : "<link rel=\"icon\" href=\"web/" + WebUtility.HtmlEncode(faviconHref) + "\" />",
            ["MANIFEST"] = string.IsNullOrEmpty(Manifest) ? string.Empty : "<link rel=\"manifest\" href=\"" + WebUtility.HtmlEncode(Manifest) + "\" />",
            ["TOUCH_ICON"] = TouchIconLink(shell.TouchIconHref),
            ["THEME_COLOR"] = "<meta name=\"theme-color\" content=\"" + WebUtility.HtmlEncode(shell.ThemeColor ?? DefaultThemeColor) + "\" />",
            ["WEB_CLIENT"] = web.ToString().TrimEnd(),
            ["FONTS"] = shell.Fonts.Length == 0 ? string.Empty : "<style>" + shell.Fonts.Replace("</", "<\\/", StringComparison.Ordinal) + "</style>",
            ["STYLESHEET"] = WebUtility.HtmlEncode(SharedPage("css")),
            ["SCRIPT"] = StringUtilities.EscapeJsString(SharedPage("js")),
            ["SERVER"] = WebUtility.HtmlEncode(server),
            ["LOGO"] = shell.LogoHref is null ? string.Empty : "<img src=\"web/" + WebUtility.HtmlEncode(shell.LogoHref) + "\" alt=\"\" />",
            ["MARK"] = WebUtility.HtmlEncode(Mark ?? string.Empty),
            ["MARK_ICON"] = WebUtility.HtmlEncode(MarkIcon ?? string.Empty),
            ["DETAILS"] = details is null ? string.Empty : "<template id=\"stolon-shell-details\">" + details + "</template>",
            ["OPTIONS"] = ScriptOptions(),
            ["CONTENT"] = notFound || gate is not null ? string.Empty : TemplateLoader.FillText(_content.Html, Encode(values))
        });
    }

    // The touch icon link: the plugin's own, else the web client's, else none.
    private string TouchIconLink(string? webClientIcon)
    {
        var href = !string.IsNullOrEmpty(TouchIcon) ? TouchIcon : webClientIcon is null ? null : "web/" + webClientIcon;
        return href is null ? string.Empty : "<link rel=\"apple-touch-icon\" sizes=\"180x180\" href=\"" + WebUtility.HtmlEncode(href) + "\" />";
    }

    // The web client's Noto Sans faces alone, for the user page, whose own font stack names them. Its font stacks are left out,
    // since they would set the page's font in place of the user page's.
    private static string NotoFaces(string? webPath)
    {
        var fonts = WebClientAssets.Shell(webPath).Fonts;
        return string.Join('\n', fonts.Split('\n').Where(rule => rule.StartsWith("@font-face", StringComparison.Ordinal)));
    }

    // Each value HTML encoded, for the content's tokens.
    private static Dictionary<string, string> Encode(IReadOnlyDictionary<string, string>? values)
    {
        var encoded = new Dictionary<string, string>(StringComparer.Ordinal);
        if (values is not null)
        {
            foreach (var pair in values)
            {
                encoded[pair.Key] = WebUtility.HtmlEncode(pair.Value);
            }
        }

        return encoded;
    }

    // The options the page script starts with.
    private string ScriptOptions()
    {
        var hasIcon = !string.IsNullOrEmpty(TouchIcon);
        var options = new[]
        {
            (Name: "translations", Value: Translations),
            (Name: "signInIcon", Value: TouchIcon),
            (Name: "signInTitle", Value: hasIcon ? Title : null),
            (Name: "signInColor", Value: SignInColor)
        }.Where(o => !string.IsNullOrEmpty(o.Value)).Select(o => o.Name + ": '" + StringUtilities.EscapeJsString(o.Value!) + "'").ToList();
        return options.Count == 0 ? string.Empty : "{ " + string.Join(", ", options) + " }";
    }

    // The value the page script reads from data-stolon-access.
    private static string AccessName(HostedPageAccess access) => access switch
    {
        HostedPageAccess.User => "user",
        HostedPageAccess.Administrator => "administrator",
        HostedPageAccess.SelectedUsers => "selected",
        _ => "anyone"
    };

    // Whether the plugin's list names the user. A missing list names nobody, and one that fails to load fails the request, so it never admits.
    private bool Listed(Guid userId) => AllowedUsers?.Invoke()?.Contains(userId) ?? false;

    // The address of a shared Stolon page, relative to the base address.
    private string SharedPage(string extension) => "./web/configurationpage?name=" + Uri.EscapeDataString(Prefix + "_stolon." + extension);
}

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using StreamStudio.Core.Chat;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Overlay;

public static class OverlayEndpoints
{
    private static readonly IReadOnlyDictionary<string, string> ContentTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".js"] = "text/javascript; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".svg"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".woff2"] = "font/woff2",
    };

    public static IEndpointRouteBuilder MapStreamStudioOverlay(this IEndpointRouteBuilder app)
    {
        app.MapGet("/overlay", (HttpContext context, OverlayHub hub) =>
        {
            if (!IsAllowedHost(context, hub.Port))
            {
                return Results.BadRequest();
            }

            AddSecurityHeaders(context, hub.Port, contentSecurityPolicy: true);
            if (!hub.IsTokenValid(context.Request.Query["token"]))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Results.Content(OutOfDatePage, "text/html; charset=utf-8");
            }

            return Results.Content(OverlayPage, "text/html; charset=utf-8");
        });

        app.MapGet("/overlay/assets/{name}", (HttpContext context, string name) =>
        {
            if (!IsAllowedAssetName(name))
            {
                return Results.NotFound();
            }

            var resourceName = "overlay-assets/" + name;
            var stream = typeof(OverlayEndpoints).Assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                return Results.NotFound();
            }

            AddAssetHeaders(context);
            var contentType = ContentTypes.TryGetValue(Path.GetExtension(name), out var type) ? type : "application/octet-stream";
            return Results.Stream(stream, contentType);
        });

        app.MapGet("/media/{id}", (HttpContext context, string id, OverlayHub hub, IMediaLibrary mediaLibrary) =>
        {
            if (!IsAllowedHost(context, hub.Port))
            {
                return Results.BadRequest();
            }

            if (!hub.IsTokenValid(context.Request.Query["token"]))
            {
                return Results.Unauthorized();
            }

            if (!MediaIds.IsValid(id))
            {
                return Results.NotFound();
            }

            var path = mediaLibrary.GetPath(id);
            if (path is null || !File.Exists(path))
            {
                return Results.NotFound();
            }

            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers.CacheControl = "private, max-age=3600";
            return Results.File(path, MediaIds.ContentTypeOf(id) ?? "application/octet-stream", enableRangeProcessing: true);
        });

        app.Map("/overlay/ws", async (HttpContext context) =>
        {
            var hub = context.RequestServices.GetRequiredService<OverlayHub>();
            if (!IsAllowedHost(context, hub.Port))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            if (!hub.IsTokenValid(context.Request.Query["token"]))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            if (!IsAllowedOrigin(context, hub.Port))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync(new WebSocketAcceptContext { KeepAliveInterval = TimeSpan.FromSeconds(20) }).ConfigureAwait(false);
            await hub.AcceptWebSocketAsync(socket, context.RequestAborted).ConfigureAwait(false);
        });

        return app;
    }

    private static bool IsAllowedHost(HttpContext context, int port)
    {
        var host = context.Request.Host;
        if (host.Port is not null && host.Port != port)
        {
            return false;
        }

        return string.Equals(host.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host.Host, "[::1]", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAllowedOrigin(HttpContext context, int port)
    {
        var origin = context.Request.Headers.Origin.ToString();
        if (string.IsNullOrWhiteSpace(origin))
        {
            return true;
        }

        return string.Equals(origin, $"http://127.0.0.1:{port}", StringComparison.OrdinalIgnoreCase)
            || string.Equals(origin, $"http://localhost:{port}", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAllowedAssetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Contains('/') || name.Contains('\\') || name.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        return name is "overlay-errors.js" or "overlay-renderer.js" or "overlay-boot.js" or "overlay-interop.js" or "sound-playback.js" or "overlay.css"
            || ChatPlatforms.LogoFiles.Contains(name, StringComparer.Ordinal)
            || SocialNetworks.LogoFiles.Contains(name, StringComparer.Ordinal);
    }

    // Chat emotes come from the chat platforms' own picture servers (Twitch's: static-cdn.jtvnw.net).
    private static readonly string ChatPictureSources = string.Concat(ChatPlatforms.PictureHosts.Select(host => " https://" + host));

    private static void AddSecurityHeaders(HttpContext context, int port, bool contentSecurityPolicy)
    {
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers.CacheControl = "no-store";
        if (contentSecurityPolicy)
        {
            context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:" + ChatPictureSources + "; media-src 'self'; connect-src 'self' ws://127.0.0.1:" + port + " ws://localhost:" + port + "; font-src 'self'; base-uri 'none'; frame-ancestors 'none'";
        }
    }

    private static void AddAssetHeaders(HttpContext context)
    {
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.CacheControl = "no-cache";
    }

    private const string OverlayPage = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>Stream Studio Overlay</title>
          <link rel="stylesheet" href="/overlay/assets/overlay.css">
        </head>
        <body class="streamstudio-overlay-page">
          <div id="streamstudio-overlay-root"></div>
          <script src="/overlay/assets/overlay-errors.js"></script>
          <script src="/overlay/assets/sound-playback.js"></script>
          <script src="/overlay/assets/overlay-renderer.js"></script>
          <script src="/overlay/assets/overlay-boot.js"></script>
        </body>
        </html>
        """;

    private const string OutOfDatePage = """
        <!DOCTYPE html>
        <html lang="en"><head><meta charset="utf-8"><title>Stream Studio Overlay</title></head>
        <body style="font:16px Segoe UI, sans-serif;background:#111827;color:#fff;margin:2rem">
        <h1>This overlay link is out of date.</h1>
        <p>In Stream Studio, open OBS setup and click Set up OBS for me again.</p>
        </body></html>
        """;
}


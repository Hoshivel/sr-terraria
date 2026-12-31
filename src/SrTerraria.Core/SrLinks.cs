using System;
using System.Collections.Generic;

namespace SrTerraria.Core;

/// <summary>
/// Centralized allowlist of external HTTPS ecosystem URLs with UTM parameters.
/// </summary>
public static class SrLinks
{
    public const string WebsiteUrl = "https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about";
    public const string DemoUrl = "https://demo.sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about";
    public const string HoshivelUrl = "https://hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about";
    public const string WebsiteReadmeUrl = "https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme";
    public const string DemoReadmeUrl = "https://demo.sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=readme";
    public const string HoshivelReadmeUrl = "https://hoshivel.com/?utm_source=sr_terraria&utm_medium=readme";
    public const string WebsiteWorkshopUrl = "https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=workshop";
    public const string DemoWorkshopUrl = "https://demo.sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=workshop";
    public const string HoshivelWorkshopUrl = "https://hoshivel.com/?utm_source=sr_terraria&utm_medium=workshop";
    public const string SrMcUrl = "https://github.com/Hoshivel/sr-mc";
    public const string SrMiniUrl = "https://github.com/Hoshivel/sr-mini";
    public const string SrWallpaperUrl = "https://github.com/Hoshivel/sr-wallpaper";
    public const string RepoUrl = "https://github.com/Hoshivel/sr-terraria";
    public const string IssuesUrl = "https://github.com/Hoshivel/sr-terraria/issues";

    private static readonly HashSet<string> Allowlist = new HashSet<string>(StringComparer.Ordinal)
    {
        WebsiteUrl,
        DemoUrl,
        HoshivelUrl,
        WebsiteReadmeUrl,
        DemoReadmeUrl,
        HoshivelReadmeUrl,
        WebsiteWorkshopUrl,
        DemoWorkshopUrl,
        HoshivelWorkshopUrl,
        SrMcUrl,
        SrMiniUrl,
        SrWallpaperUrl,
        RepoUrl,
        IssuesUrl,
    };

    /// <summary>
    /// Gets the immutable set of allowlisted external URLs.
    /// </summary>
    public static IReadOnlyCollection<string> AllowedUrls => Allowlist;

    /// <summary>
    /// Performs strict exact ordinal validation against the HTTPS allowlist.
    /// Rejects non-HTTPS schemes, whitespace, control characters, userinfo, and unlisted URLs.
    /// </summary>
    public static bool IsAllowedUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return false;
        }

        if (url.Length != url.Trim().Length)
        {
            return false;
        }

        foreach (char c in url)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                return false;
            }
        }

        if (!url.StartsWith("https://", StringComparison.Ordinal))
        {
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? parsed))
        {
            return false;
        }

        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(parsed.UserInfo))
        {
            return false;
        }

        return Allowlist.Contains(url);
    }
}

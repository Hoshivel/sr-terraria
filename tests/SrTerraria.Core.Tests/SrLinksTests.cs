using SrTerraria.Core;
using Xunit;

namespace SrTerraria.Core.Tests;

public sealed class SrLinksTests
{
    [Theory]
    [InlineData(SrLinks.WebsiteUrl)]
    [InlineData(SrLinks.DemoUrl)]
    [InlineData(SrLinks.HoshivelUrl)]
    [InlineData(SrLinks.WebsiteReadmeUrl)]
    [InlineData(SrLinks.DemoReadmeUrl)]
    [InlineData(SrLinks.HoshivelReadmeUrl)]
    [InlineData(SrLinks.WebsiteWorkshopUrl)]
    [InlineData(SrLinks.DemoWorkshopUrl)]
    [InlineData(SrLinks.HoshivelWorkshopUrl)]
    [InlineData(SrLinks.SrMcUrl)]
    [InlineData(SrLinks.SrMiniUrl)]
    [InlineData(SrLinks.SrWallpaperUrl)]
    [InlineData(SrLinks.RepoUrl)]
    [InlineData(SrLinks.IssuesUrl)]
    public void IsAllowedUrl_AcceptsAllowlistedExactUrls(string url)
    {
        Assert.True(SrLinks.IsAllowedUrl(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about")]
    [InlineData("https://sr.hoshivel.com/?utm_source=evil&utm_medium=mod_about")]
    [InlineData("https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about ")]
    [InlineData(" https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about")]
    [InlineData("https://sr.hoshivel.com/?utm_source=sr_terraria&utm_medium=mod_about\n")]
    [InlineData("https://github.com/Hoshivel/sr-terraria/")]
    [InlineData("https://user:pass@github.com/Hoshivel/sr-terraria")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://example.com")]
    public void IsAllowedUrl_RejectsInvalidOrTamperedUrls(string? url)
    {
        Assert.False(SrLinks.IsAllowedUrl(url));
    }
}

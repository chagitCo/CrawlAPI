namespace CrawlTests.Unit;

using CrawlDomain.ValueObjects;

public sealed class UrlInfoTests
{
    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("https://example.com/path")]
    [InlineData("http://example.com")]
    public void TryCreate_ValidHttpOrHttps_ReturnsTrue(string url)
    {
        var result = UrlInfo.TryCreate(url, out var info);
        Assert.True(result);
        Assert.NotNull(info);
        Assert.NotNull(info!.NormalizedUrl);
        Assert.Equal("example.com", info.Host);
        Assert.Equal("example.com", info.Host);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://example.com")]
    [InlineData("mailto:test@example.com")]
    [InlineData("javascript:void(0)")]
    [InlineData("not-a-uri")]
    public void TryCreate_Invalid_ReturnsFalse(string? url)
    {
        var result = UrlInfo.TryCreate(url!, out var info);
        Assert.False(result);
        Assert.Null(info);
    }

    [Fact]
    public void TryCreate_StripsFragment()
    {
        Assert.True(UrlInfo.TryCreate("https://example.com/page#section", out var info));
        Assert.NotNull(info);
        Assert.DoesNotContain("#", info!.NormalizedUrl);
    }

    [Fact]
    public void TryResolve_AbsoluteHref_Resolves()
    {
        var result = UrlInfo.TryResolve("https://example.com/", "https://example.com/other", out var info);
        Assert.True(result);
        Assert.NotNull(info);
        Assert.Equal("https://example.com/other", info!.NormalizedUrl);
    }

    [Fact]
    public void TryResolve_RelativeHref_Resolves()
    {
        var result = UrlInfo.TryResolve("https://example.com/folder/", "page.html", out var info);
        Assert.True(result);
        Assert.NotNull(info);
        Assert.Contains("page.html", info!.NormalizedUrl);
    }

    [Theory]
    [InlineData("mailto:test@example.com")]
    [InlineData("javascript:void(0)")]
    [InlineData("#anchor")]
    [InlineData("tel:+123")]
    public void TryResolve_NonHttpHref_ReturnsFalse(string href)
    {
        var result = UrlInfo.TryResolve("https://example.com/", href, out var info);
        Assert.False(result);
        Assert.Null(info);
    }

    [Fact]
    public void Equals_SameNormalizedUrl_ReturnsTrue()
    {
        UrlInfo.TryCreate("https://Example.COM/", out var a);
        UrlInfo.TryCreate("https://example.com/", out var b);
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.True(a!.Equals(b));
        Assert.Equal(a.GetHashCode(), b!.GetHashCode());
    }
}

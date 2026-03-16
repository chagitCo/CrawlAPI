namespace CrawlTests.Unit;

using CrawlWorker.Services;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class LinkParserTests
{
    private readonly LinkParser _parser = new(NullLogger<LinkParser>.Instance);

    [Fact]
    public void Parse_EmptyHtml_ReturnsEmptyLinks()
    {
        var result = _parser.Parse("", "https://example.com/", "example.com");
        Assert.Empty(result.Links);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.InDomainCount);
    }

    [Fact]
    public void Parse_ExtractsAbsoluteLinks()
    {
        var html = @"<html><body>
            <a href=""https://example.com/page1"">One</a>
            <a href=""https://example.com/page2"">Two</a>
            <a href=""https://other.com/page"">Other</a>
        </body></html>";
        var result = _parser.Parse(html, "https://example.com/", "example.com");
        Assert.Equal(3, result.Links.Count);
        Assert.Equal(2, result.InDomainCount);
        Assert.Equal(3, result.TotalCount);
        Assert.Contains(result.Links, l => l.NormalizedUrl.Contains("page1") && l.IsInDomain);
        Assert.Contains(result.Links, l => l.NormalizedUrl.Contains("other.com") && !l.IsInDomain);
    }

    [Fact]
    public void Parse_ResolvesRelativeLinks()
    {
        var html = @"<html><body><a href=""/about"">About</a></body></html>";
        var result = _parser.Parse(html, "https://example.com/", "example.com");
        Assert.Single(result.Links);
        Assert.Contains("about", result.Links[0].NormalizedUrl);
        Assert.True(result.Links[0].IsInDomain);
    }

    [Fact]
    public void Parse_IgnoresMailtoAndJavascript()
    {
        var html = @"<html><body>
            <a href=""mailto:x@y.com"">Mail</a>
            <a href=""javascript:void(0)"">Js</a>
            <a href=""https://example.com/ok"">Ok</a>
        </body></html>";
        var result = _parser.Parse(html, "https://example.com/", "example.com");
        Assert.Single(result.Links);
        Assert.Contains("ok", result.Links[0].NormalizedUrl);
    }

    [Fact]
    public void Parse_DeduplicatesSameUrl()
    {
        var html = @"<html><body>
            <a href=""https://example.com/same"">A</a>
            <a href=""https://example.com/same"">B</a>
        </body></html>";
        var result = _parser.Parse(html, "https://example.com/", "example.com");
        Assert.Single(result.Links);
    }
}

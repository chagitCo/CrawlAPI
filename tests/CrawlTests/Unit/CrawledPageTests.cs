namespace CrawlTests.Unit;

using CrawlDomain.Entities;

public sealed class CrawledPageTests
{
    [Fact]
    public void SetDomainLinkRatio_CalculatesRatio()
    {
        var page = new CrawledPage
        {
            Id = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            Url = "https://example.com/",
            NormalizedUrl = "https://example.com/",
            Host = "example.com",
            Depth = 0
        };
        page.SetDomainLinkRatio(3, 10);
        Assert.Equal(0.3m, page.DomainLinkRatio);
    }

    [Fact]
    public void SetDomainLinkRatio_ZeroTotal_SetsZero()
    {
        var page = CreatePage();
        page.SetDomainLinkRatio(0, 0);
        Assert.Equal(0m, page.DomainLinkRatio);
    }

    [Fact]
    public void SetDomainLinkRatio_InDomainExceedsTotal_Throws()
    {
        var page = CreatePage();
        Assert.Throws<ArgumentOutOfRangeException>(() => page.SetDomainLinkRatio(5, 3));
    }

    private static CrawledPage CreatePage()
    {
        return new CrawledPage
        {
            Id = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            Url = "https://example.com/",
            NormalizedUrl = "https://example.com/",
            Host = "example.com",
            Depth = 0
        };
    }
}

using AgentSmith.Server.Services.Tickets.Review;
using FluentAssertions;

namespace AgentSmith.Tests.Server;

public sealed class StaticReviewDocumentTests
{
    [Fact]
    public void Compose_InlinesConfiguredStylesheetAndLocksThePreviewDown()
    {
        var result = StaticReviewDocument.Compose(
            "<html><head><link rel=\"stylesheet\" href=\"styles.css\"></head><body><h1>Site</h1></body></html>",
            "body { background: pink; }", "site/styles.css");

        result.Should().Contain("Content-Security-Policy")
            .And.Contain("<style>body { background: pink; }</style>")
            .And.NotContain("href=\"styles.css\"");
    }
}

using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using FluentAssertions;

namespace AgentSmith.Tests.ConfigStudio;

public sealed class ProjectReviewConfigTests
{
    [Fact]
    public void ProjectReview_RoundTripsThroughTheDatabaseCatalogProjection()
    {
        var review = new ProjectReviewConfig
        {
            ManualApproval = true,
            Preview = new StaticSitePreviewConfig
            {
                Repo = "site", HtmlPath = "site/index.html", CssPath = "site/styles.css",
            },
            Publish = new StaticSitePublishConfig
            {
                Repo = "site", Branch = "gh-pages", SourceDirectory = "site",
                Files = ["index.html", "styles.css"],
            },
        };
        var raw = new RawProjectEntry
        {
            Agent = "agent", Tracker = "tracker", Repos = [new RawRepoRef("site")], Review = review,
        };

        var projected = ProjectEntityMapping.ToProject("project", raw);
        var stored = RawProjectPatch.Apply(projected, existing: null);

        stored.Review.Should().BeEquivalentTo(review);
    }

    [Fact]
    public void ProjectReview_AbsentFromAnOlderClient_PreservesTheStoredGate()
    {
        var existing = new RawProjectEntry
        {
            Review = new ProjectReviewConfig { ManualApproval = true },
        };
        var olderClient = new ProjectEntity("project", "agent", "tracker", ["site"], null, []);

        RawProjectPatch.Apply(olderClient, existing).Review.ManualApproval.Should().BeTrue();
    }
}

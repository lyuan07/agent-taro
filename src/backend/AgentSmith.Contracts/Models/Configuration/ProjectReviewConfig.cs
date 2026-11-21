namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>Human review and optional static-site delivery for one project.</summary>
public sealed class ProjectReviewConfig
{
    public bool ManualApproval { get; set; }
    public StaticSitePreviewConfig? Preview { get; set; }
    public StaticSitePublishConfig? Publish { get; set; }
}

public sealed class StaticSitePreviewConfig
{
    public string Repo { get; set; } = string.Empty;
    public string HtmlPath { get; set; } = "site/index.html";
    public string CssPath { get; set; } = "site/styles.css";
}

public sealed class StaticSitePublishConfig
{
    public string Repo { get; set; } = string.Empty;
    public string Branch { get; set; } = "gh-pages";
    public string SourceDirectory { get; set; } = "site";
    public List<string> Files { get; set; } = ["index.html", "styles.css"];
}

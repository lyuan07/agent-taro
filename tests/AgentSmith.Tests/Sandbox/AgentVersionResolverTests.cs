using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace AgentSmith.Tests.Sandbox;

/// <summary>
/// Agent Taro uses one sandbox version for every project. The installation can pin that
/// version or derive it from a published server; projects cannot diverge.
/// </summary>
public sealed class AgentVersionResolverTests
{
    [Fact]
    public void AgentVersion_NotDeclared_IsDerivedFromTheServer()
    {
        var choice = Sut(declared: "", serverVersion: "0.135.0").Resolve(new ResolvedProject());

        choice.Version.Should().Be("0.135.0");
        choice.IsPinned.Should().BeFalse();
        choice.DiffersFromServer.Should().BeFalse("there is nothing left to forget to move");
    }

    [Fact]
    public void AgentVersion_DeliberatelyPinned_IsUsed()
    {
        var choice = Sut(declared: "0.121.0", serverVersion: "0.135.0").Resolve(new ResolvedProject());

        choice.Version.Should().Be("0.121.0",
            "an air-gapped mirror and a bisecting developer both need the override");
        choice.IsPinned.Should().BeTrue();
    }

    [Fact]
    public void AgentVersion_PinnedPerProject_IsRejectedEvenWhenAGlobalPinExists()
    {
        var project = new ResolvedProject
        {
            Name = "future-project",
            Sandbox = new SandboxConfig { AgentVersion = "0.74.1" }
        };

        var act = () => Sut(declared: "0.121.0", serverVersion: "0.135.0").Resolve(project);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*future-project*one installation-wide sandbox version*");
    }

    [Fact]
    public void AgentVersion_NewProjectsWithoutOverrides_UseTheInstallationPin()
    {
        var sut = Sut(declared: "0.187.0", serverVersion: null);
        var projects = new[] { "agent-taro", "test-website", "future-project" }
            .Select(name => new ResolvedProject { Name = name });

        projects.Select(project => sut.Resolve(project).Version)
            .Should().OnlyContain(version => version == "0.187.0");
    }

    [Fact]
    public void AgentVersion_PinnedToTheServersOwnRelease_IsNotADifference()
    {
        Sut(declared: "0.135.0", serverVersion: "0.135.0").Resolve(new ResolvedProject())
            .DiffersFromServer.Should().BeFalse();
    }

    [Fact]
    public void AgentVersion_PinnedOnABuildThatCannotNameItsRelease_IsNotADifference()
    {
        Sut(declared: "0.121.0", serverVersion: null).Resolve(new ResolvedProject())
            .DiffersFromServer.Should().BeFalse("a half that does not know what it is says "
                + "nothing, and silence is not a mismatch");
    }

    [Fact]
    public void AgentVersion_NeitherDeclaredNorDerivable_SaysHowToNameOne()
    {
        var act = () => Sut(declared: "", serverVersion: null).Resolve(new ResolvedProject());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*deployment.version*");
    }

    private static AgentVersionResolver Sut(string declared, string? serverVersion)
    {
        var global = Options.Create(new SandboxGlobalConfig { AgentVersion = declared });
        return new AgentVersionResolver(global, new BuildIdentity("deadbeefcafe", serverVersion));
    }
}

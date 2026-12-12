using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Exceptions;

namespace EnvSecrets.Domain.Tests;

public class ProjectEnvironmentTests
{
    [Fact]
    public void Create_RequiresProject()
    {
        var error = Assert.Throws<DomainException>(() =>
            ProjectEnvironment.Create(Guid.Empty, "Development", null, "code", "green", true));
        Assert.Equal("Environment.Project.Required", error.Code);
    }

    [Fact]
    public void Create_StoresDefaultFlag()
    {
        var environment = ProjectEnvironment.Create(Guid.NewGuid(), " QA ", "quality", "shield", "teal", true);
        Assert.Equal("QA", environment.Name);
        Assert.True(environment.IsDefault);
        environment.ClearDefault();
        Assert.False(environment.IsDefault);
        environment.SetDefault();
        Assert.True(environment.IsDefault);
    }

    [Fact]
    public void Rename_RejectsBlankName()
    {
        var environment = ProjectEnvironment.Create(Guid.NewGuid(), "Local", null, "terminal", "slate", false);
        var error = Assert.Throws<DomainException>(() => environment.Rename(" "));
        Assert.Equal("Environment.Name.Required", error.Code);
    }
}

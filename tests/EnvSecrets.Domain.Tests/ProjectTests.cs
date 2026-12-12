using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Exceptions;

namespace EnvSecrets.Domain.Tests;

public class ProjectTests
{
    [Fact]
    public void Create_TrimsNameAndKeepsTimestampsEqual()
    {
        var project = Project.Create("  SIGEST API  ", " API local ", "folder-code", "blue");

        Assert.Equal("SIGEST API", project.Name);
        Assert.Equal("API local", project.Description);
        Assert.Equal("folder-code", project.IconKey);
        Assert.Equal("blue", project.ColorKey);
        Assert.False(project.IsFavorite);
        Assert.False(project.IsArchived);
        Assert.Equal(project.CreatedAtUtc, project.UpdatedAtUtc);
        Assert.NotEqual(Guid.Empty, project.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsMissingName(string? name)
    {
        var error = Assert.Throws<DomainException>(() => Project.Create(name!, null, "folder", "blue"));
        Assert.Equal("Project.Name.Required", error.Code);
    }

    [Fact]
    public void Create_RejectsLongName()
    {
        var error = Assert.Throws<DomainException>(() => Project.Create(new string('a', 101), null, "folder", "blue"));
        Assert.Equal("Project.Name.TooLong", error.Code);
    }

    [Fact]
    public void Create_RejectsInvalidIcon()
    {
        var error = Assert.Throws<DomainException>(() => Project.Create("API", null, "Folder", "blue"));
        Assert.Equal("Project.Icon.Invalid", error.Code);
    }

    [Fact]
    public void ArchiveAndFavorite_UpdateTimestampOnlyWhenStateChanges()
    {
        var project = Project.Create("API", null, "folder", "blue");
        var created = project.UpdatedAtUtc;

        project.SetFavorite(true);
        Assert.True(project.IsFavorite);
        Assert.True(project.UpdatedAtUtc >= created);

        var afterFavorite = project.UpdatedAtUtc;
        project.SetFavorite(true);
        Assert.Equal(afterFavorite, project.UpdatedAtUtc);

        project.Archive();
        Assert.True(project.IsArchived);
        project.Restore();
        Assert.False(project.IsArchived);
    }

    [Fact]
    public void UpdateDetails_ChangesNameAndDescription()
    {
        var project = Project.Create("API", "old", "folder", "blue");
        project.UpdateDetails("API 2", " new ");
        Assert.Equal("API 2", project.Name);
        Assert.Equal("new", project.Description);
    }
}

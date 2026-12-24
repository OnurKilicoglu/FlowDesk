using System.Text.RegularExpressions;
using FlowDesk.Domain.Common;

namespace FlowDesk.Domain.Workspaces;

/// <summary>The tenant. Every <see cref="ITenantOwned"/> row belongs to one workspace.</summary>
public sealed partial class Workspace : Entity
{
    public const int NameMaxLength = 100;
    public const int SlugMaxLength = 60;

    private readonly List<WorkspaceMember> _members = [];

    private Workspace() { }

    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyCollection<WorkspaceMember> Members => _members;

    /// <summary>Creates a workspace together with its first owner, so none exists without one.</summary>
    public static Workspace Create(string name, string slug, Guid ownerId, DateTimeOffset now)
    {
        var validSlug = Guard.Required(slug, SlugMaxLength, "Slug");
        if (!SlugPattern().IsMatch(validSlug))
            throw new DomainException("Slug may only contain lowercase letters, digits and single hyphens.");

        var workspace = new Workspace
        {
            Name = Guard.Required(name, NameMaxLength, "Workspace name"),
            Slug = validSlug,
            CreatedAt = now
        };
        workspace._members.Add(new WorkspaceMember(workspace.Id, ownerId, WorkspaceRole.Owner, now));
        return workspace;
    }

    public void Rename(string name) => Name = Guard.Required(name, NameMaxLength, "Workspace name");

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();
}

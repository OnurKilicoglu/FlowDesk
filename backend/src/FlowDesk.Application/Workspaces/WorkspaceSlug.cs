using System.Security.Cryptography;
using System.Text;
using FlowDesk.Domain.Workspaces;

namespace FlowDesk.Application.Workspaces;

public static class WorkspaceSlug
{
    private const string Accented = "İçğıöşüâîûáàäéèêëíìïóòôúùñß";
    private const string Plain = "icgiosuaiuaaaeeeeiiiooouuns";
    private const int BaseMaxLength = Workspace.SlugMaxLength - 7; // leaves room for "-" and a suffix

    /// <summary>
    /// Always adds a random suffix. That avoids a race between two people picking the same
    /// name and does not reveal that someone else's workspace already uses it.
    /// </summary>
    public static string NewFor(string name) => $"{From(name)}-{RandomNumberGenerator.GetHexString(6, lowercase: true)}";

    /// <summary>Turns a display name into the readable part of a URL.</summary>
    public static string From(string name)
    {
        var slug = new StringBuilder();
        foreach (var raw in name.ToLowerInvariant())
        {
            var index = Accented.IndexOf(raw);
            var c = index >= 0 ? Plain[index] : raw;
            if (char.IsAsciiLetterOrDigit(c))
                slug.Append(c);
            else if (slug.Length > 0 && slug[^1] != '-')
                slug.Append('-');
        }

        if (slug.Length > BaseMaxLength)
            slug.Length = BaseMaxLength;
        var result = slug.ToString().Trim('-');
        return result.Length > 0 ? result : "workspace";
    }
}

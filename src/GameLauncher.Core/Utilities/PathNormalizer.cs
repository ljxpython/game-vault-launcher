using System.Text;

namespace GameLauncher.Core.Utilities;

public static class PathNormalizer
{
    public static string Combine(string rootPath, string folderName)
    {
        return Path.Combine(rootPath.Trim(), folderName.Trim());
    }

    public static string CreateKey(string rootPath, string folderName)
    {
        return NormalizePath(Combine(rootPath, folderName));
    }

    public static string NormalizePath(string path)
    {
        return path
            .Trim()
            .TrimEnd('\\', '/')
            .Replace('/', '\\')
            .ToUpperInvariant();
    }

    public static bool IsSamePath(string left, string right)
    {
        return string.Equals(NormalizePath(left), NormalizePath(right), StringComparison.OrdinalIgnoreCase);
    }

    public static string ToRelativePath(string rootPath, string filePath)
    {
        try
        {
            return Path.GetRelativePath(rootPath, filePath);
        }
        catch
        {
            return filePath;
        }
    }

    public static string NormalizeToken(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}


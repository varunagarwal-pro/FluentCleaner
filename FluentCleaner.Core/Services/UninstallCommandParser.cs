using System;

namespace FluentCleaner.Services;

/// <summary>
/// Parses Windows UninstallString / QuietUninstallString command lines into (Executable, Arguments)
/// so callers can invoke the uninstaller directly without wrapping in <c>cmd.exe /c</c>.
/// </summary>
public static class UninstallCommandParser
{
    /// <summary>
    /// Splits <paramref name="raw"/> into executable path and arguments without falling back to cmd.exe /c.
    /// Supports quoted paths and unquoted paths containing spaces (e.g. C:\Program Files\App\unins000.exe /S).
    /// Returns ("", "") if the command is empty, malformed, or not a .exe/.cmd/.bat target.
    /// </summary>
    public static (string Exe, string Args) TryParseCommand(string? raw)
    {
        var trimmed = raw?.Trim() ?? "";
        if (trimmed.Length == 0) return ("", "");

        string exe, args;
        if (trimmed.StartsWith("\"", StringComparison.Ordinal))
        {
            var close = trimmed.IndexOf('"', 1);
            if (close < 0) return ("", "");
            exe  = trimmed.Substring(1, close - 1).Trim();
            args = trimmed.Substring(close + 1).TrimStart();
        }
        else
        {
            var split = FindUnquotedExecutableEnd(trimmed);
            if (split < 0) return ("", "");
            exe  = trimmed.Substring(0, split).Trim();
            args = trimmed.Substring(split).TrimStart();
        }

        if (!HasAllowedExtension(exe) || exe.IndexOfAny(['&', '|', ';', '<', '>', '^']) >= 0)
            return ("", "");

        return (exe, args);
    }

    private static int FindUnquotedExecutableEnd(string trimmed)
    {
        string[] exts = [".exe", ".cmd", ".bat"];
        int best = -1;
        foreach (var ext in exts)
        {
            int idx = 0;
            while ((idx = trimmed.IndexOf(ext, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = idx + ext.Length;
                if (end == trimmed.Length || char.IsWhiteSpace(trimmed[end]))
                {
                    if (end > best) best = end;
                }
                idx = end;
            }
        }
        return best;
    }

    private static bool HasAllowedExtension(string exe) =>
        exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
        exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) ||
        exe.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
}

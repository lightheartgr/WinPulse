using System.Text.RegularExpressions;
using WinPulse.Models;

namespace WinPulse.Services;

public record WinGetInstalledEntry(string Name, string Id, string Version, string Available, string Source);

public static class WinGetParser
{
    private static readonly Regex DashSeparatorRegex = new(@"^-{10,}$", RegexOptions.Compiled);
    private static readonly Regex MultiSpaceRegex = new(@"\s{2,}", RegexOptions.Compiled);

    /// <summary>
    /// Cleans terminal carriage-return spinner frames from a raw line.
    /// </summary>
    private static string CleanLine(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        // Strip Windows CRLF trailing \r BEFORE checking for internal spinner \r frames
        var trimmed = raw.TrimEnd('\r');
        var lastCr = trimmed.LastIndexOf('\r');
        var cleaned = lastCr >= 0 ? trimmed.Substring(lastCr + 1) : trimmed;
        return cleaned.TrimEnd();
    }

    private static (int headerIdx, string headerLine) FindTableHeader(List<string> lines)
    {
        for (int i = 1; i < lines.Count; i++)
        {
            if (DashSeparatorRegex.IsMatch(lines[i].Trim()))
            {
                return (i - 1, lines[i - 1]);
            }
        }
        return (-1, string.Empty);
    }

    private static List<(string Name, int Start)> ParseHeaderColumns(string headerLine)
    {
        var cols = new List<(string Name, int Start)>();
        var matches = Regex.Matches(headerLine, @"\S+");
        foreach (Match m in matches)
        {
            cols.Add((m.Value, m.Index));
        }
        return cols;
    }

    public static List<UpdateItem> ParseUpgradeOutput(string output)
    {
        var items = new List<UpdateItem>();
        var lines = output.Split('\n').Select(CleanLine).ToList();
        var (headerIdx, headerLine) = FindTableHeader(lines);
        if (headerIdx < 0) return items;

        var cols = ParseHeaderColumns(headerLine);
        if (cols.Count < 4) return items;

        int idCol = cols[1].Start;
        int verCol = cols[2].Start;
        int availCol = cols[3].Start;
        int srcCol = cols.Count >= 5 ? cols[4].Start : -1;

        for (int i = headerIdx + 2; i < lines.Count; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;

            // Stop at footer summaries like "6 upgrades available." or "The following packages..."
            if (Regex.IsMatch(line.Trim(), @"^\d+\s+upgrade", RegexOptions.IgnoreCase) ||
                line.StartsWith("The following", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("cannot be determined", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("have pins", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (line.Length < verCol) continue;

            var parsed = SliceUpgradeRow(line, idCol, verCol, availCol, srcCol);
            if (parsed is null) continue;

            var (name, id, ver, avail, src) = parsed.Value;
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(avail)) continue;
            if (id.Equals("Id", StringComparison.OrdinalIgnoreCase)) continue;

            bool isUnknown = ver.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                          || ver.StartsWith("<", StringComparison.Ordinal);

            bool isStore = src.Equals("msstore", StringComparison.OrdinalIgnoreCase);

            items.Add(new UpdateItem
            {
                Name = name,
                Id = id,
                CurrentVersion = ver,
                AvailableVersion = avail,
                Source = isStore ? PackageSource.MsStore : PackageSource.WinGet,
                IsUnknownVersion = isUnknown,
                IsSelected = !isUnknown // Uncheck Unknown by default so user reviews them, or keep clear
            });
        }

        return items;
    }

    private static (string Name, string Id, string Version, string Available, string Source)? SliceUpgradeRow(
        string line, int idCol, int verCol, int availCol, int srcCol)
    {
        // Primary: exact column-offset slicing, adjusted if any token overflows a column boundary
        try
        {
            // When winget prints a wide version/id, it keeps at least 1 space between columns,
            // so we can parse from the right for Source, Available, Version, Id, then Name!
            var tokens = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length >= 5 && (tokens[tokens.Length - 1].Equals("winget", StringComparison.OrdinalIgnoreCase)
                                    || tokens[tokens.Length - 1].Equals("msstore", StringComparison.OrdinalIgnoreCase)))
            {
                string src = tokens[tokens.Length - 1];
                string avail = tokens[tokens.Length - 2];
                // Handle "< 1.2.3" two-token version format from winget
                string ver;
                int idTokenIdx;
                if (tokens.Length >= 6 && tokens[tokens.Length - 4] == "<")
                {
                    ver = "< " + tokens[tokens.Length - 3];
                    idTokenIdx = tokens.Length - 5;
                }
                else
                {
                    ver = tokens[tokens.Length - 3];
                    idTokenIdx = tokens.Length - 4;
                }

                string id = tokens[idTokenIdx];
                string name = string.Join(" ", tokens.Take(idTokenIdx));

                // Sanity check: Id shouldn't be empty
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id))
                    return (name.Trim(), id.Trim(), ver.Trim(), avail.Trim(), src.Trim());
            }

            // Fallback: fixed column offsets
            string SafeSub(int start, int end)
            {
                if (start >= line.Length) return string.Empty;
                int len = end < 0 ? line.Length - start : Math.Min(end, line.Length) - start;
                return len > 0 ? line.Substring(start, len).Trim() : string.Empty;
            }

            var fName = SafeSub(0, idCol);
            var fId = SafeSub(idCol, verCol);
            var fVer = SafeSub(verCol, availCol);
            var fAvail = srcCol > 0 ? SafeSub(availCol, srcCol) : SafeSub(availCol, -1);
            var fSrc = srcCol > 0 ? SafeSub(srcCol, -1) : "winget";

            return (fName, fId, fVer, fAvail, fSrc);
        }
        catch
        {
            return null;
        }
    }

    public static List<WinGetInstalledEntry> ParseListOutput(string output)
    {
        var results = new List<WinGetInstalledEntry>();
        var lines = output.Split('\n').Select(CleanLine).ToList();
        var (headerIdx, headerLine) = FindTableHeader(lines);
        if (headerIdx < 0) return results;

        var cols = ParseHeaderColumns(headerLine);
        if (cols.Count < 3) return results;

        int idCol = cols[1].Start;
        int verCol = cols[2].Start;
        int availCol = cols.Count >= 4 && cols[3].Name.Equals("Available", StringComparison.OrdinalIgnoreCase)
            ? cols[3].Start
            : -1;
        int srcCol = cols[cols.Count - 1].Name.Equals("Source", StringComparison.OrdinalIgnoreCase)
            ? cols[cols.Count - 1].Start
            : -1;

        for (int i = headerIdx + 2; i < lines.Count; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || line.Length < idCol + 2) continue;

            string SafeSub(int start, int end)
            {
                if (start < 0 || start >= line.Length) return string.Empty;
                int len = end < 0 ? line.Length - start : Math.Min(end, line.Length) - start;
                return len > 0 ? line.Substring(start, len).Trim() : string.Empty;
            }

            var name = SafeSub(0, idCol);
            var id = SafeSub(idCol, verCol);
            var verEnd = availCol > 0 ? availCol : (srcCol > 0 ? srcCol : -1);
            var ver = SafeSub(verCol, verEnd);
            var avail = availCol > 0 ? SafeSub(availCol, srcCol) : string.Empty;
            var src = srcCol > 0 ? SafeSub(srcCol, -1) : string.Empty;

            // Normalize occasional column shift on right side
            if (string.IsNullOrWhiteSpace(src) && (ver.EndsWith(" winget") || ver.EndsWith(" msstore")))
            {
                var parts = ver.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                src = parts[parts.Length - 1];
                ver = string.Join(" ", parts.Take(parts.Length - 1));
            }

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id)) continue;

            results.Add(new WinGetInstalledEntry(name, id, ver, avail, src));
        }

        return results;
    }

    public static List<(string Name, string Id, string Version)> ParseSearchOutput(string output, int maxResults = 5)
    {
        var results = new List<(string Name, string Id, string Version)>();
        var lines = output.Split('\n').Select(CleanLine).ToList();
        var (headerIdx, headerLine) = FindTableHeader(lines);
        if (headerIdx < 0) return results;

        var cols = ParseHeaderColumns(headerLine);
        if (cols.Count < 3) return results;

        int idCol = cols[1].Start;
        int verCol = cols[2].Start;
        int matchCol = cols.Count >= 4 ? cols[3].Start : -1;

        for (int i = headerIdx + 2; i < lines.Count && results.Count < maxResults; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || line.Length < idCol + 2) continue;

            string SafeSub(int start, int end)
            {
                if (start < 0 || start >= line.Length) return string.Empty;
                int len = end < 0 ? line.Length - start : Math.Min(end, line.Length) - start;
                return len > 0 ? line.Substring(start, len).Trim() : string.Empty;
            }

            var name = SafeSub(0, idCol);
            var id = SafeSub(idCol, verCol);
            var ver = SafeSub(verCol, matchCol);

            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id))
                results.Add((name, id, ver));
        }

        return results;
    }

    public static List<string> ParseSourceNames(string output)
    {
        var names = new List<string>();
        var lines = output.Split('\n').Select(CleanLine).ToList();
        var (headerIdx, _) = FindTableHeader(lines);
        if (headerIdx < 0) return names;

        for (int i = headerIdx + 2; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            var first = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
            if (!string.IsNullOrWhiteSpace(first)) names.Add(first);
        }

        return names;
    }
}

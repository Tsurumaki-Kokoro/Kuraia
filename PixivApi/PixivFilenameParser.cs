using System.Text.RegularExpressions;

namespace PixivApi;

public sealed record PixivParsedIdentifier(string Pid, int? PageIndex, string MatchedRule);

/// <summary>
/// Parses Pixiv artwork IDs (pid) and optional page indices from filenames, paths, or user input.
/// </summary>
public static class PixivFilenameParser
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    private static readonly Regex CameraPrefixRegex = new(
        @"^(?:IMG|DSC|VID|PXL|Screenshot|Screen[ _]Shot|WXWork|mmexport|MVIMG|SAVE)[_\-\s]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        RegexTimeout);

    private static readonly (string RuleName, Regex Pattern, bool DefaultPageZero)[] BuiltInRules =
    [
        ("app-illust-datetime", new Regex(@"^illust_(?<pid>\d{6,10})_\d{8}_\d{6}(?:_p(?<page>\d+))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), false),
        ("app-illust-other", new Regex(@"^illust_(?<pid>\d{6,10})(?:_p(?<page>\d+))?(?:_.*)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), false),
        ("pixiv-prefix", new Regex(@"(?:^|[\s_\-\[\(])pixiv[_\-\s]*(?<pid>\d{6,10})(?:_p(?<page>\d+))?(?:$|[^\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), true),
        ("standard-pid-page", new Regex(@"(?:^|[^\d])(?<pid>\d{6,10})_p(?<page>\d+)(?:_master\d+)?(?:$|[^\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), false),
        ("standard-pid-master-ugoira", new Regex(@"(?:^|[^\d])(?<pid>\d{6,10})_(?:master\d+|ugoira(?<page>\d+))(?:$|[^\d])", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), true),
        // Pixiv-Shaft format: {Title}_{pid} (e.g. 11巻発売！_105601842.jpg, Kotone_148003832.jpg)
        ("shaft", new Regex(@"_(?<pid>\d{6,10})$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), true),
        ("bracketed-pid", new Regex(@"[\(\[](?:pid[=:\s]*)?(?<pid>\d{6,10})[\)\]]", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), true),
        ("pid-dash-page", new Regex(@"^(?<pid>\d{6,10})-(?<page>\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), false),
        ("pure-pid", new Regex(@"^(?<pid>\d{6,10})$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout), true),
    ];

    private static readonly Regex[] ParentFolderRules =
    [
        new Regex(@"^(?<pid>\d{6,10})$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout),
        new Regex(@"^illust_(?<pid>\d{6,10})(?:_.*)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout),
    ];

    private static readonly Regex ManualUrlPidRegex = new(
        @"(?:pixiv\.net/(?:[a-z]{2}/)?artworks/|illust_id=)(?<pid>\d{6,10})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex ManualPidPageRegex = new(
        @"^(?<pid>\d{6,10})(?:_p(?<page>\d+))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        RegexTimeout);

    public static PixivParsedIdentifier? ParseFromPath(string? filePath, IReadOnlyList<string>? customPatterns = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        var normalized = filePath.Replace('\\', '/');
        var fileName = Path.GetFileName(normalized);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        if (string.IsNullOrWhiteSpace(stem))
        {
            return null;
        }

        // 1. User-configured custom regex patterns take highest precedence.
        if (customPatterns is { Count: > 0 })
        {
            for (var i = 0; i < customPatterns.Count; i++)
            {
                var patternText = customPatterns[i];
                if (string.IsNullOrWhiteSpace(patternText))
                {
                    continue;
                }

                try
                {
                    var regex = new Regex(patternText, RegexOptions.IgnoreCase, RegexTimeout);
                    var match = TryMatch(regex, stem, $"custom-{i}", defaultPageZero: false)
                        ?? TryMatch(regex, normalized, $"custom-{i}", defaultPageZero: false);
                    if (match != null)
                    {
                        return match;
                    }
                }
                catch (ArgumentException)
                {
                    // Ignore malformed user regex rather than breaking batch sync.
                }
                catch (RegexMatchTimeoutException)
                {
                    // Ignore pathological regex timeouts.
                }
            }
        }

        // 2. Reject obvious camera/screenshot filenames on stem.
        if (CameraPrefixRegex.IsMatch(stem))
        {
            return null;
        }

        // 3. Built-in prioritized rules against filename stem.
        foreach (var (ruleName, pattern, defaultPageZero) in BuiltInRules)
        {
            var parsed = TryMatch(pattern, stem, ruleName, defaultPageZero);
            if (parsed != null)
            {
                return parsed;
            }
        }

        // 4. Fallback: check immediate parent folder name (e.g. {pid}/p0.jpg).
        var lastSlash = normalized.LastIndexOf('/');
        if (lastSlash > 0)
        {
            var dirPart = normalized[..lastSlash];
            var parentFolder = Path.GetFileName(dirPart);
            if (!string.IsNullOrWhiteSpace(parentFolder) && !CameraPrefixRegex.IsMatch(parentFolder))
            {
                foreach (var parentRule in ParentFolderRules)
                {
                    var parsed = TryMatch(parentRule, parentFolder, "parent-folder-pid", defaultPageZero: false);
                    if (parsed != null)
                    {
                        return parsed;
                    }
                }
            }
        }

        return null;
    }

    public static PixivParsedIdentifier? ParseManualInput(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var trimmed = input.Trim();

        var urlMatch = TryMatch(ManualUrlPidRegex, trimmed, "manual-url", defaultPageZero: false);
        if (urlMatch != null)
        {
            return urlMatch;
        }

        var pidMatch = TryMatch(ManualPidPageRegex, trimmed, "manual-pid", defaultPageZero: false);
        if (pidMatch != null)
        {
            return pidMatch;
        }

        return ParseFromPath(trimmed);
    }

    private static PixivParsedIdentifier? TryMatch(Regex regex, string input, string ruleName, bool defaultPageZero)
    {
        try
        {
            var match = regex.Match(input);
            if (!match.Success)
            {
                return null;
            }

            var pidGroup = match.Groups["pid"];
            if (!pidGroup.Success || !IsValidPid(pidGroup.Value))
            {
                return null;
            }

            int? pageIndex = null;
            var pageGroup = match.Groups["page"];
            if (pageGroup.Success && int.TryParse(pageGroup.Value, out var parsedPage) && parsedPage >= 0)
            {
                pageIndex = parsedPage;
            }
            else if (defaultPageZero)
            {
                pageIndex = 0;
            }

            return new PixivParsedIdentifier(pidGroup.Value, pageIndex, ruleName);
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    private static bool IsValidPid(string pid)
    {
        if (pid.Length < 6 || pid.Length > 10)
        {
            return false;
        }

        return long.TryParse(pid, out var num) && num >= 10000;
    }
}

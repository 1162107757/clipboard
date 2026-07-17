using System.Text.RegularExpressions;

namespace ClipFlow.Services;

public static partial class SensitiveContentDetector
{
    private static readonly string[] BlockedSourceFragments =
    {
        "1password", "bitwarden", "keepass", "lastpass", "credentialui"
    };

    public static bool ShouldIgnore(string text, string sourceApplication)
    {
        if (BlockedSourceFragments.Any(fragment =>
                sourceApplication.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            return true;

        var value = text.Trim();
        return PrivateKeyRegex().IsMatch(value) ||
               AwsAccessKeyRegex().IsMatch(value) ||
               ConnectionStringPasswordRegex().IsMatch(value);
    }

    [GeneratedRegex("-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----", RegexOptions.IgnoreCase)]
    private static partial Regex PrivateKeyRegex();

    [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b")]
    private static partial Regex AwsAccessKeyRegex();

    [GeneratedRegex(@"(?:password|pwd)\s*=\s*[^;\s]{4,}", RegexOptions.IgnoreCase)]
    private static partial Regex ConnectionStringPasswordRegex();
}

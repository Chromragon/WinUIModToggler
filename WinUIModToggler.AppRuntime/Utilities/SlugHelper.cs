using System.Text.RegularExpressions;

namespace WinUIModToggler.AppRuntime.Utilities;

public static class SlugHelper
{
    public static string GenerateSlug(string input, Func<string, bool> isUniquePredicate)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return GenerateFallbackUniqueKey(isUniquePredicate);
        }

        string trimmed = input.Trim();

        // 1. Detect if the string contains non-ASCII characters (e.g. Chinese, Japanese, Cyrillic)
        // This regex looks for any character outside the standard printable ASCII range (32-126)
        if (Regex.IsMatch(trimmed, @"[^\x20-\x7E]"))
        {
            return GenerateFallbackUniqueKey(isUniquePredicate);
        }

        // 2. Safe ASCII path: Proceed with standard slugification
        string slug = trimmed.ToLowerInvariant();

        // Convert typical punctuation and whitespace groupings into a single underscore
        slug = Regex.Replace(slug, @"[\s\-_/\\|.]+", "_");

        // Strip everything that isn't a alphanumeric or an underscore
        slug = Regex.Replace(slug, @"[^a-z0-9_]", "");
        slug = slug.Trim('_');

        // If the ASCII slug somehow collapses to nothing, grab a fallback key anyway
        if (string.IsNullOrWhiteSpace(slug))
        {
            return GenerateFallbackUniqueKey(isUniquePredicate);
        }

        // 3. Ensure uniqueness across existing elements
        string finalSlug = slug;
        int counter = 1;
        while (!isUniquePredicate(finalSlug))
        {
            finalSlug = $"{slug}_{counter++}";
        }

        return finalSlug;
    }

    private static string GenerateFallbackUniqueKey(Func<string, bool> isUniquePredicate)
    {
        string key;
        do
        {
            key = "id_" + Guid.NewGuid().ToString("n")[..8];
        }
        while (!isUniquePredicate(key));

        return key;
    }
}
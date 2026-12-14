using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WinUIModToggler.UIPrimitives.Forms;

public static class Validators
{
    // Reusable "Required" constraint
    public static Func<string, string?> Required(string errorMessage = "Field cannot be blank.")
    {
        return val => string.IsNullOrWhiteSpace(val) ? errorMessage : null;
    }

    public static Func<string, string?> Optional(params Func<string, string?>[] validators)
    {
        return value =>
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            foreach (var validate in validators)
            {
                if (validate(value) is { } error)
                    return error;
            }

            return null;
        };
    }

    // Reusable collection uniqueness constraint
    public static Func<string, string?> Unique(Func<IEnumerable<string>> collectionSelector, string errorMessage = "Value must be unique.")
    {
        return val => collectionSelector().Contains(val, StringComparer.OrdinalIgnoreCase) ? errorMessage : null;
    }

    public static Func<string, string?> ValidFolderNamePart(
        string errorMessage = "Contains characters that cannot be used in folder names.")
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();

        return val => val.IndexOfAny(invalidCharacters) >= 0
            ? errorMessage
            : null;
    }

    public static Func<string, string?> Version(
    string errorMessage = "Version must contain only numbers and dots.")
    {
        var regex = new Regex(
            @"^\d+(\.\d+)*\.?$",
            RegexOptions.Compiled);

        return value =>
        {
            if (string.IsNullOrWhiteSpace(value))
                return null; // optional field

            return regex.IsMatch(value)
                ? null
                : errorMessage;
        };
    }

    public static Func<string, string?> Url(
    string errorMessage = "Enter a valid URL.")
    {
        return value =>
        {
            if (string.IsNullOrWhiteSpace(value))
                return null; // optional

            var candidate = value.Trim();

            if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                candidate = "https://" + candidate;
            }

            return Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
                && !string.IsNullOrWhiteSpace(uri.Host)
                && uri.Host.Contains('.')
                ? null
                : errorMessage;
        };
    }

    public static Func<string, string?> ValidFileName(
    string errorMessage = "Contains characters that cannot be used in file names.")
    {
        var invalidChars = Path.GetInvalidFileNameChars();

        var reservedNames = new HashSet<string>(
        [
            "CON", "PRN", "AUX", "NUL",
        "COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9",
        "LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"
        ], StringComparer.OrdinalIgnoreCase);

        return value =>
        {
            if (value.IndexOfAny(invalidChars) >= 0)
                return errorMessage;

            if (value.EndsWith(' ') || value.EndsWith('.'))
                return errorMessage;

            if (reservedNames.Contains(value))
                return errorMessage;

            return null;
        };
    }

    private static readonly char[] ConventionDelimiterChars = ['[', ']', '(', ')', '-'];

    /// <summary>
    /// Validates that a routing keyword is safe for folder names and excludes mod-folder
    /// naming convention delimiters ('[', ']', '(', ')', '-').
    /// </summary>
    public static Func<string, string?> ValidRoutingKeyword(
        string folderErrorMessage = "Contains characters or names that cannot be used in folder names.",
        string delimiterErrorMessage = "Cannot contain '[', ']', '(', ')', or '-' because they are reserved for mod folder naming.")
    {
        var fileNameValidator = ValidFileName(folderErrorMessage);

        return value =>
        {
            if (string.IsNullOrEmpty(value))
                return null;

            var fileError = fileNameValidator(value);
            if (fileError != null)
                return fileError;

            if (value.IndexOfAny(ConventionDelimiterChars) >= 0)
                return delimiterErrorMessage;

            return null;
        };
    }

    public static Func<string, string?> NoLeadingOrTrailingSpaces(
    string errorMessage = "Value cannot start or end with spaces.")
    {
        return value =>
        {
            if (string.IsNullOrEmpty(value))
                return null;

            return value != value.Trim()
                ? errorMessage
                : null;
        };
    }

    public static Func<string, string?> NoSpaces(
    string errorMessage = "Value cannot contain spaces.")
    {
        return value =>
        {
            if (string.IsNullOrEmpty(value))
                return null;

            return value.Any(char.IsWhiteSpace)
               ? errorMessage
               : null;
        };
    }
}
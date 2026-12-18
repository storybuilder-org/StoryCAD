#nullable enable
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace StoryCADLib.Services.Email;

/// <summary>
/// Performs platform-independent email format checks and offers suggestions for a small,
/// explicit list of common consumer-domain misspellings. Suggestions are never applied.
/// </summary>
public sealed class EmailAddressValidator
{
    private const int MaxStoredEmailLength = 128;
    private static readonly EmailAddressAttribute EmailAddressAttribute = new();
    private static readonly IdnMapping IdnMapping = new();

    private static readonly IReadOnlyDictionary<string, string> CommonDomainTypos =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["gmial.com"] = "gmail.com",
            ["gmai.com"] = "gmail.com",
            ["gamil.com"] = "gmail.com",
            ["gnail.com"] = "gmail.com",
            ["gmal.com"] = "gmail.com",
            ["yaho.com"] = "yahoo.com",
            ["yahho.com"] = "yahoo.com",
            ["yahooo.com"] = "yahoo.com",
            ["hotmal.com"] = "hotmail.com",
            ["hotmai.com"] = "hotmail.com",
            ["hotmial.com"] = "hotmail.com",
            ["outlok.com"] = "outlook.com",
            ["outllok.com"] = "outlook.com",
            ["outloook.com"] = "outlook.com",
            ["iclod.com"] = "icloud.com",
            ["iclould.com"] = "icloud.com",
            ["protonmai.com"] = "protonmail.com"
        };

    /// <summary>
    /// Checks basic syntax, converts an internationalized domain for validation, and returns
    /// a suggested domain for known common typos. The input is not trimmed or corrected.
    /// </summary>
    public EmailAddressValidationResult Validate(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return EmailAddressValidationResult.Invalid("Enter an email address.");

        if (email.Length > MaxStoredEmailLength)
            return EmailAddressValidationResult.Invalid($"Email address cannot exceed {MaxStoredEmailLength} characters.");

        if (email.Any(char.IsWhiteSpace) || email.Any(char.IsControl))
            return EmailAddressValidationResult.Invalid("Enter a valid email address without spaces.");

        var atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex != email.LastIndexOf('@') || atIndex == email.Length - 1)
            return EmailAddressValidationResult.Invalid("Enter a valid email address.");

        var localPart = email[..atIndex];
        var domain = email[(atIndex + 1)..];
        if (localPart.Length > 64)
            return EmailAddressValidationResult.Invalid("The part of the email address before @ is too long.");

        if (localPart[0] == '.'
            || localPart[^1] == '.'
            || localPart.Contains("..", StringComparison.Ordinal))
            return EmailAddressValidationResult.Invalid("Enter a valid email address.");

        if (HasInvalidLocalPartSyntax(localPart))
            return EmailAddressValidationResult.Invalid("Enter a valid email address.");

        string asciiDomain;
        try
        {
            asciiDomain = IdnMapping.GetAscii(domain);
        }
        catch (ArgumentException)
        {
            return EmailAddressValidationResult.Invalid("Enter a valid email domain.");
        }

        if (!IsQualifiedDomain(asciiDomain))
            return EmailAddressValidationResult.Invalid("Enter a valid email domain.");

        // EmailAddressAttribute supplies the requested BCL format check. For a Unicode domain,
        // also allow the equivalent ASCII IDN form in case the runtime's attribute rejects it.
        var attributeAcceptsAddress = EmailAddressAttribute.IsValid(email)
                                      || (!string.Equals(domain, asciiDomain, StringComparison.Ordinal)
                                          && EmailAddressAttribute.IsValid($"{localPart}@{asciiDomain}"));
        if (!attributeAcceptsAddress)
            return EmailAddressValidationResult.Invalid("Enter a valid email address.");

        if (CommonDomainTypos.TryGetValue(asciiDomain, out var suggestedDomain))
        {
            var suggestion = $"{localPart}@{suggestedDomain}";
            return EmailAddressValidationResult.Valid(
                $"This domain may be misspelled. Please check the address; a common correction is {suggestion}.",
                suggestion);
        }

        return EmailAddressValidationResult.Valid();
    }

    /// <summary>
    /// Compares the two fields without silently trimming or rewriting either entry.
    /// Email domains are conventionally case-insensitive; local-part case is also ignored
    /// here to make confirmation practical with common mail providers.
    /// </summary>
    public bool ConfirmationMatches(string? email, string? confirmation) =>
        !string.IsNullOrEmpty(email)
        && !string.IsNullOrEmpty(confirmation)
        && string.Equals(email, confirmation, StringComparison.OrdinalIgnoreCase);

    private static bool IsQualifiedDomain(string domain)
    {
        if (domain.Length is 0 or > 253 || !domain.Contains('.'))
            return false;

        var labels = domain.Split('.');
        if (labels.Length < 2)
            return false;

        return labels.All(label =>
            label.Length is > 0 and <= 63
            && label[0] != '-'
            && label[^1] != '-'
            && label.All(character =>
                character is >= 'a' and <= 'z'
                or >= 'A' and <= 'Z'
                or >= '0' and <= '9'
                or '-'));
    }

    private static bool HasInvalidLocalPartSyntax(string localPart)
    {
        if (localPart[0] == '"' || localPart[^1] == '"')
            return !IsValidQuotedLocalPart(localPart);

        // EmailAddressAttribute accepts RFC-special delimiters in an unquoted local part.
        return localPart.Any(character => character is '(' or ')' or ',' or ':' or ';' or '<' or '>'
                                          or '[' or ']' or '\\' or '"');
    }

    private static bool IsValidQuotedLocalPart(string localPart)
    {
        if (localPart.Length < 3 || localPart[0] != '"' || localPart[^1] != '"')
            return false;

        for (var index = 1; index < localPart.Length - 1; index++)
        {
            if (localPart[index] == '\\')
            {
                if (index + 1 >= localPart.Length - 1)
                    return false;
                index++;
            }
            else if (localPart[index] == '"')
                return false;
        }

        return true;
    }
}

#nullable enable
namespace StoryCADLib.Services.Email;

/// <summary>Result of a basic email address validation.</summary>
public sealed record EmailAddressValidationResult(bool IsValid, string Message = "", string? SuggestedAddress = null)
{
    public static EmailAddressValidationResult Valid(string message = "", string? suggestedAddress = null) =>
        new(true, message, suggestedAddress);

    public static EmailAddressValidationResult Invalid(string message, string? suggestedAddress = null) =>
        new(false, message, suggestedAddress);
}

#nullable enable
namespace StoryCADLib.Services.Email;

/// <summary>Result from format, confirmation, and optional domain mail-route checks.</summary>
public sealed record EmailValidationResult(
    bool IsValid,
    string Message = "",
    string? SuggestedAddress = null,
    bool RequiresAcknowledgement = false)
{
    public static EmailValidationResult Valid() => new(true);

    public static EmailValidationResult Invalid(string message, string? suggestedAddress = null) =>
        new(false, message, suggestedAddress);

    public static EmailValidationResult Warning(string message, string? suggestedAddress = null) =>
        new(false, message, suggestedAddress, RequiresAcknowledgement: true);
}

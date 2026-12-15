#nullable enable
namespace StoryCADLib.Services.Email;

/// <summary>
/// Combines the shared format and confirmation rules with a pluggable DNS mail-route check.
/// DNS failures are advisory; a user can explicitly continue after seeing a warning.
/// </summary>
public sealed class EmailValidationService
{
    private readonly EmailAddressValidator _addressValidator;
    private readonly IDomainMailRouteValidator? _domainValidator;

    /// <summary>Creates a validator without DNS support; domain checks are reported as unknown.</summary>
    public EmailValidationService() : this(null)
    {
    }

    public EmailValidationService(IDomainMailRouteValidator? domainValidator)
    {
        _addressValidator = new EmailAddressValidator();
        _domainValidator = domainValidator;
    }

    public async Task<EmailValidationResult> ValidateAsync(
        string? email,
        string? confirmation,
        CancellationToken cancellationToken = default)
    {
        var addressResult = _addressValidator.Validate(email);
        if (!addressResult.IsValid)
            return EmailValidationResult.Invalid(addressResult.Message, addressResult.SuggestedAddress);

        if (!_addressValidator.ConfirmationMatches(email, confirmation))
            return EmailValidationResult.Invalid("The email addresses do not match.");

        var warnings = new List<string>();
        if (!string.IsNullOrWhiteSpace(addressResult.Message))
            warnings.Add(addressResult.Message);

        var validatedEmail = email!;
        var domain = validatedEmail[(validatedEmail.LastIndexOf('@') + 1)..];
        DomainMailRouteStatus routeStatus;
        try
        {
            routeStatus = _domainValidator == null
                ? DomainMailRouteStatus.Unknown
                : await _domainValidator.CheckAsync(domain, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // DNS is advisory. A resolver failure, including offline use, must not strand setup
            // or prevent a user from saving a syntactically valid address after acknowledgement.
            routeStatus = DomainMailRouteStatus.Unknown;
        }

        if (routeStatus == DomainMailRouteStatus.Unknown)
            warnings.Add("The domain's mail servers could not be verified. You can continue without DNS verification.");
        else if (routeStatus == DomainMailRouteStatus.NoMailRoute)
            warnings.Add("No mail servers were found for this domain. Check the address before continuing.");

        if (warnings.Count == 0)
            return EmailValidationResult.Valid();

        return EmailValidationResult.Warning(string.Join(" ", warnings), addressResult.SuggestedAddress);
    }
}

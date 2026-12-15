namespace StoryCADLib.Services.Email;

/// <summary>What a DNS check can establish about a domain's ability to receive mail.</summary>
public enum DomainMailRouteStatus
{
    MailRouteFound,
    NoMailRoute,
    Unknown
}

/// <summary>DNS implementation contract so applications can inject and test DNS independently.</summary>
public interface IDomainMailRouteValidator
{
    Task<DomainMailRouteStatus> CheckAsync(string domain, CancellationToken cancellationToken = default);
}

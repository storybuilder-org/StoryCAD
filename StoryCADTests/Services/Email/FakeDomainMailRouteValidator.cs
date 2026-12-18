using StoryCADLib.Services.Email;

namespace StoryCADTests.Services.Email;

internal sealed class FakeDomainMailRouteValidator : IDomainMailRouteValidator
{
    public DomainMailRouteStatus Status { get; set; } = DomainMailRouteStatus.MailRouteFound;
    public bool ThrowOnCheck { get; set; }
    public TaskCompletionSource<DomainMailRouteStatus>? PendingResult { get; set; }
    public int CheckCount { get; private set; }
    public string? LastDomain { get; private set; }

    public async Task<DomainMailRouteStatus> CheckAsync(string domain, CancellationToken cancellationToken = default)
    {
        CheckCount++;
        LastDomain = domain;
        if (ThrowOnCheck)
            throw new TimeoutException("Simulated DNS timeout");

        if (PendingResult is not null)
            return await PendingResult.Task.WaitAsync(cancellationToken);

        return Status;
    }
}

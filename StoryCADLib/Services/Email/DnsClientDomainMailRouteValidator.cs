using DnsClient;
using DnsClient.Protocol;
using StoryCADEmailValidation;

namespace StoryCADLib.Services.Email;

/// <summary>
/// Checks for MX records, with the SMTP implicit-MX A/AAAA fallback. It only reports routing
/// information; it cannot establish that a mailbox exists or that the user owns the address.
/// </summary>
public sealed class DnsClientDomainMailRouteValidator : IDomainMailRouteValidator
{
    private readonly ILookupClient _lookupClient;

    public DnsClientDomainMailRouteValidator()
        : this(new LookupClient(new LookupClientOptions
        {
            Timeout = TimeSpan.FromSeconds(2),
            Retries = 0,
            UseCache = true,
            ThrowDnsErrors = false
        }))
    {
    }

    public DnsClientDomainMailRouteValidator(ILookupClient lookupClient)
    {
        _lookupClient = lookupClient;
    }

    public async Task<DomainMailRouteStatus> CheckAsync(
        string domain,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var mxResponse = await _lookupClient.QueryAsync(domain, QueryType.MX, QueryClass.IN, cancellationToken);
            if (IsNameError(mxResponse))
                return DomainMailRouteStatus.NoMailRoute;
            if (mxResponse.HasError)
                return DomainMailRouteStatus.Unknown;

            var mxRecords = mxResponse.Answers.OfType<MxRecord>().ToArray();
            if (mxRecords.Any(record => string.Equals(record.Exchange.Value, ".", StringComparison.Ordinal)))
                return DomainMailRouteStatus.NoMailRoute; // RFC 7505 Null MX: the domain accepts no mail.
            if (mxRecords.Length > 0)
                return DomainMailRouteStatus.MailRouteFound;

            // SMTP permits an implicit MX when the domain has no MX record but resolves directly
            // to an address. Query A and AAAA together so a slow/failing network is bounded.
            var addressResponses = await Task.WhenAll(
                _lookupClient.QueryAsync(domain, QueryType.A, QueryClass.IN, cancellationToken),
                _lookupClient.QueryAsync(domain, QueryType.AAAA, QueryClass.IN, cancellationToken));

            if (addressResponses.Any(response =>
                    response.Answers.Any(record => record is ARecord or AaaaRecord)))
                return DomainMailRouteStatus.MailRouteFound;

            if (addressResponses.Any(response => response.HasError && !IsNameError(response)))
                return DomainMailRouteStatus.Unknown;

            return DomainMailRouteStatus.NoMailRoute;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Resolver timeouts, offline devices, and DNS server failures are advisory.
            return DomainMailRouteStatus.Unknown;
        }
    }

    private static bool IsNameError(IDnsQueryResponse response) =>
        response.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain;
}

using System.Collections.Concurrent;
using System.Net;
using System.Reflection;
using DnsClient;
using DnsClient.Protocol;
using StoryCADEmailValidation;
using StoryCADLib.Services.Email;

namespace StoryCADTests.Services.Email;

[TestClass]
public class DnsClientDomainMailRouteValidatorTests
{
    [TestMethod]
    public async Task CheckAsync_MxRecord_ReturnsMailRouteFoundWithoutFallback()
    {
        var (validator, client) = CreateValidator();
        client.Responses[QueryType.MX] = Response(Mx("example.com", "mail.example.com"));

        var result = await validator.CheckAsync("example.com");

        Assert.AreEqual(DomainMailRouteStatus.MailRouteFound, result);
        CollectionAssert.AreEqual(new[] { QueryType.MX }, client.Queries.ToArray());
    }

    [TestMethod]
    public async Task CheckAsync_NullMx_ReturnsNoMailRouteWithoutFallback()
    {
        var (validator, client) = CreateValidator();
        client.Responses[QueryType.MX] = Response(Mx("example.com", "."));

        var result = await validator.CheckAsync("example.com");

        Assert.AreEqual(DomainMailRouteStatus.NoMailRoute, result);
        CollectionAssert.AreEqual(new[] { QueryType.MX }, client.Queries.ToArray());
    }

    [TestMethod]
    public async Task CheckAsync_NoMxWithARecord_UsesImplicitMxFallback()
    {
        var (validator, client) = CreateValidator();
        client.Responses[QueryType.A] = Response(A("example.com", IPAddress.Parse("192.0.2.1")));

        var result = await validator.CheckAsync("example.com");

        Assert.AreEqual(DomainMailRouteStatus.MailRouteFound, result);
        CollectionAssert.AreEquivalent(new[] { QueryType.MX, QueryType.A, QueryType.AAAA }, client.Queries.ToArray());
    }

    [TestMethod]
    public async Task CheckAsync_NoMxWithAaaaRecord_UsesImplicitMxFallback()
    {
        var (validator, client) = CreateValidator();
        client.Responses[QueryType.AAAA] = Response(Aaaa("example.com", IPAddress.Parse("2001:db8::1")));

        var result = await validator.CheckAsync("example.com");

        Assert.AreEqual(DomainMailRouteStatus.MailRouteFound, result);
        CollectionAssert.AreEquivalent(new[] { QueryType.MX, QueryType.A, QueryType.AAAA }, client.Queries.ToArray());
    }

    [TestMethod]
    public async Task CheckAsync_ResolverThrows_ReturnsUnknown()
    {
        var (validator, client) = CreateValidator();
        client.ExceptionToThrow = new TimeoutException("Simulated resolver timeout");

        var result = await validator.CheckAsync("example.com");

        Assert.AreEqual(DomainMailRouteStatus.Unknown, result);
        CollectionAssert.AreEqual(new[] { QueryType.MX }, client.Queries.ToArray());
    }

    [TestMethod]
    public async Task CheckAsync_ServerFailureResponse_ReturnsUnknown()
    {
        var (validator, client) = CreateValidator();
        client.Responses[QueryType.MX] = Response(
            responseCode: DnsHeaderResponseCode.ServerFailure,
            hasError: true);

        var result = await validator.CheckAsync("example.com");

        Assert.AreEqual(DomainMailRouteStatus.Unknown, result);
    }

    private static (DnsClientDomainMailRouteValidator Validator, FakeLookupClientProxy Client) CreateValidator()
    {
        var lookupClient = DispatchProxy.Create<ILookupClient, FakeLookupClientProxy>();
        var proxy = (FakeLookupClientProxy)(object)lookupClient;
        proxy.Responses[QueryType.MX] = Response();
        proxy.Responses[QueryType.A] = Response();
        proxy.Responses[QueryType.AAAA] = Response();
        return (new DnsClientDomainMailRouteValidator(lookupClient), proxy);
    }

    private static IDnsQueryResponse Response(
        params DnsResourceRecord[] answers) => Response(DnsHeaderResponseCode.NoError, false, answers);

    private static IDnsQueryResponse Response(
        DnsHeaderResponseCode responseCode,
        bool hasError,
        params DnsResourceRecord[] answers)
    {
        var response = DispatchProxy.Create<IDnsQueryResponse, FakeDnsQueryResponseProxy>();
        var proxy = (FakeDnsQueryResponseProxy)(object)response;
        proxy.Answers = answers;
        proxy.Header = new DnsResponseHeader(1, (ushort)responseCode, 1, answers.Length, 0, 0);
        proxy.HasError = hasError;
        return response;
    }

    private static MxRecord Mx(string domain, string exchange) =>
        new(RecordInfo(domain, ResourceRecordType.MX, 0), 10, DnsString.Parse(exchange));

    private static ARecord A(string domain, IPAddress address) =>
        new(RecordInfo(domain, ResourceRecordType.A, 4), address);

    private static AaaaRecord Aaaa(string domain, IPAddress address) =>
        new(RecordInfo(domain, ResourceRecordType.AAAA, 16), address);

    private static ResourceRecordInfo RecordInfo(string domain, ResourceRecordType type, int dataLength) =>
        new(domain, type, QueryClass.IN, 60, dataLength);

    public class FakeLookupClientProxy : DispatchProxy
    {
        public Dictionary<QueryType, IDnsQueryResponse> Responses { get; } = new();
        public ConcurrentBag<QueryType> Queries { get; } = new();
        public Exception? ExceptionToThrow { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != "QueryAsync" || args is null)
                throw new NotSupportedException($"Unexpected DNS client call: {targetMethod?.Name}");

            var queryType = (QueryType)args[1]!;
            Queries.Add(queryType);
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            var response = Responses.TryGetValue(queryType, out var configured)
                ? configured
                : Response();
            return Task.FromResult(response);
        }
    }

    public class FakeDnsQueryResponseProxy : DispatchProxy
    {
        public IReadOnlyList<DnsResourceRecord> Answers { get; set; } = Array.Empty<DnsResourceRecord>();
        public DnsResponseHeader Header { get; set; } = new(1, 0, 1, 0, 0, 0);
        public bool HasError { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_Answers" => Answers,
            "get_Header" => Header,
            "get_HasError" => HasError,
            "get_ErrorMessage" => HasError ? "Simulated DNS resolver failure" : string.Empty,
            _ => throw new NotSupportedException($"Unexpected DNS response property: {targetMethod?.Name}")
        };
    }
}

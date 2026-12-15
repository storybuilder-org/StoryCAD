using StoryCADLib.Services.Email;

namespace StoryCADTests.Services.Email;

[TestClass]
public class EmailValidationServiceTests
{
    [TestMethod]
    [DataRow("test123")]
    [DataRow("name@@example.com")]
    [DataRow("name@localhost")]
    [DataRow(" name@example.com")]
    public async Task ValidateAsync_InvalidFormat_ReturnsErrorWithoutDnsLookup(string email)
    {
        var dns = new FakeDomainMailRouteValidator();
        var service = new EmailValidationService(dns);

        var result = await service.ValidateAsync(email, email);

        Assert.IsFalse(result.IsValid);
        Assert.IsFalse(result.RequiresAcknowledgement);
        Assert.AreEqual(0, dns.CheckCount);
    }

    [TestMethod]
    public async Task ValidateAsync_CommonDomainTypo_IsAcknowledgementWarningNotSyntaxError()
    {
        var dns = new FakeDomainMailRouteValidator();
        var service = new EmailValidationService(dns);
        const string email = "writer@gmial.com";

        var formatResult = new EmailAddressValidator().Validate(email);
        var result = await service.ValidateAsync(email, email);

        Assert.IsTrue(formatResult.IsValid, formatResult.Message);
        Assert.AreEqual("writer@gmail.com", formatResult.SuggestedAddress);
        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.RequiresAcknowledgement);
        Assert.AreEqual("writer@gmail.com", result.SuggestedAddress);
        StringAssert.Contains(result.Message, result.SuggestedAddress);
        Assert.AreEqual(1, dns.CheckCount);
    }

    [TestMethod]
    public async Task ValidateAsync_InternationalizedDomain_AcceptsValidAddress()
    {
        var service = new EmailValidationService(new FakeDomainMailRouteValidator());

        var result = await service.ValidateAsync("writer@bücher.de", "writer@bücher.de");

        Assert.IsTrue(result.IsValid, result.Message);
    }

    [TestMethod]
    public async Task ValidateAsync_ConfirmationDiffers_ReturnsErrorWithoutDnsLookup()
    {
        var dns = new FakeDomainMailRouteValidator();
        var service = new EmailValidationService(dns);

        var result = await service.ValidateAsync("writer@example.com", "writer@exmaple.com");

        Assert.IsFalse(result.IsValid);
        StringAssert.Contains(result.Message, "do not match");
        Assert.AreEqual(0, dns.CheckCount);
    }

    [TestMethod]
    public async Task ValidateAsync_MailRouteFound_ReturnsValid()
    {
        var dns = new FakeDomainMailRouteValidator { Status = DomainMailRouteStatus.MailRouteFound };
        var service = new EmailValidationService(dns);

        var result = await service.ValidateAsync("writer@example.com", "writer@example.com");

        Assert.IsTrue(result.IsValid, result.Message);
        Assert.AreEqual("example.com", dns.LastDomain);
    }

    [TestMethod]
    public async Task ValidateAsync_NoMailRoute_RequiresExplicitAcknowledgement()
    {
        var dns = new FakeDomainMailRouteValidator { Status = DomainMailRouteStatus.NoMailRoute };
        var service = new EmailValidationService(dns);

        var result = await service.ValidateAsync("writer@example.com", "writer@example.com");

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.RequiresAcknowledgement);
        StringAssert.Contains(result.Message, "No mail servers");
    }

    [TestMethod]
    public async Task ValidateAsync_DnsUnknown_RequiresVisibleWarningAcknowledgement()
    {
        var dns = new FakeDomainMailRouteValidator { Status = DomainMailRouteStatus.Unknown };
        var service = new EmailValidationService(dns);

        var result = await service.ValidateAsync("writer@example.com", "writer@example.com");

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.RequiresAcknowledgement);
        StringAssert.Contains(result.Message, "continue without DNS verification");
        Assert.AreEqual(1, dns.CheckCount);
    }

    [TestMethod]
    public async Task ValidateAsync_DnsThrows_ReturnsOfflineWarningInsteadOfThrowing()
    {
        var dns = new FakeDomainMailRouteValidator { ThrowOnCheck = true };
        var service = new EmailValidationService(dns);

        var result = await service.ValidateAsync("writer@example.com", "writer@example.com");

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.RequiresAcknowledgement);
        StringAssert.Contains(result.Message, "could not be verified");
    }

    [TestMethod]
    public void ConfirmationMatches_CaseDiffers_ReturnsTrue()
    {
        var validator = new EmailAddressValidator();

        Assert.IsTrue(validator.ConfirmationMatches("Writer@Example.com", "writer@example.COM"));
    }

    [TestMethod]
    [DataRow("test..name@gmail.com")]
    [DataRow(".test@gmail.com")]
    [DataRow("test.@gmail.com")]
    public void Validate_InvalidDotPlacementInLocalPart_ReturnsInvalid(string email)
    {
        var result = new EmailAddressValidator().Validate(email);

        Assert.IsFalse(result.IsValid, $"Expected '{email}' to be rejected.");
    }

    [TestMethod]
    [DataRow("name(first)@gmail.com")]
    [DataRow("name,first@gmail.com")]
    [DataRow("name:first@gmail.com")]
    [DataRow("name;first@gmail.com")]
    [DataRow("name<first@gmail.com")]
    [DataRow("name>first@gmail.com")]
    [DataRow("name[first@gmail.com")]
    [DataRow("name]first@gmail.com")]
    [DataRow("name\\first@gmail.com")]
    [DataRow("name\"first@gmail.com")]
    public void Validate_UnquotedReservedLocalPartCharacters_ReturnsInvalid(string email)
    {
        var result = new EmailAddressValidator().Validate(email);

        Assert.IsFalse(result.IsValid, $"Expected unquoted reserved character in '{email}' to be rejected.");
    }

    [TestMethod]
    public void Validate_QuotedReservedLocalPartCharacter_RemainsValid()
    {
        var result = new EmailAddressValidator().Validate("\"name,first\"@gmail.com");

        Assert.IsTrue(result.IsValid, result.Message);
    }

    [TestMethod]
    public void Validate_AddressAtMySqlColumnLimit_IsValid()
    {
        var email = $"{new string('a', 64)}@{new string('a', 59)}.com";

        Assert.AreEqual(128, email.Length);
        Assert.IsTrue(new EmailAddressValidator().Validate(email).IsValid);
    }

    [TestMethod]
    public void Validate_AddressOverMySqlColumnLimit_IsInvalid()
    {
        var email = $"{new string('a', 64)}@{new string('a', 60)}.com";

        Assert.AreEqual(129, email.Length);
        var result = new EmailAddressValidator().Validate(email);

        Assert.IsFalse(result.IsValid);
        StringAssert.Contains(result.Message, "128 characters");
    }
}

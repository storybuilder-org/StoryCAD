using CommunityToolkit.Mvvm.DependencyInjection;
using StoryCADLib.Models;
using StoryCADLib.Services;
using StoryCADLib.Services.Backend;
using StoryCADLib.ViewModels.Tools;
using StoryCADTests.Services.Backend;
using StoryCADTests.Services.Email;

#nullable disable

namespace StoryCADTests.ViewModels.Tools;

[TestClass]
public class InitVMTests
{
    /// <summary>
    ///     Issue #1596: startup provisions StoreUserGuid before the first-run page saves. The save
    ///     writes a new PreferencesModel, which must keep the GUID or beta Join sends an empty one.
    /// </summary>
    [TestMethod]
    public async Task Save_WhenStoreUserGuidProvisioned_KeepsStoreUserGuid()
    {
        // Arrange
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var original = preferenceService.Model;
        var backend = new BackendService(new TestLogService(), Ioc.Default.GetRequiredService<AppState>(),
            preferenceService, new TestMySqlIo());
        var root = Path.Combine(Path.GetTempPath(), "InitVMTests_" + Guid.NewGuid().ToString("N"));
        var guid = Guid.NewGuid().ToString();
        preferenceService.Model.StoreUserGuid = guid;
        var vm = new InitVM(preferenceService, backend)
        {
            ProjectDir = Path.Combine(root, "Projects"),
            BackupDir = Path.Combine(root, "Backups"),
            Email = "jane@example.com",
            ConfirmEmail = "jane@example.com"
        };

        try
        {
            // Act
            Assert.IsFalse(await vm.ValidateEmailForContinueAsync()); // A missing DNS result is first shown as a warning.
            Assert.IsTrue(await vm.ValidateEmailForContinueAsync()); // The second click acknowledges continuing.
            await vm.Save();

            // Assert
            Assert.AreEqual(guid, preferenceService.Model.StoreUserGuid);
        }
        finally
        {
            preferenceService.Model = original;
            await new StoryCADLib.DAL.PreferencesIo().WritePreferences(original);
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [TestMethod]
    public async Task Save_InvalidEmail_DoesNotCreatePreferenceDirectories()
    {
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var backend = new BackendService(new TestLogService(), Ioc.Default.GetRequiredService<AppState>(),
            preferenceService, new TestMySqlIo());
        var root = Path.Combine(Path.GetTempPath(), "InitVMInvalidEmail_" + Guid.NewGuid().ToString("N"));
        var vm = new InitVM(preferenceService, backend)
        {
            ProjectDir = Path.Combine(root, "Projects"),
            BackupDir = Path.Combine(root, "Backups"),
            Email = "test123",
            ConfirmEmail = "test123"
        };

        try
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => vm.Save());
            Assert.IsFalse(Directory.Exists(root));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public async Task ValidateEmailForContinueAsync_DnsWarningIsVisibleAndRequiresAcknowledgement()
    {
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var backend = new BackendService(new TestLogService(), Ioc.Default.GetRequiredService<AppState>(),
            preferenceService, new TestMySqlIo());
        var dns = new FakeDomainMailRouteValidator { Status = StoryCADEmailValidation.DomainMailRouteStatus.Unknown };
        var vm = new InitVM(preferenceService, backend, new StoryCADEmailValidation.EmailValidationService(dns))
        {
            Email = "setup@example.com",
            ConfirmEmail = "setup@example.com"
        };

        var firstContinue = await vm.ValidateEmailForContinueAsync();

        Assert.IsFalse(firstContinue);
        StringAssert.Contains(vm.ErrorMessage, "could not be verified");
        StringAssert.Contains(vm.ErrorMessage, "Click Continue again");
        Assert.IsTrue(vm.EmailValidationMessage.Length > 0);

        var acknowledgedContinue = await vm.ValidateEmailForContinueAsync();

        Assert.IsTrue(acknowledgedContinue);
        Assert.AreEqual(1, dns.CheckCount);
    }

    [TestMethod]
    public async Task ValidateEmailForContinueAsync_DisablesFieldsAndRejectsDuplicateChecks()
    {
        var preferenceService = Ioc.Default.GetRequiredService<PreferenceService>();
        var backend = new BackendService(new TestLogService(), Ioc.Default.GetRequiredService<AppState>(),
            preferenceService, new TestMySqlIo());
        var dns = new FakeDomainMailRouteValidator
        {
            PendingResult = new TaskCompletionSource<StoryCADEmailValidation.DomainMailRouteStatus>(
                TaskCreationOptions.RunContinuationsAsynchronously)
        };
        var vm = new InitVM(preferenceService, backend, new StoryCADEmailValidation.EmailValidationService(dns))
        {
            Email = "setup@example.com",
            ConfirmEmail = "setup@example.com"
        };

        var pendingCheck = vm.ValidateEmailForContinueAsync();

        Assert.IsTrue(vm.IsEmailValidationRunning);
        Assert.IsFalse(vm.AreEmailFieldsEnabled);
        vm.Email = "changed@example.com";
        Assert.AreEqual("setup@example.com", vm.Email);
        Assert.IsFalse(await vm.ValidateEmailForContinueAsync());
        Assert.AreEqual(1, dns.CheckCount);

        dns.PendingResult.SetResult(StoryCADEmailValidation.DomainMailRouteStatus.MailRouteFound);
        Assert.IsTrue(await pendingCheck);
        Assert.AreEqual("setup@example.com", vm.Email);
        Assert.IsTrue(vm.AreEmailFieldsEnabled);
    }
}

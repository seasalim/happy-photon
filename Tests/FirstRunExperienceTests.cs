using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using Xunit;

namespace HappyPhoton.Tests;

public sealed partial class FirstRunExperienceTests : IDisposable
{
    private readonly CatalogVmFixture _fx = new("first-run");

    [Fact]
    public void StartupDecision_DistinguishesNewExistingAndCompletedInstalls()
    {
        Assert.Equal(
            FirstRunStartupDecision.ShowWelcome,
            MainWindowViewModel.DecideFirstRunStartup(new AppSettings()));
        Assert.Equal(
            FirstRunStartupDecision.GrandfatherExistingInstallation,
            MainWindowViewModel.DecideFirstRunStartup(new AppSettings
            {
                RootFolderPath = _fx.Root
            }));
        Assert.Equal(
            FirstRunStartupDecision.Restore,
            MainWindowViewModel.DecideFirstRunStartup(new AppSettings
            {
                FirstRunExperienceVersion = 1
            }));
    }

    [Fact]
    public async Task Completion_PersistsBeforeOpeningWorkspace()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        string? persistedPath = null;
        var focusRequested = false;
        vm.PersistFirstRunCompletionAsync = path =>
        {
            persistedPath = path;
            return Task.CompletedTask;
        };
        vm.RequestFolderTreeFocus = () => focusRequested = true;
        vm.ShowFirstRunWelcome(_fx.Root);
        vm.ResumeFirstRunAfterStorage(_fx.Root);

        await vm.CompleteFirstRunFromLocationAsync(_fx.Root);

        Assert.Equal(FirstRunStep.AllSet, vm.FirstRunStep);
        Assert.Null(persistedPath);
        await vm.FinishFirstRunCommand.ExecuteAsync(null);

        Assert.Equal(_fx.Root, persistedPath);
        Assert.Equal(StartupGateState.Ready, vm.StartupGateState);
        Assert.Equal(1, vm.FirstRunExperienceVersion);
        Assert.True(vm.CanPersistFolderSession);
        Assert.True(focusRequested);
        await vm.DisposeAsync();
    }

    [Fact]
    public async Task CompletionFailure_KeepsWelcomeVisible()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        vm.PersistFirstRunCompletionAsync =
            _ => Task.FromException(new IOException("write failed"));
        vm.ShowFirstRunWelcome(_fx.Root);
        vm.ResumeFirstRunAfterStorage(_fx.Root);

        await vm.CompleteFirstRunFromLocationAsync(_fx.Root);
        await vm.FinishFirstRunCommand.ExecuteAsync(null);

        Assert.True(vm.IsFirstRunVisible);
        Assert.False(vm.CanPersistFolderSession);
        Assert.NotNull(vm.FirstRunErrorMessage);
        await vm.DisposeAsync();
    }

    [Fact]
    public async Task CatalogLocation_IsRejectedWithoutPersistingCompletion()
    {
        var catalogPath = Directory.CreateDirectory(_fx.Path("catalog")).FullName;
        using var catalog = new CatalogService(catalogPath);
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        var persistenceRequested = false;
        vm.PersistFirstRunCompletionAsync = _ =>
        {
            persistenceRequested = true;
            return Task.CompletedTask;
        };
        vm.ShowFirstRunWelcome(_fx.Root);
        vm.ResumeFirstRunAfterStorage(_fx.Root);

        await vm.CompleteFirstRunFromLocationAsync(catalogPath);

        Assert.False(persistenceRequested);
        Assert.True(vm.IsFirstRunVisible);
        Assert.NotNull(vm.FirstRunErrorMessage);
        await vm.DisposeAsync();
    }

    [Fact]
    public void BrowseRequest_DoesNotCompleteFirstRun()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        var browseRequested = false;
        vm.BrowseLocationRequested = () => browseRequested = true;
        vm.ShowFirstRunWelcome(_fx.Root);

        vm.BrowseElsewhereCommand.Execute(null);

        Assert.True(browseRequested);
        Assert.True(vm.IsFirstRunVisible);
        Assert.Null(vm.FirstRunExperienceVersion);
    }

    [Fact]
    public async Task PreparedTree_DoesNotSelectOrLoadDefaultFolder()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);

        await vm.InitializeFolderTreeWithRootAsync(
            _fx.Root,
            selectFolder: false);

        Assert.Single(vm.RootFolders);
        Assert.Null(vm.SelectedFolder);
        Assert.Null(vm.CurrentFolderPath);
        await vm.DisposeAsync();
    }

    [Fact]
    public void MissingPictures_UsesPickerLedPicturesStep()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);

        vm.ShowFirstRunWelcome(null);
        vm.ResumeFirstRunAfterStorage(null);

        Assert.True(vm.IsPickerLedFirstRun);
        Assert.False(vm.HasDefaultFirstRunLocation);
    }

    [Fact]
    public async Task Wizard_VisitsWelcomeStorageAndPicturesInOrder()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        var storageCommits = 0;
        vm.CompleteDataLocationSetupAsync = () =>
        {
            storageCommits++;
            vm.MarkFirstRunStorageCommitted();
            vm.ResumeFirstRunAfterStorage(_fx.Root);
            return Task.CompletedTask;
        };
        vm.ShowFirstRunWelcome(_fx.Root);

        Assert.Equal(FirstRunStep.Welcome, vm.FirstRunStep);
        await vm.ContinueFirstRunCommand.ExecuteAsync(null);
        Assert.Equal(FirstRunStep.Storage, vm.FirstRunStep);
        await vm.ContinueFirstRunCommand.ExecuteAsync(null);
        Assert.Equal(FirstRunStep.Pictures, vm.FirstRunStep);
        Assert.Equal(1, storageCommits);

        Assert.True(vm.IsFirstRunStorageReadOnly);
        vm.ResumeFirstRunAfterStorage(_fx.Root);
        Assert.Equal(FirstRunStep.Pictures, vm.FirstRunStep);
        Assert.Equal(1, storageCommits);
        await vm.DisposeAsync();
    }

    [Fact]
    public async Task Welcome_DoesNotCreateStorageUntilStorageContinues()
    {
        var pictures = _fx.Path("pictures");
        var pointer = _fx.Path("pointer");
        var data = _fx.Path("data");
        var cache = _fx.Path("cache");
        var locations = new AppDataLocationService(new AppDataPlatformPaths(
            pictures, pointer, data, cache));
        using var catalog = _fx.CreateCatalog("vm-catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        var storageCommits = 0;
        vm.PrepareFirstRunStorage(locations, null);
        vm.CompleteDataLocationSetupAsync = async () =>
        {
            storageCommits++;
            await locations.CreateFreshAsync(
                catalogRoot: vm.SetupCatalogRoot,
                cacheRoot: vm.SetupCacheRoot);
            vm.MarkFirstRunStorageCommitted();
            vm.ResumeFirstRunAfterStorage(pictures);
        };
        vm.ShowFirstRunWelcome(pictures);

        Assert.False(Directory.Exists(pictures));
        Assert.False(Directory.Exists(cache));
        Assert.False(File.Exists(locations.PointerPath));
        await vm.ContinueFirstRunCommand.ExecuteAsync(null);
        Assert.False(File.Exists(locations.PointerPath));

        await vm.ContinueFirstRunCommand.ExecuteAsync(null);

        Assert.Equal(1, storageCommits);
        Assert.True(File.Exists(locations.PointerPath));
        Assert.True(Directory.Exists(pictures));
        Assert.True(Directory.Exists(cache));
        await vm.DisposeAsync();
    }

    [Fact]
    public async Task PicturesDetection_DefersCompletionUntilImportApplies()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        var lightroomCatalog = _fx.Path("photos.lrcat");
        var persisted = false;
        var applied = false;
        var focusRequested = false;
        vm.DetectLightroomAsync = (_, _) => Task.FromResult(
            new LightroomDetectionResult(true, lightroomCatalog));
        vm.RequestFirstRunCatalogImportAsync = path =>
        {
            Assert.Equal(lightroomCatalog, path);
            return Task.FromResult(applied);
        };
        vm.PersistFirstRunCompletionAsync = _ =>
        {
            persisted = true;
            return Task.CompletedTask;
        };
        vm.RequestFolderTreeFocus = () => focusRequested = true;
        vm.ShowFirstRunWelcome(_fx.Root);
        vm.ResumeFirstRunAfterStorage(_fx.Root);

        await vm.CompleteFirstRunFromLocationAsync(_fx.Root);

        Assert.Equal(FirstRunStep.Lightroom, vm.FirstRunStep);
        Assert.False(persisted);
        Assert.Equal(StartupGateState.Welcome, vm.StartupGateState);
        await vm.ImportDetectedLightroomCommand.ExecuteAsync(null);
        Assert.Equal(FirstRunStep.Lightroom, vm.FirstRunStep);
        Assert.False(persisted);

        applied = true;
        await vm.ImportDetectedLightroomCommand.ExecuteAsync(null);

        Assert.Equal(FirstRunStep.AllSet, vm.FirstRunStep);
        Assert.False(persisted);
        await vm.FinishFirstRunCommand.ExecuteAsync(null);

        Assert.True(persisted);
        Assert.Equal(StartupGateState.Ready, vm.StartupGateState);
        Assert.True(vm.IsBrowseMode);
        Assert.True(focusRequested);
        await vm.DisposeAsync();
    }

    [Fact]
    public async Task LightroomSkip_UsesTheSameWizardFinishPath()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        string? persistedPath = null;
        vm.DetectLightroomAsync = (_, _) => Task.FromResult(
            new LightroomDetectionResult(true, (string?)null));
        vm.PersistFirstRunCompletionAsync = path =>
        {
            persistedPath = path;
            return Task.CompletedTask;
        };
        vm.ShowFirstRunWelcome(_fx.Root);
        vm.ResumeFirstRunAfterStorage(_fx.Root);
        await vm.CompleteFirstRunFromLocationAsync(_fx.Root);

        vm.SkipDetectedLightroomCommand.Execute(null);

        Assert.Equal(FirstRunStep.AllSet, vm.FirstRunStep);
        Assert.Null(persistedPath);
        await vm.FinishFirstRunCommand.ExecuteAsync(null);

        Assert.Equal(_fx.Root, persistedPath);
        Assert.Equal(StartupGateState.Ready, vm.StartupGateState);
        Assert.True(vm.IsBrowseMode);
        await vm.DisposeAsync();
    }

    [Fact]
    public async Task StorageRows_RequestTheirOwnPickerDirectly()
    {
        var service = new AppDataLocationService(new AppDataPlatformPaths(
            _fx.Path("pictures"),
            _fx.Path("pointer"),
            _fx.Path("data"),
            _fx.Path("cache")));
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        vm.PrepareFirstRunStorage(service, null);
        var requested = new List<bool>();
        vm.ChangeSetupLocationAsync = catalogLocation =>
        {
            requested.Add(catalogLocation);
            return Task.CompletedTask;
        };
        vm.ShowFirstRunWelcome(_fx.Root);
        await vm.ContinueFirstRunCommand.ExecuteAsync(null);

        Assert.True(vm.CanChangeFirstRunStorage);
        await vm.ChangeSetupCatalogCommand.ExecuteAsync(null);
        await vm.ChangeSetupCacheCommand.ExecuteAsync(null);
        Assert.Equal([true, false], requested);
        await vm.DisposeAsync();
    }

    [Fact]
    public async Task LightroomCandidates_AreSelectableAndImportUsesSelection()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);
        var first = _fx.Path("first.lrcat");
        var second = _fx.Path("second.lrcat");
        var third = _fx.Path("third.lrcat");
        string? imported = null;
        vm.DetectLightroomAsync = (_, _) => Task.FromResult(
            new LightroomDetectionResult(true, [first, second]));
        vm.RequestFirstRunCatalogImportAsync = path =>
        {
            imported = path;
            return Task.FromResult(false);
        };
        vm.RequestFirstRunCatalogPathAsync = () => Task.FromResult<string?>(third);
        vm.ShowFirstRunWelcome(_fx.Root);
        vm.ResumeFirstRunAfterStorage(_fx.Root);

        await vm.CompleteFirstRunFromLocationAsync(_fx.Root);

        Assert.Equal([first, second], vm.DetectedLightroomCatalogPaths);
        Assert.Equal(first, vm.DetectedLightroomCatalogPath);
        await vm.ChooseAnotherLightroomCatalogCommand.ExecuteAsync(null);
        Assert.Equal(third, vm.DetectedLightroomCatalogPath);
        Assert.Contains(third, vm.DetectedLightroomCatalogPaths);
        vm.DetectedLightroomCatalogPath = second;
        await vm.ImportDetectedLightroomCommand.ExecuteAsync(null);
        Assert.Equal(second, imported);
        Assert.Equal(FirstRunStep.Lightroom, vm.FirstRunStep);
        await vm.DisposeAsync();
    }

    [Fact]
    public void StartupFailure_PreservesActionableMessage()
    {
        using var catalog = _fx.CreateCatalog("catalog");
        var vm = _fx.CreateViewModel(catalog);
        vm.ProbeDcpProfilesAsync = _ => Task.FromResult(DcpAdobeProfilePresence.Unknown);

        vm.ShowStartupFailure("Move the incompatible catalog aside, then retry.");

        Assert.True(vm.IsStartupError);
        Assert.Equal(
            "Move the incompatible catalog aside, then retry.",
            vm.FirstRunErrorMessage);
        Assert.False(vm.CanPersistFolderSession);
    }

    public void Dispose() => _fx.Dispose();
}

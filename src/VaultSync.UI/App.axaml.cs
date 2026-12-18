using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using VaultSync.Core.Config;
using VaultSync.Core.Models;
using VaultSync.UI.Notifications;
using VaultSync.UI.ViewModels;
using VaultSync.UI.ViewModels.Notifications;
using VaultSync.UI.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.Media;
using Avalonia.Layout;
using VaultSync.Core.Services;
using VaultSync.UI.Infrastructure;
using VaultSync.UI.Services;
using System.Globalization;
using Avalonia.VisualTree;
using System.Collections.Specialized;

namespace VaultSync.UI;

public partial class App : Application
{
    private const string TelemetrySourceCode = "source";
    private const string OpenEncryptedTitleKey = "Backups.OpenEncrypted.Title";
    private const string OpenEncryptedTitleFallback = "Open encrypted backup";
    private static readonly IAppConfigStore ConfigStore = StaticAppConfigStore.Instance;

    // Optional test hook is environment-driven; do not force onboarding in normal builds.
    private static readonly bool ForceOnboardingAtStartupForTesting = false;
    private static readonly string OnboardingSentinelPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vaultsync", "onboarding.seen");

    public static bool IsShuttingDown { get; private set; }
    public static bool IsCrashing { get; private set; }

    public static AppViewModel? AppViewModelInstance { get; private set; }
    internal static ActiveInstallationReporter? InstallationActivity { get; private set; }

    // Keep a reference to the tray/menu-bar icon so it stays alive.
    private TrayIcon? _trayIcon;
    private NativeMenu? _trayMenu;
    private TrayPanelService? _trayPanelService;
    private static App? _instance;
    private static bool _trayRecentLatestOnly = true;
    private const string DefaultDriveHealthLabel = "Storage health: tap Recheck";
    private static string _cachedDriveHealthLabel = DefaultDriveHealthLabel;
    private static DriveHealthStatus _cachedDriveHealthStatus = DriveHealthStatus.Unknown;
    private static bool _cachedDriveHealthIsNetwork;
    private const int MaxRecentBackupsPerProject = 3;
    private int _trayMenuRefreshInFlight;
    private int _trayMenuRefreshQueued;
    private DateTime _lastTrayMenuRefreshUtc = DateTime.MinValue;
    private DateTime _lastTrayMenuRefreshFailureUtc = DateTime.MinValue;
    private int _trayMenuRefreshFailureCount;
    private string? _trayMenuSignature;
    private DateTime _lastTrayMenuOpenUtc = DateTime.MinValue;
    private DateTime _trayMenuSuppressUntilUtc = DateTime.MinValue;
    private DateTime _lastTrayIconDestroyedUtc = DateTime.MinValue;
    private int _trayIconCreateQueued;
    private const string DefaultFontFallback =
        "Inter, Segoe UI, SF Pro Text, Helvetica Neue, Nirmala UI, Microsoft YaHei UI, Microsoft JhengHei UI, " +
        "Meiryo, Malgun Gothic, Geeza Pro, Al Nile, Al Bayan, Kohinoor Arabic, Noto Sans Arabic, " +
        "Noto Naskh Arabic, Arial Unicode MS, Arial, Tahoma";
    private FontFamily? _defaultFontFamily;
    private readonly HashSet<Window> _arabicFontHooked = [];
    private static readonly FontFamily ArabicFontFamily = new(
        $"avares://VaultSync.UI/Assets/Fonts/#Noto Sans Arabic, avares://VaultSync.UI/Assets/Fonts/#Noto Sans, {DefaultFontFallback}");
    private static readonly FontFamily ArabicMacFontFamily = new(
        "avares://VaultSync.UI/Assets/Fonts/#Noto Sans Arabic, avares://VaultSync.UI/Assets/Fonts/#Noto Sans, " +
        "Geeza Pro, Al Nile, Al Bayan, Kohinoor Arabic, Noto Naskh Arabic, Arial Unicode MS, Arial");
    private static readonly TimeSpan EncryptedOpenTempRetention = TimeSpan.FromMinutes(30);
    private const int DefaultEncryptedOpenTimeoutMinutes = 10;
    private static int _encryptedOpenInFlight;
    private static Timer? _uiWatchdogTimer;
    private static DispatcherTimer? _uiHeartbeatTimer;

    private static string L(string key, string fallback) =>
        LocalizationProvider.Service?.GetString(key) ?? fallback;

    private static void SetCurrentInstance(App? instance) => _instance = instance;

    private static void SetAppViewModelInstance(AppViewModel? viewModel) => AppViewModelInstance = viewModel;

    private static void RefreshCachedDriveHealthLabel() =>
        _cachedDriveHealthLabel = L("Tray.Health.DefaultLabel", DefaultDriveHealthLabel);

    private static void ToggleRecentBackupsLatestOnly() =>
        _trayRecentLatestOnly = !_trayRecentLatestOnly;

    internal static void MarkCrashing()
    {
        if (IsCrashing)
            return;

        IsCrashing = true;
        IsShuttingDown = true;
        DiagnosticsLogger.RecordWithStack("MarkCrashing called.");
        GlobalNotificationCenter.Instance.SuppressNotifications = true;
    }

    internal static void MarkShuttingDown()
    {
        IsShuttingDown = true;
        DiagnosticsLogger.RecordWithStack("MarkShuttingDown called.");
    }

    private static string Lf(string key, string fallback, params object[] args)
    {
        string fmt = L(key, fallback);
        return string.Format(CultureInfo.CurrentCulture, fmt, args);
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        SetCurrentInstance(this);
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            InitializeDesktopApplication(desktop);

        // Apply theme from stored config on startup
        ApplyThemeFromConfig();

        base.OnFrameworkInitializationCompleted();
    }

    private void InitializeDesktopApplication(IClassicDesktopStyleApplicationLifetime desktop)
    {
        string localData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VaultSync");
        ProductDiagnostics.Initialize(Path.Combine(localData, "product-diagnostics"), typeof(App).Assembly);
        InstallationActivity = new ActiveInstallationReporter(Path.Combine(localData, "installation-activity"));
        ProductDiagnostics.Record(VaultSync.Core.Models.DiagnosticOperation.Application, VaultSync.Core.Models.DiagnosticOutcome.Started);
        desktop.Exit += (_, _) =>
        {
            if (ProductDiagnostics.IsBeta)
                ProductDiagnostics.Record(DiagnosticOperation.Application, DiagnosticOutcome.Completed, phase: DiagnosticPhase.Cleanup);
            ProductDiagnostics.Shutdown();
            InstallationActivity?.Dispose();
            InstallationActivity = null;
        };
        CrashHandler.RegisterAvalonia();
        WireGlobalExceptionHandlers();
        WireLifecycleBreadcrumbs(desktop);
        InitializeLocalizationProviderEarly();
        var appViewModel = new AppViewModel();
        SetAppViewModelInstance(appViewModel);
        DiagnosticsLogger.Record($"App initialization completed. OS={Environment.OSVersion}, 64bit={Environment.Is64BitProcess}, App={appViewModel.CurrentVersionDisplay}");
        ConfigureLanguageChanges();
        ConfigureMainWindow(desktop);
        ScheduleStartupWork(desktop);
        ConfigureBackupWidget(desktop, appViewModel);
        ConfigureSystemNotifications();
        if (ConfigStore.GetSnapshot().Behavior?.ShowTrayIcon is true)
            CreateTrayIcon(desktop);
        StartUiWatchdog(desktop);
    }

    private void ConfigureLanguageChanges()
    {
        if (_defaultFontFamily is null && Resources.TryGetResource("AppFontFamily", ThemeVariant.Default, out object? fontResource))
            _defaultFontFamily = fontResource as FontFamily;
        ApplyLanguageFontOverrides();
        if (LocalizationProvider.Service is not { } localizationService)
            return;

        localizationService.LanguageChanged += () =>
        {
            RefreshCachedDriveHealthLabel();
            if (_trayIcon is not null)
                _trayIcon.ToolTipText = L("Tray.Tooltip", "VaultSync - snapshots & backups");
            ApplyLanguageFontOverrides();
            RefreshTrayMenu();
        };
    }

    private void ConfigureMainWindow(IClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.MainWindow = new MainWindow
        {
            DataContext = AppViewModelInstance,
            WindowState = WindowState.Maximized,
            Icon = LoadAppWindowIcon()
        };
        ApplyArabicFontOverridesToWindow(desktop.MainWindow, IsArabicActive());
        if (desktop.Windows is INotifyCollectionChanged windowsChanged)
            windowsChanged.CollectionChanged += (_, e) => ApplyLanguageToNewWindows(e);
    }

    private void ApplyLanguageToNewWindows(NotifyCollectionChangedEventArgs args)
    {
        if (args.NewItems is null)
            return;
        foreach (Window window in args.NewItems.OfType<Window>())
            ApplyArabicFontOverridesToWindow(window, IsArabicActive());
    }

    private void ScheduleStartupWork(IClassicDesktopStyleApplicationLifetime desktop)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!TryShowOnboarding(desktop))
                TryShowWhatsNew(desktop);
            if (ProductDiagnostics.IsBeta)
                ProductDiagnostics.Record(DiagnosticOperation.Application, DiagnosticOutcome.Completed, phase: DiagnosticPhase.Initialize);
            InstallationActivity?.MarkActive();
            _ = ProductDiagnosticWindows.ShowStartupNoticesAsync(desktop.MainWindow, InstallationActivity);
        });
        _ = Task.Run(CleanupStaleEncryptedOpenTempFolders, CancellationToken.None);
        _ = HandleInitialActivationArgsAsync(desktop);
    }

    private void ConfigureBackupWidget(
        IClassicDesktopStyleApplicationLifetime desktop,
        AppViewModel appViewModel)
    {
        var backupWidgetService = new BackupWidgetService(
            desktop,
            appViewModel.BackupsViewModel,
            () => BringMainWindowToFront(desktop));
        appViewModel.AttachBackupWidgetService(backupWidgetService);
        appViewModel.TrayMenuRefreshRequested += () =>
        {
            RefreshTrayMenu();
            _trayPanelService?.Refresh();
        };
        appViewModel.SettingsViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsViewModel.ShowTrayIcon))
                UpdateTrayIconVisibility(desktop, appViewModel.SettingsViewModel.ShowTrayIcon);
        };
    }

    private static void ConfigureSystemNotifications()
    {
        GlobalNotificationCenter.Instance.SystemNotificationService =
            CreateSystemNotificationService() ?? new StubSystemNotificationService();
        GlobalNotificationCenter.Instance.ShouldShowSystemNotification = _ => ShouldShowSystemNotification();
    }

    private static bool ShouldShowSystemNotification()
    {
        AppConfig cfg = ConfigStore.GetSnapshot();
        if (!cfg.Notifications.UseOsNotifications)
            return false;
        bool hasEnabledEvent = cfg.Notifications.OnBackupSuccess ||
                               cfg.Notifications.OnBackupFailure ||
                               cfg.Notifications.OnSnapshotSuccess ||
                               cfg.Notifications.OnSnapshotFailure ||
                               cfg.Notifications.OnLowDisk;
        return hasEnabledEvent &&
               (!cfg.Notifications.OnlyWhenInactive || !MainWindow.IsForeground);
    }

    [SuppressMessage("Design", "S1075:URIs should not be hardcoded", Justification = "Avalonia embedded-resource identities are compile-time application assets, not configurable external locations.")]
    private static WindowIcon? LoadAppWindowIcon()
    {
        try
        {
            var uri = new Uri("avares://VaultSync.UI/Assets/vaultsync-tray.png");
            using Stream iconStream = AssetLoader.Open(uri);
            return new WindowIcon(iconStream);
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Record($"Window icon load failed: {ex.Message}");
            return null;
        }
    }

    private static void InitializeLocalizationProviderEarly()
    {
        if (LocalizationProvider.Service is not null)
            return;

        try
        {
            var localizationService = new LocalizationService();
            AppConfig cfg = ConfigStore.GetSnapshot();
            if (!string.IsNullOrWhiteSpace(cfg.Advanced.Language))
            {
                localizationService.SetLanguage(cfg.Advanced.Language);
            }

            LocalizationProvider.Initialize(localizationService);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Localization] Early bootstrap failed: {ex.Message}");
        }
    }


    private static void StartUiWatchdog(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (_uiHeartbeatTimer is not null)
            return;

        var monitor = new UiHeartbeatMonitor(Stopwatch.GetTimestamp());
        var foregroundInterval = TimeSpan.FromMilliseconds(250);
        var backgroundInterval = TimeSpan.FromSeconds(1);
        var timer = new DispatcherTimer { Interval = foregroundInterval };
        timer.Tick += (_, _) =>
        {
            bool visible = desktop.MainWindow is { IsVisible: true, WindowState: not WindowState.Minimized };
            monitor.Beat(includeInLatencySamples: visible);
            TimeSpan interval = visible ? foregroundInterval : backgroundInterval;
            if (timer.Interval != interval)
                timer.Interval = interval;
        };
        _uiHeartbeatTimer = timer;
        timer.Start();

        int checking = 0;
        _uiWatchdogTimer = new Timer(_ =>
        {
            if (Interlocked.Exchange(ref checking, 1) != 0)
                return;
            try
            {
                var observation = monitor.Poll(Stopwatch.GetTimestamp());
                if (observation.Recovery is { } recovery)
                {
                    DiagnosticsLogger.Record($"UI heartbeat resumed after stall ({recovery.TotalMilliseconds:0}ms).");
                    if (ProductDiagnostics.IsBeta)
                        ProductDiagnostics.Record(DiagnosticOperation.UserInterface, DiagnosticOutcome.Completed, duration: recovery);
                }
                if (ProductDiagnostics.IsBeta && observation.Sample is { } sample)
                    ProductDiagnostics.Record(DiagnosticOperation.UserInterface, DiagnosticOutcome.Completed, duration: sample);
                if (observation.Hang is not { } hang)
                    return;

                double ageMs = hang.TotalMilliseconds;
                using var process = Process.GetCurrentProcess();
                DiagnosticsLogger.Record(
                    $"UI hang suspected ({ageMs:0}ms). Threads={process.Threads.Count}, " +
                    $"WorkingSetMB={process.WorkingSet64 / (1024 * 1024)}, GC0={GC.CollectionCount(0)}, GC1={GC.CollectionCount(1)}, GC2={GC.CollectionCount(2)}");
                DiagnosticsLogger.TryCollectDump($"ui_hang_{ageMs:0}ms");
                ProductDiagnostics.Record(DiagnosticOperation.UserInterface, DiagnosticOutcome.Hang, duration: hang);
            }
            finally
            {
                Volatile.Write(ref checking, 0);
            }
        }, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    private static void StopUiWatchdog()
    {
        _uiHeartbeatTimer?.Stop();
        _uiHeartbeatTimer = null;
        _uiWatchdogTimer?.Dispose();
        _uiWatchdogTimer = null;
    }

    private void ApplyLanguageFontOverrides()
    {
        if (IsArabicActive())
        {
            Resources["AppFontFamily"] = OperatingSystem.IsMacOS()
                ? ArabicMacFontFamily
                : ArabicFontFamily;
            ApplyArabicFontOverridesToWindows(true);
            return;
        }

        if (_defaultFontFamily is not null)
        {
            Resources["AppFontFamily"] = _defaultFontFamily;
        }
        ApplyArabicFontOverridesToWindows(false);
    }

    private static bool IsArabicActive()
    {
        return string.Equals(LocalizationProvider.Service?.CurrentLanguage, "ar", StringComparison.OrdinalIgnoreCase);
    }

    private void ApplyArabicFontOverridesToWindows(bool enable)
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;

        foreach (Window window in desktop.Windows)
        {
            ApplyArabicFontOverridesToWindow(window, enable);
        }
    }

    private void ApplyArabicFontOverridesToWindow(Window window, bool enable)
    {
        if (_arabicFontHooked.Add(window))
        {
            void Apply() => ApplyArabicFontOverridesToWindowCore(window, IsArabicActive());
            window.Opened += (_, __) => Apply();
            window.AttachedToVisualTree += (_, __) => Apply();
            window.Closed += (_, __) => _arabicFontHooked.Remove(window);
        }

        ApplyArabicFontOverridesToWindowCore(window, enable);
    }

    private static void ApplyArabicFontOverridesToWindowCore(Window window, bool enable)
    {
        FontFamily fontFamily = OperatingSystem.IsMacOS() ? ArabicMacFontFamily : ArabicFontFamily;
        foreach (TextBlock textBlock in window.GetVisualDescendants().OfType<TextBlock>())
        {
            if (enable)
            {
                textBlock.FontFamily = fontFamily;
                if (textBlock.FontWeight >= FontWeight.SemiBold)
                {
                    textBlock.FontWeight = FontWeight.Normal;
                }
            }
            else
            {
                textBlock.ClearValue(TextBlock.FontFamilyProperty);
                textBlock.ClearValue(TextBlock.FontWeightProperty);
            }
        }
    }

    [SuppressMessage("Design", "S1075:URIs should not be hardcoded", Justification = "Avalonia embedded-resource identities are compile-time application assets, not configurable external locations.")]
    private void CreateTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        // Avoid creating multiple tray icons.
        if (_trayIcon != null)
            return;

        if (OperatingSystem.IsLinux() &&
            DateTime.UtcNow - _lastTrayIconDestroyedUtc < TimeSpan.FromMilliseconds(750))
        {
            QueueTrayIconCreate(desktop);
            return;
        }

        // Use a dedicated embedded tray icon resource.
        // Make sure Assets/vaultsync-tray.png exists and is marked as AvaloniaResource in the csproj.
        var uri = new Uri("avares://VaultSync.UI/Assets/vaultsync-tray.png");
        using Stream iconStream = AssetLoader.Open(uri);
        var trayIconSource = new WindowIcon(iconStream);

        _trayIcon = new TrayIcon
        {
            Icon = trayIconSource,
            ToolTipText = L("Tray.Tooltip", "VaultSync - snapshots & backups")
        };

        _trayMenu = [];
        IReadOnlyList<AppViewModel.TrayProjectItem> initialTrayProjects =
            AppViewModelInstance?.GetProjectsForTray() ?? [];
        PopulateTrayMenu(
            _trayMenu,
            desktop,
            policySummary: AppViewModelInstance?.GetBackupPolicyTraySummary(),
            trayProjects: initialTrayProjects);

        // macOS prefers the native menu; custom tray panels can fail to open.
        if (OperatingSystem.IsMacOS())
        {
            _trayIcon.Menu = _trayMenu;
            _trayIcon.Clicked += (_, _) =>
            {
                _lastTrayMenuOpenUtc = DateTime.UtcNow;
                _trayMenuSuppressUntilUtc = _lastTrayMenuOpenUtc.AddSeconds(10);
            };
        }
        else
        {
            // Allow right-click native menu while left-click opens the custom tray panel.
            _trayIcon.Menu = _trayMenu;
            _trayPanelService ??= new TrayPanelService(desktop, () => AppViewModelInstance);
            _trayIcon.Clicked += (_, _) => _trayPanelService?.Toggle();
        }
        TrayIcon.SetIcons(this, [_trayIcon]);
    }

    private void QueueTrayIconCreate(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (Interlocked.Exchange(ref _trayIconCreateQueued, 1) == 1)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(750).ConfigureAwait(false);
                Dispatcher.UIThread.Post(() =>
                {
                    Interlocked.Exchange(ref _trayIconCreateQueued, 0);
                    if (_trayIcon is not null || IsShuttingDown)
                        return;

                    bool showTrayIcon = AppViewModelInstance?.SettingsViewModel.ShowTrayIcon
                                        ?? ConfigStore.GetSnapshot().Behavior?.ShowTrayIcon
                                        ?? true;
                    if (showTrayIcon)
                        CreateTrayIcon(desktop);
                });
            }
            catch
            {
                Interlocked.Exchange(ref _trayIconCreateQueued, 0);
            }
        });
    }

    private static void TryShowWhatsNew(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (AppViewModelInstance is null)
            return;

        AppConfig cfg = ConfigStore.GetSnapshot();
        string currentVersion = AppViewModelInstance.CurrentVersionDisplay.TrimStart('v');
        if (string.IsNullOrWhiteSpace(currentVersion))
            return;

        if (string.Equals(cfg.Advanced.LastWhatsNewVersion, currentVersion, StringComparison.OrdinalIgnoreCase))
            return;

        List<WhatsNewSection> sections = LoadWhatsNewSections(currentVersion);
        if (sections.Count == 0)
        {
            sections.Add(new WhatsNewSection(L("WhatsNew.Section.General", "Highlights")));
            sections[0].Items.Add(L("WhatsNew.Fallback", "This update includes improvements and fixes across VaultSync."));
        }

        var vm = new WhatsNewViewModel($"v{currentVersion}");
        foreach (WhatsNewSection section in sections)
        {
            vm.AddSection(section.Title, [.. section.Items]);
        }

        var window = new WhatsNewWindow
        {
            DataContext = vm,
            WindowStartupLocation = WindowStartupLocation.Manual
        };
        Window? owner = desktop.MainWindow;
        window.Opened += (_, _) => CenterWindowOnOwner(window, owner);

        vm.CloseRequested += () =>
        {
            cfg.Advanced.LastWhatsNewVersion = currentVersion;
            ConfigStore.Save(cfg);
            window.Close();
        };

        if (owner is not null)
            window.ShowDialog(owner);
        else
            window.Show();
    }

    private static void CenterWindowOnOwner(Window window, Window? owner)
    {
        if (window is null || owner is null)
            return;

        Avalonia.Platform.Screen? screen =
            owner.Screens.ScreenFromWindow(owner) ??
            owner.Screens.ScreenFromVisual(owner) ??
            owner.Screens.Primary;
        if (screen is null)
            return;

        PixelRect area = screen.WorkingArea;
        double ownerWidth = owner.Bounds.Width > 0 ? owner.Bounds.Width : area.Width;
        double ownerHeight = owner.Bounds.Height > 0 ? owner.Bounds.Height : area.Height;
        int ownerX = owner.Position.X;
        int ownerY = owner.Position.Y;

        if (owner.WindowState == WindowState.Maximized || ownerWidth <= 0 || ownerHeight <= 0)
        {
            ownerX = area.X;
            ownerY = area.Y;
            ownerWidth = area.Width;
            ownerHeight = area.Height;
        }

        double windowWidth = window.Bounds.Width > 0 ? window.Bounds.Width : window.Width;
        double windowHeight = window.Bounds.Height > 0 ? window.Bounds.Height : window.Height;
        if (windowWidth <= 0)
            windowWidth = 640;
        if (windowHeight <= 0)
            windowHeight = 720;

        int x = ownerX + (int)Math.Round((ownerWidth - windowWidth) / 2);
        int y = ownerY + (int)Math.Round((ownerHeight - windowHeight) / 2);

        int minX = area.X;
        int minY = area.Y;
        int maxX = area.X + area.Width - (int)Math.Ceiling(windowWidth);
        int maxY = area.Y + area.Height - (int)Math.Ceiling(windowHeight);

        window.Position = new PixelPoint(
            Math.Clamp(x, minX, Math.Max(minX, maxX)),
            Math.Clamp(y, minY, Math.Max(minY, maxY)));
    }

    private bool TryShowOnboarding(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (AppViewModelInstance is null)
            return false;

        AppConfig cfg = ConfigStore.GetSnapshot();
        bool showForTesting = IsOnboardingAlwaysEnabledForTesting();
        if (!showForTesting)
        {
            bool isFreshInstall = ConfigStore.WasConfigMissingOnFirstLoad;
            bool sentinelExists = File.Exists(OnboardingSentinelPath);

            if (!isFreshInstall || sentinelExists || cfg.Advanced.HasSeenOnboarding)
            {
                EnsureOnboardingSuppressed(cfg);
                return false;
            }

            MarkOnboardingSeen(cfg);
        }

        AppViewModel viewModel = AppViewModelInstance;
        void Finish()
        {
            viewModel.OnboardingTour.TourCompleted -= Finish;
            TryShowWhatsNew(desktop);
        }

        viewModel.OnboardingTour.TourCompleted += Finish;
        viewModel.OnboardingTour.Start();
        return true;
    }

    private static void EnsureOnboardingSuppressed(AppConfig cfg)
    {
        bool needsConfigUpdate = !cfg.Advanced.HasSeenOnboarding;
        bool needsSentinel = !File.Exists(OnboardingSentinelPath);
        if (!needsConfigUpdate && !needsSentinel)
            return;

        MarkOnboardingSeen(cfg);
    }

    private static void MarkOnboardingSeen(AppConfig cfg)
    {
        try
        {
            string? dir = Path.GetDirectoryName(OnboardingSentinelPath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            if (!File.Exists(OnboardingSentinelPath))
                File.WriteAllText(OnboardingSentinelPath, DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        }
        catch
        {
            // Best effort sentinel.
        }

        if (!cfg.Advanced.HasSeenOnboarding)
        {
            cfg.Advanced.HasSeenOnboarding = true;
            ConfigStore.Save(cfg);
        }
    }

    private static bool IsOnboardingAlwaysEnabledForTesting()
    {
        if (ForceOnboardingAtStartupForTesting)
            return true;

        // Optional override for local/manual testing without code changes.
        string? raw = Environment.GetEnvironmentVariable("VAULTSYNC_FORCE_ONBOARDING");
        return string.Equals(raw, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(raw, "yes", StringComparison.OrdinalIgnoreCase);
    }

    private static List<WhatsNewSection> LoadWhatsNewSections(string currentVersion)
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "WHATS_NEW.md"),
            Path.Combine(baseDir, "docs", "WHATS_NEW.md"),
            Path.Combine(baseDir, "CHANGELOG.md"),
            Path.Combine(baseDir, "..", "CHANGELOG.md"),
            Path.Combine(baseDir, "..", "..", "CHANGELOG.md")
        ];
        string? content = TryReadFirstExistingFile(candidates);
        return string.IsNullOrWhiteSpace(content)
            ? []
            : ParseWhatsNewSections(content, currentVersion);
    }

    private static string? TryReadFirstExistingFile(IEnumerable<string> candidates)
    {
        foreach (string? path in candidates)
        {
            if (!File.Exists(path))
                continue;
            try
            {
                return File.ReadAllText(path);
            }
            catch
            {
                // Continue to the next packaged or development fallback.
            }
        }

        return null;
    }

    private static List<WhatsNewSection> ParseWhatsNewSections(string content, string currentVersion)
    {
        var sections = new List<WhatsNewSection>();
        string[] lines = content.Split(["\r\n", "\n"], StringSplitOptions.None);
        bool hasWhatsNewHeader = Array.Exists(lines, line => line.StartsWith('#') && line.Contains("What's New", StringComparison.OrdinalIgnoreCase));
        string headerPrefix = $"## [{currentVersion}]";
        int startIndex = Array.FindIndex(lines, line => line.StartsWith(headerPrefix, StringComparison.OrdinalIgnoreCase));
        if (startIndex < 0 && !hasWhatsNewHeader)
            return sections;

        WhatsNewSection? currentSection = null;
        int lineStart = startIndex >= 0 ? startIndex + 1 : 0;
        bool stopAtNextVersion = startIndex >= 0;
        for (int i = lineStart; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd();
            if (IsNextVersionHeader(line, stopAtNextVersion))
                break;

            if (TryParseSectionTitle(line, out string title))
            {
                currentSection = new WhatsNewSection(title);
                sections.Add(currentSection);
                continue;
            }

            if (currentSection is not null && TryParseBulletItem(line, out string item))
                currentSection.Items.Add(item);
        }

        return sections;
    }

    private static bool IsNextVersionHeader(string line, bool stopAtNextVersion) =>
        stopAtNextVersion && line.StartsWith("## [", StringComparison.Ordinal);

    private static bool TryParseSectionTitle(string line, out string title)
    {
        title = line.StartsWith("### ", StringComparison.Ordinal)
            ? line[4..].Trim()
            : string.Empty;
        return title.Length > 0;
    }

    private static bool TryParseBulletItem(string line, out string item)
    {
        string trimmed = line.Trim();
        item = trimmed.StartsWith('-')
            ? trimmed.TrimStart('-').Trim()
            : string.Empty;
        return item.Length > 0;
    }

    private void DestroyTrayIcon()
    {
        TrayIcon? trayIcon = _trayIcon;
        if (trayIcon is null)
            return;

        _lastTrayIconDestroyedUtc = DateTime.UtcNow;
        _trayIcon = null;
        _trayMenu = null;

        try
        {
            _trayPanelService?.Hide();
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Record($"Tray panel hide during shutdown failed: {ex.GetType().Name} - {ex.Message}");
        }

        try
        {
            _trayPanelService?.Dispose();
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Record($"Tray panel dispose during shutdown failed: {ex.GetType().Name} - {ex.Message}");
        }
        _trayPanelService = null;

        try
        {
            trayIcon.IsVisible = false;
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Record($"Tray icon hide during shutdown failed: {ex.GetType().Name} - {ex.Message}");
        }

        if (!OperatingSystem.IsMacOS())
        {
            try
            {
                trayIcon.Menu = null;
            }
            catch (Exception ex)
            {
                DiagnosticsLogger.Record($"Tray menu detach during shutdown failed: {ex.GetType().Name} - {ex.Message}");
            }
        }

        try
        {
            TrayIcon.SetIcons(this, null);
            trayIcon.Dispose();
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Record($"Tray icon dispose during shutdown failed: {ex.GetType().Name} - {ex.Message}");
        }
    }

    private void UpdateTrayIconVisibility(IClassicDesktopStyleApplicationLifetime desktop, bool? showTrayIcon = null)
    {
        bool shouldShow = showTrayIcon ?? ConfigStore.GetSnapshot().Behavior?.ShowTrayIcon == true;
        if (shouldShow)
        {
            if (_trayIcon is null)
            {
                CreateTrayIcon(desktop);
            }
            else
            {
                // Ensure the menu stays fresh when the icon is toggled on/off.
                RefreshTrayMenu();
            }
        }
        else
        {
            DestroyTrayIcon();
        }
    }

    private void PopulateTrayMenu(
        NativeMenu menu,
        IClassicDesktopStyleApplicationLifetime desktop,
        IReadOnlyList<AppViewModel.TrayProjectBackups>? recentBackups = null,
        string? policySummary = null,
        IReadOnlyList<AppViewModel.TrayProjectItem>? trayProjects = null)
    {
        if (!OperatingSystem.IsMacOS())
        {
            PopulateCompactTrayMenu(menu, desktop, policySummary);
            return;
        }

        // Build a small context menu: header / Open / Backup / Snapshot / Recent backups / Quit.
        menu.Items.Clear();

        AddTrayHeader(menu);

        IReadOnlyList<AppViewModel.DestinationProbeSummary> destinationSummaries = AppViewModelInstance?.GetDestinationProbeSummaries()
                                   ?? [];

        AppConfig cfg = ConfigStore.GetSnapshot();
        List<BackupDestination> configuredDestinations = GetConfiguredDestinations(cfg);

        (string destinationsTitle, string destinationsStatus) =
            GetDestinationStatus(destinationSummaries, configuredDestinations);

        menu.Items.Add(new NativeMenuItem($"{destinationsTitle} - {destinationsStatus}") { IsEnabled = false });
        if (!string.IsNullOrWhiteSpace(policySummary))
        {
            menu.Items.Add(new NativeMenuItem(policySummary) { IsEnabled = false });
        }
        menu.Items.Add(new NativeMenuItemSeparator());

        NativeMenuItem openItem = BuildOpenTrayItem(desktop);

        // ---------- Storage health ----------
        NativeMenuItem? healthItem = BuildDriveHealthItem();

        // ---------- Destinations submenu ----------
        NativeMenuItem destinationRootItem = BuildDestinationMenu(destinationsTitle, destinationSummaries, configuredDestinations);

        // ---------- Backup submenu ----------
        NativeMenuItem backupRootItem = BuildBackupMenu(desktop, trayProjects ?? []);

        // ---------- Snapshot submenu ----------
        NativeMenuItem snapshotRootItem = BuildSnapshotMenu(desktop, trayProjects ?? []);

        // ---------- Recent backups (keep/delete) ----------
        NativeMenuItem manageBackupsRoot = BuildRecentBackupsMenu(desktop, recentBackups);

        var separator1 = new NativeMenuItemSeparator();
        var separator2 = new NativeMenuItemSeparator();
        NativeMenuItem settingsItem = BuildTraySettingsItem(desktop);
        NativeMenuItem quitItem = BuildQuitTrayItem(desktop);

        menu.Items.Add(openItem);
        menu.Items.Add(backupRootItem);
        menu.Items.Add(snapshotRootItem);
        menu.Items.Add(manageBackupsRoot);
        menu.Items.Add(separator1);
        menu.Items.Add(destinationRootItem);
        if (healthItem is not null)
        {
            menu.Items.Add(healthItem);
        }
        menu.Items.Add(settingsItem);
        menu.Items.Add(separator2);
        menu.Items.Add(quitItem);

    }

    private void PopulateCompactTrayMenu(
        NativeMenu menu,
        IClassicDesktopStyleApplicationLifetime desktop,
        string? policySummary = null)
    {
        menu.Items.Clear();

        AddTrayHeader(menu);

        IReadOnlyList<AppViewModel.DestinationProbeSummary> destinationSummaries = AppViewModelInstance?.GetDestinationProbeSummaries()
                                   ?? [];
        AppConfig cfg = ConfigStore.GetSnapshot();
        List<BackupDestination> configuredDestinations = GetConfiguredDestinations(cfg);
        (string destinationsTitle, string destinationsStatus) =
            GetDestinationStatus(destinationSummaries, configuredDestinations);

        menu.Items.Add(new NativeMenuItem($"{destinationsTitle} - {destinationsStatus}") { IsEnabled = false });
        if (!string.IsNullOrWhiteSpace(policySummary))
        {
            menu.Items.Add(new NativeMenuItem(policySummary) { IsEnabled = false });
        }

        menu.Items.Add(new NativeMenuItemSeparator());

        var panelItem = new NativeMenuItem(L("Tray.Panel.Open", "Open tray panel"));
        panelItem.Click += (_, _) => _trayPanelService?.Show();
        menu.Items.Add(panelItem);
        menu.Items.Add(BuildOpenTrayItem(desktop));

        var backupAllItem = new NativeMenuItem(L("Tray.Backup.All", "Backup all projects"));
        backupAllItem.Click += (_, _) =>
        {
            BringWindowToFrontIfUserWants(desktop);
            AppViewModelInstance?.RequestBackupAllFromTray();
        };
        menu.Items.Add(backupAllItem);

        var snapshotAllItem = new NativeMenuItem(L("Tray.Snapshot.All", "Snapshot all projects"));
        snapshotAllItem.Click += async (_, _) =>
        {
            BringWindowToFrontIfUserWants(desktop);
            if (AppViewModelInstance is not null)
            {
                await AppViewModelInstance.TakeSnapshotAllFromTrayAsync();
            }
        };
        menu.Items.Add(snapshotAllItem);

        var openBackupsItem = new NativeMenuItem(L("Tray.Recent.OpenInApp", "Open in VaultSync"));
        openBackupsItem.Click += (_, _) =>
        {
            BringMainWindowToFront(desktop);
            AppViewModelInstance?.NavigateBackups?.Execute(null);
        };
        menu.Items.Add(openBackupsItem);

        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(BuildTraySettingsItem(desktop));
        menu.Items.Add(BuildQuitTrayItem(desktop));
    }

    private static void AddTrayHeader(NativeMenu menu)
    {
        string headerText = L("Tray.Header", "VaultSync");
        string? versionLabel = AppViewModelInstance?.CurrentVersionDisplay;
        if (!string.IsNullOrWhiteSpace(versionLabel))
        {
            headerText = $"{headerText} {versionLabel}";
        }
        menu.Items.Add(new NativeMenuItem(headerText) { IsEnabled = false });
    }

    private static List<BackupDestination> GetConfiguredDestinations(AppConfig cfg)
    {
        var configuredDestinations = new List<BackupDestination>();

        if (cfg.Backups.UseAdvancedDestinations && cfg.Backups.Destinations is { Count: > 0 })
        {
            configuredDestinations = [.. cfg.Backups.Destinations.Where(d => d.Active)];
        }
        else if (!string.IsNullOrWhiteSpace(cfg.Backups.BackupLocation))
        {
            configuredDestinations.Add(new BackupDestination
            {
                Alias       = "Primary",
                Path        = cfg.Backups.BackupLocation,
                Active      = true,
                PreMounted  = true,
                AutoMount   = false,
                AutoUnmount = false
            });
        }

        return configuredDestinations;
    }

    private static (string Title, string Status) GetDestinationStatus(
        IReadOnlyList<AppViewModel.DestinationProbeSummary> destinationSummaries,
        List<BackupDestination> configuredDestinations)
    {
        string destinationsTitle = L("Tray.Destinations.Title", "Destinations");
        string destinationsStatus = string.Empty;
        if (destinationSummaries.Count > 0)
        {
            int reachableCount = destinationSummaries.Count(d => d.Reachable);
            destinationsStatus = reachableCount == destinationSummaries.Count
                ? L("Tray.Destinations.Ready", "Ready")
                : L("Tray.Destinations.Unreachable", "Unreachable");
        }
        else if (configuredDestinations.Count > 0)
        {
            destinationsStatus = L("Tray.Destinations.Ready", "Ready");
        }
        else
        {
            destinationsStatus = L("Tray.Destinations.None", "No destinations configured");
        }

        return (destinationsTitle, destinationsStatus);
    }

    private static NativeMenuItem BuildOpenTrayItem(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var openItem = new NativeMenuItem(L("Tray.Open", "Open VaultSync"));
        openItem.Click += (_, _) =>
        {
            Window? window = desktop.MainWindow;
            if (window is null)
                return;

            // If the window was hidden (RunInBackground + X pressed), show it again.
            if (!window.IsVisible)
                window.Show();

            // If minimized, restore.
            if (window.WindowState == WindowState.Minimized)
                window.WindowState = WindowState.Normal;

            window.Activate();
        };

        return openItem;
    }

    private static NativeMenuItem BuildDestinationMenu(
        string destinationsTitle,
        IReadOnlyList<AppViewModel.DestinationProbeSummary> destinationSummaries,
        List<BackupDestination> configuredDestinations)
    {
        var destinationRootItem = new NativeMenuItem(destinationsTitle);
        var destinationMenu = new NativeMenu();

        if (destinationSummaries.Any())
            AddDestinationProbeItems(destinationMenu, destinationSummaries);
        else if (configuredDestinations.Any())
            AddConfiguredDestinationItems(destinationMenu, configuredDestinations);
        else
            destinationMenu.Items.Add(new NativeMenuItem(L("Tray.Destinations.None", "No destinations configured")) { IsEnabled = false });

        destinationRootItem.Menu = destinationMenu;
        return destinationRootItem;
    }

    private static void AddDestinationProbeItems(
        NativeMenu menu,
        IEnumerable<AppViewModel.DestinationProbeSummary> destinations)
    {
        foreach (AppViewModel.DestinationProbeSummary destination in destinations)
        {
            string status = destination.Reachable
                ? L("Tray.Destinations.Ready", "Ready")
                : L("Tray.Destinations.Unreachable", "Unreachable");
            string text = string.IsNullOrWhiteSpace(destination.Alias)
                ? $"{destination.Path} - {status}"
                : $"{destination.Alias} - {status}";
            menu.Items.Add(new NativeMenuItem(text) { IsEnabled = false });
        }
    }

    private static void AddConfiguredDestinationItems(
        NativeMenu menu,
        IEnumerable<BackupDestination> destinations)
    {
        foreach (BackupDestination destination in destinations)
        {
            string label = string.IsNullOrWhiteSpace(destination.Alias)
                ? destination.Path ?? string.Empty
                : destination.Alias;
            menu.Items.Add(new NativeMenuItem(label) { IsEnabled = false });
        }
    }

    private static NativeMenuItem BuildBackupMenu(
        IClassicDesktopStyleApplicationLifetime desktop,
        IReadOnlyList<AppViewModel.TrayProjectItem> backupProjects)
    {
        var backupRootItem = new NativeMenuItem(L("Tray.Backup.Title", "Backup"));
        var backupMenu = new NativeMenu();

        if (backupProjects.Any())
        {
            var backupAllItem = new NativeMenuItem(L("Tray.Backup.All", "Backup all projects"));
            backupAllItem.Click += (_, _) =>
            {
                BringWindowToFrontIfUserWants(desktop);
                AppViewModelInstance?.RequestBackupAllFromTray();
            };
            backupMenu.Items.Add(backupAllItem);
            backupMenu.Items.Add(new NativeMenuItemSeparator());

            foreach (AppViewModel.TrayProjectItem project in backupProjects)
            {
                string projectId = project.Id.ToString(CultureInfo.InvariantCulture);
                string projectName = project.Name;

                var projectBackupItem = new NativeMenuItem(projectName);
                projectBackupItem.Click += (_, _) =>
                {
                    BringWindowToFrontIfUserWants(desktop);
                    AppViewModelInstance?.RequestBackupProjectFromTray(projectId);
                };

                backupMenu.Items.Add(projectBackupItem);
            }
        }
        else
        {
            backupMenu.Items.Add(new NativeMenuItem(L("Tray.Common.NoProjects", "No projects available")) { IsEnabled = false });
        }

        backupRootItem.Menu = backupMenu;
        return backupRootItem;
    }

    private static NativeMenuItem BuildSnapshotMenu(
        IClassicDesktopStyleApplicationLifetime desktop,
        IReadOnlyList<AppViewModel.TrayProjectItem> snapshotProjects)
    {
        var snapshotRootItem = new NativeMenuItem(L("Tray.Snapshot.Title", "Snapshot"));
        var snapshotMenu = new NativeMenu();

        if (snapshotProjects.Any())
        {
            var snapshotAllItem = new NativeMenuItem(L("Tray.Snapshot.All", "Snapshot all projects"));
            snapshotAllItem.Click += async (_, _) =>
            {
                BringWindowToFrontIfUserWants(desktop);

                if (AppViewModelInstance is not null)
                {
                    await AppViewModelInstance.TakeSnapshotAllFromTrayAsync();
                }
            };
            snapshotMenu.Items.Add(snapshotAllItem);
            snapshotMenu.Items.Add(new NativeMenuItemSeparator());

            foreach (string projectName in snapshotProjects.Select(project => project.Name))
            {
                var projectSnapshotItem = new NativeMenuItem(projectName);
                projectSnapshotItem.Click += async (_, _) =>
                {
                    BringWindowToFrontIfUserWants(desktop);

                    if (AppViewModelInstance is not null)
                    {
                        await AppViewModelInstance.TakeSnapshotForProjectFromTrayAsync(projectName);
                    }
                };

                snapshotMenu.Items.Add(projectSnapshotItem);
            }
        }
        else
        {
            snapshotMenu.Items.Add(new NativeMenuItem(L("Tray.Common.NoProjects", "No projects available")) { IsEnabled = false });
        }

        snapshotRootItem.Menu = snapshotMenu;
        return snapshotRootItem;
    }

    private NativeMenuItem BuildRecentBackupsMenu(
        IClassicDesktopStyleApplicationLifetime desktop,
        IReadOnlyList<AppViewModel.TrayProjectBackups>? recentBackups)
    {
        var manageBackupsRoot = new NativeMenuItem(L("Tray.Recent.Title", "Recent backups"));
        var manageBackupsMenu = new NativeMenu();

        IReadOnlyList<AppViewModel.TrayProjectBackups> recentByProject = recentBackups
                              ?? AppViewModelInstance?.GetRecentBackupsForTray(MaxRecentBackupsPerProject)
                              ?? [];

        var latestOnlyToggle = new NativeMenuItem(L("Tray.Recent.LatestOnly", "Show only latest per project"))
        {
            IsChecked = _trayRecentLatestOnly
        };
        latestOnlyToggle.Click += (_, _) =>
        {
            ToggleRecentBackupsLatestOnly();
            RefreshTrayMenu();
        };
        manageBackupsMenu.Items.Add(latestOnlyToggle);
        manageBackupsMenu.Items.Add(new NativeMenuItemSeparator());

        bool anyBackups = false;
        foreach (AppViewModel.TrayProjectBackups project in recentByProject)
        {
            if (!project.Backups.Any())
                continue;

            anyBackups = true;

            var projectMenuItem = new NativeMenuItem(project.ProjectName);
            var projectMenu = new NativeMenu();

            IEnumerable<AppViewModel.TrayBackupItem> backupsToShow = _trayRecentLatestOnly
                ? project.Backups.Take(1)
                : project.Backups;

            foreach (AppViewModel.TrayBackupItem? backup in backupsToShow)
            {
                var backupItem = new NativeMenuItem(backup.Label);
                var recentBackupMenu = new NativeMenu();
                string keepLabel = backup.IsProtected ? L("Tray.Recent.Unkeep", "Unkeep") : L("Tray.Recent.Keep", "Keep");
                var keepItem = new NativeMenuItem(keepLabel);
                keepItem.Click += (_, _) => AppViewModelInstance?.ToggleBackupProtectionFromTray(backup.Id);

                var deleteItem = new NativeMenuItem(L("Tray.Recent.Delete", "Delete"));
                deleteItem.Click += (_, _) => AppViewModelInstance?.DeleteBackupFromTray(backup.Id);

                var openFolderItem = new NativeMenuItem(L("Tray.Recent.OpenFolder", "Open folder"));
                openFolderItem.Click += (_, _) => AppViewModelInstance?.OpenBackupFolderFromTray(backup.Id);

                var viewInAppItem = new NativeMenuItem(L("Tray.Recent.ViewInApp", "View in VaultSync"));
                viewInAppItem.Click += (_, _) => AppViewModelInstance?.ShowBackupInAppFromTray(backup.ProjectId);

                recentBackupMenu.Items.Add(openFolderItem);
                recentBackupMenu.Items.Add(viewInAppItem);
                recentBackupMenu.Items.Add(new NativeMenuItemSeparator());
                recentBackupMenu.Items.Add(keepItem);
                recentBackupMenu.Items.Add(deleteItem);

                backupItem.Menu = recentBackupMenu;
                projectMenu.Items.Add(backupItem);
            }

            projectMenuItem.Menu = projectMenu;
            manageBackupsMenu.Items.Add(projectMenuItem);
            manageBackupsMenu.Items.Add(new NativeMenuItemSeparator());
        }

        if (anyBackups)
        {
            // Trim trailing separator after the last project.
            if (manageBackupsMenu.Items.LastOrDefault() is NativeMenuItemSeparator)
                manageBackupsMenu.Items.RemoveAt(manageBackupsMenu.Items.Count - 1);
            manageBackupsMenu.Items.Add(new NativeMenuItemSeparator());

            var openBackups = new NativeMenuItem(L("Tray.Recent.OpenInApp", "Open in VaultSync"));
            openBackups.Click += (_, _) =>
            {
                BringMainWindowToFront(desktop);
                AppViewModelInstance?.NavigateBackups?.Execute(null);
            };
            manageBackupsMenu.Items.Add(openBackups);
        }
        else
        {
            manageBackupsMenu.Items.Add(new NativeMenuItem(L("Tray.Recent.None", "No backups yet")) { IsEnabled = false });
        }

        manageBackupsRoot.Menu = manageBackupsMenu;
        return manageBackupsRoot;
    }

    private static NativeMenuItem BuildTraySettingsItem(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var settingsItem = new NativeMenuItem(L("Nav.Settings", "Settings"));
        settingsItem.Click += (_, _) =>
        {
            BringMainWindowToFront(desktop);
            AppViewModelInstance?.NavigateSettings?.Execute(null);
        };
        return settingsItem;
    }

    private static NativeMenuItem BuildQuitTrayItem(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var quitItem = new NativeMenuItem(L("Tray.Quit", "Quit VaultSync"));
        quitItem.Click += (_, _) =>
        {
            // Tell the window we're intentionally shutting down so it doesn't hijack the close.
            DiagnosticsLogger.RecordWithStack("Quit tray menu clicked.");
            IsShuttingDown = true;
            desktop.Shutdown();
        };
        return quitItem;
    }

    /// <summary>
    /// Global crash/exception hooks that log anonymised details before the process exits.
    /// </summary>
    private static void WireGlobalExceptionHandlers()
    {
        try
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                if (ex is not null)
                {
                    DiagnosticsLogger.RecordException("Global unhandled exception", ex, includeStack: true);
                    Telemetry.Log("app_crash", b => b
                        .WithException(ex)
                        .WithCode(TelemetrySourceCode, "unhandled"));
                }
                else
                {
                    DiagnosticsLogger.Record("Global unhandled exception: non-Exception object.");
                    Telemetry.Log("app_crash", b => b
                        .WithCode(TelemetrySourceCode, "unhandled")
                        .WithCode("detail", "non_exception"));
                }
            };

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                try
                {
                    if (ExpectedDesktopNoise.IsExpectedUnobservedTaskException(e.Exception))
                        return;

                    DiagnosticsLogger.RecordException("Global unobserved task exception", e.Exception, includeStack: true);
                    ProductDiagnostics.Record(VaultSync.Core.Models.DiagnosticOperation.BackgroundTask, VaultSync.Core.Models.DiagnosticOutcome.Failed, e.Exception);
                    Telemetry.Log("app_crash", b => b
                        .WithException(e.Exception)
                        .WithCode(TelemetrySourceCode, "unobserved_task"));
                }
                catch
                {
                    // ignore
                }
                finally
                {
                    e.SetObserved();
                }
            };
        }
        catch
        {
            // Swallow to avoid startup failures; telemetry must never break the app.
        }
    }

    /// <summary>
    /// Lifecycle breadcrumbs for start/exit to correlate crash sessions.
    /// </summary>
    private static void WireLifecycleBreadcrumbs(IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            Telemetry.SetSessionId(Guid.NewGuid());

            Telemetry.Log("app_start");

            desktop.Exit += (_, _) =>
            {
                DiagnosticsLogger.Record($"Desktop exit event. IsShuttingDown={IsShuttingDown}, IsCrashing={IsCrashing}.");
                StopUiWatchdog();
                _instance?.DestroyTrayIcon();
                CleanupAllEncryptedOpenTempFolders();
                Telemetry.Log("app_exit", b => b.WithCode(TelemetrySourceCode, "desktop_exit"));
                DiagnosticsLogger.Shutdown();
            };

            desktop.ShutdownRequested += (_, e) =>
            {
                DiagnosticsLogger.Record($"Desktop shutdown requested. Cancel={e.Cancel}, IsShuttingDown={IsShuttingDown}, IsCrashing={IsCrashing}.");
                MarkShuttingDown();
                _instance?.DestroyTrayIcon();
            };

            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                DiagnosticsLogger.Record($"ProcessExit event. IsShuttingDown={IsShuttingDown}, IsCrashing={IsCrashing}.");
                StopUiWatchdog();
                CleanupAllEncryptedOpenTempFolders();
                Telemetry.Log("app_exit", b => b.WithCode(TelemetrySourceCode, "process_exit"));
                DiagnosticsLogger.Shutdown();
            };
        }
        catch
        {
            // Never throw from telemetry wiring.
        }
    }

    private static NativeMenuItem? BuildDriveHealthItem()
    {
        try
        {
            AppConfig cfg        = AppViewModelInstance?.GetConfigSnapshot() ?? ConfigStore.GetSnapshot();
            string backupRoot = cfg.Backups.BackupLocation ?? string.Empty;
            string driveLabel = FormatDriveLabel(backupRoot);
            if (_cachedDriveHealthIsNetwork)
            {
                return null;
            }
            if (_cachedDriveHealthLabel == DefaultDriveHealthLabel)
            {
                _cachedDriveHealthLabel = L("Tray.Health.DefaultLabel", DefaultDriveHealthLabel);
            }

            string healthTitle = L("Tray.Health.Title", "Storage health");
            if (!string.IsNullOrWhiteSpace(backupRoot) && !string.IsNullOrWhiteSpace(driveLabel))
            {
                healthTitle = $"{healthTitle} ({driveLabel})";
            }
            var healthMenu = new NativeMenuItem(healthTitle);
            var statusMenu = new NativeMenu();

            string statusLabel = string.IsNullOrWhiteSpace(backupRoot)
                ? L("Tray.Health.NoPath", "Backup path not set")
                : _cachedDriveHealthLabel;

            statusMenu.Items.Add(new NativeMenuItem(statusLabel) { IsEnabled = false });
            statusMenu.Items.Add(new NativeMenuItemSeparator());

            var recheck = new NativeMenuItem(L("Tray.Health.Recheck", "Recheck now"));
            recheck.Click += async (_, _) => await RecheckDriveHealthAsync();
            statusMenu.Items.Add(recheck);

            healthMenu.Menu = statusMenu;
            return healthMenu;
        }
        catch
        {
            return new NativeMenuItem(L("Tray.Health.Unavailable", "Storage health: unavailable")) { IsEnabled = false };
        }
    }

    public void RefreshTrayMenu()
    {
        _ = RefreshTrayMenuAsync();
    }

    public async Task RefreshTrayMenuAsync()
    {
        if (_trayIcon is null ||
            ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;

        DateTime now = DateTime.UtcNow;
        if (ShouldSkipTrayMenuRefresh(now))
            return;

        if (Interlocked.Exchange(ref _trayMenuRefreshInFlight, 1) == 1)
        {
            Interlocked.Exchange(ref _trayMenuRefreshQueued, 1);
            return;
        }

        _lastTrayMenuRefreshUtc = now;
        try
        {
            var trayResult = await Task.Run(BuildTrayMenuData);
            Dispatcher.UIThread.Post(() => ApplyTrayMenuRefresh(desktop, trayResult));
        }
        catch (Exception ex)
        {
            RecordTrayMenuRefreshFailure(ex);
            CompleteTrayMenuRefresh();
        }
    }

    private bool ShouldSkipTrayMenuRefresh(DateTime now)
    {
        return now - _lastTrayMenuRefreshUtc < GetTrayMenuRefreshInterval() ||
               OperatingSystem.IsMacOS() && now < _trayMenuSuppressUntilUtc ||
               _trayMenuRefreshFailureCount >= 3 &&
               now - _lastTrayMenuRefreshFailureUtc < TimeSpan.FromSeconds(10);
    }

    private static TimeSpan GetTrayMenuRefreshInterval() =>
        OperatingSystem.IsMacOS() ? TimeSpan.FromSeconds(2) : TimeSpan.FromSeconds(1);

    private static (IReadOnlyList<AppViewModel.TrayProjectBackups> Recent,
        IReadOnlyList<AppViewModel.TrayProjectItem> Projects,
        string Signature,
        string PolicySummary) BuildTrayMenuData()
    {
        AppViewModel? viewModel = AppViewModelInstance;
        IReadOnlyList<AppViewModel.TrayProjectBackups> recent =
            viewModel?.GetRecentBackupsForTray(MaxRecentBackupsPerProject) ?? [];
        IReadOnlyList<AppViewModel.DestinationProbeSummary> destinations =
            viewModel?.GetDestinationProbeSummaries() ?? [];
        IReadOnlyList<AppViewModel.TrayProjectItem> projects = viewModel?.GetProjectsForTray() ?? [];
        string policySummary = viewModel?.GetBackupPolicyTraySummary() ?? string.Empty;
        string policySignature = viewModel?.GetBackupPolicySignatureForTray() ?? string.Empty;
        string signature = BuildTrayMenuSignature(
            recent,
            destinations,
            projects,
            policySignature,
            policySummary);
        return (recent, projects, signature, policySummary);
    }

    private void ApplyTrayMenuRefresh(
        IClassicDesktopStyleApplicationLifetime desktop,
        (IReadOnlyList<AppViewModel.TrayProjectBackups> Recent,
            IReadOnlyList<AppViewModel.TrayProjectItem> Projects,
            string Signature,
            string PolicySummary) result)
    {
        try
        {
            if (_trayIcon is null || IsShuttingDown ||
                _trayMenuSignature == result.Signature && _trayMenu is not null)
                return;

            NativeMenu targetMenu = OperatingSystem.IsMacOS()
                ? new NativeMenu()
                : _trayMenu ?? new NativeMenu();
            PopulateTrayMenu(targetMenu, desktop, result.Recent, result.PolicySummary, result.Projects);
            _trayMenu = targetMenu;
            if (OperatingSystem.IsMacOS() || _trayIcon.Menu is null)
                _trayIcon.Menu = targetMenu;

            _trayMenuSignature = result.Signature;
            _trayMenuRefreshFailureCount = 0;
        }
        catch (Exception ex)
        {
            RecordTrayMenuRefreshFailure(ex);
        }
        finally
        {
            CompleteTrayMenuRefresh();
        }
    }

    private void RecordTrayMenuRefreshFailure(Exception ex)
    {
        if (OperatingSystem.IsMacOS() &&
            ex.Message.Contains("menu being updated does not match", StringComparison.OrdinalIgnoreCase))
            _trayMenuSuppressUntilUtc = DateTime.UtcNow.AddSeconds(10);

        Console.WriteLine($"[Tray] Failed to refresh tray menu: {ex.Message}");
        _trayMenuRefreshFailureCount++;
        _lastTrayMenuRefreshFailureUtc = DateTime.UtcNow;
    }

    private void CompleteTrayMenuRefresh()
    {
        bool refreshQueued = ReleaseTrayMenuRefreshGate(
            ref _trayMenuRefreshInFlight,
            ref _trayMenuRefreshQueued);
        if (IsShuttingDown || !refreshQueued)
            return;

        _ = Task.Run(async () =>
        {
            await Task.Delay(GetTrayMenuRefreshInterval()).ConfigureAwait(false);
            await RefreshTrayMenuAsync().ConfigureAwait(false);
        });
    }

    internal static bool ReleaseTrayMenuRefreshGate(ref int inFlight, ref int queued)
    {
        Interlocked.Exchange(ref inFlight, 0);
        return Interlocked.Exchange(ref queued, 0) == 1;
    }

    private static string BuildTrayMenuSignature(
        IReadOnlyList<AppViewModel.TrayProjectBackups> recent,
        IReadOnlyList<AppViewModel.DestinationProbeSummary> destinations,
        IReadOnlyList<AppViewModel.TrayProjectItem> projects,
        string policySignature,
        string policySummary)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(_trayRecentLatestOnly ? "latest=1;" : "latest=0;");
        sb.Append(_cachedDriveHealthStatus).Append(';')
          .Append(_cachedDriveHealthLabel).Append(';')
          .Append(_cachedDriveHealthIsNetwork).Append(';')
          .Append(policySignature ?? string.Empty).Append(';')
          .Append(policySummary ?? string.Empty).Append(';');

        foreach (AppViewModel.DestinationProbeSummary? dest in destinations.OrderBy(d => d.Id, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append(dest.Id).Append('|')
              .Append(dest.Reachable).Append('|')
              .Append(dest.LastChecked.ToString("O")).Append(';');
        }

        foreach (AppViewModel.TrayProjectItem project in projects)
        {
            sb.Append("project=")
              .Append(project.Id).Append('|')
              .Append(project.Name).Append(';');
        }

        foreach (AppViewModel.TrayProjectBackups project in recent)
        {
            sb.Append(project.ProjectId).Append('|').Append(project.ProjectName).Append(';');
            foreach (AppViewModel.TrayBackupItem backup in project.Backups)
            {
                sb.Append(backup.Id).Append('|')
                  .Append(backup.Label).Append('|')
                  .Append(backup.IsProtected).Append('|')
                  .Append(backup.ProjectId).Append(';');
            }
        }

        return sb.ToString();
    }


    private static void BringWindowToFrontIfUserWants(IClassicDesktopStyleApplicationLifetime desktop)
    {
        Window? window = desktop.MainWindow;
        if (window is null)
            return;

        AppConfig config = ConfigStore.GetSnapshot();
        if (config.Behavior?.ShowWindowOnTrayActions != true)
            return;

        if (!window.IsVisible)
            window.Show();

        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        window.Activate();
    }

    public static void ActivateMainWindowFromSignal()
    {
        ActivateFromSignal("activate");
    }

    public static void ActivateFromSignal(string? payload)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;

        string payloadKind = payload is { Length: > 0 } && payload.StartsWith("open-vse|", StringComparison.Ordinal)
            ? "open-vse"
            : "activate";
        DiagnosticsLogger.Record($"Activation signal received; payloadKind='{payloadKind}'.");
        Dispatcher.UIThread.Post(async () =>
        {
            BringMainWindowToFront(desktop);
            await HandleActivationPayloadAsync(desktop, payload).ConfigureAwait(false);
        });
    }

    private static async Task HandleInitialActivationArgsAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        string[] args = desktop.Args ?? [];
        if (args.Length == 0)
            return;

        string? encryptedArchivePath = args.FirstOrDefault(IsEncryptedArchivePath);
        if (string.IsNullOrWhiteSpace(encryptedArchivePath))
            return;

        await HandleEncryptedArchiveOpenRequestAsync(desktop, encryptedArchivePath).ConfigureAwait(false);
    }

    private static async Task HandleActivationPayloadAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload) || string.Equals(payload, "activate", StringComparison.OrdinalIgnoreCase))
            return;

        if (!payload.StartsWith("open-vse|", StringComparison.Ordinal))
            return;

        string encodedPath = payload["open-vse|".Length..];
        if (string.IsNullOrWhiteSpace(encodedPath))
            return;

        string archivePath;
        try
        {
            archivePath = Encoding.UTF8.GetString(Convert.FromBase64String(encodedPath));
        }
        catch
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(archivePath))
            await HandleEncryptedArchiveOpenRequestAsync(desktop, archivePath).ConfigureAwait(false);
    }

    private static async Task HandleEncryptedArchiveOpenRequestAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        string archivePath)
    {
        if (Interlocked.Exchange(ref _encryptedOpenInFlight, 1) == 1)
            return;

        try
        {
        if (!File.Exists(archivePath))
        {
            await ShowInfoDialogAsync(
                desktop,
                L(OpenEncryptedTitleKey, OpenEncryptedTitleFallback),
                Lf("Backups.OpenEncrypted.MissingFile", "The selected encrypted backup was not found: {0}", archivePath))
                .ConfigureAwait(false);
            return;
        }

        while (true)
        {
                (bool Confirmed, string Password) prompt = await PromptEncryptedArchivePasswordAsync(desktop, archivePath).ConfigureAwait(false);
            if (!prompt.Confirmed)
                return;

            if (string.IsNullOrWhiteSpace(prompt.Password))
            {
                await ShowInfoDialogAsync(
                    desktop,
                    L(OpenEncryptedTitleKey, OpenEncryptedTitleFallback),
                    L("Backups.Restore.EncryptedPasswordRequired", "A password is required to restore encrypted backups."))
                    .ConfigureAwait(false);
                continue;
            }

            try
            {
                    string extractedDir = await Task.Run(() => ExtractEncryptedArchive(archivePath, prompt.Password)).ConfigureAwait(false);
                SystemFileLauncher.OpenPath(extractedDir);
                ScheduleEncryptedOpenTempCleanup(extractedDir);
                return;
            }
            catch (Exception ex) when (string.Equals(ex.Message, BackupArchiveCryptoService.InvalidPasswordOrCorruptedMessage, StringComparison.Ordinal))
            {
                await ShowInfoDialogAsync(
                    desktop,
                    L(OpenEncryptedTitleKey, OpenEncryptedTitleFallback),
                    L("Backups.Status.RestoreWrongPassword", "Restore failed: invalid password or encrypted backup is corrupted."))
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await ShowInfoDialogAsync(
                    desktop,
                    L(OpenEncryptedTitleKey, OpenEncryptedTitleFallback),
                    ex.Message)
                    .ConfigureAwait(false);
                return;
            }
        }
        }
        finally
        {
            Interlocked.Exchange(ref _encryptedOpenInFlight, 0);
        }
    }

    private static async Task<(bool Confirmed, string Password)> PromptEncryptedArchivePasswordAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        string archivePath)
    {
        Window? owner = desktop.MainWindow;
        if (owner is null)
            return (false, string.Empty);

        var tcs = new TaskCompletionSource<(bool Confirmed, string Password)>();
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var title = new TextBlock
            {
                Text = L("Backups.Restore.EncryptedPasswordTitle", "Encrypted backup password"),
                FontSize = 18,
                FontWeight = FontWeight.SemiBold
            };

            var prompt = new TextBlock
            {
                Text = Lf("Backups.OpenEncrypted.PasswordPrompt", "Enter the password to open '{0}'.", Path.GetFileName(archivePath)),
                TextWrapping = TextWrapping.Wrap
            };

            var passwordLabel = new TextBlock
            {
                Text = L("Backups.Restore.EncryptedPasswordLabel", "Password"),
                FontWeight = FontWeight.SemiBold,
                Margin = new Thickness(0, 6, 0, 0)
            };

            var passwordBox = new TextBox
            {
                Width = 320,
                PasswordChar = '●'
            };

            var buttonRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 10
            };

            var cancelButton = new Button
            {
                Content = L("Common.Cancel", "Cancel"),
                MinWidth = 120
            };
            cancelButton.Classes.Add("action-ghost");

            var openButton = new Button
            {
                Content = L("Common.Open", "Open"),
                MinWidth = 140
            };
            openButton.Classes.Add("action-primary");

            Window? window = null;
            bool confirmed = false;
            cancelButton.Click += (_, _) => window?.Close();
            openButton.Click += (_, _) =>
            {
                confirmed = true;
                window?.Close();
            };

            buttonRow.Children.Add(cancelButton);
            buttonRow.Children.Add(openButton);

            var content = new StackPanel { Spacing = 10 };
            content.Children.Add(title);
            content.Children.Add(prompt);
            content.Children.Add(passwordLabel);
            content.Children.Add(passwordBox);
            content.Children.Add(buttonRow);

            var card = new Border
            {
                Padding = new Thickness(18),
                Margin = new Thickness(16)
            };
            card.Classes.Add("card");
            card.Child = content;

            window = new Window
            {
                Title = L(OpenEncryptedTitleKey, OpenEncryptedTitleFallback),
                Content = card,
                CanResize = false,
                Width = 540,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Icon = owner.Icon
            };

            await window.ShowDialog(owner);
            tcs.TrySetResult((confirmed, passwordBox.Text ?? string.Empty));
        });

        return await tcs.Task.ConfigureAwait(false);
    }

    private static async Task ShowInfoDialogAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        string title,
        string message)
    {
        Window? owner = desktop.MainWindow;
        if (owner is null)
            return;

        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var messageBlock = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };

            var okButton = new Button
            {
                Content = L("Common.Ok", "OK"),
                MinWidth = 120,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            okButton.Classes.Add("action-primary");

            Window? window = null;
            okButton.Click += (_, _) => window?.Close();

            var stack = new StackPanel { Spacing = 10 };
            stack.Children.Add(messageBlock);
            stack.Children.Add(okButton);

            var card = new Border
            {
                Padding = new Thickness(18),
                Margin = new Thickness(16)
            };
            card.Classes.Add("card");
            card.Child = stack;

            window = new Window
            {
                Title = title,
                Content = card,
                CanResize = false,
                Width = 520,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Icon = owner.Icon
            };

            await window.ShowDialog(owner);
        });
    }

    private static string ExtractEncryptedArchive(string archivePath, string password)
    {
        string sourceArchivePath = archivePath;
        string? sourceDir = Path.GetDirectoryName(archivePath);
        if (string.IsNullOrWhiteSpace(sourceDir))
            throw new InvalidOperationException("Unable to resolve archive source directory.");

        string? copiedSourceRoot = null;
        if (!string.Equals(Path.GetFileName(archivePath), BackupArchiveCryptoService.EncryptedArchiveFileName, StringComparison.OrdinalIgnoreCase))
        {
            copiedSourceRoot = Path.Combine(Path.GetTempPath(), $"vaultsync-open-src-{Guid.NewGuid():N}");
            Directory.CreateDirectory(copiedSourceRoot);
            string copiedSourcePath = Path.Combine(copiedSourceRoot, BackupArchiveCryptoService.EncryptedArchiveFileName);
            File.Copy(archivePath, copiedSourcePath, overwrite: true);
            sourceArchivePath = copiedSourcePath;
            sourceDir = copiedSourceRoot;
        }

        string stagingRoot = Path.Combine(Path.GetTempPath(), $"vaultsync-open-{Guid.NewGuid():N}");
        string stagingArchive = Path.Combine(stagingRoot, BackupArchiveCryptoService.PlainArchiveFileName);
        string extractDir = Path.Combine(stagingRoot, "content");

        try
        {
            EncryptedOpenWorkspaceManager.RegisterOwnedWorkspace(stagingRoot);
            Directory.CreateDirectory(extractDir);
            if (!File.Exists(sourceArchivePath))
                throw new FileNotFoundException("Encrypted backup archive not found.", sourceArchivePath);

            BackupArchiveCryptoService.DecryptArchiveToPlainZip(sourceDir, password, stagingArchive);
            SafeZipExtractor.ExtractToDirectory(stagingArchive, extractDir, overwriteFiles: true);
            return extractDir;
        }
        catch
        {
            TryDeleteEncryptedOpenWorkspace(stagingRoot);
            throw;
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(copiedSourceRoot) && Directory.Exists(copiedSourceRoot))
                TryDeleteTemporaryDirectory(copiedSourceRoot, "encrypted archive source copy");
        }
    }

    private static void TryDeleteEncryptedOpenWorkspace(string path)
    {
        if (TryDeleteTemporaryDirectory(path, "encrypted-open workspace"))
            EncryptedOpenWorkspaceManager.ForgetOwnedWorkspace(path);
    }

    private static bool TryDeleteTemporaryDirectory(string path, string description)
    {
        if (!Directory.Exists(path))
            return true;

        try
        {
            Directory.Delete(path, recursive: true);
            return true;
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.RecordException($"Failed to remove {description}", ex, includeStack: false);
            return false;
        }
    }

    private static void CleanupStaleEncryptedOpenTempFolders()
    {
        try
        {
            EncryptedOpenWorkspaceManager.CleanupStaleWorkspaces(
                Path.GetTempPath(),
                DateTime.UtcNow,
                EncryptedOpenTempRetention);
        }
        catch
        {
            // Best effort cleanup only.
        }
    }

    private static void CleanupAllEncryptedOpenTempFolders()
    {
        try
        {
            EncryptedOpenWorkspaceManager.CleanupOwnedWorkspaces();
        }
        catch
        {
            // Best effort cleanup only.
        }
    }

    private static void ScheduleEncryptedOpenTempCleanup(string extractedDir)
    {
        string? stagingRoot = ResolveEncryptedOpenStagingRoot(extractedDir);
        if (string.IsNullOrWhiteSpace(stagingRoot))
            return;
        TimeSpan delay = GetEncryptedOpenAutoCleanupDelay();

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay).ConfigureAwait(false);
                if (Directory.Exists(stagingRoot))
                    Directory.Delete(stagingRoot, recursive: true);
                EncryptedOpenWorkspaceManager.ForgetOwnedWorkspace(stagingRoot);
            }
            catch
            {
                // Best effort cleanup only.
            }
        });
    }

    private static string? ResolveEncryptedOpenStagingRoot(string extractedDir)
        => EncryptedOpenWorkspaceManager.ResolveWorkspaceRoot(extractedDir);

    private static TimeSpan GetEncryptedOpenAutoCleanupDelay()
    {
        try
        {
            AppConfig cfg = ConfigStore.GetSnapshot();
            int minutes = Math.Clamp(
                cfg?.Backups?.Encryption?.OpenUnlockTimeoutMinutes ?? DefaultEncryptedOpenTimeoutMinutes,
                1,
                240);
            return TimeSpan.FromMinutes(minutes);
        }
        catch
        {
            return TimeSpan.FromMinutes(DefaultEncryptedOpenTimeoutMinutes);
        }
    }

    private static bool IsEncryptedArchivePath(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (value.StartsWith('-'))
            return false;

        return value.EndsWith(".vse", StringComparison.OrdinalIgnoreCase);
    }

    private static void BringMainWindowToFront(IClassicDesktopStyleApplicationLifetime desktop)
    {
        Window? window = desktop.MainWindow;
        if (window is null)
            return;

        if (!window.IsVisible)
            window.Show();

        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        window.Activate();
    }

    private static ISystemNotificationService? CreateSystemNotificationService()
    {
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                // macOS Notification Center implementation.
                return new MacSystemNotificationService();
            }

            if (OperatingSystem.IsWindows())
            {
                // Windows toast/notification implementation.
                return new WindowsSystemNotificationService();
            }

            if (OperatingSystem.IsLinux())
            {
                // Linux desktop notification implementation via notify-send/libnotify.
                return new LinuxSystemNotificationService();
            }
        }
        catch (Exception ex)
        {
            DiagnosticsLogger.Record($"System notification service unavailable: {ex.GetType().Name} - {ex.Message}");
        }

        // On unsupported platforms (or on failure), return null
        // so the caller can fall back to a stub implementation.
        return null;
    }

    private static void ApplyThemeFromConfig()
    {
        AppConfig config = ConfigStore.GetSnapshot();
        ThemeManager.ApplyAppearance(config.Appearance);
        ThemeManager.ApplyCompactLayout(config.Appearance.CompactLayout);
    }

    public static void ApplyTheme(string themeOption)
    {
        AppConfig config = ConfigStore.Load();
        config.Appearance.Theme = themeOption;
        ThemeManager.ApplyAppearance(config.Appearance);
        ConfigStore.Save(config);
    }

    private static string FormatDriveLabel(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return L("DriveHealth.UnknownDrive", "drive");

        try
        {
            string? root = Path.GetPathRoot(path);
            if (!string.IsNullOrWhiteSpace(root))
            {
                return root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
        }
        catch
        {
            // ignore and fall back
        }

        // UNC paths: try to take \\server\share
        if (path.StartsWith("\\\\") || path.StartsWith("//"))
        {
            string[] parts = path.Trim('\\', '/').Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"\\\\{parts[0]}\\{parts[1]}";
        }

        return path;
    }

    private static string DescribeHealth(DriveHealthResult health, string driveLabel)
    {
        return health.Status switch
        {
            DriveHealthStatus.Healthy => Lf("DriveHealth.OkMessage", "Storage health ({0}): OK ({1})", driveLabel, health.Message),
            DriveHealthStatus.Warning => Lf("DriveHealth.WarningMessage", "Drive health warning on {0}: {1}.", driveLabel, health.Message),
            DriveHealthStatus.Failing => Lf("DriveHealth.FailingMessage", "Storage health failing ({0}): {1}", driveLabel, health.Message),
            _ => Lf("DriveHealth.GenericMessage", "Storage health ({0}): {1}", driveLabel, health.Message)
        };
    }

    private static async Task RecheckDriveHealthAsync()
    {
        try
        {
            var result = await Task.Run(() =>
            {
                AppConfig cfg = AppViewModelInstance?.GetConfigSnapshot() ?? ConfigStore.GetSnapshot();
                string backupRoot = cfg.Backups.BackupRoot ?? string.Empty;
                string driveLabel = FormatDriveLabel(backupRoot);

                if (string.IsNullOrWhiteSpace(backupRoot))
                {
                    return new DriveHealthNotificationResult(
                        Message: L("Tray.Health.NoPathDetail", "Backup path not set. Set a backup location to check drive health."),
                        Severity: NotificationSeverity.Warning,
                        HealthStatus: _cachedDriveHealthStatus,
                        IsNetwork: _cachedDriveHealthIsNetwork,
                        RefreshTray: false);
                }

                DriveHealthResult health = new DriveHealthService().CheckPath(backupRoot);
                NotificationSeverity severity = health.Status switch
                {
                    DriveHealthStatus.Failing => NotificationSeverity.Error,
                    DriveHealthStatus.Warning => NotificationSeverity.Warning,
                    _ => NotificationSeverity.Info
                };

                return new DriveHealthNotificationResult(
                    Message: DescribeHealth(health, driveLabel),
                    Severity: severity,
                    HealthStatus: health.Status,
                    IsNetwork: IsNetworkHealthResult(health),
                    RefreshTray: true);
            }).ConfigureAwait(false);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _cachedDriveHealthLabel = result.Message;
                _cachedDriveHealthStatus = result.HealthStatus;
                _cachedDriveHealthIsNetwork = result.IsNetwork;

                GlobalNotificationCenter.Instance.Show(result.Message, result.Severity, L("Tray.Health.Title", "Storage health"));

                if (result.RefreshTray)
                {
                    _instance?.RefreshTrayMenu();
                }
            });
        }
        catch
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                GlobalNotificationCenter.Instance.Show(
                    L("Tray.Health.Error", "Unable to check drive health."),
                    NotificationSeverity.Warning,
                    L("Tray.Health.Title", "Storage health"));
            });
        }
    }

    private sealed record DriveHealthNotificationResult(
        string Message,
        NotificationSeverity Severity,
        DriveHealthStatus HealthStatus,
        bool IsNetwork,
        bool RefreshTray);

    private static bool IsNetworkHealthResult(DriveHealthResult health)
    {
        string id = health.DriveId ?? string.Empty;
        if (id.StartsWith("//", StringComparison.OrdinalIgnoreCase))
            return true;
        if (id.Contains("://", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!id.StartsWith("/dev/", StringComparison.OrdinalIgnoreCase) && id.Contains(':'))
            return true;

        string path = health.Path ?? string.Empty;
        return path.StartsWith("smb://", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("nfs://", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(@"\\", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("//", StringComparison.OrdinalIgnoreCase);
    }
}

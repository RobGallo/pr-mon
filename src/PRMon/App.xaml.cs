using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PRMon.Services;
using Application = System.Windows.Application;

namespace PRMon;

public partial class App : Application
{
    private IHost? _host;
    private TrayIconManager? _trayIcon;

    public IServiceProvider Services { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Build the host with all services
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                // Core services
                services.AddSingleton<GitHubAuthService>();
                services.AddSingleton<GitHubPrService>();
                services.AddSingleton<PrLifecycleClassifier>();
                services.AddSingleton<StateService>();
                services.AddSingleton<NotificationService>();
                services.AddSingleton<MonitorViewModel>();

                // Background monitor
                services.AddSingleton<PrMonitorBackgroundService>();
                services.AddHostedService(sp => sp.GetRequiredService<PrMonitorBackgroundService>());

                // WPF Blazor
                services.AddWpfBlazorWebView();
            })
            .ConfigureLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Information);
            })
            .Build();

        Services = _host.Services;

        // Start hosted services (including the background monitor)
        await _host.StartAsync();

        // Run authentication
        await InitializeAuthAsync();

        // Show the main window
        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();

        // Set up the system tray icon
        var viewModel = Services.GetRequiredService<MonitorViewModel>();
        _trayIcon = new TrayIconManager(mainWindow, viewModel);
    }

    private async Task InitializeAuthAsync()
    {
        var authService = Services.GetRequiredService<GitHubAuthService>();
        var githubPrService = Services.GetRequiredService<GitHubPrService>();
        var viewModel = Services.GetRequiredService<MonitorViewModel>();
        var stateService = Services.GetRequiredService<StateService>();

        var result = await authService.GetTokenAsync();
        if (!result.IsSuccess)
        {
            viewModel.SetError(result.ErrorMessage!);
            return;
        }

        githubPrService.Configure(result.Token!);

        // Validate token and get user info
        var client = new Octokit.GitHubClient(new Octokit.ProductHeaderValue("PRMon"))
        {
            Credentials = new Octokit.Credentials(result.Token!)
        };

        var scopeError = await authService.ValidateScopesAsync(client);
        if (scopeError is not null)
        {
            viewModel.SetError(scopeError);
            return;
        }

        await githubPrService.InitializeUserAsync();

        viewModel.IsAuthenticated = true;
        viewModel.CurrentUser = githubPrService.CurrentUserLogin;

        // Load previously selected repo
        var settings = await stateService.LoadSettingsAsync();
        viewModel.SelectedRepo = settings.SelectedRepoFullName;
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();

        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(5));
            _host.Dispose();
        }

        base.OnExit(e);
    }
}


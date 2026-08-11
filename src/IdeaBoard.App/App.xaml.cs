using System.Diagnostics.CodeAnalysis;
using Uno.Resizetizer;

namespace IdeaBoard.App;

public partial class App : XamlApplication
{
    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        this.InitializeComponent();
    }

    protected Window? MainWindow { get; private set; }
    protected IHost? Host { get; private set; }

    [SuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "Uno.Extensions APIs are used in a way that is safe for trimming in this template context.")]
    protected async override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var builder = this.CreateBuilder(args)
            // Add navigation support for toolkit controls such as TabBar and NavigationView
            .UseToolkitNavigation()
            .Configure(host => host
#if DEBUG
                // Switch to Development environment when running in DEBUG
                .UseEnvironment(Environments.Development)
#endif
                .UseLogging(configure: (context, logBuilder) =>
                {
                    // Configure log levels for different categories of logging
                    logBuilder
                        .SetMinimumLevel(
                            context.HostingEnvironment.IsDevelopment() ?
                                LogLevel.Information :
                                LogLevel.Warning)

                        // Default filters for core Uno Platform namespaces
                        .CoreLogLevel(LogLevel.Warning);

                    // Uno Platform namespace filter groups
                    // Uncomment individual methods to see more detailed logging
                    //// Generic Xaml events
                    //logBuilder.XamlLogLevel(LogLevel.Debug);
                    //// Layout specific messages
                    //logBuilder.XamlLayoutLogLevel(LogLevel.Debug);
                    //// Storage messages
                    //logBuilder.StorageLogLevel(LogLevel.Debug);
                    //// Binding related messages
                    //logBuilder.XamlBindingLogLevel(LogLevel.Debug);
                    //// Binder memory references tracking
                    //logBuilder.BinderMemoryReferenceLogLevel(LogLevel.Debug);
                    //// DevServer and HotReload related
                    //logBuilder.HotReloadCoreLogLevel(LogLevel.Information);
                    //// Debug JS interop
                    //logBuilder.WebAssemblyLogLevel(LogLevel.Debug);

                }, enableUnoLogging: true)
                .UseConfiguration(configure: configBuilder =>
                    configBuilder
                        .EmbeddedSource<App>()
                        .Section<AppConfig>()
                )
                // Enable localization (see appsettings.json for supported languages)
                .UseLocalization()
                .UseHttp((context, services) => {
#if DEBUG
                // DelegatingHandler will be automatically injected
                services.AddTransient<DelegatingHandler, DebugHttpHandler>();
#endif

})
                .ConfigureServices((context, services) =>
                {
                    services.AddSingleton<IdeaBoard.Domain.Primitives.IClock, IdeaBoard.Infrastructure.SystemClock>();
                    services.AddSingleton<IdeaBoard.Domain.Primitives.IIdGenerator, IdeaBoard.Infrastructure.GuidGenerator>();
                    services.AddSingleton(sp =>
                    {
                        var databasePath = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "IdeaBoard", "database", "ideaboard.db");
                        var database = new IdeaBoard.Infrastructure.Sqlite.SqliteDatabase(databasePath);
                        database.Migrate();
                        return database;
                    });
                    services.AddSingleton<IdeaBoard.Application.Ports.IIdeaRepository, IdeaBoard.Infrastructure.Sqlite.SqliteIdeaRepository>();
                    services.AddSingleton<IdeaBoard.Domain.Events.MeaningfulEventFactory>();
                    services.AddSingleton<IdeaBoard.Application.Ports.IDomainChangeNotifier, IdeaBoard.Application.Ports.DomainChangeNotifier>();
                    services.AddSingleton(sp =>
                    {
                        var signal = new RefreshSignal();
                        sp.GetRequiredService<IdeaBoard.Application.Ports.IDomainChangeNotifier>().Changed += _ => signal.Bump();
                        return signal;
                    });
                    services.AddSingleton(new IdeaBoard.Domain.Policies.AttentionPolicy());
                    services.AddSingleton<IdeaBoard.Application.Services.GraphLayoutService>();
                    services.AddSingleton<ProjectionService>();
                    services.AddSingleton<IdeaBoard.Application.Commands.UndoService>();
                    services.AddSingleton<IdeaBoard.Application.Commands.IdeaCommandService>();
                    services.AddSingleton<RecoveryDraftService>();
                    services.AddSingleton<IdeaBoard.Infrastructure.BackupService>();
                })
                .UseNavigation(ReactiveViewModelMappings.ViewModelMappings, RegisterRoutes)
            );
        ApplyReducedMotion();

        // Repaint the token brushes before the first frame, so launching into dark does not
        // flash light. The matching RequestedTheme for stock controls is set once MainPage loads
        // and there is a visual tree to apply it to.
        var storedTheme = new SessionStateService().Load()?.Theme;
        ThemeService.Instance.Apply(
            storedTheme is null ? ThemeService.SystemDefault() : ThemeService.Parse(storedTheme),
            root: null);

        MainWindow = builder.Window;

        #if DEBUG
        MainWindow.UseStudio();
#endif
                MainWindow.SetWindowIcon();

        Host = await builder.NavigateAsync<Shell>();
    }

    /// <summary>
    /// Honours the system "show animations" setting (design brief §19; test plan §12).
    /// Zeroes the two motion durations rather than suppressing the visual states, so every
    /// state cue still lands - it just arrives instantly instead of fading.
    /// </summary>
    /// <remarks>
    /// Writes onto <c>Application.Current.Resources</c> itself, which takes precedence over its
    /// merged dictionaries, so this beats the value in IdeaBoardTokens.xaml. It must run before
    /// the first Button is realized, because that is when the templates resolve the StaticResource.
    /// The setting is read once: Windows requires a restart of the app to pick up a change anyway.
    /// </remarks>
    private void ApplyReducedMotion()
    {
        try
        {
            // The env var exists because the real path is otherwise only reachable by changing a
            // Windows accessibility setting, which makes it untestable in a normal loop.
            if (new Windows.UI.ViewManagement.UISettings().AnimationsEnabled
                && Environment.GetEnvironmentVariable("IDEABOARD_FORCE_REDUCED_MOTION") is null)
            {
                return;
            }

            Resources["IdeaBoard.Duration.Hover"] = new Duration(TimeSpan.Zero);
            Resources["IdeaBoard.Duration.Press"] = new Duration(TimeSpan.Zero);
        }
        catch
        {
            // UISettings is unavailable on some targets; animating is the safe default.
        }
    }

    private static void RegisterRoutes(IViewRegistry views, IRouteRegistry routes)
    {
        views.Register(
            new ViewMap(ViewModel: typeof(ShellModel)),
            new ViewMap<MainPage, MainModel>()
        );

        routes.Register(
            new RouteMap("", View: views.FindByViewModel<ShellModel>(),
                Nested:
                [
                    new ("Main", View: views.FindByViewModel<MainModel>(), IsDefault:true),
                ]
            )
        );
    }
}

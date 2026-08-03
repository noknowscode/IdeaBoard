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
        MainWindow = builder.Window;

        #if DEBUG
        MainWindow.UseStudio();
#endif
                MainWindow.SetWindowIcon();

        Host = await builder.NavigateAsync<Shell>();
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

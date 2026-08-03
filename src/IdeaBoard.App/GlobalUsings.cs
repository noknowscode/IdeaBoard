global using System.Collections.Immutable;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Hosting;
global using Microsoft.Extensions.Localization;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Options;
global using IdeaBoard.App.Models;
global using IdeaBoard.App.Presentation;
global using IdeaBoard.App.Services.Endpoints;
global using Uno.Extensions.Http.Kiota;
global using ApplicationExecutionState = Windows.ApplicationModel.Activation.ApplicationExecutionState;
// The IdeaBoard.Application project namespace shadows the XAML Application type; use XamlApplication instead.
global using XamlApplication = Microsoft.UI.Xaml.Application;
[assembly: Uno.Extensions.Reactive.Config.BindableGenerationTool(3)]

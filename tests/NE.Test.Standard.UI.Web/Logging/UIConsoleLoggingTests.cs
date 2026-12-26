using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Server.Logging;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Logging;

public sealed class UIConsoleLoggingTests
{
    [Fact]
    public async Task WebStartupUsesStandardConsoleFormatterByDefaultAndRespectsExplicitFormatter()
    {
        WebApplicationBuilder defaultBuilder = WebApplication.CreateBuilder();
        WebStartupBuilder.Configure<ConsoleTestWebStartup, DefaultLoggingAppStartup>(defaultBuilder.Services);

        WebApplication defaultApp = defaultBuilder.Build();

        await using (defaultApp.ConfigureAwait(false))
        {
            ConsoleLoggerOptions options = defaultApp.Services.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value;
            Assert.Equal(UIConsoleFormatter.FormatterName, options.FormatterName);
            Assert.Contains(defaultApp.Services.GetServices<ConsoleFormatter>(), static formatter => formatter is UIConsoleFormatter);
        }

        WebApplicationBuilder slimBuilder = WebApplication.CreateSlimBuilder();
        WebStartupBuilder.Configure<ConsoleTestWebStartup, DefaultLoggingAppStartup>(slimBuilder.Services);

        WebApplication slimApp = slimBuilder.Build();

        await using (slimApp.ConfigureAwait(false))
        {
            ConsoleLoggerOptions options = slimApp.Services.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value;
            Assert.Equal(UIConsoleFormatter.FormatterName, options.FormatterName);
        }

        WebApplicationBuilder jsonBuilder = WebApplication.CreateBuilder();
        _ = jsonBuilder.Logging.AddJsonConsole();
        WebStartupBuilder.Configure<ConsoleTestWebStartup, DefaultLoggingAppStartup>(jsonBuilder.Services);

        WebApplication jsonApp = jsonBuilder.Build();

        await using (jsonApp.ConfigureAwait(false))
        {
            ConsoleLoggerOptions options = jsonApp.Services.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value;
            Assert.Equal(ConsoleFormatterNames.Json, options.FormatterName);
        }
    }

    [Fact]
    public void ConsoleFormatterWritesBracketedTimestampShortCategoryAndPaletteAnsiColors()
    {
        DateTimeOffset fixedUtc = new(2026, 11, 19, 14, 32, 24, 128, TimeSpan.Zero);
        FixedTimeProvider clock = new(fixedUtc, TimeZoneInfo.CreateCustomTimeZone("PlusThree", TimeSpan.FromHours(3), "PlusThree", "PlusThree"));

        ServiceCollection services = [];
        _ = services.AddSingleton<TimeProvider>(clock);
        _ = services.AddSingleton(new UILoggingOptions());
        using ServiceProvider provider = services.BuildServiceProvider();

        UIConsoleFormatter plainFormatter = new(new StaticOptionsMonitor<SimpleConsoleFormatterOptions>(new SimpleConsoleFormatterOptions
        {
            ColorBehavior = LoggerColorBehavior.Disabled
        }), provider);

        using StringWriter plainWriter = new();
        LogEntry<string> infoEntry = new(LogLevel.Information, "NE.Standard.UI.Hosting.UIHost", new EventId(21), "Ended session cleanly.", exception: null, static (state, _) => state);
        plainFormatter.Write(in infoEntry, scopeProvider: null, plainWriter);

        Assert.Equal("[17:32:24.128] [INF] UIHost: Ended session cleanly." + Environment.NewLine, plainWriter.ToString());

        UIConsoleFormatter coloredFormatter = new(new StaticOptionsMonitor<SimpleConsoleFormatterOptions>(new SimpleConsoleFormatterOptions
        {
            ColorBehavior = LoggerColorBehavior.Enabled
        }), provider);

        using StringWriter coloredWriter = new();
        coloredFormatter.Write(in infoEntry, scopeProvider: null, coloredWriter);

        UIColorPalette palette = new();
        Color primaryInk = palette.PrimaryInk.ToColor();
        var expectedInfoAnsi = string.Create(CultureInfo.InvariantCulture, $"\x1b[38;2;{primaryInk.R};{primaryInk.G};{primaryInk.B}m");
        var coloredText = coloredWriter.ToString();

        Assert.Contains("\x1b[38;2;140;140;140m[17:32:24.128]\x1b[0m", coloredText, StringComparison.Ordinal);
        Assert.Contains($"{expectedInfoAnsi}[INF]\x1b[0m", coloredText, StringComparison.Ordinal);
        Assert.Contains("\x1b[38;2;140;140;140mUIHost:\x1b[0m Ended session cleanly.", coloredText, StringComparison.Ordinal);

        Color onDanger = palette.OnDanger.ToColor();
        Color danger = palette.Danger.ToColor();
        var expectedCriticalAnsi = string.Create(CultureInfo.InvariantCulture, $"\x1b[1;38;2;{onDanger.R};{onDanger.G};{onDanger.B};48;2;{danger.R};{danger.G};{danger.B}m");
        Assert.Equal(expectedCriticalAnsi, UIConsoleFormatter.GetLevelAnsi(LogLevel.Critical));

        UIConsoleLogOptions autoOptions = new();
        Assert.False(UIConsoleFormatter.ShouldUseColors(autoOptions, LoggerColorBehavior.Default, isOutputRedirected: false, noColor: null, term: "dumb"));
        Assert.False(UIConsoleFormatter.ShouldUseColors(autoOptions, LoggerColorBehavior.Default, isOutputRedirected: false, noColor: null, term: "DUMB"));
        Assert.True(UIConsoleFormatter.ShouldUseColors(autoOptions, LoggerColorBehavior.Default, isOutputRedirected: false, noColor: null, term: "xterm-256color"));
        Assert.True(UIConsoleFormatter.ShouldUseColors(autoOptions, LoggerColorBehavior.Enabled, isOutputRedirected: true, noColor: "1", term: "dumb"));
    }

    [Fact]
    public void ConsoleFormatterSupportsUtcFullCategoryScopesAndOmittedTimestamp()
    {
        DateTimeOffset fixedUtc = new(2026, 11, 19, 14, 32, 24, 128, TimeSpan.Zero);
        FixedTimeProvider clock = new(fixedUtc, TimeZoneInfo.CreateCustomTimeZone("PlusThree", TimeSpan.FromHours(3), "PlusThree", "PlusThree"));

        UILoggingOptions logging = new()
        {
            Console =
            {
                UseUtcTimestamp = true,
                FullCategoryName = true,
                IncludeScopes = true,
                TimestampFormat = "yyyy-MM-dd HH:mm:ss"
            }
        };

        ServiceCollection services = [];
        _ = services.AddSingleton<TimeProvider>(clock);
        _ = services.AddSingleton(logging);
        using ServiceProvider provider = services.BuildServiceProvider();

        UIConsoleFormatter formatter = new(new StaticOptionsMonitor<SimpleConsoleFormatterOptions>(new SimpleConsoleFormatterOptions
        {
            ColorBehavior = LoggerColorBehavior.Disabled
        }), provider);

        LoggerExternalScopeProvider scopes = new();
        using IDisposable scope = scopes.Push("tab=main");
        using StringWriter writer = new();
        LogEntry<string> warnEntry = new(LogLevel.Warning, "NE.Standard.UI.Hosting.UIHost", default, "Slow network.", exception: null, static (state, _) => state);
        formatter.Write(in warnEntry, scopes, writer);

        Assert.Equal("[2026-11-19 14:32:24] [WRN] NE.Standard.UI.Hosting.UIHost => tab=main: Slow network." + Environment.NewLine, writer.ToString());

        logging.Console.TimestampFormat = string.Empty;
        using StringWriter noTimeWriter = new();
        formatter.Write(in warnEntry, scopeProvider: null, noTimeWriter);
        Assert.Equal("[WRN] NE.Standard.UI.Hosting.UIHost: Slow network." + Environment.NewLine, noTimeWriter.ToString());
    }

    [Fact]
    public async Task DisablingConsoleRemovesConsoleProviderWhileApplyingCategoryAndFileFilters()
    {
        using TempDirectory temp = new("console-logs");
        DisabledConsoleAppStartup.LogDirectory = temp.Path;

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        WebStartupBuilder.Configure<DisabledConsoleWebStartup, DisabledConsoleAppStartup>(builder.Services);

        WebApplication app = builder.Build();

        await using (app.ConfigureAwait(false))
        {
            Assert.DoesNotContain(
                app.Services.GetServices<ILoggerProvider>(),
                static p => string.Equals(p.GetType().FullName, "Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider", StringComparison.Ordinal)
            );

            ILogger logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("App.Feature");
            logger.Log(LogLevel.Debug, default, "Debug line written to file", exception: null, static (state, _) => state);
        }

        var logFile = Assert.Single(Directory.GetFiles(temp.Path, "*.log"));
        Assert.Contains("Debug line written to file", await File.ReadAllTextAsync(logFile, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => localTimeZone;

        public override DateTimeOffset GetUtcNow()
            => utcNow;
    }

    private sealed class StaticOptionsMonitor<T>(T currentValue) : IOptionsMonitor<T>
    {
        public T CurrentValue => currentValue;

        public T Get(string? name)
            => currentValue;

        public IDisposable? OnChange(Action<T, string?> listener)
            => null;
    }

    private sealed class StubView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "console-stub";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("ok").AsContent(ITextBaseComponent.TitleProperty);
    }

    private sealed class DefaultLoggingAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<StubView>("/");
    }

    private sealed class DisabledConsoleAppStartup : UIStartupBase
    {
        public static string LogDirectory { get; set; } = string.Empty;

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<StubView>("/");
            _ = application.ConfigureLogging(logging =>
            {
                logging.Console.Enabled = false;
                logging.MinimumLevel = LogLevel.Information;
                _ = logging.UseFile(LogDirectory, file => file.MinimumLevel = LogLevel.Debug);
            });
        }
    }

    private sealed class ConsoleTestWebStartup : WebStartupBase<DefaultLoggingAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class DisabledConsoleWebStartup : WebStartupBase<DisabledConsoleAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }
}

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Logging;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Logging;

public sealed class UIFileLoggingTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ne.test.logs.{Guid.NewGuid():N}");

    [Fact]
    public async Task FileLoggerWritesBracketedTimestampFullCategoryScopesAndExceptions()
    {
        FixedTimeProvider clock = new(new DateTimeOffset(2026, 11, 19, 14, 32, 24, 128, TimeSpan.Zero), TimeZoneInfo.CreateCustomTimeZone("PlusThree", TimeSpan.FromHours(3), "PlusThree", "PlusThree"));
        UIFileLogOptions options = new()
        {
            Enabled = true,
            DirectoryPath = _root,
            FileNamePrefix = "demo",
            IncludeScopes = true
        };

        UIFileLoggerProvider provider = new(options, clock);

        await using (provider.ConfigureAwait(false))
        {
            LoggerExternalScopeProvider scopes = new();
            provider.SetScopeProvider(scopes);

            ILogger logger = provider.CreateLogger("NE.Standard.UI.Hosting.UIHost");

            using (logger.BeginScope("req=42"))
            {
                WriteLog(logger, LogLevel.Information, "Ended session 'a4f8' cleanly.");
                WriteLog(logger, LogLevel.Error, "Failed command.", new InvalidOperationException("Boom"));
            }
        }

        var expectedPath = Path.Combine(_root, "demo-2026-11-19.log");
        Assert.True(File.Exists(expectedPath));

        var lines = await File.ReadAllLinesAsync(expectedPath, TestContext.Current.CancellationToken);
        Assert.True(lines.Length >= 3);
        Assert.Equal("[2026-11-19 17:32:24.128 +03:00] [INF] NE.Standard.UI.Hosting.UIHost => req=42: Ended session 'a4f8' cleanly.", lines[0]);
        Assert.Equal("[2026-11-19 17:32:24.128 +03:00] [ERR] NE.Standard.UI.Hosting.UIHost => req=42: Failed command.", lines[1]);
        Assert.Contains("System.InvalidOperationException: Boom", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task FileLoggerRollsBySizeAndDateAndResumesLatestDailySegment()
    {
        FixedTimeProvider clock = new(new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero), TimeZoneInfo.Utc);
        UIFileLogOptions options = new()
        {
            Enabled = true,
            DirectoryPath = _root,
            FileNamePrefix = "roll",
            UseUtcTimestamp = true,
            TimestampFormat = "HH:mm:ss",
            FullCategoryName = false,
            MaxFileSize = 120
        };

        using (UIFileLoggerProvider provider = new(options, clock))
        {
            ILogger logger = provider.CreateLogger("NE.Hosting.Runner");
            WriteLog(logger, LogLevel.Information, "First message padding text 0123456789");
            WriteLog(logger, LogLevel.Information, "Second message padding text 0123456789");
            WriteLog(logger, LogLevel.Information, "Third message padding text 0123456789");

            clock.SetUtcNow(new DateTimeOffset(2026, 11, 20, 0, 5, 0, TimeSpan.Zero));
            WriteLog(logger, LogLevel.Information, "Next day entry");
        }

        Assert.True(File.Exists(Path.Combine(_root, "roll-2026-11-19.log")));
        Assert.True(File.Exists(Path.Combine(_root, "roll-2026-11-19.001.log")));
        Assert.True(File.Exists(Path.Combine(_root, "roll-2026-11-19.002.log")));
        Assert.True(File.Exists(Path.Combine(_root, "roll-2026-11-20.log")));

        clock.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 0, 0, TimeSpan.Zero));
        options.MaxFileSize = 4096;

        using (UIFileLoggerProvider resumed = new(options, clock))
        {
            ILogger logger = resumed.CreateLogger("NE.Hosting.Runner");
            WriteLog(logger, LogLevel.Information, "Appended after restart");
        }

        var segmentTwo = await File.ReadAllTextAsync(Path.Combine(_root, "roll-2026-11-19.002.log"), TestContext.Current.CancellationToken);
        Assert.Contains("Third message padding text 0123456789", segmentTwo, StringComparison.Ordinal);
        Assert.Contains("Appended after restart", segmentTwo, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_root, "roll-2026-11-19.003.log")));
    }

    [Fact]
    public async Task CleanupRemovesExpiredManagedLogsAndPreservesActiveRecentAndForeignFiles()
    {
        _ = Directory.CreateDirectory(_root);
        DateTime utcNow = new(2026, 11, 19, 12, 0, 0, DateTimeKind.Utc);
        FixedTimeProvider clock = new(new DateTimeOffset(utcNow, TimeSpan.Zero), TimeZoneInfo.Utc);

        var expiredDaily = Path.Combine(_root, "app-2026-11-10.log");
        var expiredRolled = Path.Combine(_root, "app-2026-11-11.002.log");
        var recentDaily = Path.Combine(_root, "app-2026-11-17.log");
        var foreignPrefix = Path.Combine(_root, "worker-2026-11-01.log");
        var nonDateLog = Path.Combine(_root, "app-notes.log");
        var nonLogFile = Path.Combine(_root, "audit.json");

        foreach (var file in new[] { expiredDaily, expiredRolled, recentDaily, foreignPrefix, nonDateLog, nonLogFile })
            await File.WriteAllTextAsync(file, "content", TestContext.Current.CancellationToken);

        File.SetLastWriteTimeUtc(expiredDaily, utcNow - TimeSpan.FromDays(9));
        File.SetLastWriteTimeUtc(expiredRolled, utcNow - TimeSpan.FromDays(8));
        File.SetLastWriteTimeUtc(recentDaily, utcNow - TimeSpan.FromDays(2));
        File.SetLastWriteTimeUtc(foreignPrefix, utcNow - TimeSpan.FromDays(20));
        File.SetLastWriteTimeUtc(nonDateLog, utcNow - TimeSpan.FromDays(20));
        File.SetLastWriteTimeUtc(nonLogFile, utcNow - TimeSpan.FromDays(20));

        UIFileLogOptions options = new()
        {
            Enabled = true,
            DirectoryPath = _root,
            FileNamePrefix = "app",
            UseUtcTimestamp = true,
            Retention = TimeSpan.FromDays(7),
            CleanupInterval = TimeSpan.FromHours(1)
        };

        using (UIFileLoggerProvider provider = new(options, clock))
        {
            WriteLog(provider.CreateLogger("App"), LogLevel.Information, "Active entry");
            provider.Flush();

            var activeFile = Path.Combine(_root, "app-2026-11-19.log");
            File.SetLastWriteTimeUtc(activeFile, utcNow - TimeSpan.FromDays(30));

            _ = provider.Cleanup(utcNow);

            Assert.True(File.Exists(activeFile));
        }

        Assert.False(File.Exists(expiredDaily));
        Assert.False(File.Exists(expiredRolled));
        Assert.True(File.Exists(recentDaily));
        Assert.True(File.Exists(foreignPrefix));
        Assert.True(File.Exists(nonDateLog));
        Assert.True(File.Exists(nonLogFile));
    }

    [Fact]
    public async Task UITestAppSuppressesStartupFileLoggingUnlessTestOptsIn()
    {
        var startupDir = Path.Combine(_root, "startup-default");
        var explicitDir = Path.Combine(_root, "test-opt-in");
        StartupWithFileLogging.TargetDirectory = startupDir;

        UITestApp quietApp = UITestApp.Create<StartupWithFileLogging>();

        await using (quietApp.ConfigureAwait(false))
        {
            _ = await quietApp.OpenAsync("/", cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.False(Directory.Exists(startupDir));

        UITestApp optedInApp = UITestApp.Create<StartupWithFileLogging>(
            configureApplication: app => _ = app.ConfigureLogging(logging => logging.UseFile(explicitDir, TimeSpan.FromDays(2), TimeSpan.FromMinutes(30)))
        );

        await using (optedInApp.ConfigureAwait(false))
        {
            _ = await optedInApp.OpenAsync("/", cancellationToken: TestContext.Current.CancellationToken);
            WriteLog(optedInApp.Services.GetRequiredService<ILogger<UIFileLoggingTests>>(), LogLevel.Warning, "Recorded by opted-in test");
        }

        Assert.True(Directory.Exists(explicitDir));
        var files = Directory.GetFiles(explicitDir, "*.log");
        var file = Assert.Single(files);
        Assert.Contains("Recorded by opted-in test", await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public void OptionsValidateAndCloneIndependently()
    {
        UIApplicationBuilder builder = new();
        _ = builder.Route<LoggingStubView>("/");
        _ = builder.ConfigureLogging(logging =>
        {
            logging.MinimumLevel = LogLevel.Debug;
            logging.CategoryLevels["Microsoft.AspNetCore"] = LogLevel.Warning;
            logging.Console.TimestampFormat = "HH:mm:ss";
            _ = logging.UseFile(_root, TimeSpan.FromDays(14), TimeSpan.FromHours(2));
        });

        ServiceCollection services = [];
        using ServiceProvider provider = services.BuildServiceProvider();
        UIApplication built = builder.Build(provider);

        _ = builder.ConfigureLogging(logging =>
        {
            logging.MinimumLevel = LogLevel.Error;
            logging.File.Retention = TimeSpan.FromDays(30);
        });

        Assert.Equal(LogLevel.Debug, built.Logging.MinimumLevel);
        Assert.Equal(LogLevel.Warning, built.Logging.CategoryLevels["Microsoft.AspNetCore"]);
        Assert.Equal("HH:mm:ss", built.Logging.Console.TimestampFormat);
        Assert.True(built.Logging.File.Enabled);
        Assert.Equal(TimeSpan.FromDays(14), built.Logging.File.Retention);
        Assert.Equal(TimeSpan.FromHours(2), built.Logging.File.CleanupInterval);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new UIFileLogOptions { MaxFileSize = 0 }.Validate());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new UIFileLogOptions { Retention = TimeSpan.Zero }.Validate());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new UIFileLogOptions { CleanupInterval = TimeSpan.Zero }.Validate());
        _ = Assert.Throws<ArgumentException>(() => new UIFileLogOptions { DirectoryPath = "   " }.Validate());
        _ = Assert.Throws<InvalidOperationException>(() => new UIConsoleLogOptions { TimestampFormat = "Q" }.Validate());
    }

    [Theory]
    [InlineData("NE.Standard.UI.Hosting.UIHost", "UIHost")]
    [InlineData("MyNamespace.Outer+Inner", "Outer+Inner")]
    [InlineData("MyNamespace.Outer`1[[System.Int32, System.Private.CoreLib]]", "Outer")]
    [InlineData("MyNamespace.Outer`1[[System.Int32, System.Private.CoreLib]]+Inner", "Outer+Inner")]
    [InlineData("MyNamespace.Outer`1+Inner`1[[System.Int32, System.Private.CoreLib],[System.String, System.Private.CoreLib]]", "Outer+Inner")]
    [InlineData("MyNamespace.Outer<System.Collections.Generic.List<System.Int32>>+Inner<System.String>", "Outer+Inner")]
    public void TrimCategoryStripsNamespaceAndGenericArgumentsAcrossNestedTypes(string category, string expected)
    {
        Assert.Equal(expected, UILogLineFormatter.TrimCategory(category, fullCategoryName: false).ToString());
        Assert.Equal(category, UILogLineFormatter.TrimCategory(category, fullCategoryName: true).ToString());
    }

    [Fact]
    public async Task FileMinimumLevelDoesNotOverrideExplicitCategoryLevels()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        ServiceCollection services = [];
        UIApplicationBuilder builder = new();
        _ = builder.Route<LoggingStubView>("/");
        _ = builder.ConfigureLogging(logging =>
        {
            logging.MinimumLevel = LogLevel.Information;
            logging.CategoryLevels["Microsoft.AspNetCore"] = LogLevel.Warning;
            _ = logging.UseFile(_root, file =>
            {
                file.FileNamePrefix = "cat";
                file.MinimumLevel = LogLevel.Debug;
            });
        });

        using (ServiceProvider provider = services.BuildServiceProvider())
        {
            UIApplication application = builder.Build(provider);
            ServiceCollection hostServices = [];
            UILoggingRegistration.Register(hostServices, application.Logging);

            using ServiceProvider loggingProvider = hostServices.BuildServiceProvider();
            ILoggerFactory factory = loggingProvider.GetRequiredService<ILoggerFactory>();

            WriteLog(factory.CreateLogger("App.Worker"), LogLevel.Debug, "Worker debug kept");
            WriteLog(factory.CreateLogger("Microsoft.AspNetCore.Hosting"), LogLevel.Information, "AspNetCore info suppressed");
            WriteLog(factory.CreateLogger("Microsoft.AspNetCore.Hosting"), LogLevel.Warning, "AspNetCore warning kept");
        }

        var logFile = Assert.Single(Directory.GetFiles(_root, "cat-*.log"));
        var content = await File.ReadAllTextAsync(logFile, ct);
        Assert.Contains("Worker debug kept", content, StringComparison.Ordinal);
        Assert.DoesNotContain("AspNetCore info suppressed", content, StringComparison.Ordinal);
        Assert.Contains("AspNetCore warning kept", content, StringComparison.Ordinal);
    }

    private static void WriteLog(ILogger logger, LogLevel level, string message, Exception? exception = null)
        => logger.Log(level, default, message, exception, static (state, _) => state);

    public void Dispose()
    {
        if (!Directory.Exists(_root))
            return;

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset initialUtc, TimeZoneInfo localTimeZone) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtc;

        public override TimeZoneInfo LocalTimeZone => localTimeZone;

        public override DateTimeOffset GetUtcNow()
            => _utcNow;

        public void SetUtcNow(DateTimeOffset value)
            => _utcNow = value;
    }

    private sealed class LoggingStubView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "logging-stub";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("ok").AsContent(ITextBaseComponent.TitleProperty);
    }

    private sealed class StartupWithFileLogging : UIStartupBase
    {
        public static string TargetDirectory { get; set; } = string.Empty;

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<LoggingStubView>("/");
            _ = application.ConfigureLogging(logging => logging.UseFile(TargetDirectory));
        }
    }
}

using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Desktop.Hosting;
using NE.Standard.UI.Desktop.Startup;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using Xunit;

namespace NE.Test.Standard.UI.Desktop;

public sealed class DesktopLoggingTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ne.test.desktop.logs.{Guid.NewGuid():N}");

    [Fact]
    public async Task DesktopHostWritesFileLogsInBothInProcessAndRemoteModesWhileKeepingConsoleOffByDefault()
    {
        var inProcessDir = Path.Combine(_root, "inprocess");
        var remoteDir = Path.Combine(_root, "remote");

        DesktopFileLoggingAppStartup.LogDirectory = inProcessDir;
        DesktopFileLoggingAppStartup.EnableConsole = false;

        await using (DesktopBuiltHost inProcess = DesktopStartupBuilder.Build<DesktopLoggingTestStartup, DesktopFileLoggingAppStartup>())
        {
            Assert.DoesNotContain(
                inProcess.Services.GetServices<ILoggerProvider>(),
                static p => string.Equals(p.GetType().FullName, "Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider", StringComparison.Ordinal)
            );

            ILogger inProcessLogger = inProcess.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Desktop.InProcess");
            inProcessLogger.Log(LogLevel.Information, default, "In-process desktop log", exception: null, static (state, _) => state);
        }

        var inProcessFile = Assert.Single(Directory.GetFiles(inProcessDir, "*.log"));
        Assert.Contains("In-process desktop log", await File.ReadAllTextAsync(inProcessFile, TestContext.Current.CancellationToken), StringComparison.Ordinal);

        DesktopFileLoggingAppStartup.LogDirectory = remoteDir;
        DesktopFileLoggingAppStartup.EnableConsole = true;

        await using (DesktopBuiltHost remote = DesktopStartupBuilder.Build<DesktopLoggingTestStartup, DesktopFileLoggingAppStartup>(
            configureOptions: static options =>
            {
                options.Mode = DesktopHostMode.Remote;
                options.ServerUri = new Uri("https://example.invalid/");
            }))
        {
            Assert.Contains(
                remote.Services.GetServices<ILoggerProvider>(),
                static p => string.Equals(p.GetType().FullName, "Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider", StringComparison.Ordinal)
            );

            ILogger remoteLogger = remote.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Desktop.Remote");
            remoteLogger.Log(LogLevel.Warning, default, "Remote desktop log", exception: null, static (state, _) => state);
        }

        var remoteFile = Assert.Single(Directory.GetFiles(remoteDir, "*.log"));
        Assert.Contains("Remote desktop log", await File.ReadAllTextAsync(remoteFile, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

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

    private sealed class StubView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-log-stub";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("ok").AsContent(ITextBaseComponent.TitleProperty);
    }

    private sealed class DesktopFileLoggingAppStartup : UIStartupBase
    {
        public static string LogDirectory { get; set; } = string.Empty;

        public static bool EnableConsole { get; set; }

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<StubView>("/");
            _ = application.ConfigureLogging(logging =>
            {
                if (EnableConsole)
                    logging.Console.Enabled = true;

                _ = logging.UseFile(LogDirectory, TimeSpan.FromDays(4), TimeSpan.FromMinutes(20));
            });
        }
    }

    private sealed class DesktopLoggingTestStartup : DesktopStartupBase<DesktopFileLoggingAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }
}

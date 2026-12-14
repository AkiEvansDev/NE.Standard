using DemoApp;
using DemoApp.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();

builder.Logging.AddConsole();

#if DEBUG
builder.Logging.SetMinimumLevel(LogLevel.Debug);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
#else
builder.Logging.SetMinimumLevel(LogLevel.Warning);
#endif

WebStartupBuilder.Configure<DemoAppWebStartup, DemoAppStartup>(builder.Services);

WebApplication app = builder.Build();

// Compression ahead of static files so wwwroot assets are compressed too; UseRouting() after them so the framework's
// catch-all route does not shadow static files.
app.UseStandardUIResponseCompression();
app.UseStaticFiles();
app.UseRouting();

await app.MapStandardUIWebAsync().ConfigureAwait(false);

await app.RunAsync().ConfigureAwait(false);

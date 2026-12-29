# Hosting, Routing, Security, Files, Localization, and Testing Reference

Full guides:
- https://akievansdev.github.io/NE.Standard/web-hosting.html
- https://akievansdev.github.io/NE.Standard/routing.html
- https://akievansdev.github.io/NE.Standard/security.html
- https://akievansdev.github.io/NE.Standard/testing.html

## Startup & Web Host Wiring

1. **Platform-independent startup (`UIStartupBase`)**:
   ```csharp
   public sealed class AppStartup : UIStartupBase
   {
       protected override void ConfigureServices(IServiceCollection services) { ... }
       protected override void ConfigureApplication(UIApplicationBuilder app)
       {
           app.Route<HomeView, HomeController>("/");
           app.AddFrameworkWords("ru", "zh-Hans");
           // Optional: app.SetIcon("/brand/icon.svg") or app.SetNoIcon(); defaults to the shipped NE mark.
           // Optional: app.ConfigureLogging(log => log.UseFile("logs", TimeSpan.FromDays(14), TimeSpan.FromHours(2)));
       }
   }
   ```
2. **Web host startup (`WebStartupBase<AppStartup>`)**:
   ```csharp
   public sealed class AppWebStartup : WebStartupBase<AppStartup>
   {
       protected override void ConfigureServices(IServiceCollection services)
       {
           services.AddStandardRenderers();
           // Add-ons: services.AddMaterialWebIcons(...); services.AddCharts(); services.AddDataGrid(); etc.
       }
   }
   ```
3. **`Program.cs` pipeline order**:
   `WebStartupBuilder.Configure<AppWebStartup, AppStartup>(builder.Services);`
    then (behind a reverse proxy, `app.UseForwardedHeaders();` first) `app.UseStandardUIResponseCompression();`, `app.UseStaticFiles();`, `app.UseRouting();`, `app.MapStandardUIWeb();` (never `MapStaticAssets()`). Options: `WebEndpointOptions : UIServerEndpointOptions` (`RequireAuthorization`, `AuthorizationPolicy`, `EnableClientViewEndpoint = true` for `NE.Standard.UI.Client` over `GET /_ne/view`), `UIResponseCompressionOptions`, `WebViewRenderCacheOptions`, `UIValueOptions`, `UIHubOptions`, `IWebAssetRegistry`. For an API-only remote server without HTML/Web assets (`NE.Standard.UI.Server`), use `UIServerStartupBase<AppStartup>`, `UIServerStartupBuilder.Configure<AppServerStartup, AppStartup>(builder.Services)`, and `app.MapStandardUIServer();`.
4. **Windows `WebView2` Desktop host (`NE.Standard.UI.Desktop` + `NE.Standard.UI.Web.Renderers`, `net11.0-windows` + `UseWPF=true`)**:
   `AppDesktopStartup : DesktopStartupBase<AppStartup>` registers the exact same Web renderers and add-ons in `ConfigureServices` and window/host settings in `ConfigureHost(DesktopHostOptions options)` (`WindowTitle`, `Icon`, `AppUserModelId`, `InitialWidth`, `InitialHeight`, `WebRootPath`, `DownloadMode = DesktopDownloadMode.SaveDialog | Directory`, `Mode = DesktopHostMode.InProcess | Remote`, `ServerUri`); `[STAThread] static int Main(string[] args) => DesktopStartupBuilder.Run<AppDesktopStartup, AppStartup>(args);` runs an in-process HTTPS `HTTP/2` loopback host or connects to `--server <url>`.
5. **`UIApplicationBuilder` configuration hooks**: `Route`, `SignInView`, `ForbiddenView`, `NotFoundView`, `ErrorView`, `SetIcon`, `SetNoIcon`, `ConfigureSecurity`, `ConfigureSessions`, `ConfigurePersistence`, `ConfigureErrorHandling` (`UIErrorHandlingOptions`: `CommandRefusedMessage`, `CommandFailedMessage`, `ErrorRoute`, `NotFoundRoute`, `IncludeExceptionDetail`), `ConfigureLogging` (`UILoggingOptions`, `UIConsoleLogOptions`, `UIFileLogOptions`), `ConfigureLocalization`, `AddLocalizationSource` (`ITranslationSource`, `UIStrings`), `AddFrameworkWords`, `ConfigureTemporal`, `ConfigureTheme` (`UITheme`, `UIColorPalette`, `UITypography`, `UIThemeShape`, `ConfigureLightPalette`, `UseLoadingStyle`), `ConfigureFiles`, `AddViewFilter` (`IUIViewFilter`), `AddCommandFilter` (`IUICommandFilter`).

## Routing & Authorization

- Route registration:
  `app.Route<OrderView, OrderController>("/orders", route => route.Identity("id").Require(new UIAccessRule { ... }).RequireAccess((nav, session, services, ct) => ...).CompilationMode(UIViewCompilationMode.Lazy));`
  - `.Identity("id")` gives each query parameter value (`/orders?id=42`) its own controller runtime instance.
  - `UIRouteDefinitionBuilder` also supports per-route `.AddViewFilter(...)`, `.AddCommandFilter(...)`, and `.RequireAccess(...)` (both 4-arg async `(nav, session, services, ct)` and 2-arg sync `(nav, session)` overloads).
  - Bind non-`Identity` query state declaratively with `[UIQueryParameter]` / `[UIQueryParameter("q")]` on `[RecursiveMember] partial` controller properties, or `.SetAddressKey("tab")` on `TabsComponent` / `TabsViewComponent` (works on controllerless routes too; default values are omitted from the URL).
  - Read query parameters imperatively in `OnNavigatedAsync(UINavigationRequest request)` via `request.TryGetParameter("id", out var id)` (runs after `[UIQueryParameter]` hydration, so clamping a `[UIQueryParameter]` property inside `OnNavigatedAsync` updates the address bar automatically).
- Declarative security:
  - `[UIAuthorize("Admin,Support", Permissions = "orders.write", RolesMode = UIAccessMode.Any)]` on views, controllers, or `[UICommand]` methods.
  - Per-parameter / resource access (`?id=42`): subclass `UIResourceAuthorizeAttribute` (`IsAuthorizedAsync(UINavigationRequest navigation, IUserSessionContext session, IServiceProvider services, CancellationToken cancellationToken)`, optional `AllowAnonymous = true`) on views, controllers, or `[UICommand]` methods, or use `route.RequireAccess(...)` alongside `route.Identity("id")`. Guards render, attach, in-place navigation, and every command (reading live stored session + fresh `AsyncServiceScope`).
  - `[UIRateLimit(maxRequests, windowSeconds, Partition = UIRateLimitPartition.Client | RemoteAddress | Session | User | Global, PolicyName = ...)]` on controllers or `[UICommand]` methods throttles invocations via `IUICommandRateLimiter` (`UICommandRateLimitedException` → `CommandRateLimitedMessage`).
  - Brute-force sign-in protection: inject `IUISignInAttemptLimiter` (`CheckAsync`, `RecordFailureAsync`, `RecordSuccessAsync` with `Context.Connection`, configured via `UISecurityOptions.SignInAttempts`).
  - `[UIAllowAnonymous]` opens a public view (such as SignIn) when `DefaultPolicy = UIAuthorizationDefault.Authenticated`.
  - Sign in / out inside a command: `await Context.SignInAsync(userId, roles, permissions);` and `await Context.SignOutAsync();` (refusals throw `UnauthorizedAccessException` → `SignInView`, `UIForbiddenAccessException` → `ForbiddenView`; persist sessions via `AddSignedInUserSessionStore<TStore>()` or `AddUserSessionStore<TStore>()`; revoke/update across sessions via `IUISessions`; host claims mode uses `IdentitySource = UIIdentitySource.Claims`, `IUserClaimsMapper`, `HttpContext.EndUISessionAsync()`, and `IUIAuthorizationService`).
  - Validate redirect targets with `UIRoutePath.IsLocal(returnUrl)`.

## Uploads, Downloads, and Localization

- **Uploads**: bind `SelectionId` / `SelectionIds` on `FileInputComponent` or `ImageInputComponent`; in `[UICommand]`, open or read the first uploaded file via `await Context.Uploads.OpenFirstAsync(SelectionId, progress, token)` (`UIUploadedFile?`) or `await Context.Uploads.ReadBytesAsync(SelectionId, maxBytes, progress, token)` (`UIUploadedBytes?` with `Metadata` + `Content`), or inspect multi-file selections via `await Context.Uploads.GetSelectionAsync(SelectionId, token)` and `await Context.Uploads.OpenAsync(file.FileId, progress, token)` (explicit `Context.Handle` overloads also exist when targeting another handle). Set `.SetFormId(...)` so form submission waits for active uploads.
- **Downloads & user content**: `await Context.Downloads.DownloadAsync("report.csv", "text/csv", bytes, token);` or streaming `await Context.Downloads.DownloadAsync("report.csv", "text/csv", (stream, ct) => UIDataGridCsv.WriteAsync(stream, rows, columns, ct), token);` (single-use downloads bounded by `UIFileOptions.MaxDownloadBytesPerSession` and `MaxDownloadBytesTotal`, configured alongside `MaxFileSize` and `MaxUploadBytes*` in `ConfigureFiles`); persistent user-scoped media uses `IUIContentProvider` with `IUIContentAddressResolver`.
- **Localization (`UIPhrase`)**:
  - Every `[Translatable]` property (`UITableColumn.HasCaption`, `UIChoice`, presets, chart axes/series) treats plain strings as translation keys unless `.AsContent()` (or `IsContent = true` on items) is used; test non-empty words with `UIPhrase.HasWords(words)`.
  - Interpolated/pluralized translations use `UIPhrase.Of("items.count", ("count", count))` — never `string.Format`.
  - Format dates and file sizes in the reader's locale/timezone with `new UIMoment(utc)` and `new UIFileSize(bytes).Phrase()`.

## Headless Integration Testing (`NE.Standard.UI.Testing`)

Test views and controllers end-to-end without a browser:

```csharp
await using UITestApp app = UITestApp.Create<AppStartup>();
UITestPage page = await app.OpenAsync("/orders?id=42", session => session.SignIn("u1", roles: ["Admin"]));

await page.ComponentBoundTo<OrderController>(c => c.Notes).SetValueAsync("Priority");
await page.ComponentNamed("Save").ClickAsync();

Assert.Equal("Priority", page.Controller<OrderController>().Notes);
```

- Lookup methods: `page.Component(id)`, `page.Dialog(key)` (scopes into `CompiledDialog.RootComponentId`), `page.ComponentBoundTo(c => c.Prop)`, `page.ComponentNamed(accessibleNameOrTitle)` (unscoped `ComponentBoundTo` and `ComponentNamed` skip closed dialogs and prefer the active modal dialog or modal drawer), `list.Rows`, `list.Row(key)`, `row.Slot(variantKey)`, `row.ComponentBoundTo<TRow>(x => x.Prop)`.
- Client capabilities (`NE.Standard.UI.Client`, exposed directly on `UITestPage : UIClientPage`): `ClickAsync` (`UIClientCommandResult.Sent`), `SaveAsync(reason?)` on `UIClientComponent` (dispatches the component's `CompiledUIEvent` with `SubmitsForm == true`, such as `code-save` or `graph-save`), `RenameAsync(title)` on `UIClientComponent` and `UIClientRow`, `ValidationInto` target evaluation, `page.IsDialogOpen(key)` / `page.DismissDialogAsync(key)`, `page.RequestLeaveAsync(target)`, `page.IsDrawerOpen(side)` / `page.OpenDrawerAsync(side)` / `page.CloseDrawer(side)`, `page.ExpandedField` / `page.IsFieldExpanded(id)` / `page.CloseExpandedField()`, `page.PressNotificationActionAsync` for both `ShowNotificationEffect` and `ShowSystemNotificationEffect`, `EmptyTemplate` / `FlyoutComponent` / `ContextMenu` / `ExpanderComponent` / `CollapsiblePanelComponent` subtree visibility, `page.Session`, `page.SetResponsiveTier(tier)` / `page.SetViewportWidth(px)`, `page.GoBackAsync()` / `page.GoForwardAsync()` (`CanGoBack`, `CanGoForward`), `list.RequestItemWindowAsync(anchor, count, mode)`, `page.Store` (`UIClientStore`), `page.ClearEffects()` / `page.ClearDownloads()`, plain-host `FilterBy`/`SortBy`/`UIItemsQuery` evaluation on `list.Rows`, and row-field `OnSubmit` validation and submission (`UIAction.Offered(arg)` marks optional custom component arguments).
- `OpenAsync` automatically verifies view compilation and fails on any binding/command compile warning unless `app.AllowsCompileWarnings = true`.

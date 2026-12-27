using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using NE.Standard.UI.Desktop.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Desktop;

internal static class VisualQaAudit
{
    public static async Task AssertRouteCleanAsync(DesktopShellControl shell, string route, int width, int height)
    {
        CoreWebView2 core = shell.WebView.CoreWebView2;

        var metricsJson = string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"width":{{width}},"height":{{height}},"deviceScaleFactor":1,"mobile":false}"""
        );
        _ = await core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride", metricsJson);
        await Task.Delay(120);

        // Finish running animations, force a real paint & layout pass, and park pointer at (0, 0).
        _ = await shell.ExecuteScriptAsync($"({VisualQaScripts.SettleAnimationsScript})()");
        await Task.Delay(32);
        _ = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{}");
        await MoveMouseAsync(core, 0, 0);

        var staticJson = await shell.ExecuteScriptAsync(VisualQaScripts.BuildCollectAndTagInvocation(includeHoverTargets: true, maxHoverTargets: 48));
        List<string> allIssues = [];

        using (JsonDocument doc = JsonDocument.Parse(staticJson))
        {
            JsonElement root = doc.RootElement;
            foreach (JsonElement issue in root.GetProperty("issues").EnumerateArray())
            {
                var message = issue.GetString();
                if (!string.IsNullOrEmpty(message))
                    allIssues.Add(message);
            }

            foreach (JsonElement target in root.GetProperty("targets").EnumerateArray())
            {
                var probeId = target.GetProperty("probeId").GetString()!;
                var cx = target.GetProperty("cx").GetDouble();
                var cy = target.GetProperty("cy").GetDouble();

                await MoveMouseAsync(core, cx, cy);
                var hoverProblemsJson = await shell.ExecuteScriptAsync(VisualQaScripts.BuildCheckHoveredProbeInvocation(probeId));
                using JsonDocument hoverDoc = JsonDocument.Parse(hoverProblemsJson);
                if (hoverDoc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement problem in hoverDoc.RootElement.EnumerateArray())
                    {
                        var text = problem.GetString();
                        if (!string.IsNullOrEmpty(text))
                            allIssues.Add(text);
                    }
                }
            }
        }

        _ = await shell.ExecuteScriptAsync(VisualQaScripts.CleanupProbesScript);
        await MoveMouseAsync(core, 0, 0);
        _ = await core.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride", "{}");

        Assert.True(allIssues.Count == 0, $"Visual QA failed on '{route}' at {width}x{height}:\n" + string.Join('\n', allIssues));
    }

    private static async Task MoveMouseAsync(CoreWebView2 core, double x, double y)
    {
        var payload = string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"type":"mouseMoved","x":{{x:F2}},"y":{{y:F2}}}"""
        );
        _ = await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", payload);
    }
}

using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>An application with nothing of its own: the framework's endpoints alone, for a test of what they answer.</summary>
internal sealed class WebTestEmptyUIStartup : UIStartupBase;

internal sealed class WebTestEmptyWebStartup : WebStartupBase<WebTestEmptyUIStartup>;

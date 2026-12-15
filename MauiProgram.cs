using Microsoft.Extensions.Logging;

namespace GestosMano;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
		builder.Logging.AddDebug();
		// Permite inspeccionar el HybridWebView desde chrome://inspect (Android) o Safari (iOS)
		builder.Services.AddHybridWebViewDeveloperTools();
#endif

		return builder.Build();
	}
}

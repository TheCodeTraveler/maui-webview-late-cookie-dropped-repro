using System.Net;

namespace Repro;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().Build();
}

public class App : Application
{
	// CI picks the case; a plain run shows the bug
	public static string Case { get; set; } = Environment.GetEnvironmentVariable("REPRO_CASE") ?? "link";

	protected override Window CreateWindow(IActivationState? activationState) => new(new AccountPage(Case));
}

public class AccountPage : ContentPage
{
	readonly string reproCase;
	readonly Label result = new() { Text = "Loading...", FontSize = 18, Padding = 16 };
	readonly CookieContainer cookies = new();
	readonly WebView webView = new();
	readonly LocalServer server;
	readonly TaskCompletionSource<string> accountCookieSource = new();
	TaskCompletionSource pageLoadedSource = new();
	string newCookie = "";

	public AccountPage(string reproCase)
	{
		this.reproCase = reproCase;
		server = new LocalServer(HandleRequest);

		cookies.Add(new Cookie("app", "maui", "/", "127.0.0.1"));
		webView.Cookies = cookies;
		webView.Navigated += (_, _) => pageLoadedSource.TrySetResult();
		webView.Source = $"{server.Url}/home";

		var grid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
		grid.Add(result, 0, 0);
		grid.Add(webView, 0, 1);
		Content = grid;

		Loaded += async (_, _) => await AddCookieAndOpenAccountPage();

		ReproLog.Write($"case={reproCase} START");
	}

	async Task AddCookieAndOpenAccountPage()
	{
		await WaitForPage();

		// For example, the app got a new token while the user was reading the page
		var name = reproCase is "changed" ? "app" : "token";
		cookies.Add(new Cookie(name, "fresh", "/", "127.0.0.1"));
		newCookie = $"{name}=fresh";
		ReproLog.Write($"case={reproCase} ADDED {newCookie}");

		switch (reproCase)
		{
			// The bug: the user follows a link
			case "link":
			// The same with a new value for a cookie that the page already has
			case "changed":
				await TapLink();
				break;
			// The control: the app navigates
			case "source":
				webView.Source = $"{server.Url}/account";
				break;
			// Load the page again, which sends the cookies to the web view, before the user follows a link
			case "workaround":
				pageLoadedSource = new();
				webView.Source = $"{server.Url}/home";
				await WaitForPage();
				await TapLink();
				break;
			default:
				throw new ArgumentException($"Unknown case: {reproCase}");
		}

		await ShowResult(await accountCookieSource.Task);
	}

	// The pause lets the handler finish its cookie sync, which follows the navigation
	async Task WaitForPage()
	{
		await pageLoadedSource.Task;
		await Task.Delay(TimeSpan.FromSeconds(2));
	}

	Task TapLink() => webView.EvaluateJavaScriptAsync("document.links[0].click()");

	LocalServer.Response HandleRequest(string request, string cookie)
	{
		ReproLog.Write($"case={reproCase} REQUEST {request} Cookie: {(cookie.Length > 0 ? cookie : "(none)")}");

		switch (request)
		{
			case "GET /home":
				return new(Html("Home", "<a href='/account'>My account</a>"));

			case "GET /account":
				accountCookieSource.TrySetResult(cookie);
				return new(Html("My account", "<p>Your account.</p>"));

			default:
				return new("", "404 Not Found");
		}
	}

	async Task ShowResult(string cookie)
	{
		// The handler removes the cookie after the page has loaded
		await Task.Delay(TimeSpan.FromSeconds(3));

		var wasSent = cookie.Split("; ").Contains(newCookie, StringComparer.Ordinal);

		var isInContainer = cookies.GetCookies(new Uri(server.Url)).Any(x => $"{x.Name}={x.Value}" == newCookie);
		ReproLog.Write($"case={reproCase} DONE sent={ToYesNo(wasSent)} inContainer={ToYesNo(isInContainer)}");

		result.Text = wasSent && isInContainer
			? "OK: the new cookie value was sent and is still in WebView.Cookies."
			: $"BUG: the new cookie was sent: {ToYesNo(wasSent)}. It is still in WebView.Cookies: {ToYesNo(isInContainer)}.";
		result.Text += $"\nCookie header: {(cookie.Length > 0 ? cookie : "(none)")}";
	}

	static string ToYesNo(bool value) => value ? "yes" : "no";

	static string Html(string title, string body) =>
		$"<!DOCTYPE html><html><head><meta name='viewport' content='width=device-width'><title>{title}</title></head><body><h1>{title}</h1>{body}</body></html>";
}

public static class ReproLog
{
	static readonly Lock fileLock = new();

	public static void Write(string message)
	{
		var line = $"COOKIEREPRO {message}";
#if ANDROID
		Android.Util.Log.Info("COOKIEREPRO", line);
#else
		Console.WriteLine(line);
#endif
		// A Windows app has no console, so CI reads a file
		if (Environment.GetEnvironmentVariable("REPRO_LOG") is string path)
		{
			lock (fileLock)
			{
				File.AppendAllText(path, line + Environment.NewLine);
			}
		}
	}
}

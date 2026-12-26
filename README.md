# .NET MAUI: on iOS and Windows, a cookie added to `WebView.Cookies` after a page loaded is dropped when the user follows a link

Reported as [dotnet/maui#42499](https://github.com/dotnet/maui/issues/42499).

```csharp
// The page is already on the screen
cookies.Add(new Cookie("token", "fresh", "/", "127.0.0.1"));
// The user follows a link: the cookie isn't sent, and it is gone from the container
```

Android sends and keeps it.

The app runs a small web server on `127.0.0.1` and logs each request's `Cookie` header. No website is needed.

## Run it

With an iOS simulator booted (on a Mac):

```sh
dotnet run -f net11.0-ios --device <simulator UDID>
```

The app loads a page, adds a cookie and follows a link on its own. The app shows whether the cookie was sent and kept.

## Results

| Case | After the page loaded | Android | iOS | Windows |
| --- | --- | --- | --- | --- |
| `link` | Adds a cookie, the user follows a link | Sent and kept | **Dropped** | **Dropped** |
| `changed` | Gives an existing cookie a new value, the user follows a link | Sent and kept | **Old value sent and restored** | **Old value sent, new value lost** |
| `source` | Adds a cookie, the app changes `Source` (control) | Sent and kept | Sent and kept | Sent and kept |
| `workaround` | Adds a cookie, sets `Source` to the same page again, the user follows a link | Sent and kept | Sent and kept | Sent and kept |

Versions: .NET SDK 11.0.100, workload set 11.0.100.1, Microsoft.Maui.Controls 11.0.20. Android API 36.1 emulator, iOS 27.2 simulator.

[CI run with these results](https://github.com/TheCodeTraveler/maui-webview-late-cookie-dropped-repro/actions/runs/51906081428) (Windows: `windows-latest`, Windows Server 2025)

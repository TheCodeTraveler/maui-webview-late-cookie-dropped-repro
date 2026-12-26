using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Repro;

// A tiny HTTP server inside the app, so the repro needs no website and sees every Cookie header
public sealed class LocalServer
{
	readonly Func<string, string, Response> handleRequest;
	readonly TcpListener listener = new(IPAddress.Loopback, 0);

	public LocalServer(Func<string, string, Response> handleRequest)
	{
		this.handleRequest = handleRequest;

		listener.Start();
		new Thread(AcceptConnections) { IsBackground = true }.Start();
	}

	public string Url => $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";

	void AcceptConnections()
	{
		while (true)
		{
			var client = listener.AcceptTcpClient();
			new Thread(() => Respond(client)) { IsBackground = true }.Start();
		}
	}

	void Respond(TcpClient client)
	{
		using var connection = client;

		try
		{
			var stream = connection.GetStream();
			using var reader = new StreamReader(stream, Encoding.ASCII);

			// A web view may open a connection that it never uses
			if (reader.ReadLine() is not string requestLine)
			{
				return;
			}

			var cookie = "";
			var contentLength = 0;
			while (reader.ReadLine() is string header && header.Length > 0)
			{
				var (name, value) = header.Split(':', 2) is [var key, var rest] ? (key, rest.Trim()) : (header, "");
				if (name.Equals("Cookie", StringComparison.OrdinalIgnoreCase))
				{
					cookie = value;
				}
				else if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
				{
					contentLength = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
				}
			}

			// An unread body makes the closing connection reset
			reader.ReadBlock(new char[contentLength]);

			var parts = requestLine.Split(' ');
			var response = handleRequest($"{parts[0]} {parts[1]}", cookie);

			var body = Encoding.UTF8.GetBytes(response.Html);
			var head = $"HTTP/1.1 {response.Status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n{response.Headers}\r\n";
			stream.Write(Encoding.ASCII.GetBytes(head));
			stream.Write(body);
		}
		catch (IOException exception)
		{
			ReproLog.Write($"server connection closed early: {exception.Message}");
		}
	}

	public sealed record Response(string Html, string Status = "200 OK", string Headers = "");
}

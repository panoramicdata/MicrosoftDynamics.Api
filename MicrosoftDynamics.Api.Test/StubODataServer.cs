using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MicrosoftDynamics.Api.Test;

/// <summary>
/// A local HTTP server that answers each request from a function of its raw URL, and records what it received.
/// </summary>
internal sealed class StubODataServer : IDisposable
{
	private readonly HttpListener _listener = new();
	private readonly Func<string, string?> _respond;
	private readonly Task _loop;

	public StubODataServer(Func<Uri, string, string?> respond)
	{
		ArgumentNullException.ThrowIfNull(respond);

		var port = FreePort();
		BaseUri = new Uri($"http://localhost:{port}/");
		_respond = rawUrl => respond(BaseUri, rawUrl);
		_listener.Prefixes.Add(BaseUri.AbsoluteUri);
		_listener.Start();
		_loop = Task.Run(ServeAsync);
	}

	public Uri BaseUri { get; }

	public List<(string RawUrl, string? Authorization)> Requests { get; } = [];

	public void Dispose()
	{
		_listener.Stop();
		_listener.Close();
		_ = _loop.Wait(TimeSpan.FromSeconds(5));
	}

	private async Task ServeAsync()
	{
		while (_listener.IsListening)
		{
			HttpListenerContext context;
			try
			{
				context = await _listener.GetContextAsync().ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
			{
				return;
			}

			var rawUrl = context.Request.RawUrl ?? string.Empty;
			lock (Requests)
			{
				Requests.Add((rawUrl, context.Request.Headers["Authorization"]));
			}

			var body = _respond(rawUrl);
			context.Response.StatusCode = body is null ? 404 : 200;
			context.Response.ContentType = "application/json; odata.metadata=minimal";
			var bytes = Encoding.UTF8.GetBytes(body ?? """{"error":{"code":"0x0","message":"Not found"}}""");
			await context.Response.OutputStream.WriteAsync(bytes).ConfigureAwait(false);
			context.Response.Close();
		}
	}

	private static int FreePort()
	{
		using var probe = new TcpListener(IPAddress.Loopback, 0);
		probe.Start();
		var port = ((IPEndPoint)probe.LocalEndpoint).Port;
		probe.Stop();
		return port;
	}
}

using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Ets2u.Core;
using Ets2u.Core.Display;
using Ets2u.Core.Features;

namespace Ets2u.App;

/// <summary>
/// A small HTTP server on 127.0.0.1 only, so other programs on this PC can drive the destination
/// display. Off unless turned on. Requests:
/// <list type="bullet">
/// <item><c>GET /status</c>: JSON with the live state and the size hint.</item>
/// <item><c>POST /display/image</c>: an override picture; body = a PNG, JPG, BMP or GIF. Optional query: <c>led=FFCC00</c>
/// (one LED colour), <c>look=dots|plain</c>, <c>fit=fit|fill|stretch</c>, <c>size=160x24</c>.</item>
/// <item><c>POST /display/text</c>: body = the text (UTF-8); a second line becomes the smaller row.</item>
/// <item><c>POST /display/preset/{name}</c>: a gallery picture.</item>
/// <item><c>DELETE /display</c>: wash the override off.</item>
/// </list>
/// TcpListener rather than HttpListener: no URL reservation or admin rights needed.
/// </summary>
public sealed class DisplayApi : IDisposable
{
    const int MaxBody = 16 << 20;
    readonly LiveDisplay _live;
    readonly Func<BusDisplaySettings> _settings;
    readonly TcpListener _listener;
    readonly CancellationTokenSource _stop = new();

    public int Port { get; }

    public DisplayApi(LiveDisplay live, Func<BusDisplaySettings> settings, int port)
    {
        _live = live;
        _settings = settings;
        Port = port;
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        _ = Task.Run(Accept);
    }

    async Task Accept()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch (Exception) { break; }
            _ = Task.Run(() => Serve(client));
        }
    }

    async Task Serve(TcpClient client)
    {
        using var _ = client;
        client.ReceiveTimeout = client.SendTimeout = 10000;
        var stream = client.GetStream();
        int status = 200;
        string reply;
        try
        {
            var (method, target, body) = await Read(stream);
            (status, reply) = Handle(method, target, body);
        }
        catch (Exception ex) when (ex is IOException or FormatException or InvalidOperationException or NotSupportedException or ArgumentException or FileFormatException)
        {
            (status, reply) = (400, Json(new { ok = false, error = ex.Message }));
        }
        var bytes = Encoding.UTF8.GetBytes(reply);
        var head = $"HTTP/1.1 {status} {(status == 200 ? "OK" : "Error")}\r\nContent-Type: application/json; charset=utf-8\r\n" +
                   $"Content-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
            await stream.WriteAsync(bytes);
        }
        catch (IOException) { }
    }

    (int, string) Handle(string method, string target, byte[] body)
    {
        var path = target.Split('?')[0].TrimEnd('/');
        var query = (target.Contains('?') ? target[(target.IndexOf('?') + 1)..] : "")
            .Split('&', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2))
            .ToDictionary(p => Uri.UnescapeDataString(p[0]).ToLowerInvariant(), p => p.Length > 1 ? Uri.UnescapeDataString(p[1]) : "");
        switch (method, path)
        {
            case ("GET", "/status"):
                return (200, Json(new { ok = true, live = _live.Status, maxLeds = $"{SignRender.MaxDots.Width}x{SignRender.MaxDots.Height}" }));
            case ("POST", "/display/image"):
            {
                if (body.Length == 0) throw new FormatException("Send the picture as the request body.");
                // WPF's decoders belong on its own thread.
                var picture = System.Windows.Application.Current.Dispatcher.Invoke(() => DisplayPictures.Decode(new MemoryStream(body)));
                var style = _settings().OverrideStyle.Clone();
                if (query.TryGetValue("led", out var led)) style.LedColor = led;
                if (query.TryGetValue("look", out var look)) style.Look = look == "plain" ? SignLook.Plain : SignLook.LedDots;
                if (query.TryGetValue("fit", out var fit)) style.Fit = Enum.Parse<SignFit>(fit, ignoreCase: true);
                if (query.TryGetValue("size", out var size)) (style.Width, style.Height) = PanelMarkup.ParseSize(size);
                _live.ShowPicture(picture, style);
                return (200, Json(new { ok = true, hint = SignRender.SizeHint(picture, style) }));
            }
            case ("POST", "/display/text"):
            {
                var lines = Encoding.UTF8.GetString(body).Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length == 0) throw new FormatException("Send the text as the request body.");
                _live.ShowText(lines[0].Trim(), lines.Length > 1 ? lines[1].Trim() : null);
                return (200, Json(new { ok = true }));
            }
            case ("DELETE", "/display"):
                _live.Clear();
                return (200, Json(new { ok = true }));
        }
        if (method == "POST" && path.StartsWith("/display/preset/"))
        {
            var name = Uri.UnescapeDataString(path["/display/preset/".Length..]);
            var settings = _settings();
            var preset = settings.Presets.FirstOrDefault(p => string.Equals(p.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (preset is null) return (404, Json(new { ok = false, error = $"No override picture nicknamed \"{name}\"." }));
            return (200, Json(new { ok = true, said = _live.ShowPreset(preset, settings.OverrideStyle) }));
        }
        return (404, Json(new { ok = false, error = "Unknown request. See GET /status, POST /display/image, /display/text, /display/preset/{name}, DELETE /display." }));
    }

    static async Task<(string Method, string Target, byte[] Body)> Read(NetworkStream stream)
    {
        var head = new List<byte>();
        var one = new byte[1];
        while (!(head.Count >= 4 && head[^4] == '\r' && head[^3] == '\n' && head[^2] == '\r' && head[^1] == '\n'))
        {
            if (await stream.ReadAsync(one) == 0) throw new IOException("The request ended early.");
            head.Add(one[0]);
            if (head.Count > 16384) throw new FormatException("The request's headers are too long.");
        }
        var lines = Encoding.ASCII.GetString(head.ToArray()).Split("\r\n");
        var first = lines[0].Split(' ');
        if (first.Length < 2) throw new FormatException("Not an HTTP request.");
        var length = lines.Select(l => l.Split(':', 2)).Where(p => p.Length == 2 && p[0].Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            .Select(p => int.Parse(p[1].Trim())).FirstOrDefault();
        if (length is < 0 or > MaxBody) throw new FormatException($"The body is limited to {MaxBody >> 20} MB.");
        var body = new byte[length];
        await stream.ReadExactlyAsync(body);
        return (first[0].ToUpperInvariant(), first[1], body);
    }

    static string Json(object value) => JsonSerializer.Serialize(value);

    public void Dispose()
    {
        _stop.Cancel();
        try { _listener.Stop(); }
        catch (SocketException ex) { AppDirs.Log("Display API: " + ex.Message); }
    }
}

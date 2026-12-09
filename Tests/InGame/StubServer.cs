using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace RimConnection.Tests.InGame;

public sealed record RegisteredCommand(string actionHash, string name, string description, string category, string prefix);

public sealed record QueuedCommand(string actionHash, int amount, string boughtBy);

// Stands in for the RimConnect server, which is private. It answers the requests the mod makes
// (see API/RimConnectAPI.cs), remembers what the mod sent, and hands out the commands a test
// queues. A Debug build of the mod talks to http://localhost:8080, so that is where it listens.
public sealed class StubServer : IDisposable
{
    public const string Url = "http://localhost:8080/";
    private const string Token = "stub-token";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpListener listener = new();
    private readonly string secret;
    private readonly object gate = new();
    private readonly List<QueuedCommand> waiting = new();

    public ConcurrentQueue<string> SecretsTried { get; } = new();
    public ConcurrentQueue<RegisteredCommand> Registered { get; } = new();
    public ConcurrentQueue<int> PacketNumbers { get; } = new();
    public ConcurrentQueue<string> WorldNames { get; } = new();
    public ConcurrentQueue<int> Acknowledged { get; } = new();
    public ConcurrentQueue<string> Unexpected { get; } = new();
    private int polls;
    private int handedOut;
    private long lastPollTicks = DateTime.UtcNow.Ticks;

    public TimeSpan SinceLastPoll => DateTime.UtcNow - new DateTime(Interlocked.Read(ref lastPollTicks), DateTimeKind.Utc);

    private int dropped;

    // While true the server drops every connection without answering, as a server that is down
    // or unreachable would
    public volatile bool Offline;

    public int Dropped => Volatile.Read(ref dropped);
    public int Polls => Volatile.Read(ref polls);
    public int HandedOut => Volatile.Read(ref handedOut);

    public StubServer(string secret)
    {
        this.secret = secret;
    }

    public void Start()
    {
        listener.Prefixes.Add(Url);
        try
        {
            listener.Start();
        }
        catch (HttpListenerException error)
        {
            throw new InvalidOperationException(
                $"Could not listen on {Url} ({error.Message}). A Debug build of the mod only talks to that address, " +
                "so stop whatever is using port 8080 (the RimConnect backend's dev server, perhaps) and run the tests again.");
        }
        _ = Task.Run(Serve);
    }

    // Commands for the mod to collect the next time it asks, as viewers' purchases would be
    public void Queue(IEnumerable<QueuedCommand> commands)
    {
        lock (gate)
        {
            waiting.AddRange(commands);
        }
    }

    private async Task Serve()
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (Exception) when (!listener.IsListening)
            {
                return;
            }
            catch (Exception error)
            {
                // A connection the game dropped. Note it and keep serving.
                Unexpected.Enqueue($"While waiting for a request: {error.Message}");
                continue;
            }

            if (Offline)
            {
                Interlocked.Increment(ref dropped);
                context.Response.Abort();
                continue;
            }

            try
            {
                await Answer(context);
            }
            catch (Exception error)
            {
                Unexpected.Enqueue($"{context.Request.HttpMethod} {context.Request.Url?.AbsolutePath}: {error.Message}");
                context.Response.StatusCode = 500;
                context.Response.Close();
            }
        }
    }

    private async Task Answer(HttpListenerContext context)
    {
        var request = context.Request;
        var route = $"{request.HttpMethod} {request.Url!.AbsolutePath.TrimEnd('/')}";
        using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
        var body = await reader.ReadToEndAsync();

        if (route == "POST /auth/mod")
        {
            var tried = JsonDocument.Parse(body).RootElement.GetProperty("secret").GetString() ?? "";
            SecretsTried.Enqueue(tried);
            if (tried != secret)
            {
                await Reply(context, 401, new { success = false, message = "No User found with associated secret" });
                return;
            }
            await Reply(context, 200, new { token = Token });
            return;
        }

        // Everything else needs the token that /auth/mod handed out
        if (request.Headers["Authorization"] != $"Bearer {Token}")
        {
            await Reply(context, 401, new { success = false, message = "No authorization token provided" });
            return;
        }

        switch (route)
        {
            case "POST /command/valid":
                var packet = JsonDocument.Parse(body).RootElement;
                PacketNumbers.Enqueue(packet.GetProperty("packetNumber").GetInt32());
                foreach (var command in packet.GetProperty("validCommands").Deserialize<List<RegisteredCommand>>(Json)!)
                {
                    Registered.Enqueue(command);
                }
                await Reply(context, 200, new { success = true });
                return;

            case "GET /command/valid":
                // The server's copy of each command's price and cooldowns. The stub keeps the mod's defaults.
                var options = Registered.Select(command => new { command.actionHash, localCooldownMs = 120000, globalCooldownMs = 60000, costSilverStore = 0 });
                await Reply(context, 200, new { commands = options });
                return;

            case "GET /command/list":
                List<QueuedCommand> collected;
                lock (gate)
                {
                    collected = waiting.ToList();
                    waiting.Clear();
                }
                Interlocked.Increment(ref polls);
                Interlocked.Exchange(ref lastPollTicks, DateTime.UtcNow.Ticks);
                Interlocked.Add(ref handedOut, collected.Count);
                await Reply(context, 200, new { commands = collected });
                return;

            case "DELETE /command/list":
                Acknowledged.Enqueue(int.Parse(request.QueryString["toDelete"] ?? "0"));
                await Reply(context, 200, new { success = true });
                return;

            case "POST /mod/world":
                WorldNames.Enqueue(JsonDocument.Parse(body).RootElement.GetProperty("world").GetString() ?? "");
                await Reply(context, 200, new { success = true });
                return;

            case "GET /loyalty/config":
                await Reply(context, 200, new { silverAwardPoints = 30 });
                return;

            case "POST /loyalty/config":
            case "POST /command/options":
                await Reply(context, 200, new { success = true });
                return;

            default:
                Unexpected.Enqueue(route);
                await Reply(context, 404, new { success = false, message = $"The stub server has no answer for {route}" });
                return;
        }
    }

    private static async Task Reply(HttpListenerContext context, int status, object body)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(body);
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes);
        context.Response.Close();
    }

    public void Dispose()
    {
        if (listener.IsListening)
        {
            listener.Stop();
        }
        listener.Close();
    }
}

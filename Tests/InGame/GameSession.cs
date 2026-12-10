using System.Diagnostics;
using System.Text.RegularExpressions;

namespace RimConnection.Tests.InGame;

// Starts the real game with the mod that was just built, against the stub server, and keeps it
// running for all the in-game tests. The game uses a save-data folder of its own, so your saves,
// settings and mod list are not touched.
//
// Environment variables:
//   RIMWORLD_BASE_PATH        the RimWorld folder (the build needs this too)
//   RIMCONNECT_TEST_HEADLESS  set to 1 to run the game with no window. Quicker to ignore, but the
//                             game stops ticking after the inspiration commands in this mode, so
//                             the test that runs every command fails there.
//   RIMCONNECT_TEST_KEEP_OPEN set to 1 to leave the game running when the tests finish
public sealed class GameSession : IAsyncLifetime
{
    // The mod asks the server for commands every 30 seconds (ServerPoller.cs)
    public static readonly TimeSpan OnePoll = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromMinutes(4);
    private static readonly Regex ErrorLine = new(@" ERROR \[", RegexOptions.Compiled);

    public const string Secret = "in-game-test-secret";

    // What the mod logs when the server has accepted its secret (API/RimConnectAPI.cs)
    private const string SignedInLine = "Successfully authenticated with server!";

    private Process? game;
    private DateTime launchedAt;
    private string saveData = "";

    public StubServer Server { get; } = new(Secret);

    // Why the in-game tests cannot run on this machine, or null when they can
    public string? Unavailable { get; private set; }

    // True once the test colony has loaded and the mod has reported its world's name
    public bool ColonyLoaded { get; private set; }

    // Error lines logged between the game starting and the colony finishing loading
    public IReadOnlyList<string> StartupErrors { get; private set; } = Array.Empty<string>();

    // Why the game's log cannot be relied on, or null when it can. The tests that look for errors
    // look in the log, so with no log to read they would pass without having checked anything.
    public string? LogUnreadable { get; private set; }

    public static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "AppData", "LocalLow", "Ludeon Studios", "RimWorld by Ludeon Studios", "Logs", "Player.log");

    public async ValueTask InitializeAsync()
    {
        var rimWorld = Environment.GetEnvironmentVariable("RIMWORLD_BASE_PATH") ?? "";
        var executable = Path.Combine(rimWorld, "RimWorld.exe");
        if (!OperatingSystem.IsWindows())
        {
            Unavailable = "The in-game tests only know how to start RimWorld on Windows.";
            return;
        }
        if (!File.Exists(executable))
        {
            Unavailable = $"RimWorld is not installed at RIMWORLD_BASE_PATH ('{rimWorld}'), so the in-game tests were skipped.";
            return;
        }
        if (Process.GetProcessesByName("RimWorld").Length > 0)
        {
            throw new InvalidOperationException("RimWorld is already running. Close it first: the in-game tests start it with settings of their own.");
        }

        Server.Start();

        saveData = Path.Combine(AppContext.BaseDirectory, "savedata");
        if (Directory.Exists(saveData))
        {
            Directory.Delete(saveData, recursive: true);
        }
        WriteSaveData(rimWorld);

        // -quicktest skips the menus and starts a small colony straight away
        var arguments = $"-quicktest \"-savedatafolder={saveData.Replace('\\', '/')}\"";
        if (Environment.GetEnvironmentVariable("RIMCONNECT_TEST_HEADLESS") == "1")
        {
            arguments += " -Headless -NoCrashDialog";
        }
        launchedAt = DateTime.UtcNow;
        game = Process.Start(new ProcessStartInfo(executable, arguments)
        {
            WorkingDirectory = rimWorld,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        // The game repeats its log on standard output. Player.log has it all, so drop this copy
        // rather than let it flood the test results.
        game.OutputDataReceived += (_, _) => { };
        game.ErrorDataReceived += (_, _) => { };
        game.BeginOutputReadLine();
        game.BeginErrorReadLine();

        // The mod reports the world's name when the colony has loaded. If the mod could not load
        // or connect that never happens, so stop waiting soon after the first error is logged.
        var deadline = DateTime.UtcNow + LoadTimeout;
        DateTime? firstError = null;
        while (DateTime.UtcNow < deadline && Server.WorldNames.IsEmpty && game is { HasExited: false })
        {
            await Task.Delay(1000);
            if (firstError is null && ErrorsIn(ReadLog()).Count > 0)
            {
                firstError = DateTime.UtcNow;
            }
            if (firstError is not null && Server.SecretsTried.IsEmpty && DateTime.UtcNow - firstError > TimeSpan.FromSeconds(30))
            {
                break;
            }
        }

        ColonyLoaded = !Server.WorldNames.IsEmpty;
        // Errors come in bursts, so let the rest of one be written before reading them
        await Task.Delay(3000);
        var log = ReadLog();
        StartupErrors = ErrorsIn(log);

        // The server saw the mod sign in, so the log has to say so too. If it does not, what is
        // being read is not the log of the game that was just started.
        if (!Server.SecretsTried.IsEmpty && !log.Contains(SignedInLine))
        {
            LogUnreadable =
                $"The mod signed in to the test server, but the game log at {LogPath} does not have its \"{SignedInLine}\" line. " +
                "The in-game tests find errors by reading that log, so they cannot be trusted until it is found. Has RimWorld moved it?";
        }
    }

    // What became of the game process, for the message of a test that stopped hearing from it
    public string GameState => game switch
    {
        null => "The game was never started.",
        { HasExited: true } => $"The game process has exited with code {game.ExitCode}.",
        _ => "The game process is still running.",
    };

    // Everything the game has logged since this run started it
    public string ReadLog()
    {
        if (!File.Exists(LogPath) || File.GetLastWriteTimeUtc(LogPath) < launchedAt)
        {
            return "";
        }
        using var stream = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static IReadOnlyList<string> ErrorsIn(string log) =>
        log.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => ErrorLine.IsMatch(line)).ToList();

    public async Task<bool> WaitFor(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return true;
            }
            await Task.Delay(500, TestContext.Current.CancellationToken);
        }
        return condition();
    }

    private void WriteSaveData(string rimWorld)
    {
        var config = Directory.CreateDirectory(Path.Combine(saveData, "Config")).FullName;
        var version = File.ReadAllText(Path.Combine(rimWorld, "Version.txt")).Trim();

        // Harmony, the base game and this build of the mod. A Workshop copy of RimConnect has the
        // same package id; the game gives that one a _steam suffix, so this names the local build.
        File.WriteAllText(Path.Combine(config, "ModsConfig.xml"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <ModsConfigData>
              <version>{version}</version>
              <activeMods>
                <li>brrainz.harmony</li>
                <li>ludeon.rimworld</li>
                <li>betterscenes.rimconnect</li>
              </activeMods>
              <knownExpansions />
            </ModsConfigData>
            """);

        // runInBackground keeps the game ticking while its window does not have the focus
        File.WriteAllText(Path.Combine(config, "Prefs.xml"), """
            <?xml version="1.0" encoding="utf-8"?>
            <PrefsData>
              <volumeGame>0</volumeGame>
              <volumeMusic>0</volumeMusic>
              <volumeAmbient>0</volumeAmbient>
              <screenWidth>1280</screenWidth>
              <screenHeight>720</screenHeight>
              <fullscreen>False</fullscreen>
              <runInBackground>True</runInBackground>
              <devMode>True</devMode>
              <pauseOnLoad>False</pauseOnLoad>
              <automaticPauseMode>Never</automaticPauseMode>
              <resetModsConfigOnCrash>False</resetModsConfigOnCrash>
              <langFolderName>English</langFolderName>
            </PrefsData>
            """);

        // What a streamer does by pasting their secret into Options > Mod Settings > RimConnect
        File.WriteAllText(Path.Combine(config, "Mod_RimConnect_RimConnection.xml"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <SettingsBlock>
              <ModSettings Class="RimConnection.RimConnectSettings">
                <secret>{Secret}</secret>
                <silverAwardPoints>30</silverAwardPoints>
              </ModSettings>
            </SettingsBlock>
            """);
    }

    public ValueTask DisposeAsync()
    {
        if (game is { HasExited: false } && Environment.GetEnvironmentVariable("RIMCONNECT_TEST_KEEP_OPEN") != "1")
        {
            game.Kill(entireProcessTree: true);
            game.WaitForExit(15000);
        }
        game?.Dispose();
        Server.Dispose();
        return ValueTask.CompletedTask;
    }
}

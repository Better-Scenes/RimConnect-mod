using Xunit.Sdk;
using Xunit.v3;

namespace RimConnection.Tests.InGame;

// Smoke tests in the real game. They start RimWorld once (see GameSession), so they need the
// game installed and take a few minutes. Where it is not installed they are reported as skipped.
[TestMethodOrderer(typeof(ColonyWreckingTestLast))]
public class InGameTests(GameSession session) : IClassFixture<GameSession>
{
    // Every category the mod offers, grouped by the kind of thing it does to the game. The order
    // is the order they are run in: the ones that wreck the colony go last.
    private static readonly (string Family, string[] Categories)[] Families =
    [
        ("Things dropped in", ["Apparel", "Consumables", "Drugs", "Furniture", "Item", "Leather", "Meat", "Melee Weapons", "Metals", "Ranged Weapons"]),
        ("Weather and conditions", ["Weather", "Game Condition"]),
        ("Colonists", ["Colonists", "Colonist State", "Health effect"]),
        ("Animals", ["Tame Animals", "Untame Animals"]),
        ("Events", ["Event"]),
        ("Mental breaks", ["Mental Break"]),
        ("Orbital strikes", ["Orbital"]),
    ];

    private StubServer Server => session.Server;

    private void RequireGame()
    {
        Assert.SkipWhen(session.Unavailable is not null, session.Unavailable ?? "");
        Assert.True(session.LogUnreadable is null, session.LogUnreadable);
    }

    private void RequireColony()
    {
        RequireGame();
        Assert.True(
            session.ColonyLoaded,
            "The test colony never loaded with the mod connected. The game log is at " + GameSession.LogPath +
            " and its first errors were:\n" + string.Join("\n", session.StartupErrors.Take(5)));
    }

    private IReadOnlyList<string> ErrorsLoggedSince(int logLength)
    {
        var log = session.ReadLog();
        return GameSession.ErrorsIn(log[Math.Min(logLength, log.Length)..]);
    }

    [Fact]
    public void The_game_and_the_mod_load_without_logging_an_error()
    {
        RequireGame();

        Assert.Empty(session.StartupErrors);
    }

    [Fact]
    public void The_mod_signs_in_with_the_secret_from_its_settings()
    {
        RequireGame();

        Assert.Equal([GameSession.Secret], Server.SecretsTried);
    }

    [Fact]
    public void The_colony_loads_with_the_mod_connected_and_reports_its_worlds_name()
    {
        RequireColony();

        Assert.All(Server.WorldNames, name => Assert.False(string.IsNullOrWhiteSpace(name)));
    }

    [Fact]
    public void The_mod_registers_commands_in_every_category_viewers_can_buy_from()
    {
        RequireColony();

        // The categories are the store's sections in the extension. A category missing here means a
        // whole kind of command has stopped being offered. One that is new has to be added to a
        // family above, or the test that runs every command will not run it.
        var expected = string.Join(", ", Families.SelectMany(family => family.Categories).Order());
        var registered = string.Join(", ", Server.Registered.Select(command => command.category).Distinct().Order());

        Assert.Equal(expected, registered);
    }

    [Fact]
    public void Every_registered_command_has_a_name_and_a_description()
    {
        RequireColony();

        var unnamed = Server.Registered.Where(command => string.IsNullOrWhiteSpace(command.name) || string.IsNullOrWhiteSpace(command.description));

        Assert.Empty(unnamed);
    }

    [Fact]
    public void No_two_registered_commands_share_a_hash()
    {
        RequireColony();

        // The game looks a command up by its hash, so of two commands with one hash only one can ever run
        var clashes = Server.Registered
            .GroupBy(command => command.actionHash)
            .Where(group => group.Count() > 1)
            .Select(group => string.Join(" = ", group.Select(command => $"{command.category}/{command.name}")));

        Assert.Empty(clashes);
    }

    [Fact]
    public void The_first_packet_of_commands_is_numbered_zero()
    {
        RequireColony();

        // Packet 0 is how the server knows the mod has reconnected
        Assert.Equal(0, Server.PacketNumbers.First());
    }

    [Fact]
    public async Task A_viewers_purchase_is_collected_on_the_next_poll_and_acknowledged()
    {
        RequireColony();
        var steel = Server.Registered.Single(command => command.category == "Metals" && command.name == "steel");
        var logBefore = session.ReadLog().Length;
        var handedOutBefore = Server.HandedOut;
        var acknowledgedBefore = Server.Acknowledged.Count;

        Server.Queue([new QueuedCommand(steel.actionHash, 30, "in_game_test_viewer")]);

        Assert.True(
            await session.WaitFor(() => Server.HandedOut == handedOutBefore + 1, GameSession.OnePoll),
            "The mod did not collect the purchase within one poll");
        Assert.True(
            await session.WaitFor(() => Server.Acknowledged.Count == acknowledgedBefore + 1, TimeSpan.FromSeconds(10)),
            "The mod did not tell the server it had taken the purchase");
        Assert.Equal(1, Server.Acknowledged.Last());

        // Give the game a moment to run it
        await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Empty(ErrorsLoggedSince(logBefore));
    }

    // Known bug: https://github.com/Better-Scenes/RimConnect-mod/issues/61. Remove Skip with the fix.
    [Fact(Skip = "Known bug, issue #61: every poll logs two errors while the server is unreachable")]
    public async Task A_poll_the_server_does_not_answer_is_not_an_error()
    {
        RequireColony();
        var logBefore = session.ReadLog().Length;
        var droppedBefore = Server.Dropped;

        // A streamer's connection drops, or the server restarts, in the middle of a game
        Server.Offline = true;
        try
        {
            Assert.True(
                await session.WaitFor(() => Server.Dropped > droppedBefore, GameSession.OnePoll),
                "The mod did not ask for commands while the server was offline");
            await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        }
        finally
        {
            Server.Offline = false;
        }

        Assert.Empty(ErrorsLoggedSince(logBefore));
    }

    [Fact]
    public async Task After_a_poll_the_server_did_not_answer_the_mod_collects_on_the_next_one()
    {
        RequireColony();
        var steel = Server.Registered.Single(command => command.category == "Metals" && command.name == "steel");
        var droppedBefore = Server.Dropped;
        Server.Offline = true;
        try
        {
            await session.WaitFor(() => Server.Dropped > droppedBefore, GameSession.OnePoll);
        }
        finally
        {
            Server.Offline = false;
        }
        var handedOutBefore = Server.HandedOut;

        Server.Queue([new QueuedCommand(steel.actionHash, 30, "in_game_test_viewer")]);

        Assert.True(
            await session.WaitFor(() => Server.HandedOut == handedOutBefore + 1, GameSession.OnePoll),
            "The mod did not collect a purchase on the poll after one that failed");
    }

    [Fact]
    public async Task Every_command_the_mod_offers_runs_in_the_game_without_an_error()
    {
        RequireColony();

        // One family at a time, so a failure says which kind of command caused it
        var failures = new List<string>();
        foreach (var (family, categories) in Families)
        {
            var failure = await RunEveryCommandIn(family, categories);
            if (failure is not null)
            {
                failures.Add(failure);
            }
            if (Server.SinceLastPoll > GameSession.OnePoll)
            {
                failures.Add($"The game stopped asking the server for commands after \"{family}\", so the rest were not run. {session.GameState}");
                break;
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n\n", failures));

        var pollsBefore = Server.Polls;
        Assert.True(
            await session.WaitFor(() => Server.Polls > pollsBefore, GameSession.OnePoll),
            $"The game stopped asking the server for commands after running them all. {session.GameState}");
    }

    // Queues one of each command in the categories, waits for the mod to collect them and the
    // game to run them, and returns a description of what went wrong, or null if nothing did
    private async Task<string?> RunEveryCommandIn(string family, string[] categories)
    {
        var commands = Server.Registered
            .Where(command => categories.Contains(command.category))
            .Select(command => new QueuedCommand(command.actionHash, 1, "in_game_test_viewer"))
            .ToList();
        var logBefore = session.ReadLog().Length;
        var handedOutBefore = Server.HandedOut;

        Server.Queue(commands);
        if (!await session.WaitFor(() => Server.HandedOut == handedOutBefore + commands.Count, GameSession.OnePoll))
        {
            return $"{family}: the mod did not collect its {commands.Count} commands within one poll";
        }

        // The game runs one collected command per tick, sixty ticks a second at normal speed
        await Task.Delay(TimeSpan.FromSeconds(5 + commands.Count / 20.0), TestContext.Current.CancellationToken);

        var errors = ErrorsLoggedSince(logBefore);
        return errors.Count == 0
            ? null
            : $"{family}: {errors.Count} errors logged while running {commands.Count} commands. The first few:\n  " + string.Join("\n  ", errors.Take(5));
    }
}

// The in-game tests share one colony, and the test that runs every command leaves it with raids,
// mental breaks and fires still going. Left to itself xunit picks an order that is stable but not
// one anyone chose, and nothing kept that test from running first. This holds it back
// until the others have had a quiet colony.
public sealed class ColonyWreckingTestLast : ITestMethodOrderer
{
    public IReadOnlyCollection<TTestMethod?> OrderTestMethods<TTestMethod>(IReadOnlyCollection<TTestMethod?> testMethods)
        where TTestMethod : ITestMethod =>
        testMethods
            .OrderBy(method => method?.MethodName == nameof(InGameTests.Every_command_the_mod_offers_runs_in_the_game_without_an_error))
            .ToList();
}

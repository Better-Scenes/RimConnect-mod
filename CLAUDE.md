# RimConnect mod

C# mod for RimWorld. This repository is public; the RimConnect server and Twitch extension are private. Build and run steps are in `README.md`.

## Commands

-   Build: `dotnet build Source/RimConnection/RimConnection.csproj -c Debug` with `RIMWORLD_BASE_PATH` set to the RimWorld folder. Needs the .NET 10 SDK. Output goes straight into `<RimWorld>\Mods\RimConnect`.
-   Run: `RimWorld.exe -quicktest -savedatafolder=<scratch folder>`, adding `-Headless` for no window.
-   Test: `dotnet test --project Tests/RimConnection.Tests.csproj`. Unit tests and a build check run anywhere. The in-game smoke tests start RimWorld against a stand-in server (`Tests/InGame/`), need the game closed and port 8080 free, and take about seven minutes; add `--filter-not-namespace RimConnection.Tests.InGame` to leave them out. CI runs everything but the in-game tests.
-   A change to what the mod does in game is checked by the in-game tests, then by reading `Player.log` (`%USERPROFILE%AppDataLocalLowLudeon StudiosRimWorld by Ludeon StudiosLogsPlayer.log`) for `ERROR` lines. A new action is covered automatically by the test that runs every command. Read "Tests" in `CONTRIBUTING.md` before adding or changing a test.
-   The stand-in server answers what `API/RimConnectAPI.cs` asks. Change a request there and change `Tests/InGame/StubServer.cs` to match.

## Conventions

-   Commits and pull requests follow `CONTRIBUTING.md` (Conventional Commits, one change per pull request).
-   A new action implements `IAction` and is added in `Actions/ActionList.cs`.
-   Game state is only touched on the main thread. `ServerPoller` fetches on a background task and queues commands for `GameComponentTick`.
-   Reproduce a bug in the game before filing it, and file it with the steps and the log.

## Gotchas

-   Releasing is in the README. Two things go wrong silently: uploading a Debug build, and uploading without `1.6\Assemblies`, which the build does not produce and players on 1.6 need. Only the Workshop item's owner (InfinitySamurai) can upload; uploading is never done by an assistant.
-   Debug builds talk to `http://localhost:8080`, Release builds to the live server (`Settings/Settings.cs`). Never publish a Debug build to the Workshop.
-   An action's hash is built from its name, description, category and prefix (`Actions/Action.cs`). The server stores each streamer's custom price and cooldowns against that hash, so rewording any of the four gives the action a new identity and every streamer loses their settings for it.
-   `Assemblies/` must contain `RestSharp.dll` and `0MultiplayerAPI.dll` beside `RimConnection.dll`. If they are missing the mod loads but every server call throws `TypeLoadException`.
-   The Workshop copy and a local build share the package id `betterscenes.rimconnect`. The game can have both installed but only one active.
-   The Multiplayer mod is optional. Anything marked `[SyncMethod]` has to stay deterministic or multiplayer games desync.
-   Each supported game version has its own folder (`1.6`, `1.7`) listed in `LoadFolders.xml` and `About/About.xml`.

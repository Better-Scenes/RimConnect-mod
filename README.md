# RimConnect mod for RimWorld

This repository is the mod half of RimConnect, a Twitch integration for RimWorld. It holds the actions viewers can trigger and the code that fetches them from the RimConnect server. To use RimConnect as a streamer or viewer, see the [wiki](https://github.com/Better-Scenes/RimConnect-mod/wiki).

The rest of this page is for people changing the mod. Commit and pull request conventions are in [CONTRIBUTING.md](CONTRIBUTING.md).

## Building

You need RimWorld 1.7 and the [.NET 10 SDK](https://dotnet.microsoft.com/download). RimWorld 1.7 runs mods on .NET 10, so Visual Studio is optional: any editor works.

1. Set an environment variable `RIMWORLD_BASE_PATH` to your RimWorld folder, for example `D:\SteamLibrary\steamapps\common\RimWorld`. The build writes straight into its `Mods` folder.
2. Build:

    ```
    dotnet build Source/RimConnection/RimConnection.csproj -c Debug
    ```

That creates `Mods\RimConnect` inside your RimWorld folder, ready to load. The game references come from the `Krafs.Rimworld.Ref` NuGet package, so the project compiles even without the game installed.

**Debug or Release matters.** A Debug build talks to a RimConnect server at `http://localhost:8080`. A Release build talks to the live server.

## Running

RimConnect needs [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077). Enable Harmony and RimConnect in the Mods menu. If you are also subscribed to RimConnect on the Workshop, the game lists both copies and only one can be active: pick the one from your `Mods` folder.

Two launch options make testing much faster:

```
RimWorld.exe -quicktest -savedatafolder=C:/rimconnect-test
```

-   `-quicktest` skips the menus and drops you into a small colony.
-   `-savedatafolder` keeps this run's settings, mod list and saves in a folder of their own, away from your real game. The first time, enable the mods in the Mods menu; the folder remembers.
-   `-Headless` runs the game with no window. It is not a complete stand-in: see [Tests](#tests).

Turn on Options, Development mode for the debug log and the debug actions menu. The log file is `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\Player.log`. A healthy start has these two lines (the count depends on your DLC and other mods):

```
Successfully authenticated with server!
Provided a total of 779 valid commands to the server
```

`Unable to Connect to RimConnect server.` means no server answered or the secret was wrong.

## Tests

```
dotnet test --project Tests/RimConnection.Tests.csproj
```

This builds the mod into your RimWorld folder, then runs three kinds of test:

-   **Unit tests** of the code with no game in it: the hash that identifies an action, and the packets the command list is sent in.
-   **A build check:** `1.7/Assemblies` holds the mod and the two libraries it needs and nothing else, and the mod folder has the files RimWorld reads to load it.
-   **In-game smoke tests:** these start the real game on a small test colony and check that the mod loads without logging an error, signs in, registers its commands, collects a viewer's purchase, and that every command the mod offers runs in the game without an error.

The in-game tests do not need the RimConnect server. `Tests/InGame/StubServer.cs` stands in for it on `http://localhost:8080`, answering the handful of requests the mod makes. They use a save-data folder of their own under `Tests/bin`, so your saves, settings and mod list are not touched.

They need:

-   Windows, with RimWorld at `RIMWORLD_BASE_PATH` and Harmony installed
-   RimWorld closed, and nothing else listening on port 8080
-   about seven minutes. A game window opens; leave it alone until the run ends.

A test run leaves a Debug build of the mod in `ModsRimConnect`. A Debug build talks to `http://localhost:8080`, not the live server, so a game started normally afterwards says `Unable to Connect to RimConnect server.` Before you play or stream, build it again in Release:

```
dotnet build Source/RimConnection/RimConnection.csproj -c Release
```

Where RimWorld is not installed, as in GitHub Actions, the in-game tests are reported as skipped and the rest still run. To run only the quick ones:

```
dotnet test --project Tests/RimConnection.Tests.csproj --filter-not-namespace RimConnection.Tests.InGame
```

Two environment variables change how the in-game tests run:

-   `RIMCONNECT_TEST_KEEP_OPEN=1` leaves the game running afterwards, to look at what the tests did.
-   `RIMCONNECT_TEST_HEADLESS=1` runs the game with no window. In this mode the game stops ticking after the inspiration commands, so the test that runs every command fails; the others pass.

A test marked `Skip` with an issue number is a known bug. What makes a good test is in [CONTRIBUTING.md](CONTRIBUTING.md#tests).

## Connecting to a server

The mod does nothing visible until it has a secret from a RimConnect server, pasted into Options, Mod Settings, RimConnect. The streamer gets it from the config page of the Twitch extension.

The server and the extension are private repositories. If you have access, both run on your machine without Twitch: start each with `yarn dev:local`, copy the secret from http://localhost:8081/config.html?role=broadcaster into a Debug build of the mod, and buy things from the store as a test viewer. Without access you can build the mod and check it loads cleanly, and a maintainer will test the rest on your pull request.

## Releasing

A release is an upload of the built mod folder to the [Steam Workshop item](https://steamcommunity.com/sharedfiles/filedetails/?id=1880784338). Steam only lets the account that created the item update it, which is InfinitySamurai's. Anyone can prepare the folder; the owner uploads it.

1. **Set the version.** `About/Manifest.xml` has `<version>`, and the description in `About/About.xml` ends with the same number.
2. **Build in Release, into an empty folder.** Delete `Mods\RimConnect` from your RimWorld folder first, then:

    ```
    dotnet build Source/RimConnection/RimConnection.csproj -c Release
    ```

    A Release build talks to the live server. A Debug build talks to `localhost` and must never be uploaded.

3. **Add the assemblies for the older game version.** The build only makes the folder for the current version (`1.7`). The upload replaces everything on the Workshop, so players still on 1.6 lose the mod unless `1.6\Assemblies` is in the folder too. Copy it from the copy Steam has installed for you:

    ```
    <Steam library>\steamapps\workshop\content\294100\1880784338\1.6
    ```

4. **Check the folder.** It should hold exactly this:

    ```
    1.6/Assemblies/   0MultiplayerAPI.dll  RestSharp.dll  RimConnection.dll
    1.7/Assemblies/   0MultiplayerAPI.dll  RestSharp.dll  RimConnection.dll
    About/            About.xml  Manifest.xml  Preview.png  PublishedFileId.txt
    Defs/  Languages/  LoadFolders.xml
    ```

    `PublishedFileId.txt` is what makes the upload update the existing item. Without it Steam creates a new one.

5. **Try it.** Start the game normally with this local copy active (not the Workshop one) and your own secret in the mod settings. The log should say `Successfully authenticated with server!` and `Provided a total of N valid commands to the server`.
6. **Upload.** With Steam running as the owner and Development mode on, open Mods, select the local RimConnect and use the upload button. [The RimWorld wiki](https://rimworldwiki.com/wiki/Modding_Tutorials/Distribution) has screenshots.
7. **Afterwards.** Add an entry to the [changelog](https://github.com/Better-Scenes/RimConnect-mod/wiki/Changelog) and tag the commit that was released.

## How the code is laid out

-   `Actions/`: everything a viewer can trigger. Each action implements `IAction` and is registered in `ActionList.cs`.
-   `API/`: calls to the RimConnect server and the data sent each way.
-   `IncidentWorkers/`: custom events, written here first and then wrapped in an action.
-   `ServerPoller.cs`: asks the server for new commands every 30 seconds and runs them on the game's main thread.

## Useful links

-   [RimWorld wiki: testing mods](https://rimworldwiki.com/wiki/Modding_Tutorials/Testing_mods)
-   [RimWorld wiki: setting up a solution](https://rimworldwiki.com/wiki/Modding_Tutorials/Setting_up_a_solution)
-   `ModUpdating.txt` in your RimWorld folder, Ludeon's own notes on mod structure and metadata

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
-   `-Headless` runs the game with no window, for automated checks.

Turn on Options, Development mode for the debug log and the debug actions menu. The log file is `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Logs\Player.log`. A healthy start has these two lines (the count depends on your DLC and other mods):

```
Successfully authenticated with server!
Provided a total of 779 valid commands to the server
```

`Unable to Connect to RimConnect server.` means no server answered or the secret was wrong.

## Connecting to a server

The mod does nothing visible until it has a secret from a RimConnect server, pasted into Options, Mod Settings, RimConnect. The streamer gets it from the config page of the Twitch extension.

The server and the extension are private repositories. If you have access, both run on your machine without Twitch: start each with `yarn dev:local`, copy the secret from http://localhost:8081/config.html?role=broadcaster into a Debug build of the mod, and buy things from the store as a test viewer. Without access you can build the mod and check it loads cleanly, and a maintainer will test the rest on your pull request.

## How the code is laid out

-   `Actions/`: everything a viewer can trigger. Each action implements `IAction` and is registered in `ActionList.cs`.
-   `API/`: calls to the RimConnect server and the data sent each way.
-   `IncidentWorkers/`: custom events, written here first and then wrapped in an action.
-   `ServerPoller.cs`: asks the server for new commands every 30 seconds and runs them on the game's main thread.

## Useful links

-   [RimWorld wiki: testing mods](https://rimworldwiki.com/wiki/Modding_Tutorials/Testing_mods)
-   [RimWorld wiki: setting up a solution](https://rimworldwiki.com/wiki/Modding_Tutorials/Setting_up_a_solution)
-   `ModUpdating.txt` in your RimWorld folder, Ludeon's own notes on mod structure and metadata

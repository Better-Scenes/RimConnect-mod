using System.Xml.Linq;

namespace RimConnection.Tests.Build;

// Checks what the build leaves in the RimWorld Mods folder. Building the tests builds the mod,
// so this always looks at a fresh build.
public class BuildOutputTests
{
    private static string ModFolder()
    {
        var rimWorld = Environment.GetEnvironmentVariable("RIMWORLD_BASE_PATH");
        Assert.False(
            string.IsNullOrEmpty(rimWorld),
            "RIMWORLD_BASE_PATH is not set. The build writes the mod to <RIMWORLD_BASE_PATH>/Mods/RimConnect, so set it before building or testing.");
        return Path.Combine(rimWorld!, "Mods", "RimConnect");
    }

    [Fact]
    public void The_Assemblies_folder_holds_the_mod_and_the_two_libraries_it_needs_and_nothing_else()
    {
        var assemblies = Path.Combine(ModFolder(), "1.7", "Assemblies");
        Assert.True(Directory.Exists(assemblies), $"The build did not create {assemblies}");

        var libraries = string.Join(", ", Directory.GetFiles(assemblies, "*.dll").Select(Path.GetFileName).Order());

        // RimWorld only loads what is in this folder. Without RestSharp and the Multiplayer API
        // the mod loads but cannot talk to the server. Anything else would ship to players.
        Assert.Equal("0MultiplayerAPI.dll, RestSharp.dll, RimConnection.dll", libraries);
    }

    [Fact]
    public void The_mod_folder_has_the_files_RimWorld_reads_to_list_and_load_the_mod()
    {
        var modFolder = ModFolder();

        Assert.True(File.Exists(Path.Combine(modFolder, "About", "About.xml")), "About/About.xml is missing");
        Assert.True(File.Exists(Path.Combine(modFolder, "LoadFolders.xml")), "LoadFolders.xml is missing");

        // RimWorld 1.7 loads the folders listed under <v1.7>: the mod's root and its 1.7 folder
        var foldersFor17 = XDocument.Load(Path.Combine(modFolder, "LoadFolders.xml")).Root!.Element("v1.7")!.Elements("li").Select(folder => folder.Value);
        Assert.Equal(new[] { "/", "1.7" }, foldersFor17);
    }
}

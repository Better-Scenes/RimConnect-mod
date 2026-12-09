namespace RimConnection.Tests.Unit;

// The server stores each streamer's price and cooldowns for an action against its hash. If the
// hash of an existing action changes, every streamer loses their settings for it.
public class ActionHashTests
{
    private sealed class TestAction : global::RimConnection.Action
    {
        public override void Execute(int amount, string boughtBy) { }
    }

    private static TestAction Raid() => new()
    {
        Name = "Raid",
        Description = "Sends a raid at the colony",
        Category = "Event",
        Prefix = "Trigger",
    };

    [Fact]
    public void The_hash_is_the_SHA1_of_the_name_description_category_and_prefix()
    {
        // printf 'RaidSends a raid at the colonyEventTrigger' | sha1sum
        Assert.Equal("41609D94D1C20BB1BDEE7C1F93580F6BD5139CB7", Raid().GenerateActionHash());
    }

    [Fact]
    public void Rewording_the_prefix_gives_the_action_a_different_hash()
    {
        var action = Raid();
        action.Prefix = "Spawn";

        // printf 'RaidSends a raid at the colonyEventSpawn' | sha1sum
        Assert.Equal("6FF11DA0BA57E37020D67802686832D8B2DE5A80", action.GenerateActionHash());
    }

    [Fact]
    public void The_price_and_cooldowns_are_not_part_of_the_hash()
    {
        var action = Raid();
        action.CostSilverStore = 5000;
        action.LocalCooldownMs = 1;
        action.GlobalCooldownMs = 1;
        action.ShouldShowAmount = true;

        Assert.Equal("41609D94D1C20BB1BDEE7C1F93580F6BD5139CB7", action.GenerateActionHash());
    }

    [Fact]
    public void What_is_sent_to_the_server_describes_the_action_and_carries_its_hash()
    {
        var action = Raid();
        action.CostSilverStore = 800;
        action.LocalCooldownMs = 120000;
        action.GlobalCooldownMs = 60000;

        var sent = action.ToApiCall();

        Assert.Equal("Raid", sent.name);
        Assert.Equal("Sends a raid at the colony", sent.description);
        Assert.Equal("Event", sent.category);
        Assert.Equal("Trigger", sent.prefix);
        Assert.Equal(800, sent.costSilverStore);
        Assert.Equal(120000, sent.localCooldownMs);
        Assert.Equal(60000, sent.globalCooldownMs);
        Assert.Equal("41609D94D1C20BB1BDEE7C1F93580F6BD5139CB7", sent.actionHash);
    }
}

namespace RimConnection.Tests.Unit;

// The mod sends its commands in packets of 1000. The server treats packet 0 as "the mod has
// reconnected" and the last packet as "the list is complete", so the numbering matters.
public class ValidCommandPayloadTests
{
    private static List<ValidCommand> Commands(int count) =>
        Enumerable.Range(0, count).Select(index => new ValidCommand { name = $"command {index}" }).ToList();

    private static List<ValidCommandListPostPayload> AllPackets(ValidCommandPayloadGenerator generator)
    {
        var packets = new List<ValidCommandListPostPayload>();
        while (generator.isThereAnotherChunk())
        {
            packets.Add(generator.getNextChunk());
        }
        return packets;
    }

    [Fact]
    public void A_list_of_2500_commands_goes_out_as_three_packets_of_1000_1000_and_500()
    {
        var packets = AllPackets(new ValidCommandPayloadGenerator(Commands(2500)));

        Assert.Equal(new[] { 1000, 1000, 500 }, packets.Select(packet => packet.validCommands.Count));
    }

    [Fact]
    public void Packets_are_numbered_from_zero_and_each_says_how_many_there_are()
    {
        var packets = AllPackets(new ValidCommandPayloadGenerator(Commands(2500)));

        Assert.Equal(new[] { 0, 1, 2 }, packets.Select(packet => packet.packetNumber));
        Assert.Equal(new[] { 3, 3, 3 }, packets.Select(packet => packet.totalPackets));
    }

    [Fact]
    public void Every_command_is_sent_once_and_in_order()
    {
        var packets = AllPackets(new ValidCommandPayloadGenerator(Commands(2500)));

        var sent = packets.SelectMany(packet => packet.validCommands).Select(command => command.name);
        Assert.Equal(Enumerable.Range(0, 2500).Select(index => $"command {index}"), sent);
    }

    [Fact]
    public void Exactly_1000_commands_fit_in_one_packet()
    {
        var packets = AllPackets(new ValidCommandPayloadGenerator(Commands(1000)));

        Assert.Equal(new[] { 1000 }, packets.Select(packet => packet.validCommands.Count));
        Assert.Equal(1, packets[0].totalPackets);
    }

    [Fact]
    public void One_command_over_1000_goes_in_a_second_packet()
    {
        var packets = AllPackets(new ValidCommandPayloadGenerator(Commands(1001)));

        Assert.Equal(new[] { 1000, 1 }, packets.Select(packet => packet.validCommands.Count));
    }

    [Fact]
    public void With_no_commands_there_is_nothing_to_send()
    {
        var generator = new ValidCommandPayloadGenerator(Commands(0));

        Assert.False(generator.isThereAnotherChunk());
    }
}

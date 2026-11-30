using System.Text.Json;

namespace DmxBox.Tests.Stack;

/// <summary>What the pages get of the levels the running sequences give: only the channels they light.</summary>
public sealed class SequenceLevelsTests
{
    [Fact]
    public void OnlyTheChannelsLitGoToThePagesHoweverManyUniversesTheProjectHas()
    {
        var time = new ManualTime();
        var desk = new Desk(time);
        desk.SetUniverses(16);
        desk.SetSequence(3, loop: true, [new Step("channel", 7, 200, 0, 1, 0), new Step("channel", 8000, 100, 0, 1, 0)]);
        desk.SetMemoryLevel(3, 255);
        time.Pass(0.5);

        Playback playback = desk.GetPlayback();
        Assert.Equal(16 * 512, playback.Levels.Length);   // the desk program keeps every channel
        ChannelLevels? lit = playback.SequenceLevels;
        Assert.NotNull(lit);
        Assert.Equal([7], lit.Channels);
        Assert.Equal([200], lit.Levels);

        string json = JsonSerializer.Serialize(playback, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"sequenceLevels\":{\"channels\":[7],\"levels\":[200]}", json);
        Assert.DoesNotContain("[0,0,0", json);             // no list of every channel
        Assert.True(json.Length < 600, $"{json.Length} characters");
    }

    [Fact]
    public void ChannelsAtZeroAreLeftOutAndNoneLitIsNone()
    {
        Assert.Null(ChannelLevels.Lit(new int[512]));

        ChannelLevels? lit = ChannelLevels.Lit([0, 0, 5, .. new int[508], 9]);
        Assert.NotNull(lit);
        Assert.Equal([3, 512], lit.Channels);
        Assert.Equal([5, 9], lit.Levels);
    }
}

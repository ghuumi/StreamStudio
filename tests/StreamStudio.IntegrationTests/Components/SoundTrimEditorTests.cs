using StreamStudio.App.Components.Shared;

namespace StreamStudio.IntegrationTests.Components;

public sealed class SoundTrimEditorTests
{
    [Fact]
    public void Removing_an_existing_end_trim_makes_the_editor_dirty()
    {
        Assert.True(SoundTrimEditor.IsDirty(
            duration: 10,
            start: 0,
            end: 10,
            savedStart: 0,
            savedEnd: 4));
    }

    [Fact]
    public void Keeping_the_saved_end_is_not_dirty()
    {
        Assert.False(SoundTrimEditor.IsDirty(
            duration: 10,
            start: 0,
            end: 4,
            savedStart: 0,
            savedEnd: 4));
    }
}

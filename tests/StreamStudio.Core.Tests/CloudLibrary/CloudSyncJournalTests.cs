using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Tests.CloudLibrary;

public sealed class CloudSyncJournalTests : IDisposable
{
    private static readonly string AssetA = new('a', 32);
    private static readonly string AssetB = new('b', 32);
    private static readonly string AssetC = new('c', 32);
    private static readonly string AssetD = new('d', 32);
    private static readonly DateTime Stamp = new(2025, 3, 4, 5, 6, 7, DateTimeKind.Utc);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-journal-" + Guid.NewGuid().ToString("N"));
    private readonly AppPaths _paths;
    private readonly CloudSyncJournal _journal;

    public CloudSyncJournalTests()
    {
        _paths = AppPaths.ForRoot(_root);
        _journal = Open();
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch (IOException)
        {
        }
    }

    private CloudSyncJournal Open() => new(_paths, NullLogger<CloudSyncJournal>.Instance);

    private string Write(string name, int length = 10)
    {
        var folder = Path.Combine(_root, "files");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, new byte[length]);
        File.SetLastWriteTimeUtc(path, Stamp);
        return path;
    }

    // Describes the file as it is now, the way a send does once it has dealt with it.
    private static CloudSyncEntry Entry(string path, CloudSyncState state, string? assetId = null)
    {
        var info = new FileInfo(path);
        return new CloudSyncEntry
        {
            Path = path,
            Bytes = info.Length,
            ModifiedTicks = info.LastWriteTimeUtc.Ticks,
            State = state,
            AssetId = assetId,
        };
    }

    [Fact]
    public void What_is_noted_is_still_there_after_a_restart()
    {
        var path = Write("a.mp4");
        _journal.Set(Entry(path, CloudSyncState.Sent, AssetA));
        _journal.MarkBroughtBack(AssetB);

        var reopened = Open();

        var entry = Assert.Single(reopened.Entries());
        Assert.Equal((path, CloudSyncState.Sent, AssetA), (entry.Path, entry.State, entry.AssetId));
        Assert.True(reopened.Has(AssetB));
    }

    [Fact]
    public void A_file_is_found_however_its_path_is_cased_and_noting_it_again_replaces_the_note()
    {
        var path = Write("Take 1.mp4");
        _journal.Set(Entry(path, CloudSyncState.Sending, AssetA));
        _journal.Set(Entry(path.ToLowerInvariant(), CloudSyncState.Sent, AssetA));

        Assert.Single(_journal.Entries());
        Assert.Equal(CloudSyncState.Sent, _journal.Find(path.ToUpperInvariant())?.State);
        Assert.Null(_journal.Find(Path.Combine(_root, "files", "other.mp4")));
    }

    [Theory]
    [InlineData(CloudSyncState.Sent, 0, 0, true)]
    [InlineData(CloudSyncState.KeptHere, 0, 0, true)]
    [InlineData(CloudSyncState.Sending, 0, 0, false)]
    [InlineData(CloudSyncState.Sent, 1, 0, false)]
    [InlineData(CloudSyncState.Sent, 0, 1, false)]
    [InlineData(CloudSyncState.KeptHere, 1, 0, false)]
    public void A_file_is_settled_only_when_it_was_sent_or_turned_down_and_has_not_changed(
        CloudSyncState state, int moreBytes, int laterTicks, bool settled)
    {
        var path = Write("a.mp4");
        var entry = Entry(path, state, state == CloudSyncState.Sent ? AssetA : null);
        _journal.Set(entry);

        Assert.Equal(settled, _journal.IsSettled(path, entry.Bytes + moreBytes, entry.ModifiedTicks + laterTicks));
    }

    [Fact]
    public void Only_a_sent_file_compares_its_name_when_checking_if_it_is_settled()
    {
        var path = Write("a.mp3");
        var entry = Entry(path, CloudSyncState.Sent, AssetA) with { Name = "Before.mp3" };
        _journal.Set(entry);

        Assert.True(_journal.IsSettled(path, entry.Bytes, entry.ModifiedTicks, "Before.mp3"));
        Assert.False(_journal.IsSettled(path, entry.Bytes, entry.ModifiedTicks, "After.mp3"));
        Assert.True(_journal.IsSettled(path, entry.Bytes, entry.ModifiedTicks));

        _journal.Set(entry with { State = CloudSyncState.KeptHere, AssetId = null, Name = null });
        Assert.True(_journal.IsSettled(path, entry.Bytes, entry.ModifiedTicks, "After.mp3"));
        Assert.True(Open().IsSettled(path, entry.Bytes, entry.ModifiedTicks, "After.mp3"));
    }

    [Fact]
    public void A_requested_sound_name_and_its_canonical_sound_survive_a_restart_and_upload_notes()
    {
        var path = Write("a.mp3");
        _journal.Set(Entry(path, CloudSyncState.Sent, AssetA) with { Name = "Before.mp3", SoundId = "canonical" });
        _journal.SetRequestedName(path, "After", "Before");

        var restarted = Open();
        var entry = restarted.Find(path)!;
        Assert.Equal(("canonical", "After", "Before"), (entry.SoundId, entry.RequestedName, entry.RequestedSoundName));
        restarted.SetUpload(entry with { Name = "After.mp3", SoundId = null, RequestedName = null, RequestedSoundName = null });
        var after = Open().Find(path)!;
        Assert.Equal(("canonical", "After", "Before"), (after.SoundId, after.RequestedName, after.RequestedSoundName));
    }

    [Fact]
    public void An_unconfirmed_name_has_a_bounded_retry_and_a_manual_retry_preserves_the_sent_file()
    {
        var path = Write("a.mp3");
        _journal.Set(Entry(path, CloudSyncState.Sent, AssetA) with { Name = "Before.mp3" });
        _journal.SetRequestedName(path, "After", "Before");
        _journal.NoteNameAttempt(AssetA, "After.mp3", Stamp.AddHours(1));

        var reopened = Open();
        var entry = reopened.Find(path)!;
        Assert.Equal(("Before.mp3", "After.mp3", "After"), (entry.Name, entry.AttemptedName, entry.RequestedName));
        Assert.True(reopened.IsSettled(path, entry.Bytes, entry.ModifiedTicks, "After.mp3", Stamp));
        Assert.False(reopened.IsSettled(path, entry.Bytes, entry.ModifiedTicks, "After.mp3", Stamp.AddHours(1)));
        Assert.False(reopened.IsSettled(path, entry.Bytes, entry.ModifiedTicks, "Different.mp3", Stamp));
        Assert.True(reopened.ResetNameAttempt(path));
        Assert.Equal(CloudSyncState.Sent, reopened.Find(path)!.State);
        Assert.Null(reopened.Find(path)!.AttemptedName);
        Assert.Equal("After", reopened.Find(path)!.RequestedName);
        reopened.ReconcileAsset(AssetA, "After.mp3", "sound");
        Assert.Equal("After.mp3", Open().Find(path)!.Name);
    }

    [Fact]
    public void Reconciling_a_shared_asset_updates_only_sent_entries_and_survives_a_restart()
    {
        var first = Write("first.mp3");
        var second = Write("second.mp3");
        var rejected = Write("rejected.mp3");
        var sending = Write("sending.mp3");
        var other = Write("other.mp3");
        _journal.Set(Entry(first, CloudSyncState.Sent, AssetA) with { Name = "First.mp3", SoundId = "first" });
        _journal.Set(Entry(second, CloudSyncState.Sent, AssetA) with { Name = "Second.mp3", SoundId = "second" });
        _journal.Set(Entry(rejected, CloudSyncState.KeptHere) with { SoundId = "rejected" });
        _journal.Set(Entry(sending, CloudSyncState.Sending, AssetA) with { SoundId = "sending" });
        _journal.Set(Entry(other, CloudSyncState.Sent, AssetB) with { Name = "Other.mp3", SoundId = "other" });

        _journal.ReconcileAsset(AssetA, "Canonical.mp3", "first");

        foreach (var journal in new[] { _journal, Open() })
        {
            Assert.Equal(("Canonical.mp3", "first"), (journal.Find(first)!.Name, journal.Find(first)!.SoundId));
            Assert.Equal(("Canonical.mp3", "first"), (journal.Find(second)!.Name, journal.Find(second)!.SoundId));
            Assert.Equal((CloudSyncState.KeptHere, "rejected"), (journal.Find(rejected)!.State, journal.Find(rejected)!.SoundId));
            Assert.Equal((CloudSyncState.Sending, "sending"), (journal.Find(sending)!.State, journal.Find(sending)!.SoundId));
            Assert.Equal(("Other.mp3", "other"), (journal.Find(other)!.Name, journal.Find(other)!.SoundId));
        }
    }

    [Fact]
    public void A_library_file_is_here_when_it_was_sent_or_brought_back_but_not_while_it_is_still_going_up()
    {
        _journal.Set(Entry(Write("sent.mp4"), CloudSyncState.Sent, AssetA));
        _journal.Set(Entry(Write("going.mp4"), CloudSyncState.Sending, AssetB));
        _journal.MarkBroughtBack(AssetC);

        Assert.True(_journal.Has(AssetA));
        Assert.False(_journal.Has(AssetB));
        Assert.True(_journal.Has(AssetC));
        Assert.False(_journal.Has(AssetD));
    }

    [Fact]
    public void A_library_file_counts_as_on_this_pc_only_while_the_file_it_was_sent_from_is_still_here_unchanged()
    {
        var same = Write("same.mp4");
        var longer = Write("longer.mp4");
        var touched = Write("touched.mp4");
        var gone = Write("gone.mp4");
        _journal.Set(Entry(same, CloudSyncState.Sent, AssetA));
        _journal.Set(Entry(longer, CloudSyncState.Sent, AssetB));
        _journal.Set(Entry(touched, CloudSyncState.Sent, AssetC));
        _journal.Set(Entry(gone, CloudSyncState.Sent, AssetD));
        _journal.Set(Entry(Write("going.mp4"), CloudSyncState.Sending, new string('e', 32)));
        _journal.Set(Entry(Write("skipped.mp4"), CloudSyncState.KeptHere));
        _journal.Set(Entry(Write("old.mp4"), CloudSyncState.Sent));
        _journal.MarkBroughtBack(new string('f', 32));

        File.AppendAllText(longer, "x");
        File.SetLastWriteTimeUtc(longer, Stamp);
        File.SetLastWriteTimeUtc(touched, Stamp.AddSeconds(1));
        File.Delete(gone);

        Assert.Equal([AssetA], _journal.AssetsOnThisPc().Order(StringComparer.Ordinal));

        // Asking about one library file gives the same answer, and looks at the disk again each time.
        Assert.True(_journal.IsOnThisPc(AssetA));
        Assert.All(
            new[] { AssetB, AssetC, AssetD, new string('e', 32), new string('f', 32), new string('9', 32) },
            id => Assert.False(_journal.IsOnThisPc(id)));
        File.Delete(same);
        Assert.False(_journal.IsOnThisPc(AssetA));
    }

    [Fact]
    public void A_library_file_that_two_identical_recordings_share_is_on_this_pc_while_either_is_left()
    {
        var first = Write("first.mp4");
        var second = Write("second.mp4");
        _journal.Set(Entry(first, CloudSyncState.Sent, AssetA));
        _journal.Set(Entry(second, CloudSyncState.Sent, AssetA));

        File.Delete(first);

        Assert.True(_journal.IsOnThisPc(AssetA));
        Assert.Contains(AssetA, _journal.AssetsOnThisPc());

        File.Delete(second);

        Assert.False(_journal.IsOnThisPc(AssetA));
        Assert.DoesNotContain(AssetA, _journal.AssetsOnThisPc());
    }

    [Fact]
    public void Forgetting_by_a_test_removes_only_what_it_picks_and_says_how_many()
    {
        var a = Write("a.mp4");
        var b = Write("b.mp4");
        var c = Write("c.mp3");
        _journal.Set(Entry(a, CloudSyncState.Sent, AssetA));
        _journal.Set(Entry(b, CloudSyncState.KeptHere));
        _journal.Set(Entry(c, CloudSyncState.Sent, AssetB));

        var count = _journal.ForgetWhere(e => e.Path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(2, count);
        Assert.Equal([c], _journal.Entries().Select(e => e.Path));
        Assert.Equal([c], Open().Entries().Select(e => e.Path));
        Assert.True(File.Exists(a));
        Assert.True(File.Exists(b));
        Assert.True(File.Exists(c));
    }

    [Fact]
    public void Forgetting_when_the_test_picks_nothing_changes_nothing()
    {
        _journal.Set(Entry(Write("a.mp4"), CloudSyncState.Sent, AssetA));

        Assert.Equal(0, _journal.ForgetWhere(_ => false));
        Assert.Single(_journal.Entries());
    }

    [Fact]
    public void Forgetting_library_files_clears_that_they_were_sent_and_that_they_were_brought_back()
    {
        var a = Write("a.mp4");
        var b = Write("b.mp4");
        var c = Write("c.mp4");
        var d = Write("d.mp4");
        _journal.Set(Entry(a, CloudSyncState.Sent, AssetA));
        _journal.Set(Entry(b, CloudSyncState.Sent, AssetB));
        _journal.Set(Entry(c, CloudSyncState.KeptHere));
        _journal.Set(Entry(d, CloudSyncState.Sending, AssetD));
        _journal.MarkBroughtBack(AssetA);
        _journal.MarkBroughtBack(AssetC);
        var forgotten = Entry(a, CloudSyncState.Sent, AssetA);

        _journal.ForgetAssets([AssetA, AssetC, AssetD]);

        foreach (var journal in new[] { _journal, Open() })
        {
            Assert.Equal([b, c], journal.Entries().Select(e => e.Path));
            Assert.False(journal.Has(AssetA));
            Assert.False(journal.Has(AssetC));
            Assert.True(journal.Has(AssetB));
            // The file is still on this PC, so the next send looks at it afresh.
            Assert.False(journal.IsSettled(a, forgotten.Bytes, forgotten.ModifiedTicks));
        }

        Assert.True(File.Exists(a));
        Assert.True(File.Exists(d));
    }

    [Fact]
    public void Forgetting_nothing_or_files_that_were_never_noted_changes_nothing()
    {
        _journal.Set(Entry(Write("a.mp4"), CloudSyncState.Sent, AssetA));
        _journal.MarkBroughtBack(AssetB);

        _journal.ForgetAssets([]);
        _journal.ForgetAssets([AssetC]);

        Assert.Single(_journal.Entries());
        Assert.True(_journal.Has(AssetA));
        Assert.True(_journal.Has(AssetB));
    }

    [Fact]
    public void A_brought_back_mark_that_is_not_a_library_file_name_is_ignored_after_a_restart()
    {
        _journal.MarkBroughtBack("../outside");
        _journal.MarkBroughtBack(AssetA);

        var reopened = Open();

        Assert.False(reopened.Has("../outside"));
        Assert.True(reopened.Has(AssetA));
    }
}

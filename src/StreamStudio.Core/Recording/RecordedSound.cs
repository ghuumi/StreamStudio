using StreamStudio.Core.Common;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Recording;

/// <summary>
/// A sound she recorded and saved: a WAV file in a temporary folder, waiting to be imported (which copies it into her
/// library). Call <see cref="Discard"/> once it has been imported, or if it isn't going to be.
/// </summary>
/// <remarks>
/// The recorder has already kept a copy in My recordings by the time it hands this over, and says so in
/// <see cref="LibraryProblem"/> when it couldn't. The same type is used for a recording picked out of My recordings: a
/// temporary copy, named after it, so a page treats it just like a file from Browse.
/// </remarks>
public sealed class RecordedSound
{
    private readonly string? _ownedFolder;

    public RecordedSound(string filePath, string name, string? ownedFolder = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        FilePath = filePath;
        Name = name;
        _ownedFolder = ownedFolder;
    }

    public string FilePath { get; }

    /// <summary>The untouched capture when the recorder trimmed it, if available. It is not used unless a page asks for it.</summary>
    public string? OriginalFilePath { get; init; }

    /// <summary>Where the selected sound sits in the untouched capture.</summary>
    public SoundTrim? Trim { get; init; }

    /// <summary>What she called it, made safe to use as a file name. The file is called this too.</summary>
    public string Name { get; }

    /// <summary>The soundboard group she chose in the recorder, when it was opened from a soundboard.</summary>
    public string? SoundboardGroupId { get; internal set; }

    /// <summary>
    /// Null when a copy was kept in My recordings. Otherwise why it wasn't. The sound itself is just as good either way:
    /// it still goes to the page that asked for it.
    /// </summary>
    public RecordingProblem? LibraryProblem { get; internal set; }

    /// <summary>
    /// Deletes the file, and the folder it was made in once that's empty. Nothing else is touched (the folder is never
    /// emptied), and this never fails: a file that's already gone, or in use, is left as it is.
    /// </summary>
    public void Discard()
    {
        SafeFile.TryDelete(FilePath);
        if (OriginalFilePath is not null) SafeFile.TryDelete(OriginalFilePath);
        if (_ownedFolder is not null) SafeFile.TryDeleteFolder(_ownedFolder, recursive: false);
    }
}

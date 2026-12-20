using Microsoft.Extensions.Logging;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tools;
using StreamStudio.Core.Common;

namespace StreamStudio.Core.Sounds.Recorder;

/// <summary>
/// Brings the sounds that are already on her soundboards into My recordings (0.14.0), so every Record area can use them.
/// Her soundboard isn't changed in any way: this only looks at which sounds are there, and copies their files.
/// </summary>
public interface ISoundboardImporter
{
    /// <summary>
    /// Copies each sound on her soundboards into My recordings, under the name it has on the soundboard. A sound that is
    /// already in My recordings is left out, so doing this again adds nothing. One that can't be found or read is skipped
    /// and counted. This never throws.
    /// </summary>
    Task<ImportOutcome> ImportAsync();
}

/// <summary>
/// Finds the sound files on her soundboards. It only ever reads: the studio settings are not written to (there is no
/// way to from here), and nothing in the media folder is changed, moved or deleted. A soundboard sound is a file name in
/// the studio settings, which is treated as untrusted: it must be a name Stream Studio makes, and the file must be
/// directly inside the media folder.
/// </summary>
public sealed class SoundboardImporter : ISoundboardImporter
{
    private readonly IStudioStateProvider _studio;
    private readonly AppPaths _paths;
    private readonly IRecordingLibrary _library;
    private readonly ILogger<SoundboardImporter> _logger;
    private readonly IToolLocator? _tools;

    public SoundboardImporter(IStudioStateProvider studio, AppPaths paths, IRecordingLibrary library, ILogger<SoundboardImporter> logger, IToolLocator? tools = null)
    {
        ArgumentNullException.ThrowIfNull(studio);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(logger);
        _studio = studio;
        _paths = paths;
        _library = library;
        _logger = logger;
        _tools = tools;
    }

    public async Task<ImportOutcome> ImportAsync()
    {
        var temporary = Path.Combine(_paths.RecordingTempDir, "soundboard-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (candidates, found, unreadable) = await Task.Run(() => Gather(temporary)).ConfigureAwait(false);
            var outcome = candidates.Count > 0
                ? await _library.ImportFilesAsync(candidates).ConfigureAwait(false)
                : new ImportOutcome(0, 0, 0, 0);
            _logger.LogInformation(
                "Soundboard sounds were looked at for My recordings: {Found} found, {Unreadable} couldn't be read.",
                found,
                unreadable);
            return outcome with { Found = found, Skipped = outcome.Skipped + unreadable };
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Bringing in the soundboard sounds hit a problem it didn't expect ({Problem}).", RecordingFiles.Describe(ex));
            return ImportOutcome.Failed(RecordingFiles.ProblemFor(ex));
        }
        finally
        {
            if (Directory.Exists(temporary)) SafeFile.TryDeleteFolder(temporary, recursive: true);
        }
    }

    private (List<ImportCandidate> Candidates, int Found, int Unreadable) Gather(string temporary)
    {
        var snapshot = SoundboardSoundFiles.Read(_studio.Current, _paths.MediaDir, temporary,
            _tools?.FfmpegPath ?? SoundboardSoundFiles.FindFfmpeg(_paths.ToolsDir));
        return (snapshot.Files.Select(file => new ImportCandidate(file.Path, file.Name)).ToList(), snapshot.Found, snapshot.Unreadable);
    }
}

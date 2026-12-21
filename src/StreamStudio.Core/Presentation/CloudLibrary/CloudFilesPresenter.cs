using System.Globalization;
using StreamStudio.CloudLibrary;
using StreamStudio.Core.CloudLibrary;
using StreamStudio.Core.Presentation.Recording;

namespace StreamStudio.Core.Presentation.CloudLibrary;

/// <summary>The folders in the Cloud files tree. Videos holds recordings, clips, exports and reels.</summary>
public enum CloudFolder
{
    All,
    Videos,
    Recordings,
    Clips,
    Exports,
    Sounds,
    Artwork,
    Other,
    Reels,
}

public enum CloudSort
{
    Newest,
    Oldest,
    Name,
    Largest,
}

/// <summary>One library file with its words worked out, so the page only has to draw it.</summary>
public sealed record CloudFileRow(CloudAsset Asset, string TypeTag, string SizeText, string AddedText, bool OnThisPc)
{
    public string AssetId => Asset.AssetId;

    public string Name => Asset.Name;

    /// <summary>The library has finished storing it. Until then it is still being sent.</summary>
    public bool Ready => Asset.State == CloudAssetState.Committed;

    /// <summary>Finished, and not on this PC: removing it from the library loses it, because there is nothing to send again.</summary>
    public bool OnlyInLibrary => Ready && !OnThisPc;
}

/// <summary>What "Clear videos" would remove, worked out from what the page shows.</summary>
/// <param name="Assets">The videos that would go.</param>
/// <param name="Bytes">How much room they take.</param>
/// <param name="OnlyInLibraryCount">How many videos exist only in the library. They are in <paramref name="Assets"/> only when <paramref name="IncludesOnlyInLibrary"/>.</param>
/// <param name="OnlyInLibraryBytes">How much room those take.</param>
/// <param name="IncludesOnlyInLibrary">Whether she chose to remove those as well.</param>
public sealed record CloudClearPlan(IReadOnlyList<CloudAsset> Assets, long Bytes, int OnlyInLibraryCount, long OnlyInLibraryBytes, bool IncludesOnlyInLibrary)
{
    public int Count => Assets.Count;
}

/// <summary>Turns what the library holds into what the Cloud files page draws: rows, folders, search and sort, and the clean-up plan.</summary>
public static class CloudFilesPresenter
{
    /// <summary>The folders in the order the tree shows them.</summary>
    public static IReadOnlyList<CloudFolder> Tree { get; } =
        [CloudFolder.All, CloudFolder.Videos, CloudFolder.Recordings, CloudFolder.Clips, CloudFolder.Exports, CloudFolder.Reels, CloudFolder.Sounds, CloudFolder.Artwork, CloudFolder.Other];

    /// <summary>A folder drawn inside Videos.</summary>
    public static bool IsSubfolder(CloudFolder folder) => folder is CloudFolder.Recordings or CloudFolder.Clips or CloudFolder.Exports or CloudFolder.Reels;

    /// <summary>The folders where Resync videos and Clear videos are offered. Reels are managed in ReelForge.</summary>
    public static bool IsVideoFolder(CloudFolder folder) => folder == CloudFolder.Videos || (IsSubfolder(folder) && folder != CloudFolder.Reels);

    public static bool IsVideo(CloudAsset asset) => asset.Role is CloudAssetRole.Recording or CloudAssetRole.Clip or CloudAssetRole.Export or CloudAssetRole.Reel;

    public static bool InFolder(CloudAsset asset, CloudFolder folder) => folder switch
    {
        CloudFolder.All => true,
        CloudFolder.Videos => IsVideo(asset),
        CloudFolder.Recordings => asset.Role == CloudAssetRole.Recording,
        CloudFolder.Clips => asset.Role == CloudAssetRole.Clip,
        CloudFolder.Exports => asset.Role == CloudAssetRole.Export,
        CloudFolder.Reels => asset.Role == CloudAssetRole.Reel,
        CloudFolder.Sounds => asset.Role == CloudAssetRole.Sound,
        CloudFolder.Artwork => asset.Role == CloudAssetRole.Artwork,
        CloudFolder.Other => asset.Role is CloudAssetRole.File or CloudAssetRole.Settings,
        _ => false,
    };

    /// <summary>The short name of a file's type: "MP4", "MP3", "PNG", "JPG", "GIF". Files sent before the library kept to those types show
    /// their own ending, or just what kind of file they are.</summary>
    public static string TypeTag(CloudAsset asset)
    {
        switch (asset.MimeType)
        {
            case CloudFileFormats.Mp4: return "MP4";
            case CloudFileFormats.Mp3: return "MP3";
            case CloudFileFormats.Png: return "PNG";
            case CloudFileFormats.Jpeg: return Path.GetExtension(asset.Name).Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ? "JPEG" : "JPG";
            case CloudFileFormats.Gif: return "GIF";
        }

        var ending = Path.GetExtension(asset.Name).TrimStart('.');
        if (ending.Length is >= 2 and <= 5 && ending.All(char.IsAsciiLetterOrDigit)) return ending.ToUpperInvariant();
        return asset.Kind switch
        {
            CloudAssetKind.Video => "Video",
            CloudAssetKind.Audio => "Audio",
            CloudAssetKind.Image => "Image",
            _ => "File",
        };
    }

    /// <summary>"Today", "Yesterday", "Nov 2", or "Nov 2, 2024" when it was not this year.</summary>
    public static string When(DateTimeOffset at, DateTimeOffset now, TimeZoneInfo zone, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(culture);
        var then = TimeZoneInfo.ConvertTime(at, zone);
        var today = TimeZoneInfo.ConvertTime(now, zone);
        return (today.Date - then.Date).Days switch
        {
            0 => "Today",
            1 => "Yesterday",
            _ => then.ToString(then.Year == today.Year ? "MMM d" : "MMM d, yyyy", culture),
        };
    }

    /// <summary>The time of day in the person's own style: "3:15 PM" or "15:15".</summary>
    public static string Clock(DateTimeOffset at, TimeZoneInfo zone, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(culture);
        return TimeZoneInfo.ConvertTime(at, zone).ToString("t", culture);
    }

    public static CloudFileRow Row(CloudAsset asset, bool onThisPc, DateTimeOffset now, TimeZoneInfo zone, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(asset);
        return new CloudFileRow(asset, TypeTag(asset), RecordingsPickerPresenter.Size(asset.Bytes), When(asset.CreatedAt, now, zone, culture), onThisPc);
    }

    /// <summary>Every file as a row, newest first. The order never depends on how the library listed them, so two reads of an
    /// unchanged library give equal lists.</summary>
    public static IReadOnlyList<CloudFileRow> Rows(IEnumerable<CloudAsset> assets, IReadOnlySet<string> onThisPc, DateTimeOffset now, TimeZoneInfo zone, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(onThisPc);
        return [.. Order(assets.Select(asset => Row(asset, onThisPc.Contains(asset.AssetId), now, zone, culture)), CloudSort.Newest)];
    }

    /// <summary>The rows of one folder that match the search (on the name or the type, any case), in the chosen order.</summary>
    public static IReadOnlyList<CloudFileRow> Visible(IReadOnlyList<CloudFileRow> rows, CloudFolder folder, string? search, CloudSort sort)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var term = search?.Trim();
        var found = rows.Where(row => InFolder(row.Asset, folder));
        if (!string.IsNullOrEmpty(term))
        {
            found = found.Where(row => row.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || row.TypeTag.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return [.. Order(found, sort)];
    }

    public static int Count(IReadOnlyList<CloudFileRow> rows, CloudFolder folder)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.Count(row => InFolder(row.Asset, folder));
    }

    public static string Status(CloudFileRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return !row.Ready ? CloudFilesWords.Sending
            : row.Asset.ReadOnly || row.Asset.Role == CloudAssetRole.Reel ? CloudFilesWords.ReelForgeFile
            : row.OnThisPc ? CloudFilesWords.OnThisPc : CloudFilesWords.OnlyInLibrary;
    }

    /// <summary>What is being worked on right now, by file name, or plain "Working…" while nothing is named.</summary>
    public static string Work(CloudSyncStatus sync)
    {
        ArgumentNullException.ThrowIfNull(sync);
        if (!sync.Busy || sync.Current is not { } current) return CloudFilesWords.Working;
        var file = Path.GetFileName(current);
        return sync.Preparing ? CloudFilesWords.GettingReady(file) : CloudFilesWords.WorkingOn(file);
    }

    /// <summary>How far the run has got, 0 to 100, for a progress bar.</summary>
    public static int Percent(CloudSyncStatus sync)
    {
        ArgumentNullException.ThrowIfNull(sync);
        return sync.TotalBytes <= 0 ? 0 : (int)Math.Clamp(sync.SentBytes * 100 / sync.TotalBytes, 0, 100);
    }

    /// <summary>
    /// The videos "Clear videos" removes. A video that is still being sent always goes. A finished one goes when this PC has it too,
    /// because sending again brings it back. One that exists only in the library goes only when she chose that, because nothing can bring it back.
    /// </summary>
    public static CloudClearPlan Plan(IReadOnlyList<CloudFileRow> rows, bool includeOnlyInLibrary)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var videos = rows.Where(row => !row.Asset.ReadOnly && row.Asset.Role != CloudAssetRole.Reel && IsVideo(row.Asset)).ToList();
        var included = videos.Where(row => includeOnlyInLibrary || !row.OnlyInLibrary).ToList();
        var onlyInLibrary = videos.Where(row => row.OnlyInLibrary).ToList();
        return new CloudClearPlan(
            [.. included.Select(row => row.Asset)],
            included.Sum(row => row.Asset.Bytes),
            onlyInLibrary.Count,
            onlyInLibrary.Sum(row => row.Asset.Bytes),
            includeOnlyInLibrary);
    }

    // Ties are broken the same way every time, so rows never swap places between two reads.
    private static IEnumerable<CloudFileRow> Order(IEnumerable<CloudFileRow> rows, CloudSort sort) => sort switch
    {
        CloudSort.Oldest => rows.OrderBy(row => row.Asset.CreatedAt).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.AssetId, StringComparer.Ordinal),
        CloudSort.Name => rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenByDescending(row => row.Asset.CreatedAt).ThenBy(row => row.AssetId, StringComparer.Ordinal),
        CloudSort.Largest => rows.OrderByDescending(row => row.Asset.Bytes).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.AssetId, StringComparer.Ordinal),
        _ => rows.OrderByDescending(row => row.Asset.CreatedAt).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.AssetId, StringComparer.Ordinal),
    };
}

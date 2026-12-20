using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Tests.Settings;

/// <summary>
/// 0.13.0's sound recorder settings: both the microphone and the speakers on, each on the device Windows uses, the
/// choices kept across a restart, and the limit that keeps a damaged file from pointing it at a device that can't exist.
/// </summary>
public sealed class RecorderSettingsTests : IDisposable
{
    // Her 0.12.0 settings (synthetic): the pop-out soundboard is open, and nothing about the recorder yet.
    private const string Her0120Settings = """
        {
          "schemaVersion": 1,
          "firstRunCompleted": true,
          "closeWindow": "quit",
          "hotkeys": { "stopAllSounds": null, "clearScreen": null, "muteMic": "Ctrl+KeyM", "goLive": null, "stopStreaming": null, "chatWindow": "Ctrl+Alt+KeyC", "scenes": {}, "sources": {} },
          "soundboardWindow": { "open": true, "boardId": "b2" },
          "window": { "left": 0, "top": 0, "width": 1600, "height": 1000, "maximized": true }
        }
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-settings-recorder-" + Guid.NewGuid().ToString("N"));

    private AppPaths Paths => AppPaths.ForRoot(_root);

    public void Dispose() { try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void A_new_install_listens_to_both_on_the_devices_windows_uses()
    {
        Paths.EnsureCreated();

        var service = new SettingsService(Paths, NullLogger<SettingsService>.Instance);
        var recorder = service.Current.Recorder;

        Assert.True(recorder.UseMicrophone);
        Assert.True(recorder.UseSpeakers);
        Assert.Null(recorder.MicrophoneId);
        Assert.Null(recorder.SpeakersId);
        Assert.Equal(StreamRecordingSettings.DefaultClipSecondsBefore, service.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(StreamRecordingSettings.DefaultClipSecondsAfter, service.Current.StreamRecording.ClipSecondsAfter);
        Assert.Equal(StreamRecordingSettings.DefaultVoiceClipPhrase, service.Current.StreamRecording.VoiceClipPhrase);
    }

    [Fact]
    public void Her_0120_settings_get_the_defaults_and_keep_everything_else()
    {
        var service = Load(Her0120Settings);
        var settings = service.Current;

        Assert.Null(service.LoadWarning);
        Assert.True(settings.Recorder.UseMicrophone);
        Assert.True(settings.Recorder.UseSpeakers);
        Assert.Null(settings.Recorder.MicrophoneId);
        Assert.Null(settings.Recorder.SpeakersId);
        Assert.True(settings.SoundboardWindow.Open);
        Assert.Equal("b2", settings.SoundboardWindow.BoardId);
        Assert.Equal("Ctrl+KeyM", settings.Hotkeys.MuteMic);
        Assert.True(settings.Window!.Maximized);
        Assert.Equal(StreamRecordingSettings.DefaultClipSecondsBefore, settings.StreamRecording.ClipSecondsBefore);
        Assert.Equal(StreamRecordingSettings.DefaultClipSecondsAfter, settings.StreamRecording.ClipSecondsAfter);
    }

    [Fact]
    public void Her_choices_survive_a_restart_and_nothing_she_recorded_is_saved()
    {
        var service = Load(Her0120Settings);

        service.Update(s =>
        {
            s.Recorder.MicrophoneId = "{0.0.1.00000000}.{aaaaaaaa-0000-0000-0000-000000000001}";
            s.Recorder.SpeakersId = "{0.0.0.00000000}.{bbbbbbbb-0000-0000-0000-000000000002}";
            s.Recorder.UseMicrophone = false;
            s.Recorder.UseSpeakers = true;
        });
        using var saved = JsonDocument.Parse(File.ReadAllText(Paths.SettingsFile));
        var recorder = Reload().Current.Recorder;

        var section = saved.RootElement.GetProperty("recorder");
        Assert.Equal(["microphoneId", "speakersId", "useMicrophone", "useSpeakers"], section.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("{0.0.1.00000000}.{aaaaaaaa-0000-0000-0000-000000000001}", recorder.MicrophoneId);
        Assert.Equal("{0.0.0.00000000}.{bbbbbbbb-0000-0000-0000-000000000002}", recorder.SpeakersId);
        Assert.False(recorder.UseMicrophone);
        Assert.True(recorder.UseSpeakers);
    }

    [Fact]
    public void Choosing_the_default_again_is_remembered_as_the_default()
    {
        var service = Load("""{ "schemaVersion": 1, "recorder": { "microphoneId": "{0.0.1.00000000}.{aaaaaaaa-0000-0000-0000-000000000001}", "speakersId": "x" } }""");

        service.Update(s =>
        {
            s.Recorder.MicrophoneId = null;
            s.Recorder.SpeakersId = null;
        });

        var recorder = Reload().Current.Recorder;
        Assert.Null(recorder.MicrophoneId);
        Assert.Null(recorder.SpeakersId);
    }

    [Fact]
    public void A_real_device_id_is_kept_and_spaces_around_one_are_dropped()
    {
        const string Real = "{0.0.1.00000000}.{9f1b2d1e-5a7c-4c3a-8d1e-0123456789ab}";

        Assert.Equal(Real, Normalized(Real));
        Assert.Equal("device 1", Normalized("  device 1 "));
    }

    [Fact]
    public void A_device_id_that_cant_be_one_is_forgotten_so_the_default_device_is_used()
    {
        Assert.Null(Normalized(null));
        Assert.Null(Normalized(""));
        Assert.Null(Normalized("   "));
        Assert.Null(Normalized("a\u0001b"));
        Assert.Null(Normalized("a\nb"));
        Assert.Null(Normalized("a\u007Fb"));
    }

    [Fact]
    public void A_device_id_longer_than_any_real_one_is_forgotten()
    {
        var longest = new string('d', RecorderSettings.MaxDeviceIdLength);

        Assert.Equal(512, RecorderSettings.MaxDeviceIdLength);
        Assert.Equal(longest, Normalized(longest));
        Assert.Null(Normalized(longest + "d"));
    }

    [Fact]
    public void A_damaged_id_in_her_file_is_forgotten_and_the_rest_is_kept()
    {
        var service = Load($$"""{ "schemaVersion": 1, "recorder": { "microphoneId": "{{new string('x', 900)}}", "speakersId": "headphones", "useMicrophone": false, "useSpeakers": false } }""");

        Assert.Null(service.LoadWarning);
        Assert.Null(service.Current.Recorder.MicrophoneId);
        Assert.Equal("headphones", service.Current.Recorder.SpeakersId);
        Assert.False(service.Current.Recorder.UseMicrophone);
        Assert.False(service.Current.Recorder.UseSpeakers);
    }

    [Fact]
    public void A_missing_section_gets_the_defaults()
    {
        var service = Load("""{ "schemaVersion": 1, "recorder": null }""");

        Assert.Null(service.LoadWarning);
        Assert.NotNull(service.Current.Recorder);
        Assert.True(service.Current.Recorder.UseMicrophone);
        Assert.True(service.Current.Recorder.UseSpeakers);
        Assert.Null(service.Current.Recorder.MicrophoneId);
        Assert.Null(service.Current.Recorder.SpeakersId);
    }

    [Fact]
    public void Normalizing_twice_changes_nothing()
    {
        var settings = new AppSettings
        {
            Recorder = new RecorderSettings { MicrophoneId = " mic ", SpeakersId = "spea\u0001kers", UseMicrophone = false, UseSpeakers = true },
        };

        SettingsService.Normalize(settings);
        SettingsService.Normalize(settings);

        Assert.Equal("mic", settings.Recorder.MicrophoneId);
        Assert.Null(settings.Recorder.SpeakersId);
        Assert.False(settings.Recorder.UseMicrophone);
        Assert.True(settings.Recorder.UseSpeakers);
    }

    private static string? Normalized(string? deviceId)
    {
        var settings = new AppSettings { Recorder = new RecorderSettings { MicrophoneId = deviceId } };
        SettingsService.Normalize(settings);
        return settings.Recorder.MicrophoneId;
    }

    private SettingsService Reload() => new(Paths, NullLogger<SettingsService>.Instance);

    [Fact]
    public void Stream_recording_upgrades_with_recording_on_but_never_starts_voice_listening_by_default()
    {
        var service = Load(Her0120Settings);
        Assert.True(service.Current.StreamRecording.AutoRecord);
        Assert.False(service.Current.StreamRecording.VoiceClips);
        service.Update(s =>
        {
            s.StreamRecording.AutoRecord = false;
            s.StreamRecording.VoiceClips = true;
            s.StreamRecording.ClipSecondsBefore = 45;
            s.StreamRecording.ClipSecondsAfter = 75;
            s.StreamRecording.VoiceClipPhrase = "  save   this moment  ";
        });
        Assert.False(Reload().Current.StreamRecording.AutoRecord);
        Assert.True(Reload().Current.StreamRecording.VoiceClips);
        Assert.Equal(45, Reload().Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(75, Reload().Current.StreamRecording.ClipSecondsAfter);
        Assert.Equal("save this moment", Reload().Current.StreamRecording.VoiceClipPhrase);
        Assert.True(Load("""{"streamRecording":null}""").Current.StreamRecording.AutoRecord);
    }

    [Fact]
    public void Damaged_clip_choices_are_repaired_to_a_short_shareable_window_and_a_usable_phrase()
    {
        var service = Load("""
            {
              "schemaVersion": 1,
              "streamRecording": {
                "clipSecondsBefore": 250,
                "clipSecondsAfter": 200,
                "voiceClipPhrase": "   "
              }
            }
            """);

        Assert.Null(service.LoadWarning);
        Assert.Equal(250, service.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(50, service.Current.StreamRecording.ClipSecondsAfter);
        Assert.Equal(StreamRecordingSettings.DefaultVoiceClipPhrase, service.Current.StreamRecording.VoiceClipPhrase);
    }

    private SettingsService Load(string json)
    {
        var paths = Paths;
        paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, json);
        return new SettingsService(paths, NullLogger<SettingsService>.Instance);
    }
}

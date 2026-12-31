namespace QuickCap.Models;

/// <summary>
/// A named bundle of recording options that can be applied to <see cref="AppSettings"/> in one step.
/// </summary>
public sealed class RecordingProfile
{
    public string Name { get; set; } = string.Empty;

    public int FrameRate { get; set; } = 60;

    public QualityProfile Quality { get; set; } = QualityProfile.Balanced;

    public EncoderSpeedPreset EncoderPreset { get; set; } = EncoderSpeedPreset.Balanced;

    public bool RecordSystemAudio { get; set; } = true;

    public bool RecordMicrophone { get; set; }

    public bool CaptureCursor { get; set; } = true;

    public bool ShowHudDuringRecording { get; set; } = true;

    /// <summary>Maximum recording length in seconds; 0 = unlimited.</summary>
    public int AutoStopSeconds { get; set; }

    public string FilenameTemplate { get; set; } = string.Empty;

    public RecordingProfile Clone()
    {
        return (RecordingProfile)MemberwiseClone();
    }
}

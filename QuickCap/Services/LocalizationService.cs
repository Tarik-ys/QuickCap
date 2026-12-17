using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace QuickCap.Services;

public static class LocalizationService
{
    public const string AutoLanguage = "auto";
    public const string EnglishLanguage = "en";
    public const string TurkishLanguage = "tr";

    private static string _configuredLanguage = AutoLanguage;

    public static IReadOnlyList<string> SupportedLanguages { get; } = new[]
    {
        AutoLanguage,
        EnglishLanguage,
        TurkishLanguage
    };

    private static readonly IReadOnlyDictionary<string, string> EnglishStrings = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["app.already_running"] = "QuickCap is already running in the background (system tray).",

        ["hotkey.unassigned"] = "Unassigned",
        ["hotkey.full_screen"] = "Full Screen Recording (Start/Stop)",
        ["hotkey.region"] = "Region Recording",
        ["hotkey.window"] = "Single Window Recording",
        ["hotkey.quick_gif"] = "Quick GIF Recording",
        ["hotkey.screenshot"] = "Region Screenshot",
        ["hotkey.save_replay"] = "Save Instant Replay",
        ["hotkey.pause_resume"] = "Pause / Resume",
        ["hotkey.toggle_mic"] = "Mute / Unmute Microphone",
        ["hotkey.toggle_annotation"] = "Live Screen Annotation",
        ["hotkey.toggle_keystroke"] = "Keystroke & Click Overlay",

        ["encoder.auto"] = "Auto (Best GPU)",

        ["tray.status.ready_initial"] = "QuickCap 2.1 — Ready",
        ["tray.status.ready"] = "QuickCap — Ready ({0})",
        ["tray.status.recording"] = "QuickCap — Recording ({0} FPS)",
        ["tray.status.paused"] = "QuickCap — Paused",
        ["tray.status.finalizing"] = "QuickCap — Saving...",
        ["tray.status.replay"] = "QuickCap — Instant Replay ({0} • {1} FPS)",

        ["tray.full_screen"] = "Full Screen Capture",
        ["tray.region"] = "Region Capture",
        ["tray.window"] = "Single Window Capture",
        ["tray.quick_gif"] = "Quick GIF Capture",
        ["tray.screenshot"] = "Region Screenshot",
        ["tray.pause"] = "Pause Recording",
        ["tray.resume"] = "Resume Recording",
        ["tray.stop"] = "Stop Recording",
        ["tray.mic_on"] = "Microphone: On",
        ["tray.mic_muted"] = "Microphone: Muted",
        ["tray.replay_start"] = "Start Instant Replay",
        ["tray.replay_stop"] = "Stop Instant Replay",
        ["tray.replay_save"] = "Save Instant Replay",
        ["tray.replay_save_duration"] = "Save Instant Replay ({0})",
        ["tray.annotation_open"] = "Live Screen Annotation",
        ["tray.annotation_close"] = "Close Screen Annotation",
        ["tray.keystroke_open"] = "Keystroke & Click Overlay",
        ["tray.keystroke_close"] = "Hide Keystroke Overlay",
        ["tray.gallery"] = "Open Gallery",
        ["tray.post_capture"] = "Post-Capture Tools",
        ["tray.open_folder"] = "Open Output Folder",
        ["tray.settings"] = "Settings...",
        ["tray.exit"] = "Exit",

        ["duration.short_minutes"] = "{0}m",
        ["duration.short_seconds"] = "{0}s",
        ["duration.long_minutes"] = "{0} min",
        ["duration.long_minutes_seconds"] = "{0} min {1} sec",
        ["duration.long_seconds"] = "{0} seconds",

        ["prompt.select_region"] = "Select recording region • Cancel: Esc",
        ["prompt.select_gif_region"] = "Select region for GIF • Cancel: Esc",
        ["prompt.select_screenshot_region"] = "Select region for screenshot • Cancel: Esc",

        ["notify.error_title"] = "QuickCap Error",
        ["notify.replay_error_title"] = "Instant Replay Error",
        ["notify.hotkey_conflict_title"] = "Hotkey Conflict",
        ["notify.hotkey_conflict_body"] = "Could not register hotkeys: {0}",
        ["notify.recording_started"] = "Recording Started",
        ["notify.recording_completed"] = "Recording Completed",
        ["notify.screenshot_taken"] = "Screenshot Captured",
        ["notify.screenshot_clipboard"] = " (Copied to clipboard)",
        ["notify.screenshot_saved"] = " (Saved to file)",
        ["notify.screenshot_error"] = "Screenshot Error",
        ["notify.replay_stopped_title"] = "Instant Replay Stopped",
        ["notify.replay_stopped_body"] = "Background replay buffer closed.",
        ["notify.replay_active_title"] = "Instant Replay Active",
        ["notify.replay_active_body"] = "Buffering the last {0} ({1} FPS) in the background.",
        ["notify.replay_title"] = "Instant Replay",
        ["notify.replay_busy"] = "Cannot save Instant Replay while a normal recording is active.",
        ["notify.replay_started_title"] = "Instant Replay Started",
        ["notify.replay_started_body"] = "Background buffer enabled ({0}). Press the hotkey again in a few seconds to save.",
        ["notify.replay_saved_title"] = "Instant Replay Saved ({0})",
        ["notify.replay_insufficient_buffer"] = "Not enough buffered segments yet (wait at least 2-3 seconds).",
        ["notify.open_folder_error"] = "Could Not Open Folder",

        ["settings.window_title"] = "QuickCap 2.1 — Settings",
        ["settings.sidebar_subtitle"] = "v2.1 • Settings",
        ["settings.save"] = "Save Changes",
        ["settings.cancel"] = "Cancel",
        ["settings.nav.general"] = "General",
        ["settings.nav.video"] = "Video & GPU",
        ["settings.nav.audio"] = "Audio (WASAPI)",
        ["settings.nav.replay"] = "Instant Replay",
        ["settings.nav.hotkeys"] = "Hotkeys",

        ["settings.general.output_card"] = "Output Folder",
        ["settings.general.browse"] = "Browse...",
        ["settings.general.behavior_card"] = "General Behavior & Notifications",
        ["settings.general.start_with_windows"] = "Start automatically in background when Windows starts",
        ["settings.general.countdown"] = "Show 3-2-1 countdown before recording starts",
        ["settings.general.organize_by_app"] = "Organize recordings into subfolders by active app/game",
        ["settings.general.show_hud"] = "Show mini control bar (HUD) during recording",
        ["settings.general.show_post_capture"] = "Open Quick Tools window when recording finishes",
        ["settings.general.capture_cursor"] = "Capture mouse cursor in recordings",
        ["settings.general.toast_notifications"] = "Show on-screen toast notifications (visible over games)",
        ["settings.general.sound_feedback"] = "Play subtle audio feedback for recording & Instant Replay",
        ["settings.general.language"] = "Interface Language",
        ["settings.language.auto"] = "Auto (System)",
        ["settings.language.en"] = "English",
        ["settings.language.tr"] = "Türkçe",

        ["settings.video.card_title"] = "GPU Hardware Encoding & Video Codec",
        ["settings.video.codec_label"] = "Video Codec",
        ["settings.video.codec_h264"] = "H.264 (Universal — Best compatibility)",
        ["settings.video.codec_hevc"] = "HEVC / H.265 (Smaller file size)",
        ["settings.video.codec_av1"] = "AV1 (Next-Gen — Supported GPUs)",
        ["settings.video.vendor_label"] = "Hardware Provider",
        ["settings.video.vendor_auto"] = "Auto (GPU)",
        ["settings.video.vendor_nvenc"] = "NVIDIA NVENC",
        ["settings.video.vendor_amf"] = "AMD AMF",
        ["settings.video.vendor_qsv"] = "Intel QuickSync",
        ["settings.video.vendor_cpu"] = "CPU (Software)",
        ["settings.video.scan_btn"] = "Scan",
        ["settings.video.scanning"] = "Scanning all GPU / CPU encoders...",
        ["settings.video.scan_failed"] = "Encoder scan failed: {0}",
        ["settings.video.detected_none"] = "No GPU hardware encoder found (CPU fallback active)",
        ["settings.video.detected_note"] = "Note: If an unsupported codec is selected, QuickCap automatically selects the best compatible encoder.",
        ["settings.video.quality_card"] = "FPS, Quality & BT.709 Color Settings",
        ["settings.video.quality_label"] = "Quality Profile (BT.709)",
        ["settings.video.quality_ultra"] = "Ultra — Near-Lossless (CQ 14)",
        ["settings.video.quality_high"] = "High (CQ 18)",
        ["settings.video.quality_balanced"] = "Balanced — Default (CQ 23)",
        ["settings.video.quality_compact"] = "Compact — Small File (CQ 28)",
        ["settings.video.speed_label"] = "Encoding Priority",
        ["settings.video.speed_fast"] = "Fast (Lowest GPU Load)",
        ["settings.video.speed_balanced"] = "Balanced (Spatial/Temporal AQ)",
        ["settings.video.speed_quality"] = "Sharpest (High-Quality Preset)",
        ["settings.video.fps_label"] = "Frame Rate — FPS ({0} Hz)",
        ["settings.video.monitor_label"] = "Full Screen Capture Monitor",
        ["settings.video.monitor_primary"] = "Primary Monitor (GPU Zero-Copy)",
        ["settings.video.monitor_cursor"] = "Monitor Under Cursor",
        ["settings.video.monitor_all"] = "All Monitors (Combined)",
        ["settings.video.gif_fps_label"] = "Quick GIF FPS",
        ["settings.video.gif_width_label"] = "GIF Max Width (px)",

        ["settings.audio.sys_card"] = "System Audio (WASAPI Loopback)",
        ["settings.audio.sys_toggle"] = "Record system audio (no Stereo Mix required)",
        ["settings.audio.loading_devices"] = "Loading audio devices...",
        ["settings.audio.sys_gain"] = "Volume: {0}%",
        ["settings.audio.mic_card"] = "Microphone (WASAPI) & Noise Gate",
        ["settings.audio.mic_toggle"] = "Record microphone audio",
        ["settings.audio.loading_mics"] = "Loading microphones...",
        ["settings.audio.mic_gain"] = "Mic Gain: {0}%",
        ["settings.audio.noise_gate"] = "Noise Gate (Cut keyboard/background noise)",
        ["settings.audio.multitrack_card"] = "Multi-Track Recording & Audio Bitrate",
        ["settings.audio.multitrack_toggle"] = "Multi-Track Audio (3 Tracks: Mix + System + Microphone)",
        ["settings.audio.bitrate_suffix"] = "kbps AAC  •  48 kHz Stereo (1 ms precision sync)",

        ["settings.replay.card_title"] = "Instant Replay",
        ["settings.replay.description"] = "2-second rolling segments are kept in a temporary folder to keep RAM usage minimal. Pressing the hotkey saves the configured duration as lossless MP4 in under 1 second with an instant confirmation toast.",
        ["settings.replay.autostart_toggle"] = "Start Instant Replay automatically on launch",
        ["settings.replay.duration_label"] = "Buffer Duration (How far back to save?)",
        ["settings.replay.dur_15"] = "Last 15 seconds",
        ["settings.replay.dur_30"] = "Last 30 seconds",
        ["settings.replay.dur_60"] = "Last 1 minute (60s)",
        ["settings.replay.dur_90"] = "Last 1.5 minutes (90s)",
        ["settings.replay.dur_120"] = "Last 2 minutes (120s)",
        ["settings.replay.dur_180"] = "Last 3 minutes (180s)",
        ["settings.replay.dur_300"] = "Last 5 minutes (300s)",

        ["settings.hotkeys.card_title"] = "Global Hotkeys (10)",
        ["settings.hotkeys.press_keys"] = "Press key combination...",
        ["settings.hotkeys.reset_btn"] = "Reset to Defaults",
        ["settings.hotkeys.hint"] = "Click and press shortcut • Clear: Backspace",
        ["settings.hotkeys.conflict_title"] = "Hotkey Conflict",
        ["settings.hotkeys.conflict_body"] = "The same shortcut ({0}) is assigned to multiple actions:\n• {1}\n• {2}\n\nPlease resolve the conflict or clear one with Backspace."
    };

    private static readonly IReadOnlyDictionary<string, string> TurkishStrings = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["app.already_running"] = "QuickCap zaten arka planda (sistem tepsisinde) çalışıyor.",

        ["hotkey.unassigned"] = "Atanmadı",
        ["hotkey.full_screen"] = "Tam Ekran Kayıt (Başlat/Durdur)",
        ["hotkey.region"] = "Seçili Alan (Bölge) Kaydı",
        ["hotkey.window"] = "Tek Pencere Kaydı",
        ["hotkey.quick_gif"] = "Hızlı GIF Kaydı",
        ["hotkey.screenshot"] = "Bölge Ekran Görüntüsü",
        ["hotkey.save_replay"] = "Anlık Tekrar Kaydet",
        ["hotkey.pause_resume"] = "Duraklat / Devam Et",
        ["hotkey.toggle_mic"] = "Mikrofon Sustur / Aç",
        ["hotkey.toggle_annotation"] = "Canlı Ekran Çizimi",
        ["hotkey.toggle_keystroke"] = "Tuş & Tıklama Göstergesi",

        ["encoder.auto"] = "Otomatik (En İyi GPU)",

        ["tray.status.ready_initial"] = "QuickCap 2.1 — Hazır",
        ["tray.status.ready"] = "QuickCap — Hazır ({0})",
        ["tray.status.recording"] = "QuickCap — Kayıtta ({0} FPS)",
        ["tray.status.paused"] = "QuickCap — Duraklatıldı",
        ["tray.status.finalizing"] = "QuickCap — Kaydediliyor...",
        ["tray.status.replay"] = "QuickCap — Anlık Tekrar ({0} • {1} FPS)",

        ["tray.full_screen"] = "Tam Ekran Kayıt",
        ["tray.region"] = "Seçili Alan (Bölge) Kaydı",
        ["tray.window"] = "Tek Pencere Kaydı",
        ["tray.quick_gif"] = "Hızlı GIF Kaydı",
        ["tray.screenshot"] = "Bölge Ekran Görüntüsü",
        ["tray.pause"] = "Kaydı Duraklat",
        ["tray.resume"] = "Kayda Devam Et",
        ["tray.stop"] = "Kaydı Durdur",
        ["tray.mic_on"] = "Mikrofon: Açık",
        ["tray.mic_muted"] = "Mikrofon: Susturuldu",
        ["tray.replay_start"] = "Anlık Tekrarı Başlat",
        ["tray.replay_stop"] = "Anlık Tekrarı Durdur",
        ["tray.replay_save"] = "Anlık Tekrarı Kaydet",
        ["tray.replay_save_duration"] = "Anlık Tekrarı Kaydet ({0})",
        ["tray.annotation_open"] = "Canlı Ekran Çizimi",
        ["tray.annotation_close"] = "Ekran Çizimini Kapat",
        ["tray.keystroke_open"] = "Tuş & Tıklama Göstergesi",
        ["tray.keystroke_close"] = "Tuş Göstergesini Kapat",
        ["tray.gallery"] = "Son Kayıtlar Galerisi",
        ["tray.post_capture"] = "Kayıt Sonrası Araçlar",
        ["tray.open_folder"] = "Kayıt Klasörünü Aç",
        ["tray.settings"] = "Ayarlar...",
        ["tray.exit"] = "Çıkış",

        ["duration.short_minutes"] = "{0} dk",
        ["duration.short_seconds"] = "{0} sn",
        ["duration.long_minutes"] = "{0} dakika",
        ["duration.long_minutes_seconds"] = "{0} dk {1} sn",
        ["duration.long_seconds"] = "{0} saniye",

        ["prompt.select_region"] = "Kayıt bölgesi seçin • İptal: Esc",
        ["prompt.select_gif_region"] = "GIF için alan seçin • İptal: Esc",
        ["prompt.select_screenshot_region"] = "Ekran görüntüsü için alan seçin • İptal: Esc",

        ["notify.error_title"] = "QuickCap Hata",
        ["notify.replay_error_title"] = "Anlık Tekrar Hatası",
        ["notify.hotkey_conflict_title"] = "Kısayol Çakışması",
        ["notify.hotkey_conflict_body"] = "Kaydedilemeyen kısayollar: {0}",
        ["notify.recording_started"] = "Kayıt Başladı",
        ["notify.recording_completed"] = "Kayıt Tamamlandı",
        ["notify.screenshot_taken"] = "Ekran Görüntüsü Alındı",
        ["notify.screenshot_clipboard"] = " (Panoya kopyalandı)",
        ["notify.screenshot_saved"] = " (Dosya kaydedildi)",
        ["notify.screenshot_error"] = "Ekran Görüntüsü Hatası",
        ["notify.replay_stopped_title"] = "Anlık Tekrar Durduruldu",
        ["notify.replay_stopped_body"] = "Arka plan tamponu kapatıldı.",
        ["notify.replay_active_title"] = "Anlık Tekrar Aktif",
        ["notify.replay_active_body"] = "Son {0} ({1} FPS) arka planda tamponlanıyor.",
        ["notify.replay_title"] = "Anlık Tekrar",
        ["notify.replay_busy"] = "Normal kayıt devam ederken Anlık Tekrar kaydedilemez.",
        ["notify.replay_started_title"] = "Anlık Tekrar Başlatıldı",
        ["notify.replay_started_body"] = "Arka plan tamponu açıldı ({0}). Birkaç saniye sonra tekrar kısayola basarak kaydedebilirsiniz.",
        ["notify.replay_saved_title"] = "Anlık Tekrar Kaydedildi ({0})",
        ["notify.replay_insufficient_buffer"] = "Henüz yeterli tampon segmenti oluşmadı (en az 2-3 saniye bekleyin).",
        ["notify.open_folder_error"] = "Klasör Açılamadı",

        ["settings.window_title"] = "QuickCap 2.1 — Ayarlar",
        ["settings.sidebar_subtitle"] = "v2.1 • Ayarlar",
        ["settings.save"] = "Değişiklikleri Kaydet",
        ["settings.cancel"] = "İptal",
        ["settings.nav.general"] = "Genel",
        ["settings.nav.video"] = "Video & GPU",
        ["settings.nav.audio"] = "Ses (WASAPI)",
        ["settings.nav.replay"] = "Anlık Tekrar",
        ["settings.nav.hotkeys"] = "Kısayollar",

        ["settings.general.output_card"] = "Kayıt Konumu",
        ["settings.general.browse"] = "Gözat...",
        ["settings.general.behavior_card"] = "Genel Davranış & Bildirimler",
        ["settings.general.start_with_windows"] = "Windows açılışında arka planda otomatik başlat",
        ["settings.general.countdown"] = "Kayıt başlamadan önce 3-2-1 geri sayım göster",
        ["settings.general.organize_by_app"] = "Aktif oyun/uygulama adına göre otomatik klasörle",
        ["settings.general.show_hud"] = "Kayıt sırasında Mini Kontrol Çubuğunu (HUD) göster",
        ["settings.general.show_post_capture"] = "Kayıt bitince Hızlı Araçlar penceresini aç",
        ["settings.general.capture_cursor"] = "Kayıtlarda fare imlecini yakala",
        ["settings.general.toast_notifications"] = "Ekran üstü Toast bildirimi göster (oyun üstünde de görünür)",
        ["settings.general.sound_feedback"] = "Kayıt & Anlık Tekrar için yumuşak sesli onay efekti çal",
        ["settings.general.language"] = "Arayüz Dili",
        ["settings.language.auto"] = "Otomatik (Sistem)",
        ["settings.language.en"] = "English",
        ["settings.language.tr"] = "Türkçe",

        ["settings.video.card_title"] = "GPU Donanım Kodlama & Video Kodek",
        ["settings.video.codec_label"] = "Video Kodek",
        ["settings.video.codec_h264"] = "H.264 (Evrensel — En uyumlu)",
        ["settings.video.codec_hevc"] = "HEVC / H.265 (Daha küçük dosya)",
        ["settings.video.codec_av1"] = "AV1 (Yeni Nesil — Destekleyen GPU)",
        ["settings.video.vendor_label"] = "Donanım Sağlayıcı",
        ["settings.video.vendor_auto"] = "Otomatik (GPU)",
        ["settings.video.vendor_nvenc"] = "NVIDIA NVENC",
        ["settings.video.vendor_amf"] = "AMD AMF",
        ["settings.video.vendor_qsv"] = "Intel QuickSync",
        ["settings.video.vendor_cpu"] = "CPU (Yazılım)",
        ["settings.video.scan_btn"] = "Tara",
        ["settings.video.scanning"] = "Tüm GPU / CPU kodlayıcıları taranıyor...",
        ["settings.video.scan_failed"] = "Kodlayıcı taraması başarısız: {0}",
        ["settings.video.detected_none"] = "GPU donanım kodlayıcı yok (CPU yedeği aktif)",
        ["settings.video.detected_note"] = "Not: Desteklenmeyen bir kodek seçilirse sistem otomatik en iyi uyumlu kodlayıcıya geçer.",
        ["settings.video.quality_card"] = "FPS, Kalite & BT.709 Renk Ayarları",
        ["settings.video.quality_label"] = "Kalite Profili (BT.709)",
        ["settings.video.quality_ultra"] = "Ultra — Kayıpsıza Yakın (CQ 14)",
        ["settings.video.quality_high"] = "Yüksek (CQ 18)",
        ["settings.video.quality_balanced"] = "Dengeli — Varsayılan (CQ 23)",
        ["settings.video.quality_compact"] = "Kompakt — Küçük Boyut (CQ 28)",
        ["settings.video.speed_label"] = "Kodlama Önceliği",
        ["settings.video.speed_fast"] = "Hızlı (En Düşük GPU Yükü)",
        ["settings.video.speed_balanced"] = "Dengeli (Spatial/Temporal AQ)",
        ["settings.video.speed_quality"] = "En Keskin (Yüksek Kalite Preset)",
        ["settings.video.fps_label"] = "Kare Hızı — FPS ({0} Hz)",
        ["settings.video.monitor_label"] = "Tam Ekran Yakalama Monitörü",
        ["settings.video.monitor_primary"] = "Birincil Monitör (GPU Zero-Copy)",
        ["settings.video.monitor_cursor"] = "İmlecin Bulunduğu Monitör",
        ["settings.video.monitor_all"] = "Tüm Monitörler (Birleşik)",
        ["settings.video.gif_fps_label"] = "Hızlı GIF FPS",
        ["settings.video.gif_width_label"] = "GIF Maks. Genişlik (px)",

        ["settings.audio.sys_card"] = "Sistem Sesi (WASAPI Loopback)",
        ["settings.audio.sys_toggle"] = "Sistem sesini kaydet (Stereo Mix gerektirmez)",
        ["settings.audio.loading_devices"] = "Ses cihazları yükleniyor...",
        ["settings.audio.sys_gain"] = "Ses Düzeyi: %{0}",
        ["settings.audio.mic_card"] = "Mikrofon (WASAPI) & Gürültü Kapısı",
        ["settings.audio.mic_toggle"] = "Mikrofon sesini kaydet",
        ["settings.audio.loading_mics"] = "Mikrofonlar yükleniyor...",
        ["settings.audio.mic_gain"] = "Mikrofon Düzeyi: %{0}",
        ["settings.audio.noise_gate"] = "Gürültü Kapısı (Klavye/dip sesi kes)",
        ["settings.audio.multitrack_card"] = "Çok Kanallı Kayıt & Ses Bit Hızı",
        ["settings.audio.multitrack_toggle"] = "Çok Kanallı Ses (3 İz: Mix + Ayrı Sistem + Ayrı Mikrofon)",
        ["settings.audio.bitrate_suffix"] = "kbps AAC  •  48 kHz Stereo (1 ms hassas senkron)",

        ["settings.replay.card_title"] = "Anlık Tekrar (Instant Replay)",
        ["settings.replay.description"] = "RAM kullanımını minimumda tutmak için geçici disk klasöründe 2 saniyelik döngüsel segmentler tutulur. Kısayola bastığınızda son seçili süre <1 saniyede kayıpsız MP4 olarak kaydedilir ve ekranda anında onay bildirimi görünür.",
        ["settings.replay.autostart_toggle"] = "Uygulama açılışında Anlık Tekrarı otomatik başlat",
        ["settings.replay.duration_label"] = "Tampon Süresi (Son kaç saniye/dakika kaydedilsin?)",
        ["settings.replay.dur_15"] = "Son 15 saniye",
        ["settings.replay.dur_30"] = "Son 30 saniye",
        ["settings.replay.dur_60"] = "Son 1 dakika (60 sn)",
        ["settings.replay.dur_90"] = "Son 1.5 dakika (90 sn)",
        ["settings.replay.dur_120"] = "Son 2 dakika (120 sn)",
        ["settings.replay.dur_180"] = "Son 3 dakika (180 sn)",
        ["settings.replay.dur_300"] = "Son 5 dakika (300 sn)",

        ["settings.hotkeys.card_title"] = "Global Kısayollar (10)",
        ["settings.hotkeys.press_keys"] = "Tuş kombinasyonu girin...",
        ["settings.hotkeys.reset_btn"] = "Varsayılanlara Sıfırla",
        ["settings.hotkeys.hint"] = "Tıklayıp tuş kombinasyonu girin • Temizle: Backspace",
        ["settings.hotkeys.conflict_title"] = "Kısayol Çakışması",
        ["settings.hotkeys.conflict_body"] = "Aynı kısayol ({0}) birden fazla eyleme atanmış:\n• {1}\n• {2}\n\nLütfen çakışmayı düzeltin veya Backspace ile birini temizleyin."
    };

    public static string ConfiguredLanguage => Volatile.Read(ref _configuredLanguage);

    public static string CurrentLanguage => ResolveLanguage(ConfiguredLanguage);

    public static void SetLanguage(string? code)
    {
        Volatile.Write(ref _configuredLanguage, NormalizeLanguage(code));
    }

    public static string NormalizeLanguage(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return AutoLanguage;
        }

        string trimmed = code.Trim().ToLowerInvariant();
        if (trimmed == AutoLanguage)
        {
            return AutoLanguage;
        }

        if (trimmed == TurkishLanguage || trimmed.StartsWith("tr-", StringComparison.Ordinal) || trimmed.StartsWith("tr_", StringComparison.Ordinal))
        {
            return TurkishLanguage;
        }

        if (trimmed == EnglishLanguage || trimmed.StartsWith("en-", StringComparison.Ordinal) || trimmed.StartsWith("en_", StringComparison.Ordinal))
        {
            return EnglishLanguage;
        }

        return AutoLanguage;
    }

    internal static string ResolveLanguage(string? configuredCode)
    {
        string normalized = NormalizeLanguage(configuredCode);
        if (normalized == EnglishLanguage || normalized == TurkishLanguage)
        {
            return normalized;
        }

        return ResolveSystemLanguage();
    }

    private static string ResolveSystemLanguage()
    {
        try
        {
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (iso.Equals(TurkishLanguage, StringComparison.OrdinalIgnoreCase))
            {
                return TurkishLanguage;
            }
        }
        catch
        {
        }

        return EnglishLanguage;
    }

    public static string T(string key, params object[] args)
    {
        if (string.IsNullOrEmpty(key))
        {
            return string.Empty;
        }

        IReadOnlyDictionary<string, string> primary = CurrentLanguage == TurkishLanguage ? TurkishStrings : EnglishStrings;
        if (!primary.TryGetValue(key, out string? template) && !EnglishStrings.TryGetValue(key, out template))
        {
            return key;
        }

        if (args == null || args.Length == 0)
        {
            return template;
        }

        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }
}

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
    public const string GermanLanguage = "de";

    private static string _configuredLanguage = AutoLanguage;

    public static IReadOnlyList<string> SupportedLanguages { get; } = new[]
    {
        AutoLanguage,
        EnglishLanguage,
        TurkishLanguage,
        GermanLanguage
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

        ["tray.status.ready_initial"] = "QuickCap 2.2 — Ready",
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
        ["tray.check_updates"] = "Check for Updates...",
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

        ["update.title"] = "QuickCap Updates",
        ["update.up_to_date"] = "You are using the latest version ({0}).",
        ["update.available_prompt"] = "A new version of QuickCap ({0}) is available!\nCurrent version: {1}\n\nOpen the GitHub Releases page to download?",
        ["update.check_failed"] = "Could not check for updates: {0}",

        ["settings.window_title"] = "QuickCap 2.2 — Settings",
        ["settings.sidebar_subtitle"] = "v2.2 • Settings",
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
        ["settings.language.de"] = "Deutsch",
        ["settings.general.storage_card"] = "Filename Template & Storage Guard",
        ["settings.general.filename_template"] = "Filename Template",
        ["settings.general.filename_tokens_hint"] = "Tokens: {0}",
        ["settings.general.max_storage_mb"] = "Max Storage Quota (MB, 0 = Unlimited)",
        ["settings.general.auto_cleanup"] = "Auto-delete oldest recordings when storage quota is exceeded",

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
        ["settings.hotkeys.conflict_body"] = "The same shortcut ({0}) is assigned to multiple actions:\n• {1}\n• {2}\n\nPlease resolve the conflict or clear one with Backspace.",

        ["hud.pause_resume"] = "Pause / Resume",
        ["hud.toggle_mic"] = "Mute / Unmute Microphone",
        ["hud.annotation"] = "Live Screen Annotation",
        ["hud.keystroke"] = "Keystroke & Click Overlay",
        ["hud.stop"] = "Stop Recording",

        ["window_picker.instruction"] = "Click a window to record",
        ["window_picker.cancel_hint"] = "Cancel: Right-Click / Esc",
        ["window_picker.fallback_title"] = "Window",

        ["annotation.tool.pen"] = "Pen",
        ["annotation.tool.highlighter"] = "Highlighter",
        ["annotation.tool.arrow"] = "Arrow",
        ["annotation.tool.rectangle"] = "Rectangle",
        ["annotation.tool.text"] = "Text",
        ["annotation.action.undo"] = "Undo (Ctrl+Z)",
        ["annotation.action.clear"] = "Clear All",
        ["annotation.action.close"] = "Close Annotation (Esc)",

        ["gallery.window_title"] = "QuickCap — Recordings Gallery",
        ["gallery.heading"] = "Recent Recordings",
        ["gallery.scanning"] = "Scanning...",
        ["gallery.filter.all"] = "All",
        ["gallery.filter.videos"] = "Videos",
        ["gallery.filter.gif"] = "GIF",
        ["gallery.filter.images"] = "Images",
        ["gallery.refresh"] = "Refresh",
        ["gallery.open_folder"] = "Open Folder",
        ["gallery.scan_error"] = "Error scanning recordings.",
        ["gallery.no_folder"] = "Recordings folder does not exist yet.",
        ["gallery.empty"] = "No matching recordings found.",
        ["gallery.showing_count"] = "{0} shown ({1:F1} MB)",
        ["gallery.storage_badge"] = "{0} files · {1:F1} MB",
        ["gallery.open_failed"] = "Could Not Open File",
        ["gallery.edit"] = "Edit",
        ["gallery.copied_title"] = "Copied to Clipboard",
        ["gallery.copy_failed"] = "Could Not Copy",
        ["gallery.delete_confirm"] = "Delete \"{0}\"?",
        ["gallery.delete_failed"] = "Could not delete file:\n{0}",

        ["post.window_title"] = "QuickCap — Post-Capture Quick Tools",
        ["post.media_card"] = "Media File & Preview",
        ["post.browse"] = "Browse...",
        ["post.loading_info"] = "Loading file info...",
        ["post.play"] = "Play",
        ["post.folder"] = "Folder",
        ["post.copy_path"] = "Path",
        ["post.copy_file"] = "Copy File",
        ["post.delete"] = "Delete",
        ["post.trim_card"] = "Visual Timeline & Quick Trim",
        ["post.trim_start"] = "Start (s)",
        ["post.trim_end"] = "End (s)",
        ["post.selected_duration"] = "Selected: {0:F1} s",
        ["post.selected_none"] = "Selected: —",
        ["post.image_file_note"] = "Image file (video tools disabled)",
        ["post.trim_lossless"] = "Lossless (-c copy)",
        ["post.trim_btn"] = "Trim",
        ["post.compress_card"] = "Smart Compression & Audio Export",
        ["post.compress.discord8"] = "Discord 8 MB — Auto bitrate by duration",
        ["post.compress.discord10"] = "Discord 10 MB — Free upload auto bitrate",
        ["post.compress.discord25"] = "Discord 25 MB — High quality auto bitrate",
        ["post.compress.whatsapp"] = "Web / WhatsApp 720p — Fast sharing",
        ["post.compress.compact"] = "High Efficiency — Compact H.264",
        ["post.compress_btn"] = "Compress",
        ["post.extract_audio_hint"] = "Extract audio track as 192 kbps MP3",
        ["post.extract_audio_btn"] = "Extract Audio (MP3)",
        ["post.extract_audio_no_audio"] = "This video does not contain an audio track.",
        ["post.gif_card"] = "Video → GIF Conversion (Uses Selected Range)",
        ["post.gif_fps"] = "Frame Rate (FPS)",
        ["post.gif_width"] = "Max Width (px)",
        ["post.gif_quality_hint"] = "palettegen + paletteuse high quality",
        ["post.gif_btn"] = "Create GIF",
        ["post.cancel"] = "Cancel",
        ["post.ready"] = "Ready",
        ["post.error"] = "Error: {0}",
        ["post.browse_title"] = "Select Video or Media File",
        ["post.browse_filter"] = "Media Files|*.mp4;*.mkv;*.mov;*.webm;*.gif;*.png|All Files|*.*",
        ["post.no_file"] = "No file selected yet.",
        ["post.meta_audio"] = " + Audio",
        ["post.meta_silent"] = " (Silent)",
        ["post.meta_summary"] = "{0}×{1}  •  {2:F1} s  •  {3:F2} MB  •  {4}{5}",
        ["post.no_file_to_delete"] = "No valid file to delete.",
        ["post.delete_confirm"] = "Permanently delete \"{0}\"?",
        ["post.deleted"] = "Deleted: {0}",
        ["post.delete_failed"] = "Could not delete file:\n{0}",
        ["post.trim_invalid_range"] = "End time must be greater than start time.",
        ["post.status.trimming"] = "Trimming...",
        ["post.status.compressing"] = "Compressing video...",
        ["post.status.creating_gif"] = "Creating GIF (palettegen + paletteuse)...",
        ["post.status.extracting_audio"] = "Extracting audio (MP3)...",
        ["post.status.progress"] = "{0} ({1}%)",
        ["post.status.completed"] = "Completed: {0} ({1:F2} MB)",
        ["post.status.failed"] = "Operation did not complete.",
        ["post.status.cancelled"] = "Operation cancelled.",
        ["post.need_media_file"] = "Please select a valid media file first.",
        ["post.video_only_error"] = "This action is only available for video files (.mp4, .mkv, .mov, .webm).",
        ["post.need_valid_file"] = "Please select a valid file first.",
        ["post.open_failed"] = "Could not open: {0}",
        ["post.folder_open_failed"] = "Could not open folder: {0}",
        ["post.path_copied"] = "File path copied to clipboard.",
        ["post.copy_failed"] = "Could not copy: {0}",
        ["post.file_copied"] = "File copied to clipboard (ready to paste with Ctrl+V).",
        ["post.file_copy_failed"] = "Could not copy file: {0}"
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

        ["tray.status.ready_initial"] = "QuickCap 2.2 — Hazır",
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
        ["tray.check_updates"] = "Güncellemeleri Denetle...",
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

        ["update.title"] = "QuickCap Güncellemeleri",
        ["update.up_to_date"] = "En güncel sürümü kullanıyorsunuz ({0}).",
        ["update.available_prompt"] = "QuickCap'in yeni bir sürümü ({0}) mevcut!\nMevcut sürüm: {1}\n\nİndirmek için GitHub Sürümler sayfasını açmak ister misiniz?",
        ["update.check_failed"] = "Güncellemeler denetlenemedi: {0}",

        ["settings.window_title"] = "QuickCap 2.2 — Ayarlar",
        ["settings.sidebar_subtitle"] = "v2.2 • Ayarlar",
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
        ["settings.language.de"] = "Deutsch",
        ["settings.general.storage_card"] = "Dosya Adı Şablonu & Depolama Koruması",
        ["settings.general.filename_template"] = "Dosya Adı Şablonu",
        ["settings.general.filename_tokens_hint"] = "Belirteçler: {0}",
        ["settings.general.max_storage_mb"] = "Maks. Depolama Kotası (MB, 0 = Sınırsız)",
        ["settings.general.auto_cleanup"] = "Depolama kotası aşıldığında en eski kayıtları otomatik sil",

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
        ["settings.hotkeys.conflict_body"] = "Aynı kısayol ({0}) birden fazla eyleme atanmış:\n• {1}\n• {2}\n\nLütfen çakışmayı düzeltin veya Backspace ile birini temizleyin.",

        ["hud.pause_resume"] = "Duraklat / Devam Et",
        ["hud.toggle_mic"] = "Mikrofonu Sustur / Aç",
        ["hud.annotation"] = "Canlı Ekran Çizimi",
        ["hud.keystroke"] = "Tuş & Tıklama Göstergesi",
        ["hud.stop"] = "Kaydı Durdur",

        ["window_picker.instruction"] = "Kaydedilecek pencereye tıklayın",
        ["window_picker.cancel_hint"] = "İptal: Sağ Tık / Esc",
        ["window_picker.fallback_title"] = "Pencere",

        ["annotation.tool.pen"] = "Kalem",
        ["annotation.tool.highlighter"] = "Vurgulayıcı",
        ["annotation.tool.arrow"] = "Ok",
        ["annotation.tool.rectangle"] = "Kutu",
        ["annotation.tool.text"] = "Metin",
        ["annotation.action.undo"] = "Geri Al (Ctrl+Z)",
        ["annotation.action.clear"] = "Tümünü Temizle",
        ["annotation.action.close"] = "Çizimi Kapat (Esc)",

        ["gallery.window_title"] = "QuickCap — Son Kayıtlar Galerisi",
        ["gallery.heading"] = "Son Kayıtlar",
        ["gallery.scanning"] = "Taranıyor...",
        ["gallery.filter.all"] = "Tümü",
        ["gallery.filter.videos"] = "Videolar",
        ["gallery.filter.gif"] = "GIF",
        ["gallery.filter.images"] = "Görseller",
        ["gallery.refresh"] = "Yenile",
        ["gallery.open_folder"] = "Klasörü Aç",
        ["gallery.scan_error"] = "Kayıtlar taranırken hata oluştu.",
        ["gallery.no_folder"] = "Henüz kayıt klasörü oluşmadı.",
        ["gallery.empty"] = "Eşleşen kayıt bulunamadı.",
        ["gallery.showing_count"] = "{0} gösteriliyor ({1:F1} MB)",
        ["gallery.storage_badge"] = "{0} dosya · {1:F1} MB",
        ["gallery.open_failed"] = "Oynatılamadı",
        ["gallery.edit"] = "Düzenle",
        ["gallery.copied_title"] = "Panoya Kopyalandı",
        ["gallery.copy_failed"] = "Kopyalanamadı",
        ["gallery.delete_confirm"] = "\"{0}\" silinsin mi?",
        ["gallery.delete_failed"] = "Dosya silinemedi:\n{0}",

        ["post.window_title"] = "QuickCap — Kayıt Sonrası Hızlı Araçlar",
        ["post.media_card"] = "Medya Dosyası & Önizleme",
        ["post.browse"] = "Seç...",
        ["post.loading_info"] = "Dosya bilgisi yükleniyor...",
        ["post.play"] = "Oynat",
        ["post.folder"] = "Klasör",
        ["post.copy_path"] = "Yol",
        ["post.copy_file"] = "Dosya Kopyala",
        ["post.delete"] = "Sil",
        ["post.trim_card"] = "Görsel Zaman Çizelgesi & Hızlı Kırpma (Trim)",
        ["post.trim_start"] = "Başlangıç (sn)",
        ["post.trim_end"] = "Bitiş (sn)",
        ["post.selected_duration"] = "Seçili: {0:F1} sn",
        ["post.selected_none"] = "Seçili: —",
        ["post.image_file_note"] = "Görsel dosyası (video araçları devre dışı)",
        ["post.trim_lossless"] = "Kayıpsız (-c copy)",
        ["post.trim_btn"] = "Kırp",
        ["post.compress_card"] = "Akıllı Sıkıştırma & Ses Dışa Aktarma",
        ["post.compress.discord8"] = "Discord 8 MB — Süreye göre otomatik bitrate",
        ["post.compress.discord10"] = "Discord 10 MB — Ücretsiz yükleme otomatik bitrate",
        ["post.compress.discord25"] = "Discord 25 MB — Yüksek kalite otomatik bitrate",
        ["post.compress.whatsapp"] = "Web / WhatsApp 720p — Hızlı paylaşım",
        ["post.compress.compact"] = "Yüksek Verimlilik — Kompakt H.264",
        ["post.compress_btn"] = "Sıkıştır",
        ["post.extract_audio_hint"] = "Videodaki sesi 192 kbps MP3 olarak ayıkla",
        ["post.extract_audio_btn"] = "Ses Ayıkla (MP3)",
        ["post.extract_audio_no_audio"] = "Bu videoda ses kanalı bulunmuyor.",
        ["post.gif_card"] = "Video → GIF Dönüştürme (Seçili Aralığı Kullanır)",
        ["post.gif_fps"] = "Kare Hızı (FPS)",
        ["post.gif_width"] = "Maks. Genişlik (px)",
        ["post.gif_quality_hint"] = "palettegen + paletteuse yüksek kalite",
        ["post.gif_btn"] = "GIF Oluştur",
        ["post.cancel"] = "İptal",
        ["post.ready"] = "Hazır",
        ["post.error"] = "Hata: {0}",
        ["post.browse_title"] = "Video veya Medya Dosyası Seç",
        ["post.browse_filter"] = "Medya Dosyaları|*.mp4;*.mkv;*.mov;*.webm;*.gif;*.png|Tüm Dosyalar|*.*",
        ["post.no_file"] = "Henüz bir dosya seçilmedi.",
        ["post.meta_audio"] = " + Ses",
        ["post.meta_silent"] = " (Sessiz)",
        ["post.meta_summary"] = "{0}×{1}  •  {2:F1} sn  •  {3:F2} MB  •  {4}{5}",
        ["post.no_file_to_delete"] = "Silinecek geçerli dosya yok.",
        ["post.delete_confirm"] = "\"{0}\" kalıcı olarak silinsin mi?",
        ["post.deleted"] = "Silindi: {0}",
        ["post.delete_failed"] = "Dosya silinemedi:\n{0}",
        ["post.trim_invalid_range"] = "Bitiş saniyesi başlangıçtan büyük olmalıdır.",
        ["post.status.trimming"] = "Kırpma işlemi sürüyor...",
        ["post.status.compressing"] = "Video sıkıştırılıyor...",
        ["post.status.creating_gif"] = "GIF oluşturuluyor (palettegen + paletteuse)...",
        ["post.status.extracting_audio"] = "Ses ayıklanıyor (MP3)...",
        ["post.status.progress"] = "{0} (%{1})",
        ["post.status.completed"] = "Tamamlandı: {0} ({1:F2} MB)",
        ["post.status.failed"] = "İşlem tamamlanamadı.",
        ["post.status.cancelled"] = "İşlem iptal edildi.",
        ["post.need_media_file"] = "Lütfen önce geçerli bir medya dosyası seçin.",
        ["post.video_only_error"] = "Bu işlem yalnızca video dosyaları (.mp4, .mkv, .mov, .webm) için kullanılabilir.",
        ["post.need_valid_file"] = "Lütfen önce geçerli bir dosya seçin.",
        ["post.open_failed"] = "Açılamadı: {0}",
        ["post.folder_open_failed"] = "Klasör açılamadı: {0}",
        ["post.path_copied"] = "Dosya yolu panoya kopyalandı.",
        ["post.copy_failed"] = "Kopyalanamadı: {0}",
        ["post.file_copied"] = "Dosya panoya kopyalandı (Ctrl+V ile doğrudan paylaşabilirsiniz).",
        ["post.file_copy_failed"] = "Dosya kopyalanamadı: {0}"
    };

    private static readonly IReadOnlyDictionary<string, string> GermanStrings = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["app.already_running"] = "QuickCap läuft bereits im Hintergrund (Infobereich).",

        ["hotkey.unassigned"] = "Nicht zugewiesen",
        ["hotkey.full_screen"] = "Vollbildaufnahme (Start/Stopp)",
        ["hotkey.region"] = "Bereichsaufnahme",
        ["hotkey.window"] = "Einzelfensteraufnahme",
        ["hotkey.quick_gif"] = "Schnelle GIF-Aufnahme",
        ["hotkey.screenshot"] = "Bereichs-Screenshot",
        ["hotkey.save_replay"] = "Instant Replay speichern",
        ["hotkey.pause_resume"] = "Pause / Fortsetzen",
        ["hotkey.toggle_mic"] = "Mikrofon stumm / aktivieren",
        ["hotkey.toggle_annotation"] = "Live-Bildschirmannotation",
        ["hotkey.toggle_keystroke"] = "Tasten- & Klick-Anzeige",

        ["encoder.auto"] = "Auto (Beste GPU)",

        ["tray.status.ready_initial"] = "QuickCap 2.2 — Bereit",
        ["tray.status.ready"] = "QuickCap — Bereit ({0})",
        ["tray.status.recording"] = "QuickCap — Aufnahme ({0} FPS)",
        ["tray.status.paused"] = "QuickCap — Pausiert",
        ["tray.status.finalizing"] = "QuickCap — Wird gespeichert...",
        ["tray.status.replay"] = "QuickCap — Instant Replay ({0} • {1} FPS)",

        ["tray.full_screen"] = "Vollbildaufnahme",
        ["tray.region"] = "Bereichsaufnahme",
        ["tray.window"] = "Einzelfensteraufnahme",
        ["tray.quick_gif"] = "Schnelle GIF-Aufnahme",
        ["tray.screenshot"] = "Bereichs-Screenshot",
        ["tray.pause"] = "Aufnahme pausieren",
        ["tray.resume"] = "Aufnahme fortsetzen",
        ["tray.stop"] = "Aufnahme stoppen",
        ["tray.mic_on"] = "Mikrofon: Ein",
        ["tray.mic_muted"] = "Mikrofon: Stumm",
        ["tray.replay_start"] = "Instant Replay starten",
        ["tray.replay_stop"] = "Instant Replay stoppen",
        ["tray.replay_save"] = "Instant Replay speichern",
        ["tray.replay_save_duration"] = "Instant Replay speichern ({0})",
        ["tray.annotation_open"] = "Live-Bildschirmannotation",
        ["tray.annotation_close"] = "Bildschirmannotation schließen",
        ["tray.keystroke_open"] = "Tasten- & Klick-Anzeige",
        ["tray.keystroke_close"] = "Tastenanzeige ausblenden",
        ["tray.gallery"] = "Galerie öffnen",
        ["tray.post_capture"] = "Nachbearbeitungs-Tools",
        ["tray.open_folder"] = "Ausgabeordner öffnen",
        ["tray.settings"] = "Einstellungen...",
        ["tray.check_updates"] = "Nach Updates suchen...",
        ["tray.exit"] = "Beenden",

        ["duration.short_minutes"] = "{0} Min.",
        ["duration.short_seconds"] = "{0} Sek.",
        ["duration.long_minutes"] = "{0} Min.",
        ["duration.long_minutes_seconds"] = "{0} Min. {1} Sek.",
        ["duration.long_seconds"] = "{0} Sekunden",

        ["prompt.select_region"] = "Aufnahmebereich auswählen • Abbrechen: Esc",
        ["prompt.select_gif_region"] = "Bereich für GIF auswählen • Abbrechen: Esc",
        ["prompt.select_screenshot_region"] = "Bereich für Screenshot auswählen • Abbrechen: Esc",

        ["notify.error_title"] = "QuickCap-Fehler",
        ["notify.replay_error_title"] = "Instant-Replay-Fehler",
        ["notify.hotkey_conflict_title"] = "Tastenkürzel-Konflikt",
        ["notify.hotkey_conflict_body"] = "Tastenkürzel konnten nicht registriert werden: {0}",
        ["notify.recording_started"] = "Aufnahme gestartet",
        ["notify.recording_completed"] = "Aufnahme abgeschlossen",
        ["notify.screenshot_taken"] = "Screenshot aufgenommen",
        ["notify.screenshot_clipboard"] = " (In Zwischenablage kopiert)",
        ["notify.screenshot_saved"] = " (Als Datei gespeichert)",
        ["notify.screenshot_error"] = "Screenshot-Fehler",
        ["notify.replay_stopped_title"] = "Instant Replay gestoppt",
        ["notify.replay_stopped_body"] = "Hintergrund-Wiederholungspuffer geschlossen.",
        ["notify.replay_active_title"] = "Instant Replay aktiv",
        ["notify.replay_active_body"] = "Die letzten {0} ({1} FPS) werden im Hintergrund gepuffert.",
        ["notify.replay_title"] = "Instant Replay",
        ["notify.replay_busy"] = "Instant Replay kann während einer aktiven Aufnahme nicht gespeichert werden.",
        ["notify.replay_started_title"] = "Instant Replay gestartet",
        ["notify.replay_started_body"] = "Hintergrundpuffer aktiviert ({0}). Drücken Sie das Tastenkürzel in wenigen Sekunden erneut zum Speichern.",
        ["notify.replay_saved_title"] = "Instant Replay gespeichert ({0})",
        ["notify.replay_insufficient_buffer"] = "Noch nicht genügend gepufferte Segmente (bitte 2–3 Sekunden warten).",
        ["notify.open_folder_error"] = "Ordner konnte nicht geöffnet werden",

        ["update.title"] = "QuickCap-Updates",
        ["update.up_to_date"] = "Sie verwenden bereits die neueste Version ({0}).",
        ["update.available_prompt"] = "Eine neue Version von QuickCap ({0}) ist verfügbar!\nAktuelle Version: {1}\n\nMöchten Sie die GitHub-Releases-Seite zum Herunterladen öffnen?",
        ["update.check_failed"] = "Update-Prüfung fehlgeschlagen: {0}",

        ["settings.window_title"] = "QuickCap 2.2 — Einstellungen",
        ["settings.sidebar_subtitle"] = "v2.2 • Einstellungen",
        ["settings.save"] = "Änderungen speichern",
        ["settings.cancel"] = "Abbrechen",
        ["settings.nav.general"] = "Allgemein",
        ["settings.nav.video"] = "Video & GPU",
        ["settings.nav.audio"] = "Audio (WASAPI)",
        ["settings.nav.replay"] = "Instant Replay",
        ["settings.nav.hotkeys"] = "Tastenkürzel",

        ["settings.general.output_card"] = "Ausgabeordner",
        ["settings.general.browse"] = "Durchsuchen...",
        ["settings.general.behavior_card"] = "Allgemeines Verhalten & Benachrichtigungen",
        ["settings.general.start_with_windows"] = "Beim Windows-Start automatisch im Hintergrund starten",
        ["settings.general.countdown"] = "3-2-1-Countdown vor Aufnahmebeginn anzeigen",
        ["settings.general.organize_by_app"] = "Aufnahmen nach aktiver App/Spiel in Unterordner sortieren",
        ["settings.general.show_hud"] = "Mini-Steuerleiste (HUD) während der Aufnahme anzeigen",
        ["settings.general.show_post_capture"] = "Schnelltools-Fenster nach Aufnahmeende öffnen",
        ["settings.general.capture_cursor"] = "Mauszeiger in Aufnahmen erfassen",
        ["settings.general.toast_notifications"] = "Bildschirmbenachrichtigungen anzeigen (auch über Spielen sichtbar)",
        ["settings.general.sound_feedback"] = "Dezentes Audio-Feedback für Aufnahme & Instant Replay abspielen",
        ["settings.general.language"] = "Oberflächensprache",
        ["settings.language.auto"] = "Automatisch (System)",
        ["settings.language.en"] = "English",
        ["settings.language.tr"] = "Türkçe",
        ["settings.language.de"] = "Deutsch",
        ["settings.general.storage_card"] = "Dateinamen-Vorlage & Speicherlimit",
        ["settings.general.filename_template"] = "Dateinamen-Vorlage",
        ["settings.general.filename_tokens_hint"] = "Platzhalter: {0}",
        ["settings.general.max_storage_mb"] = "Max. Speicherlimit (MB, 0 = Unbegrenzt)",
        ["settings.general.auto_cleanup"] = "Älteste Aufnahmen bei Überschreitung des Speicherlimits automatisch löschen",

        ["settings.video.card_title"] = "GPU-Hardware-Encoding & Videocodec",
        ["settings.video.codec_label"] = "Videocodec",
        ["settings.video.codec_h264"] = "H.264 (Universell — Beste Kompatibilität)",
        ["settings.video.codec_hevc"] = "HEVC / H.265 (Kleinere Dateigröße)",
        ["settings.video.codec_av1"] = "AV1 (Next-Gen — Unterstützte GPUs)",
        ["settings.video.vendor_label"] = "Hardware-Anbieter",
        ["settings.video.vendor_auto"] = "Auto (GPU)",
        ["settings.video.vendor_nvenc"] = "NVIDIA NVENC",
        ["settings.video.vendor_amf"] = "AMD AMF",
        ["settings.video.vendor_qsv"] = "Intel QuickSync",
        ["settings.video.vendor_cpu"] = "CPU (Software)",
        ["settings.video.scan_btn"] = "Scannen",
        ["settings.video.scanning"] = "Alle GPU- / CPU-Encoder werden gescannt...",
        ["settings.video.scan_failed"] = "Encoder-Scan fehlgeschlagen: {0}",
        ["settings.video.detected_none"] = "Kein GPU-Hardware-Encoder gefunden (CPU-Fallback aktiv)",
        ["settings.video.detected_note"] = "Hinweis: Wird ein nicht unterstützter Codec gewählt, nutzt QuickCap automatisch den besten kompatiblen Encoder.",
        ["settings.video.quality_card"] = "FPS, Qualität & BT.709-Farbeinstellungen",
        ["settings.video.quality_label"] = "Qualitätsprofil (BT.709)",
        ["settings.video.quality_ultra"] = "Ultra — Nahezu verlustfrei (CQ 14)",
        ["settings.video.quality_high"] = "Hoch (CQ 18)",
        ["settings.video.quality_balanced"] = "Ausgewogen — Standard (CQ 23)",
        ["settings.video.quality_compact"] = "Kompakt — Kleine Datei (CQ 28)",
        ["settings.video.speed_label"] = "Encoding-Priorität",
        ["settings.video.speed_fast"] = "Schnell (Geringste GPU-Last)",
        ["settings.video.speed_balanced"] = "Ausgewogen (Spatial/Temporal AQ)",
        ["settings.video.speed_quality"] = "Schärfste Qualität (High-Quality-Preset)",
        ["settings.video.fps_label"] = "Bildrate — FPS ({0} Hz)",
        ["settings.video.monitor_label"] = "Vollbild-Aufnahmemonitor",
        ["settings.video.monitor_primary"] = "Primärer Monitor (GPU Zero-Copy)",
        ["settings.video.monitor_cursor"] = "Monitor unter dem Mauszeiger",
        ["settings.video.monitor_all"] = "Alle Monitore (Kombiniert)",
        ["settings.video.gif_fps_label"] = "Schnell-GIF FPS",
        ["settings.video.gif_width_label"] = "GIF Max. Breite (px)",

        ["settings.audio.sys_card"] = "Systemaudio (WASAPI Loopback)",
        ["settings.audio.sys_toggle"] = "Systemaudio aufnehmen (kein Stereomix erforderlich)",
        ["settings.audio.loading_devices"] = "Audiogeräte werden geladen...",
        ["settings.audio.sys_gain"] = "Lautstärke: {0}%",
        ["settings.audio.mic_card"] = "Mikrofon (WASAPI) & Noise Gate",
        ["settings.audio.mic_toggle"] = "Mikrofon aufnehmen",
        ["settings.audio.loading_mics"] = "Mikrofone werden geladen...",
        ["settings.audio.mic_gain"] = "Mikrofonpegel: {0}%",
        ["settings.audio.noise_gate"] = "Noise Gate (Tastatur-/Hintergrundgeräusche filtern)",
        ["settings.audio.multitrack_card"] = "Mehrspuraufnahme & Audio-Bitrate",
        ["settings.audio.multitrack_toggle"] = "Mehrspur-Audio (3 Spuren: Mix + System + Mikrofon)",
        ["settings.audio.bitrate_suffix"] = "kbps AAC  •  48 kHz Stereo (1 ms präzise Synchronisation)",

        ["settings.replay.card_title"] = "Instant Replay",
        ["settings.replay.description"] = "2-Sekunden-Rollsegmente werden in einem temporären Ordner gespeichert, um den RAM-Bedarf minimal zu halten. Ein Druck auf das Tastenkürzel sichert die gewählte Dauer in unter 1 Sekunde als verlustfreie MP4.",
        ["settings.replay.autostart_toggle"] = "Instant Replay beim Programmstart automatisch aktivieren",
        ["settings.replay.duration_label"] = "Pufferdauer (Wie weit zurück speichern?)",
        ["settings.replay.dur_15"] = "Letzte 15 Sekunden",
        ["settings.replay.dur_30"] = "Letzte 30 Sekunden",
        ["settings.replay.dur_60"] = "Letzte 1 Minute (60s)",
        ["settings.replay.dur_90"] = "Letzte 1,5 Minuten (90s)",
        ["settings.replay.dur_120"] = "Letzte 2 Minuten (120s)",
        ["settings.replay.dur_180"] = "Letzte 3 Minuten (180s)",
        ["settings.replay.dur_300"] = "Letzte 5 Minuten (300s)",

        ["settings.hotkeys.card_title"] = "Globale Tastenkürzel (10)",
        ["settings.hotkeys.press_keys"] = "Tastenkombination drücken...",
        ["settings.hotkeys.reset_btn"] = "Standard wiederherstellen",
        ["settings.hotkeys.hint"] = "Klicken & Tastenkombination drücken • Löschen: Rücktaste",
        ["settings.hotkeys.conflict_title"] = "Tastenkürzel-Konflikt",
        ["settings.hotkeys.conflict_body"] = "Das gleiche Tastenkürzel ({0}) ist mehreren Aktionen zugewiesen:\n• {1}\n• {2}\n\nBitte lösen Sie den Konflikt oder löschen Sie eines mit der Rücktaste.",

        ["hud.pause_resume"] = "Pause / Fortsetzen",
        ["hud.toggle_mic"] = "Mikrofon stumm / aktivieren",
        ["hud.annotation"] = "Live-Bildschirmannotation",
        ["hud.keystroke"] = "Tasten- & Klick-Anzeige",
        ["hud.stop"] = "Aufnahme stoppen",

        ["window_picker.instruction"] = "Auf ein Fenster klicken, um aufzunehmen",
        ["window_picker.cancel_hint"] = "Abbrechen: Rechtsklick / Esc",
        ["window_picker.fallback_title"] = "Fenster",

        ["annotation.tool.pen"] = "Stift",
        ["annotation.tool.highlighter"] = "Textmarker",
        ["annotation.tool.arrow"] = "Pfeil",
        ["annotation.tool.rectangle"] = "Rechteck",
        ["annotation.tool.text"] = "Text",
        ["annotation.action.undo"] = "Rückgängig (Strg+Z)",
        ["annotation.action.clear"] = "Alles löschen",
        ["annotation.action.close"] = "Annotation schließen (Esc)",

        ["gallery.window_title"] = "QuickCap — Aufnahmegalerie",
        ["gallery.heading"] = "Letzte Aufnahmen",
        ["gallery.scanning"] = "Wird durchsucht...",
        ["gallery.filter.all"] = "Alle",
        ["gallery.filter.videos"] = "Videos",
        ["gallery.filter.gif"] = "GIF",
        ["gallery.filter.images"] = "Bilder",
        ["gallery.refresh"] = "Aktualisieren",
        ["gallery.open_folder"] = "Ordner öffnen",
        ["gallery.scan_error"] = "Fehler beim Durchsuchen der Aufnahmen.",
        ["gallery.no_folder"] = "Aufnahmeordner existiert noch nicht.",
        ["gallery.empty"] = "Keine passenden Aufnahmen gefunden.",
        ["gallery.showing_count"] = "{0} angezeigt ({1:F1} MB)",
        ["gallery.storage_badge"] = "{0} Dateien · {1:F1} MB",
        ["gallery.open_failed"] = "Datei konnte nicht geöffnet werden",
        ["gallery.edit"] = "Bearbeiten",
        ["gallery.copied_title"] = "In Zwischenablage kopiert",
        ["gallery.copy_failed"] = "Kopieren fehlgeschlagen",
        ["gallery.delete_confirm"] = "\"{0}\" löschen?",
        ["gallery.delete_failed"] = "Datei konnte nicht gelöscht werden:\n{0}",

        ["post.window_title"] = "QuickCap — Nachbearbeitungs-Tools",
        ["post.media_card"] = "Mediendatei & Vorschau",
        ["post.browse"] = "Durchsuchen...",
        ["post.loading_info"] = "Dateiinfos werden geladen...",
        ["post.play"] = "Abspielen",
        ["post.folder"] = "Ordner",
        ["post.copy_path"] = "Pfad",
        ["post.copy_file"] = "Datei kopieren",
        ["post.delete"] = "Löschen",
        ["post.trim_card"] = "Visuelle Zeitleiste & Schnellschnitt (Trim)",
        ["post.trim_start"] = "Start (s)",
        ["post.trim_end"] = "Ende (s)",
        ["post.selected_duration"] = "Auswahl: {0:F1} s",
        ["post.selected_none"] = "Auswahl: —",
        ["post.image_file_note"] = "Bilddatei (Video-Tools deaktiviert)",
        ["post.trim_lossless"] = "Verlustfrei (-c copy)",
        ["post.trim_btn"] = "Schneiden",
        ["post.compress_card"] = "Smarte Komprimierung & Audio-Export",
        ["post.compress.discord8"] = "Discord 8 MB — Auto-Bitrate nach Dauer",
        ["post.compress.discord10"] = "Discord 10 MB — Kostenloses Limit Auto-Bitrate",
        ["post.compress.discord25"] = "Discord 25 MB — Hohe Qualität Auto-Bitrate",
        ["post.compress.whatsapp"] = "Web / WhatsApp 720p — Schnelles Teilen",
        ["post.compress.compact"] = "Hohe Effizienz — Kompaktes H.264",
        ["post.compress_btn"] = "Komprimieren",
        ["post.extract_audio_hint"] = "Audiospur als 192 kbps MP3 extrahieren",
        ["post.extract_audio_btn"] = "Audio extrahieren (MP3)",
        ["post.extract_audio_no_audio"] = "Dieses Video enthält keine Audiospur.",
        ["post.gif_card"] = "Video → GIF-Konvertierung (Ausgewählter Bereich)",
        ["post.gif_fps"] = "Bildrate (FPS)",
        ["post.gif_width"] = "Max. Breite (px)",
        ["post.gif_quality_hint"] = "palettegen + paletteuse hohe Qualität",
        ["post.gif_btn"] = "GIF erstellen",
        ["post.cancel"] = "Abbrechen",
        ["post.ready"] = "Bereit",
        ["post.error"] = "Fehler: {0}",
        ["post.browse_title"] = "Video- oder Mediendatei auswählen",
        ["post.browse_filter"] = "Mediendateien|*.mp4;*.mkv;*.mov;*.webm;*.gif;*.png|Alle Dateien|*.*",
        ["post.no_file"] = "Noch keine Datei ausgewählt.",
        ["post.meta_audio"] = " + Audio",
        ["post.meta_silent"] = " (Stumm)",
        ["post.meta_summary"] = "{0}×{1}  •  {2:F1} s  •  {3:F2} MB  •  {4}{5}",
        ["post.no_file_to_delete"] = "Keine gültige Datei zum Löschen.",
        ["post.delete_confirm"] = "\"{0}\" dauerhaft löschen?",
        ["post.deleted"] = "Gelöscht: {0}",
        ["post.delete_failed"] = "Datei konnte nicht gelöscht werden:\n{0}",
        ["post.trim_invalid_range"] = "Die Endzeit muss größer als die Startzeit sein.",
        ["post.status.trimming"] = "Video wird geschnitten...",
        ["post.status.compressing"] = "Video wird komprimiert...",
        ["post.status.creating_gif"] = "GIF wird erstellt (palettegen + paletteuse)...",
        ["post.status.extracting_audio"] = "Audio wird extrahiert (MP3)...",
        ["post.status.progress"] = "{0} ({1}%)",
        ["post.status.completed"] = "Fertig: {0} ({1:F2} MB)",
        ["post.status.failed"] = "Vorgang konnte nicht abgeschlossen werden.",
        ["post.status.cancelled"] = "Vorgang abgebrochen.",
        ["post.need_media_file"] = "Bitte wählen Sie zuerst eine gültige Mediendatei aus.",
        ["post.video_only_error"] = "Diese Aktion ist nur für Videodateien (.mp4, .mkv, .mov, .webm) verfügbar.",
        ["post.need_valid_file"] = "Bitte wählen Sie zuerst eine gültige Datei aus.",
        ["post.open_failed"] = "Konnte nicht geöffnet werden: {0}",
        ["post.folder_open_failed"] = "Ordner konnte nicht geöffnet werden: {0}",
        ["post.path_copied"] = "Dateipfad in Zwischenablage kopiert.",
        ["post.copy_failed"] = "Kopieren fehlgeschlagen: {0}",
        ["post.file_copied"] = "Datei in Zwischenablage kopiert (direkt mit Strg+V einfügen).",
        ["post.file_copy_failed"] = "Datei konnte nicht kopiert werden: {0}"
    };

    public static string ConfiguredLanguage => Volatile.Read(ref _configuredLanguage);

    public static string CurrentLanguage => ResolveLanguage(ConfiguredLanguage);

    public static IReadOnlyDictionary<string, string> GetDictionaryForLanguage(string languageCode)
    {
        return NormalizeLanguage(languageCode) switch
        {
            TurkishLanguage => TurkishStrings,
            GermanLanguage => GermanStrings,
            _ => EnglishStrings,
        };
    }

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

        if (trimmed == GermanLanguage || trimmed.StartsWith("de-", StringComparison.Ordinal) || trimmed.StartsWith("de_", StringComparison.Ordinal))
        {
            return GermanLanguage;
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
        if (normalized == EnglishLanguage || normalized == TurkishLanguage || normalized == GermanLanguage)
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

            if (iso.Equals(GermanLanguage, StringComparison.OrdinalIgnoreCase))
            {
                return GermanLanguage;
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

        IReadOnlyDictionary<string, string> primary = CurrentLanguage switch
        {
            TurkishLanguage => TurkishStrings,
            GermanLanguage => GermanStrings,
            _ => EnglishStrings,
        };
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

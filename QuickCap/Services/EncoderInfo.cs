using QuickCap.Models;

namespace QuickCap.Services;

public sealed record EncoderInfo(string CodecName, string DisplayName, string VendorKey, VideoCodecFamily Family, bool IsHardware);

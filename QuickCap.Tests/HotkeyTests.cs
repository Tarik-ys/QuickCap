using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Services;
using Xunit;

namespace QuickCap.Tests;

[Collection("Sequential")]
public sealed class HotkeyTests
{
    [Fact]
    public void HotkeyBinding_ToDisplayString_FormatsFriendlyNamesAndMasksFlags()
    {
        try
        {
            var unassigned = new HotkeyBinding(2u, Keys.None);
            Assert.True(unassigned.IsUnbound);

            LocalizationService.SetLanguage("tr");
            Assert.Equal("Atanmadı", unassigned.ToDisplayString());

            LocalizationService.SetLanguage("en");
            Assert.Equal("Unassigned", unassigned.ToDisplayString());

            var ctrlShiftR = new HotkeyBinding(6u, Keys.R);
            Assert.Equal("Ctrl+Shift+R", ctrlShiftR.ToDisplayString());

            var digit = new HotkeyBinding(2u, Keys.D5);
            Assert.Equal("Ctrl+5", digit.ToDisplayString());

            var oem = new HotkeyBinding(0u, Keys.OemMinus | Keys.Shift);
            Assert.Equal("-", oem.ToDisplayString());
            Assert.Equal((uint)Keys.OemMinus, oem.NormalizedKeyCode);

            var prtSc = new HotkeyBinding(0u, Keys.Snapshot);
            Assert.Equal("PrintScreen", prtSc.ToDisplayString());
        }
        finally
        {
            LocalizationService.SetLanguage("auto");
        }
    }

    [Fact]
    public void GlobalHotkeyManager_RegisterAll_HandlesNullDuplicatesAndExposesFailures()
    {
        using var manager = new GlobalHotkeyManager();
        var bindings = new Dictionary<HotkeyAction, HotkeyBinding>
        {
            [HotkeyAction.FullScreenRecord] = null!,
            [HotkeyAction.RegionRecord] = new HotkeyBinding(0u, Keys.None),
            [HotkeyAction.PauseResume] = new HotkeyBinding(6u, Keys.F10 | Keys.Shift),
            [HotkeyAction.ToggleMicMute] = new HotkeyBinding(6u, Keys.F10)
        };

        var failed = manager.RegisterAll(bindings);

        Assert.NotNull(failed);
        Assert.Contains(HotkeyAction.ToggleMicMute, failed);
        Assert.Contains(manager.LastRegistrationFailures, f => f.Action == HotkeyAction.ToggleMicMute && f.IsDuplicate);

        var emptyFailed = manager.RegisterAll(null);
        Assert.Empty(emptyFailed);
    }
}

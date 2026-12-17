using System.Drawing;
using QuickCap.Native;
using Xunit;

namespace QuickCap.Tests;

public sealed class Win32Tests
{
    [Fact]
    public void NormalizeEvenRectangle_ClampsNegativeCoordsAndEdgeCasesWithinBounds()
    {
        var bounds = new Rectangle(-1920, 0, 3840, 1080);

        // Negative monitor coordinates with odd dimensions
        var negOdd = new Rectangle(-1920, 0, 1919, 1079);
        var normNeg = Win32.NormalizeEvenRectangle(negOdd, bounds);
        Assert.Equal(-1920, normNeg.X);
        Assert.Equal(0, normNeg.Y);
        Assert.Equal(1918, normNeg.Width);
        Assert.Equal(1078, normNeg.Height);
        Assert.True(bounds.Contains(normNeg));

        // 1px selection near right/bottom edge
        var edge1Px = new Rectangle(1919, 1079, 1, 1);
        var normEdge = Win32.NormalizeEvenRectangle(edge1Px, bounds);
        Assert.Equal(2, normEdge.Width);
        Assert.Equal(2, normEdge.Height);
        Assert.True(bounds.Contains(normEdge));
        Assert.Equal(1918, normEdge.X);
        Assert.Equal(1078, normEdge.Y);

        // Partially overhanging negative left and top
        var overhang = new Rectangle(-2000, -50, 200, 100);
        var normOverhang = Win32.NormalizeEvenRectangle(overhang, bounds);
        Assert.Equal(-1920, normOverhang.X);
        Assert.Equal(0, normOverhang.Y);
        Assert.Equal(0, normOverhang.Width % 2);
        Assert.Equal(0, normOverhang.Height % 2);
        Assert.True(bounds.Contains(normOverhang));

        // Completely outside bounds
        var outside = new Rectangle(5000, 5000, 100, 100);
        var normOutside = Win32.NormalizeEvenRectangle(outside, bounds);
        Assert.Equal(2, normOutside.Width);
        Assert.Equal(2, normOutside.Height);
        Assert.True(bounds.Contains(normOutside));
    }
}

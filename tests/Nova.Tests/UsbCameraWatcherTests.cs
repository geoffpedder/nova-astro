using Nova.Server.Services;
using Xunit;

namespace Nova.Tests;

public class UsbCameraWatcherTests
{
    [Fact]
    public void FindsCameraMakersByVendor()
    {
        string[] devices = ["2-1 04a9:3360", "1-3 03f0:0001", "3-2 04B0:0442", "1-1 1d6b:0002"];
        Assert.Equal(["Canon", "Nikon"], UsbCameraWatcher.Cameras(devices));
        Assert.Empty(UsbCameraWatcher.Cameras(["1-3 03c3:120e"])); // a ZWO camera: hot-pluggable already
    }

    [Fact]
    public void RestartsOnlyTheChosenDriversForThatMaker()
    {
        string[] selected = ["indi_lx200am5", "indi_asi_ccd", "indi_canon_ccd", "indi_gphoto_ccd"];
        Assert.Equal(["indi_canon_ccd", "indi_gphoto_ccd"], UsbCameraWatcher.DriversFor(["Canon"], selected));
        Assert.Equal(["indi_gphoto_ccd"], UsbCameraWatcher.DriversFor(["Nikon"], selected));
        Assert.Empty(UsbCameraWatcher.DriversFor(["Sony"], ["indi_canon_ccd"]));
    }
}

using System.Windows;
using System.Windows.Media.Animation;

namespace windowsDynamicIsland
{
    public partial class App : Application
    {
        static App()
        {
            // Unlock 144Hz / 120Hz high refresh rate animation rendering
            Timeline.DesiredFrameRateProperty.OverrideMetadata(
                typeof(Timeline),
                new FrameworkPropertyMetadata(144));
        }
    }
}

using System.Windows;
using Tdcad.App.Rendering;

namespace Tdcad.App.Controls;

public partial class DetachedViewportWindow : Window
{
    public DetachedViewportWindow(ViewportCamera initialFrom)
    {
        InitializeComponent();
        Viewport.HideWindowButtons();
        Viewport.Configure(initialFrom.Preset, initialFrom.DisplayMode);
        Viewport.Camera.Target = initialFrom.Target;
        Viewport.Camera.Distance = initialFrom.Distance;
        Viewport.Camera.YawDeg = initialFrom.YawDeg;
        Viewport.Camera.PitchDeg = initialFrom.PitchDeg;
        Viewport.Camera.IsPerspective = initialFrom.IsPerspective;
        Viewport.Camera.CoolStyle = initialFrom.CoolStyle;
        Title = $"TDCAD — Viewport ({initialFrom.Preset})";
        Closed += (_, _) => Viewport.DisposeRenderer();
    }
}

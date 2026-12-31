using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.ComponentModel;

namespace ContextSpool.Controls;

public static class Theme
{
    public static void Apply(FrameworkElement root, bool dark, ResourceDictionary? hostOverrides=null)
    {
        var dictionaries=root.Resources.MergedDictionaries;
        dictionaries.Clear();
        dictionaries.Add(new ResourceDictionary { Source=new Uri($"/ContextSpool.Controls;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative) });
        dictionaries.Add(new ResourceDictionary { Source=new Uri("/ContextSpool.Controls;component/Themes/Controls.xaml", UriKind.Relative) });
        if(SystemParameters.HighContrast)
        {
            var contrast=new ResourceDictionary {
                ["CanvasBrush"]=SystemColors.WindowBrush, ["SurfaceBrush"]=SystemColors.WindowBrush,
                ["RaisedBrush"]=SystemColors.ControlBrush, ["LineBrush"]=SystemColors.WindowTextBrush,
                ["TextBrush"]=SystemColors.WindowTextBrush, ["MutedBrush"]=SystemColors.WindowTextBrush,
                ["AccentBrush"]=SystemColors.HighlightBrush, ["AccentTextBrush"]=SystemColors.HighlightTextBrush,
                ["WarningBrush"]=SystemColors.WindowTextBrush, ["ErrorBrush"]=SystemColors.WindowTextBrush,
                ["InfoBrush"]=SystemColors.WindowTextBrush, ["TraceBrush"]=SystemColors.WindowTextBrush, ["FatalBrush"]=SystemColors.WindowTextBrush,
                ["RowLineBrush"]=SystemColors.WindowTextBrush, ["SelectionBrush"]=SystemColors.ControlBrush,
                ["JsonKeyBrush"]=SystemColors.WindowTextBrush, ["JsonStringBrush"]=SystemColors.WindowTextBrush,
                ["JsonNumberBrush"]=SystemColors.WindowTextBrush, ["JsonLiteralBrush"]=SystemColors.WindowTextBrush
            };
            dictionaries.Add(contrast);
        }
        if (hostOverrides is not null) dictionaries.Add(hostOverrides);
    }
    public static void WatchHighContrast(FrameworkElement root,Func<bool> dark,Func<ResourceDictionary?>? overrides=null)
    {
        void Changed(object? sender,PropertyChangedEventArgs e)
        {
            if(e.PropertyName==nameof(SystemParameters.HighContrast))
                root.Dispatcher.InvokeAsync(()=>Apply(root,dark(),overrides?.Invoke()));
        }
        root.Loaded+=(_,_)=> { SystemParameters.StaticPropertyChanged+=Changed; Apply(root,dark(),overrides?.Invoke()); };
        root.Unloaded+=(_,_)=>SystemParameters.StaticPropertyChanged-=Changed;
    }
    public static void Reveal(UIElement element, bool reduceMotion=false)
    {
        if (reduceMotion || !SystemParameters.ClientAreaAnimation) return;
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(140)));
    }
    public static FrameworkElement Mark(double size=36)
    {
        return new Image { Width=size,Height=size,Source=BrandArtwork.Image,Stretch=Stretch.Uniform };
    }
    public static FrameworkElement Icon(string name,string brush="MutedBrush",double size=22)
    {
        string shape=name switch {
            "file"=>"M 5,2 L 14,2 20,8 20,22 5,22 Z M 14,2 L 14,8 20,8 M 8,13 L 17,13 M 8,17 L 17,17",
            "warning"=>"M 12,3 L 22,21 2,21 Z M 12,9 L 12,15 M 12,17 L 12,18",
            "error"=>"M 12,2 A 10,10 0 1 1 11.99,2 Z M 12,7 L 12,14 M 12,17 L 12,18",
            "info"=>"M 12,2 A 10,10 0 1 1 11.99,2 Z M 12,10 L 12,17 M 12,6 L 12,7",
            "layers"=>"M 12,3 L 22,8 12,13 2,8 Z M 2,12 L 12,17 22,12 M 2,16 L 12,21 22,16",
            "folder"=>"M 2,6 L 9,6 11,9 22,9 22,20 2,20 Z",
            _=>"M 12,2 A 10,10 0 1 1 11.99,2 Z" };
        var icon=new System.Windows.Shapes.Path { Data=Geometry.Parse(shape),Width=size,Height=size,
            Stretch=Stretch.Uniform,StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            VerticalAlignment=VerticalAlignment.Center };
        icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,brush);
        return icon;
    }
}

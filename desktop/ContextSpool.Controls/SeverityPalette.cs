using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ContextSpool.Controls;

public static class SeverityPalette
{
    static readonly Dictionary<int, (Color Ink, Color Paper, Brush Brush)> Patterns=new();
    internal static Brush ContrastPattern(int level)
    {
        Color ink=SystemColors.WindowTextColor, paper=SystemColors.WindowColor;
        if(Patterns.TryGetValue(level,out var cached) && cached.Ink==ink && cached.Paper==paper)
            return cached.Brush;
        var group=new DrawingGroup();
        using(var dc=group.Open())
        {
            dc.DrawRectangle(SystemColors.WindowTextBrush,null,new Rect(0,0,8,8));
            var pen=new Pen(SystemColors.WindowBrush,1.3);
            void Line(double x,double y,double xx,double yy) =>
                dc.DrawLine(pen,new Point(x,y),new Point(xx,yy));
            if(level==0) { Line(0,2,8,2); Line(0,6,8,6); }
            if(level==1 || level==3) { Line(-2,2,2,-2); Line(0,8,8,0); Line(6,10,10,6); }
            if(level==2 || level==3) { Line(-2,6,2,10); Line(0,0,8,8); Line(6,-2,10,2); }
            if(level==4) dc.DrawEllipse(SystemColors.WindowBrush,null,new Point(4,4),2,2);
        }
        var brush=new DrawingBrush(group) { TileMode=TileMode.Tile,
            Viewport=new Rect(0,0,8,8),ViewportUnits=BrushMappingMode.Absolute,
            Viewbox=new Rect(0,0,8,8),ViewboxUnits=BrushMappingMode.Absolute,
            Stretch=Stretch.None };
        brush.Freeze(); Patterns[level]=(ink,paper,brush); return brush;
    }
    sealed class Swatch(int level,string name) : FrameworkElement
    {
        static readonly DependencyProperty FillProperty=DependencyProperty.Register("Fill",typeof(Brush),
            typeof(Swatch),new FrameworkPropertyMetadata(Brushes.Gray,FrameworkPropertyMetadataOptions.AffectsRender));
        protected override void OnRender(DrawingContext dc)
        {
            var brush=SystemParameters.HighContrast ? ContrastPattern(level) :
                (Brush)GetValue(FillProperty);
            dc.DrawRoundedRectangle(brush,null,new Rect(0,0,ActualWidth,ActualHeight),2,2);
        }
        void Refresh(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
        { if(e.PropertyName==nameof(SystemParameters.HighContrast)) InvalidateVisual(); }
        protected override void OnInitialized(EventArgs e)
        {
            base.OnInitialized(e);
            SetResourceReference(FillProperty,BrushKey(name));
            Loaded+=(_,_)=>SystemParameters.StaticPropertyChanged+=Refresh;
            Unloaded+=(_,_)=>SystemParameters.StaticPropertyChanged-=Refresh;
        }
    }
    public static string BrushKey(string level) => level switch {
        "Trace"=>"TraceBrush","Info"=>"InfoBrush","Warn"=>"WarningBrush",
        "Error"=>"ErrorBrush","Fatal"=>"FatalBrush",_=>"MutedBrush" };
    public static string Description(string level) => level switch {
        "Trace"=>"Detailed execution activity","Info"=>"Routine recorded activity",
        "Warn"=>"A recorded warning","Error"=>"A recorded error",
        "Fatal"=>"A recorded fatal severity event",_=>"All recorded severities" };
    public static FrameworkElement Legend()
    {
        var row=new WrapPanel { Margin=new Thickness(0,2,0,5) };
        int index=0;
        foreach(string level in new[] { "Trace","Info","Warn","Error","Fatal" })
        {
            var item=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,10,2),
                ToolTip=Description(level) };
            var dot=new Swatch(index++,level) { Width=10,Height=10,VerticalAlignment=VerticalAlignment.Center };
            var label=new TextBlock { Text=level,FontSize=11,Margin=new Thickness(4,0,0,0) };
            label.SetResourceReference(TextBlock.ForegroundProperty,BrushKey(level));
            item.Children.Add(dot); item.Children.Add(label); row.Children.Add(item);
        }
        return row;
    }
}

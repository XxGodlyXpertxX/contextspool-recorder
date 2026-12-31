using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Media;
using ContextSpool.Diagnostics;

namespace ContextSpool.Controls;

/// <summary>Interactive UTC density bins. Drag or use arrow keys to select a range.</summary>
public sealed class DensityTimeline : FrameworkElement
{
    static DependencyProperty PaintProperty(string name,Brush fallback) => DependencyProperty.Register(name,typeof(Brush),
        typeof(DensityTimeline),new FrameworkPropertyMetadata(fallback,FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly DependencyProperty AccentProperty=PaintProperty("Accent",Brushes.SeaGreen);
    static readonly DependencyProperty MutedProperty=PaintProperty("Muted",Brushes.Gray);
    static readonly DependencyProperty TraceProperty=PaintProperty("Trace",Brushes.Gray);
    static readonly DependencyProperty InfoProperty=PaintProperty("Info",Brushes.SteelBlue);
    static readonly DependencyProperty LineProperty=PaintProperty("Line",Brushes.DarkGray);
    static readonly DependencyProperty WarningProperty=PaintProperty("Warning",Brushes.Orange);
    static readonly DependencyProperty ErrorProperty=PaintProperty("Error",Brushes.IndianRed);
    static readonly DependencyProperty FatalProperty=PaintProperty("Fatal",Brushes.IndianRed);
    DensitySeries? series;
    int anchor=-1, end=-1;
    bool dragging;
    public (int First,int Last)? Range => anchor<0 ? null : (Math.Min(anchor,end),Math.Max(anchor,end));
    public event Action? RangeChanged;
    protected override AutomationPeer OnCreateAutomationPeer() => new DensityTimelinePeer(this);
    internal string AutomationRange => Range is { } r ? $"{r.First}:{r.Last}" : "";
    void AnnounceRange(string previous)
    {
        string current=AutomationRange;
        if(previous!=current && UIElementAutomationPeer.FromElement(this) is DensityTimelinePeer peer)
            peer.Announce(previous,current);
    }
    public DensityTimeline()
    {
        Height=108; Focusable=true; Cursor=Cursors.Cross;
        SetResourceReference(AccentProperty,"AccentBrush"); SetResourceReference(MutedProperty,"MutedBrush");
        SetResourceReference(TraceProperty,"TraceBrush"); SetResourceReference(InfoProperty,"InfoBrush");
        SetResourceReference(LineProperty,"RowLineBrush"); SetResourceReference(WarningProperty,"WarningBrush");
        SetResourceReference(ErrorProperty,"ErrorBrush");
        SetResourceReference(FatalProperty,"FatalBrush");
        AutomationProperties.SetName(this,"Event density timeline");
        AutomationProperties.SetHelpText(this,"Drag to select UTC time buckets. Use left and right arrows to select, Shift with arrows to extend, and Escape to clear.");
    }
    internal string AutomationSummary => series is null?"No density data":
        $"{series.Counts.Sum()} events · peak {series.Counts.Max()} per bucket";
    public void SetSeries(DensitySeries value)
    {
        string previous=AutomationSummary; series=value; InvalidateVisual();
        if(previous!=AutomationSummary && UIElementAutomationPeer.FromElement(this) is DensityTimelinePeer peer)
            peer.AnnounceSummary(previous,AutomationSummary);
    }
    public void ClearRange(bool notify=false)
    {
        string previous=AutomationRange;
        anchor=end=-1; InvalidateVisual(); AnnounceRange(previous); if(notify) RangeChanged?.Invoke();
    }
    public void SetRange(int first,int last,bool notify=false)
    {
        int limit=(series?.Counts.Length ?? 64)-1;
        string previous=AutomationRange;
        anchor=Math.Clamp(first,0,limit); end=Math.Clamp(last,0,limit);
        InvalidateVisual(); AnnounceRange(previous); if(notify) RangeChanged?.Invoke();
    }
    string dragPrevious="";
    int At(double x) => series is null ? -1 : Math.Clamp((int)(x/Math.Max(1,ActualWidth)*series.Counts.Length),0,series.Counts.Length-1);
    void Describe(int index)
    {
        if(series is null || index<0) return;
        var bounds=series.BucketBounds(index);
        string severity=series.Severity[index] switch {1=>"Info",2=>"Warn",3=>"Error",4=>"Fatal",_=>"Trace"};
        ToolTip=bounds is { } b
            ? $"{series.Tick(b.First)} – {series.Tick(b.Last)} UTC · {series.Counts[index]:N0} events" +
              (series.Counts[index]>0?$" · Highest severity: {severity} (all severities counted)":"")
            : "No recorded time in this bucket";
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if(series is null || !series.Counts.Any(n=>n>0)) return;
        dragPrevious=AutomationRange;
        Focus(); anchor=end=At(e.GetPosition(this).X); dragging=CaptureMouse(); InvalidateVisual(); e.Handled=true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i=At(e.GetPosition(this).X); Describe(i);
        if(dragging) { end=i; InvalidateVisual(); }
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if(!dragging) return;
        end=At(e.GetPosition(this).X); dragging=false; ReleaseMouseCapture();
        InvalidateVisual(); AnnounceRange(dragPrevious); RangeChanged?.Invoke(); e.Handled=true;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if(dragging) { dragging=false; ClearRange(true); }
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(e.Key==Key.Escape) { ClearRange(true); e.Handled=true; return; }
        if(series is null || !series.Counts.Any(n=>n>0) || e.Key is not (Key.Left or Key.Right)) return;
        string previous=AutomationRange;
        int next=Math.Clamp((end<0?0:end)+(e.Key==Key.Right?1:-1),0,series.Counts.Length-1);
        if((Keyboard.Modifiers & ModifierKeys.Shift)==0 || anchor<0) anchor=next;
        end=next; Describe(next); InvalidateVisual(); AnnounceRange(previous); RangeChanged?.Invoke(); e.Handled=true;
    }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); InvalidateVisual(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double width=ActualWidth, plot= Math.Max(24,ActualHeight-23);
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width,ActualHeight));
        if(series is null || width<1) return;
        var accent=(Brush)GetValue(AccentProperty); var muted=(Brush)GetValue(MutedProperty);
        var line=(Brush)GetValue(LineProperty);
        int max=Math.Max(1,series.Counts.Max()); double step=width/series.Counts.Length;
        dc.DrawLine(new Pen(line,1),new Point(0,plot),new Point(width,plot));
        for(int i=0;i<series.Counts.Length;i++)
        {
            int n=series.Counts[i]; if(n==0) continue;
            double h=Math.Max(2,(plot-24)*n/max);
            bool selected=Range is { } r && i>=r.First && i<=r.Last;
            Brush bar=SystemParameters.HighContrast ? SeverityPalette.ContrastPattern(series.Severity[i]) :
                series.Severity[i] switch { 2=>(Brush)GetValue(WarningProperty), 3=>(Brush)GetValue(ErrorProperty),
                4=>(Brush)GetValue(FatalProperty),1=>(Brush)GetValue(InfoProperty), _=>(Brush)GetValue(TraceProperty) };
            dc.DrawRoundedRectangle(SystemParameters.HighContrast || selected || Range is null ? bar:muted,null,
                new Rect(i*step+1,plot-h,Math.Max(1,step-2),h),1.5,1.5);
        }
        if(Range is { } range)
        {
            var pen=new Pen(accent,1);
            double left=range.First*step,right=(range.Last+1)*step;
            var fill=accent.Clone(); fill.Opacity=.10;
            dc.DrawRectangle(fill,pen,new Rect(left,2,right-left,plot-2));
            dc.DrawLine(new Pen(accent,2),new Point(left,2),new Point(left,plot));
            dc.DrawLine(new Pen(accent,2),new Point(right,2),new Point(right,plot));
        }
        FormattedText Label(string value) => new(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),11,muted,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var scale=Label($"0 – {max:N0} events / bucket");
        if(scale.Width<width) dc.DrawText(scale,new Point(0,0));
        if(series.Counts.Any(n=>n>0))
        {
            var first=Label(series.Tick(series.First));
            var last=Label(series.Tick(series.Last)+" UTC");
            if(first.Width+last.Width+12>width || series.First==series.Last)
            {
                var only=Label(series.Tick(series.First)+" UTC");
                dc.DrawText(only,new Point(0,plot+4));
            }
            else
            {
                dc.DrawText(first,new Point(0,plot+4));
                double cursor=first.Width+12, right=width-last.Width-12;
                for(int i=1;i<4;i++)
                {
                    ulong t=series.First+(ulong)(((UInt128)(series.Last-series.First)*(uint)i)/4);
                    if(t==series.First || t==series.Last) continue;
                    var tick=Label(series.Tick(t));
                    double x=width*i/4-tick.Width/2;
                    if(x>=cursor && x+tick.Width<=right)
                    { dc.DrawText(tick,new Point(x,plot+4)); cursor=x+tick.Width+12; }
                }
                dc.DrawText(last,new Point(width-last.Width,plot+4));
            }
        }
        else dc.DrawText(Label("No events in this scope"),new Point(0,plot/2));
        if(IsKeyboardFocused) dc.DrawRectangle(null,new Pen(accent,1),new Rect(.5,.5,Math.Max(0,width-1),Math.Max(0,ActualHeight-1)));
    }
}

/// <summary>Expose the selected UTC bucket range to accessibility clients.</summary>
internal sealed class DensityTimelinePeer(DensityTimeline owner) : FrameworkElementAutomationPeer(owner), IValueProvider
{
    protected override string GetClassNameCore() => "DensityTimeline";
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
    protected override string GetItemStatusCore() => owner.AutomationSummary;
    public override object? GetPattern(PatternInterface patternInterface) =>
        patternInterface==PatternInterface.Value ? this : base.GetPattern(patternInterface);
    bool IValueProvider.IsReadOnly => false;
    string IValueProvider.Value => owner.AutomationRange;
    void IValueProvider.SetValue(string value)
    {
        if(!owner.IsEnabled) throw new ElementNotEnabledException();
        if(value.Length==0) { owner.ClearRange(true); return; }
        var parts=value.Split(':');
        if(parts.Length!=2 || !int.TryParse(parts[0],out int first) || !int.TryParse(parts[1],out int last) ||
            first<0 || last<first || last>=96) throw new ArgumentException("Use first:last bucket indices from 0 through 95.");
        owner.SetRange(first,last,true);
    }
    internal void Announce(string previous,string current) =>
        RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty,previous,current);
    internal void AnnounceSummary(string previous,string current) =>
        RaisePropertyChangedEvent(AutomationElementIdentifiers.ItemStatusProperty,previous,current);
}

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ContextSpool.Diagnostics;

namespace ContextSpool.Controls;

public sealed record SessionEntry(string? Id,int Count,ulong First,ulong Last,string? ShortId=null)
{
    public string Title => ShortId ?? Id ?? "All sessions";
    static string ShortTime(ulong ms) => ms<=253402300799999UL
        ? DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime.ToString("HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)
        : ms.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public string CountLabel => Count.ToString("N0");
    public string Caption => Id is null ? "Retained events" : $"{ShortDate(First)} – {ShortTime(Last)} UTC";
    static string ShortDate(ulong ms) => ms<=253402300799999UL
        ? DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)
        : ms.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public string Description => Id is null ? Caption : $"{Id} · {DensitySeries.Time(First)}–{DensitySeries.Time(Last)} UTC · {Caption}";
    public override string ToString() => Title;
}

public sealed class SessionNavigator : Border
{
    readonly Button toggle=new() { Content="‹",ToolTip="Collapse sessions",Padding=new Thickness(8,3,8,3) };
    readonly ListBox list=new();
    readonly DockPanel panel=new();
    readonly Button previous=new() { Content="‹",ToolTip="Previous session" }, next=new() { Content="›",ToolTip="Next session" };
    readonly Button copy=new() { Content="Copy ID",ToolTip="Copy full session identifier" };
    readonly TextBlock title=new() { Text="Sessions",FontWeight=FontWeights.SemiBold,FontSize=16,VerticalAlignment=VerticalAlignment.Center };
    public bool Collapsed { get; private set; }
    public event Action<int>? Selected;
    public event Action<string>? StatusChanged;
    public event Action<bool>? CollapsedChanged;
    public SessionNavigator()
    {
        Margin=new Thickness(0,0,0,0); Padding=new Thickness(8,8,8,8);
        BorderThickness=new Thickness(0,0,1,0); SetResourceReference(BorderBrushProperty,"RowLineBrush");
        var head=new DockPanel { Margin=new Thickness(2,0,0,10),LastChildFill=true };
        DockPanel.SetDock(toggle,Dock.Right); head.Children.Add(toggle); head.Children.Add(title);
        AutomationProperties.SetName(toggle,"Collapse sessions");
        DockPanel.SetDock(head,Dock.Top); panel.Children.Add(head); panel.Children.Add(list); Child=panel;
        var foot=new StackPanel { Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0) };
        foot.Children.Add(previous); foot.Children.Add(next); foot.Children.Add(copy); DockPanel.SetDock(foot,Dock.Bottom);
        panel.Children.Insert(1,foot);
        AutomationProperties.SetName(previous,"Previous session"); AutomationProperties.SetName(next,"Next session");
        previous.Click+=(_,_)=>Select(Math.Max(0,list.SelectedIndex-1));
        next.Click+=(_,_)=>Select(Math.Min(list.Items.Count-1,list.SelectedIndex+1));
        list.SetResourceReference(BackgroundProperty,"SurfaceBrush"); list.BorderThickness=new Thickness(0);
        list.SetResourceReference(Control.ForegroundProperty,"TextBrush");
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(list,"Sessions");
        VirtualizingPanel.SetIsVirtualizing(list,true); VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        list.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
        list.Loaded+=(_,_)=>list.ItemTemplate=(DataTemplate)FindResource("SessionCell");
        list.SelectionChanged+=(_,_)=> { previous.IsEnabled=list.SelectedIndex>0; next.IsEnabled=list.SelectedIndex<list.Items.Count-1;
            copy.IsEnabled=list.SelectedItem is SessionEntry { Id:not null };
            if(list.SelectedIndex>=0) Selected?.Invoke(list.SelectedIndex); };
        copy.Click+=(_,_)=> { if(list.SelectedItem is SessionEntry { Id: not null } entry)
            try { Clipboard.SetText(entry.Id); StatusChanged?.Invoke("Session ID copied."); }
            catch(System.Runtime.InteropServices.ExternalException) { StatusChanged?.Invoke("Clipboard is busy. Try again."); } };
        toggle.Click+=(_,_)=>SetCollapsed(!Collapsed);
    }
    public void SetCollapsed(bool value)
    {
        Collapsed=value;
        Padding=value?new Thickness(2,8,2,8):new Thickness(8);
        toggle.Content=value?"›":"‹"; title.Visibility=value?Visibility.Collapsed:Visibility.Visible;
        list.Visibility=value?Visibility.Collapsed:Visibility.Visible;
        panel.Children[1].Visibility=value?Visibility.Collapsed:Visibility.Visible;
        AutomationProperties.SetName(toggle,value?"Expand sessions":"Collapse sessions");
        CollapsedChanged?.Invoke(value);
    }
    public void SetSessions(ReportData? data)
    {
        var entries=new List<SessionEntry> { new(null,data?.Events.Count ?? 0,0,0) };
        if(data is not null)
        {
            var prefixes=data.Sessions.GroupBy(s=>s[..Math.Min(10,s.Length)]).ToDictionary(g=>g.Key,g=>g.Count());
            entries.AddRange(data.SessionSummaries.Select(s=>new SessionEntry(s.Id,s.Count,s.FirstUnixMs,s.LastUnixMs,
                prefixes[s.Id[..Math.Min(10,s.Id.Length)]]==1?s.Id[..Math.Min(10,s.Id.Length)]:s.Id)));
        }
        list.ItemsSource=entries; list.SelectedIndex=0;
    }
    public void Select(int index) { if(list.SelectedIndex!=index) list.SelectedIndex=index; }
}

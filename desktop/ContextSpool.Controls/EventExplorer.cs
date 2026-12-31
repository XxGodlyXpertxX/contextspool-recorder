using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using ContextSpool.Diagnostics;

namespace ContextSpool.Controls;

/// <summary>A read-only, virtualized event browser. The caller owns the validated data.</summary>
public sealed partial class EventExplorer : UserControl
{
    readonly TextBox search=new() { MinWidth=150, MaxLength=128, ToolTip="Search code, value, application, session, kind or severity" };
    readonly ComboBox level=new() { MinWidth=100 }, kind=new() { MinWidth=110 }, session=new() { MinWidth=130, MaxWidth=240 };
    readonly Button previous=new() { Content="Previous session" }, next=new() { Content="Next session" };
    readonly ListView list=new();
    ListCollectionView? ownedView;
    readonly GridView view=new();
    readonly TextBlock count=new();
    readonly TextBlock metrics=new() { VerticalAlignment=VerticalAlignment.Center };
    readonly StackPanel detail=new();
    readonly TextBlock severityLabel=new() { FontWeight=FontWeights.SemiBold };
    readonly TextBlock selectedCode=new() { FontSize=18,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap };
    readonly TextBlock timeLabel=new() { FontSize=12 };
    readonly Border severityMark=new() { Width=3, CornerRadius=new CornerRadius(2), Margin=new Thickness(0,0,9,0) };
    readonly ContentControl severityIcon=new() { Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Top };
    readonly RawTextPreview raw=new() { MinHeight=100 };
    readonly Button copy=new() { Content="Copy event" };
    readonly TabControl tabs=new();
    readonly Grid body=new();
    readonly TextBlock emptyMessage=new() { TextWrapping=TextWrapping.Wrap, HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
    readonly Border emptyOverlay=new();
    readonly DensityTimeline density=new();
    readonly Button reset=new() { Content="Reset filters" };
    readonly Button clearRange=new() { Content="Clear range",Padding=new Thickness(8,3,8,3),Visibility=Visibility.Collapsed };
    readonly Button toggleInspector=new() { Content="›",ToolTip="Collapse event inspector",Padding=new Thickness(8,3,8,3),Margin=new Thickness(6,0,0,0) };
    readonly bool studio;
    readonly bool showInspector;
    ReportData? data;
    CancellationTokenSource? filtering;
    bool setting;
    bool inspectorCollapsed;
    int sortColumn=-1;
    bool descending;
    double preferredInspectorWidth=335;
    public double InspectorWidth => body.ColumnDefinitions[2].ActualWidth>=220 ? body.ColumnDefinitions[2].ActualWidth : preferredInspectorWidth;
    readonly double[] hiddenWidths={210,78,110,90,180};
    bool changingColumnVisibility, sizingColumns, manualColumnWidths;
    public double[] ColumnWidths => view.Columns.Take(5).Select((c,i)=>c.Width==0?hiddenWidths[i]:c.Width).ToArray();
    public bool[] ColumnVisibility => view.Columns.Take(5).Select(c=>c.Width>0).ToArray();
    public void SetLayoutPreferences(double inspectorWidth,double[]? widths,bool[]? visibility=null)
    {
        if(double.IsFinite(inspectorWidth) && inspectorWidth>=220 && inspectorWidth<=520) preferredInspectorWidth=inspectorWidth;
        if(body.ColumnDefinitions.Count>2 && body.ColumnDefinitions[2].MinWidth>=220)
            body.ColumnDefinitions[2].Width=new GridLength(preferredInspectorWidth);
        if(widths is not null && widths.Length==5)
            for(int i=0;i<5;i++) if(double.IsFinite(widths[i]) && widths[i]>=55 && widths[i]<=600) view.Columns[i].Width=widths[i];
        if(visibility is { Length:5 } && visibility.Any(v=>v))
            for(int i=0;i<5;i++) if(!visibility[i]) SetColumnVisible(i,false);
    }
    public event Action<string>? StatusChanged;
    public event Action<DiagnosticEvent?>? SelectionChanged;
    public DiagnosticEvent? SelectedEvent => list.SelectedItem as DiagnosticEvent;
    public void ShowRawInspector(bool show) => tabs.SelectedIndex=show?1:0;
    public void SetInspectorCollapsed(bool collapsed)
    {
        if(studio && showInspector && inspectorCollapsed!=collapsed)
            toggleInspector.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }
    public int RealizedRows => CountRows(list);
    public int VisibleCount => list.Items.Count;
    static int CountRows(DependencyObject root)
    {
        int n=root is ListViewItem ? 1 : 0;
        for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);i++)
            n+=CountRows(System.Windows.Media.VisualTreeHelper.GetChild(root,i));
        return n;
    }
    static void SetAccessibleName(DependencyObject obj,string name) => AutomationProperties.SetName(obj,name);
    static TextBlock Label(string text)
    {
        var label=new TextBlock { Text=text, Margin=new Thickness(0,0,0,4) };
        label.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); return label;
    }
    static StackPanel Field(string label, UIElement control, double width=double.NaN)
    {
        var p=new StackPanel { Margin=new Thickness(0,0,12,8), Width=width };
        p.Children.Add(Label(label)); p.Children.Add(control); return p;
    }
    public EventExplorer(bool studio=false,bool showInspector=true)
    {
        this.studio=studio; this.showInspector=showInspector;
        SetAccessibleName(search,"Search events"); SetAccessibleName(level,"Severity"); SetAccessibleName(kind,"Event kind"); SetAccessibleName(session,"Session");
        level.ToolTip="Recorded severity. Errors and fatal events can be combined in Advanced filters.";
        AutomationProperties.SetHelpText(level,"Select a recorded severity, or use advanced filters for multiple levels.");
        SetAccessibleName(list,"Chronological events"); SetAccessibleName(raw,"Selected event JSON"); SetAccessibleName(copy,"Copy selected event");
        VirtualizingPanel.SetIsVirtualizing(session,true);
        VirtualizingPanel.SetVirtualizationMode(session,VirtualizationMode.Recycling);
        var factory=new FrameworkElementFactory(typeof(VirtualizingStackPanel));
        session.ItemsPanel=new ItemsPanelTemplate(factory);
        level.ItemsSource=new[] {"All levels","Trace","Info","Warn","Error","Fatal","Custom levels"};
        kind.ItemsSource=new[] {"All kinds","Event","Breadcrumb"};
        level.SelectedIndex=kind.SelectedIndex=0;
        var layout=new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        var center=new Grid();
        center.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        center.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        center.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        center.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        var densityPanel=new StackPanel { Margin=new Thickness(12,12,12,4), Visibility=studio?Visibility.Visible:Visibility.Collapsed };
        var eventHeader=new DockPanel { Margin=new Thickness(0,0,0,10) };

        var densityHeader=new DockPanel();
        toggleInspector.Visibility=studio && showInspector?Visibility.Visible:Visibility.Collapsed;
        var eventHeading=new TextBlock { Text="Events",FontSize=22,FontWeight=FontWeights.SemiBold };
        eventHeading.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush");
        metrics.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        DockPanel.SetDock(metrics,Dock.Right); eventHeader.Children.Add(metrics); eventHeader.Children.Add(eventHeading);
        DockPanel.SetDock(clearRange,Dock.Right); densityHeader.Children.Add(clearRange);
        densityHeader.Children.Add(new TextBlock { Text="Event density",FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center });
        densityPanel.Children.Add(eventHeader); densityPanel.Children.Add(densityHeader); densityPanel.Children.Add(density);
        densityPanel.Children.Add(SeverityPalette.Legend()); center.Children.Add(densityPanel);
        clearRange.Click+=(_,_)=>density.ClearRange(true);
        density.RangeChanged+=async ()=> { clearRange.Visibility=density.Range is null?Visibility.Collapsed:Visibility.Visible; await FilterAsync(); };
        var filters=new WrapPanel { Margin=new Thickness(12,6,6,8) };
        var searchHost=new Grid { Width=210,Margin=new Thickness(0,0,8,4) };
        searchHost.Children.Add(search);
        var placeholder=new TextBlock { Text="Search events",IsHitTestVisible=false,Margin=new Thickness(10,0,0,0),
            VerticalAlignment=VerticalAlignment.Center };
        placeholder.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); searchHost.Children.Add(placeholder);
        search.TextChanged+=(_,_)=>placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        filters.Children.Add(searchHost);
        foreach(var control in new Control[] { level,kind,reset })
        { control.Margin=new Thickness(0,0,8,4); control.VerticalAlignment=VerticalAlignment.Center; filters.Children.Add(control); }
        if(!studio && showInspector) filters.Children.Add(Field("Session",session));
        var nav=new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Bottom, Margin=new Thickness(0,0,0,8) };
        nav.Children.Add(previous); next.Margin=new Thickness(6,0,0,0); nav.Children.Add(next); if(!studio && showInspector) filters.Children.Add(nav);
        var filterArea=new StackPanel();
        filterArea.Children.Add(filters);
        BuildAdvanced(filterArea);
        Grid.SetRow(filterArea,1); center.Children.Add(filterArea);
        foreach(var (title,path,width) in new[] { ("Time · UTC","TimeLabel",210d),("Level","Level",78d),
            ("Kind","Kind",110d),("Code","CodeLabel",90d),("Value","ValueLabel",180d) })
            view.Columns.Add(new GridViewColumn { Header=title, DisplayMemberBinding=path is "TimeLabel" or "Level" ? null : new Binding(path), Width=width });
        for(int i=0;i<view.Columns.Count;i++)
        {
            int index=i; var column=view.Columns[i];
            ((System.ComponentModel.INotifyPropertyChanged)column).PropertyChanged+=(_,e)=> {
                if(e.PropertyName!="Width" || changingColumnVisibility || sizingColumns) return;
                double width=column.Width;
                if(double.IsNaN(width)) { column.Width=hiddenWidths[index]; return; }
                if(width<55) { column.Width=55; return; }
                if(width>600) { column.Width=600; return; }
                hiddenWidths[index]=width; manualColumnWidths=true;
            };
        }
        list.SizeChanged+=(_,e)=> { if(!manualColumnWidths) FitColumns(e.NewSize.Width); };
        list.Loaded+=(_,_)=> {
            view.Columns[0].CellTemplate=(DataTemplate)list.FindResource("TimelineCell");
            view.Columns[1].CellTemplate=(DataTemplate)list.FindResource("SeverityCell");
            level.ItemTemplate=(DataTemplate)list.FindResource("SeverityOption");
        };
        list.View=view; list.SelectionMode=SelectionMode.Single;
        list.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler(async (_,e)=> {
            if(e.OriginalSource is not GridViewColumnHeader h || h.Column is null) return;
            int index=view.Columns.IndexOf(h.Column);
            if(index<0 || index>4) return;
            descending=sortColumn==index && !descending; sortColumn=index;
            UpdateSortHeaders();
            await FilterAsync();
        }));
        body.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star), MinWidth=230 });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(showInspector?(studio?6:14):0) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(showInspector?preferredInspectorWidth:0),MinWidth=showInspector?220:0,MaxWidth=520 });
        var listArea=new Grid();
        listArea.Children.Add(list);
        emptyOverlay.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");
        emptyMessage.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        emptyOverlay.Child=emptyMessage; emptyOverlay.IsHitTestVisible=false;
        listArea.Children.Add(emptyOverlay); Grid.SetRow(listArea,2); center.Children.Add(listArea); body.Children.Add(center);
        var inspector=new DockPanel();
        var heading=new TextBlock { Text="Event inspector", FontSize=18, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,10) };
        var inspectorHead=new DockPanel();
        if(studio && showInspector) { DockPanel.SetDock(toggleInspector,Dock.Right); inspectorHead.Children.Add(toggleInspector); }
        inspectorHead.Children.Add(heading); DockPanel.SetDock(inspectorHead,Dock.Top); inspector.Children.Add(inspectorHead);
        var selection=new Grid { Margin=new Thickness(0,0,0,12) };
        selection.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        selection.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        selection.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        selection.Children.Add(severityMark);
        Grid.SetColumn(severityIcon,1); selection.Children.Add(severityIcon);
        var selectedText=new StackPanel(); selectedText.Children.Add(selectedCode); selectedText.Children.Add(severityLabel);
        timeLabel.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); selectedText.Children.Add(timeLabel);
        Grid.SetColumn(selectedText,2); selection.Children.Add(selectedText);
        DockPanel.SetDock(selection,Dock.Top); inspector.Children.Add(selection);
        DockPanel.SetDock(copy,Dock.Bottom); copy.Margin=new Thickness(0,10,0,0); inspector.Children.Add(copy);
        tabs.Items.Add(new TabItem { Header="Details", Content=new ScrollViewer { Content=detail, VerticalScrollBarVisibility=ScrollBarVisibility.Auto } });
        tabs.Items.Add(new TabItem { Header="Raw JSON", Content=raw }); inspector.Children.Add(tabs);
        var inspectorFrame=new Border { Child=inspector,Padding=new Thickness(14),BorderThickness=studio?new Thickness(1,0,0,0):new Thickness(1),
            CornerRadius=new CornerRadius(studio?0:7),Margin=new Thickness(0) };
        inspectorFrame.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");
        inspectorFrame.SetResourceReference(Border.BorderBrushProperty,"LineBrush");
        if(!showInspector) inspectorFrame.Visibility=Visibility.Collapsed;
        var splitter=new GridSplitter { Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,
            ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,Background=System.Windows.Media.Brushes.Transparent,
            Visibility=studio?Visibility.Visible:Visibility.Collapsed };
        SetAccessibleName(splitter,"Resize event inspector");
        toggleInspector.Click+=(_,_)=> {
            inspectorCollapsed=!inspectorCollapsed;
            if(inspectorCollapsed) { inspectorHead.Children.Remove(toggleInspector); eventHeader.Children.Insert(0,toggleInspector);
                toggleInspector.Content="‹ Inspector"; toggleInspector.ToolTip="Expand event inspector"; }
            else { eventHeader.Children.Remove(toggleInspector); inspectorHead.Children.Insert(0,toggleInspector);
                toggleInspector.Content="›"; toggleInspector.ToolTip="Collapse event inspector"; }
            inspectorFrame.Visibility=inspectorCollapsed?Visibility.Collapsed:Visibility.Visible;
            if(inspectorCollapsed)
            {
                if(body.ColumnDefinitions[2].ActualWidth>=220) preferredInspectorWidth=body.ColumnDefinitions[2].ActualWidth;
                body.ColumnDefinitions[2].MinWidth=0; body.ColumnDefinitions[2].Width=new GridLength(0);
                if(body.ColumnDefinitions[2].ActualWidth>=220) preferredInspectorWidth=body.ColumnDefinitions[2].ActualWidth;
                body.ColumnDefinitions[1].Width=new GridLength(0); splitter.Visibility=Visibility.Collapsed;
                if(body.RowDefinitions.Count>1) body.RowDefinitions[1].Height=new GridLength(0);
            }
            else
            {
                ArrangeInspector(layout.ActualWidth,inspectorFrame,splitter);
                if(body.RowDefinitions.Count>1) body.RowDefinitions[1].Height=new GridLength(230);
                else { body.ColumnDefinitions[1].Width=new GridLength(6); body.ColumnDefinitions[2].MinWidth=220;
                    body.ColumnDefinitions[2].Width=new GridLength(preferredInspectorWidth); splitter.Visibility=Visibility.Visible; }
            }
        };
        Grid.SetColumn(splitter,1); body.Children.Add(splitter);
        Grid.SetColumn(inspectorFrame,2); body.Children.Add(inspectorFrame); layout.Children.Add(body);
        count.Margin=new Thickness(12,8,0,8); count.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        Grid.SetRow(count,3); center.Children.Add(count);
        Content=layout;
        layout.SizeChanged+=(_,e)=> {
            if(showInspector && !inspectorCollapsed) ArrangeInspector(e.NewSize.Width,inspectorFrame,splitter);
            if(advancedScroll is not null) advancedScroll.MaxHeight=Math.Clamp(e.NewSize.Height*.28,100,245);
        };
        search.TextChanged+=async (_,_)=> { if(setting) return; activeFilter=activeFilter with { Search=search.Text.Trim() };
            density.ClearRange(); await FilterAsync(true); };
        level.SelectionChanged+=async (_,_)=> { if(setting) return;
            string l=level.SelectedItem as string??"All levels";
            if(l=="Custom levels") { advanced.IsExpanded=true; SyncFilterControls(); return; }
            activeFilter=activeFilter with { Levels=l=="All levels"?SeveritySet.All:DiagnosticFilter.Level(l) };
            SyncFilterControls(); density.ClearRange(); await FilterAsync(); };
        kind.SelectionChanged+=async (_,_)=> { if(setting) return; string k=kind.SelectedItem as string??"All kinds";
            activeFilter=activeFilter with { Kind=k=="All kinds"?null:k }; density.ClearRange(); await FilterAsync(); };
        session.SelectionChanged+=async (_,_)=> { if(setting) return;
            activeFilter=activeFilter with { Session=session.SelectedIndex>0?session.SelectedItem as string:null };
            density.ClearRange(); await FilterAsync(); };
        reset.Click+=async (_,_)=> { activeFilter=new(Session:activeFilter.Session); SyncFilterControls();
            advancedStatus.Text=""; ExitContext(); density.ClearRange(); await FilterAsync(); };
        previous.Click+=(_,_)=>MoveSession(-1); next.Click+=(_,_)=>MoveSession(1);
        list.SelectionChanged+=(_,_)=>ShowSelected();
        copy.Click+=(_,_)=> { if(list.SelectedItem is DiagnosticEvent e) try { Clipboard.SetText(e.Raw); StatusChanged?.Invoke("Event copied to the clipboard."); }
            catch(System.Runtime.InteropServices.ExternalException) { StatusChanged?.Invoke("Clipboard is busy. Try again."); } };
        Unloaded+=(_,_)=>CancelFilter();
        SetData(null);
    }
    void FitColumns(double width)
    {
        if(!double.IsFinite(width) || width<1 || view.Columns.Count!=5) return;
        double[] minimum={190,72,85,72,90}, weights={.30,.12,.17,.15,.26};
        var visible=Enumerable.Range(0,5).Where(i=>view.Columns[i].Width>0).ToArray();
        if(visible.Length==0) return;
        double spare=Math.Max(0,width-24-visible.Sum(i=>minimum[i]));
        double weight=visible.Sum(i=>weights[i]);
        sizingColumns=true;
        try
        {
            foreach(int i in visible)
            {
                double size=Math.Min(600,minimum[i]+spare*weights[i]/weight);
                view.Columns[i].Width=size; hiddenWidths[i]=size;
            }
        }
        finally { sizingColumns=false; }
    }
    void ArrangeInspector(double width, FrameworkElement inspector,GridSplitter splitter)
    {
        bool narrow=width<850;
        if(narrow && body.RowDefinitions.Count==1)
        {
            body.ColumnDefinitions[1].Width=new GridLength(0); body.ColumnDefinitions[2].MinWidth=0;
            body.ColumnDefinitions[2].Width=new GridLength(0); splitter.Visibility=Visibility.Collapsed;
            body.RowDefinitions.Add(new RowDefinition { Height=new GridLength(230) });
            Grid.SetColumn(inspector,0); Grid.SetRow(inspector,1); inspector.Margin=new Thickness(0,10,0,0);
        }
        else if(!narrow && body.RowDefinitions.Count==2)
        {
            body.RowDefinitions.RemoveAt(1); body.ColumnDefinitions[1].Width=new GridLength(studio?6:14);
            body.ColumnDefinitions[2].MinWidth=220; body.ColumnDefinitions[2].Width=new GridLength(preferredInspectorWidth);
            splitter.Visibility=studio?Visibility.Visible:Visibility.Collapsed;
            Grid.SetColumn(inspector,2); Grid.SetRow(inspector,0); inspector.Margin=new Thickness(0);
        }
    }
    void CancelFilter() { filtering?.Cancel(); filtering?.Dispose(); filtering=null; }
    void ReleaseRows()
    {
        list.ItemsSource=null;
        ownedView?.DetachFromSourceCollection();
        ownedView=null;
    }
    void UpdateSortHeaders()
    {
        string[] headers={ "Time · UTC","Level","Kind","Code","Value" };
        for(int i=0;i<headers.Length;i++) view.Columns[i].Header=headers[i]+(i==sortColumn?(descending?" ↓":" ↑"):"");
    }
    public void SetData(ReportData? value)
    {
        CancelFilter(); navigationGeneration++; data=value; navigatorCache=null; navigatorSource=null; ExitContext(); setting=true;
        activeFilter=new(); restoreOrdinal=null;
        ReleaseRows(); ShowSelected();
        session.ItemsSource=new[] {"All sessions"}.Concat(value?.Sessions ?? Array.Empty<string>()).ToArray();
        density.ClearRange();
        session.SelectedIndex=0; search.Text=""; level.SelectedIndex=kind.SelectedIndex=0;
        SyncFilterControls(); setting=false; _=FilterAsync();
    }
    public async Task SetFiltersAsync(string query, string severity="All levels", string eventKind="All kinds")
    {
        activeFilter=new(Levels:severity=="All levels"?SeveritySet.All:DiagnosticFilter.Level(severity),
            Kind:eventKind=="All kinds"?null:eventKind,Session:activeFilter.Session,Search:query.Trim());
        SyncFilterControls(); advancedStatus.Text=""; density.ClearRange(); await FilterAsync();
    }
    public async Task SelectRangeAsync(int first,int last)
    {
        density.SetRange(first,last); await FilterAsync();
    }
    public async Task SelectSessionAsync(int index)
    {
        setting=true; session.SelectedIndex=Math.Clamp(index,0,Math.Max(0,session.Items.Count-1));
        activeFilter=activeFilter with { Session=session.SelectedIndex>0?session.SelectedItem as string:null };
        density.ClearRange(); setting=false; await FilterAsync();
    }
    void MoveSession(int delta)
    {
        int index=session.SelectedIndex;
        int candidate=index==0 && delta<0 ? 0 : Math.Clamp(index+delta,0,Math.Max(0,session.Items.Count-1));
        session.SelectedIndex=candidate;
    }
    public async Task FilterAsync(bool debounce=false)
    {
        if(setting) return;
        CancelFilter(); navigationGeneration++; filtering=new CancellationTokenSource(); var token=filtering.Token;
        var source=data;
        var range=density.Range; int requestedSort=sortColumn; bool reverseSort=descending;
        var advanced=activeFilter;
        var dictionary=eventDictionary;
        UpdateFilterSummary(advanced,range);
        ExitContext();
        clearRange.Visibility=range is null?Visibility.Collapsed:Visibility.Visible;
        previous.IsEnabled=session.SelectedIndex>0; next.IsEnabled=session.SelectedIndex<session.Items.Count-1;
        try
        {
            if(debounce) await Task.Delay(180,token);
            var rows=await Task.Run(()=> {
                bool all=advanced==new DiagnosticFilter();
                IReadOnlyList<DiagnosticEvent> matched=Array.Empty<DiagnosticEvent>();
                if(source is not null && all) matched=source.Events;
                else if(source is not null)
                {
                    var result=new List<DiagnosticEvent>();
                    for(int i=0;i<source.Events.Count;i++)
                    {
                        if((i & 127)==0) token.ThrowIfCancellationRequested();
                        if(source.Matches(i,advanced,dictionary)) result.Add(source.Events[i]);
                    }
                    matched=result;
                }
                var series=all && source is not null?source.FullDensity:DensitySeries.Build(matched,token);
                IReadOnlyList<DiagnosticEvent> displayed=matched;
                if(range is { } r)
                {
                    var subset=new List<DiagnosticEvent>();
                    for(int i=0;i<matched.Count;i++)
                    {
                        if((i&127)==0) token.ThrowIfCancellationRequested();
                        var e=matched[i]; int n=series.Index(e.UnixMs);
                        if(n>=r.First && n<=r.Last) subset.Add(e);
                    }
                    displayed=subset;
                }
                int column=requestedSort; bool reverse=reverseSort;
                if(column>=0)
                {
                    var result=displayed.ToList();
                    result.Sort((a,b)=> {
                        int cmp=column switch {
                            0=>a.UnixMs.CompareTo(b.UnixMs),1=>SeverityRank(a.Level).CompareTo(SeverityRank(b.Level)),
                            2=>StringComparer.Ordinal.Compare(a.Kind,b.Kind),3=>a.Code.CompareTo(b.Code),
                            4=>a.Value.CompareTo(b.Value),_=>0 };
                        if(cmp==0) cmp=a.Ordinal.CompareTo(b.Ordinal);
                        return reverse?-cmp:cmp;
                    });
                    token.ThrowIfCancellationRequested();
                    displayed=result;
                }
                int warnings=0,errors=0;
                if(all && range is null && source is not null) { warnings=source.Warnings; errors=source.Errors+source.Fatals; }
                else for(int i=0;i<displayed.Count;i++)
                {
                    if((i&127)==0) token.ThrowIfCancellationRequested();
                    if(displayed[i].Level=="Warn") warnings++;
                    else if(displayed[i].Level is "Error" or "Fatal") errors++;
                }
                return (Rows:displayed,Series:series,Warnings:warnings,Errors:errors);
            },token);
            if(token.IsCancellationRequested) return;
            density.SetSeries(rows.Series);
            ReleaseRows();
            // Explicit ownership prevents the default WPF view cache from
            // retaining a replaced report's index and shared payload.
            ownedView=new ListCollectionView((System.Collections.IList)rows.Rows);
            list.ItemsSource=ownedView;
            count.Text=$"{rows.Rows.Count:N0} of {source?.Events.Count ?? 0:N0} events";
            SetMetrics(rows.Rows.Count,rows.Warnings,rows.Errors);
            emptyOverlay.Visibility=rows.Rows.Count==0?Visibility.Visible:Visibility.Collapsed;
            emptyMessage.Text=source is null || source.Events.Count==0 ? "No events to display." : "No events match these filters.";
            if(rows.Rows.Count>0)
            {
                int index=-1;
                if(restoreOrdinal.HasValue)
                    for(int i=0;i<rows.Rows.Count;i++) if(rows.Rows[i].Ordinal==restoreOrdinal.Value) { index=i; break; }
                list.SelectedIndex=index<0?0:index; restoreOrdinal=null;
                if(list.SelectedItem is not null) list.ScrollIntoView(list.SelectedItem);
            }
            else ShowSelected();
        }
        catch(OperationCanceledException) { }
    }
    void SetMetrics(int total,int warnings,int errors) =>
        metrics.Text=$"Matching {total:N0}   ·   Warn {warnings:N0}   ·   Error / fatal {errors:N0}";
    static int SeverityRank(string level)=>level switch { "Trace"=>0,"Info"=>1,"Warn"=>2,"Error"=>3,"Fatal"=>4,_=>5 };
    void ShowSelected()
    {
        SelectionChanged?.Invoke(SelectedEvent);
        detail.Children.Clear();
        if(list.SelectedItem is DiagnosticEvent e)
        {
            string brush=SeverityPalette.BrushKey(e.Level);
            var meaning=eventDictionary?.Resolve(e);
            selectedCode.Text=meaning is null?"Code "+e.CodeLabel:meaning.Name+" · Code "+e.CodeLabel;
            selectedCode.ToolTip=meaning is null?e.CodeLabel:"Developer interpretation · "+meaning.Description;
            selectedCode.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush");
            severityIcon.Content=Theme.Icon(e.Level=="Warn"?"warning":e.Level is "Error" or "Fatal"?"error":"info",brush,22);
            severityLabel.Text=e.Level; severityLabel.SetResourceReference(TextBlock.ForegroundProperty,brush);
            severityMark.SetResourceReference(Border.BackgroundProperty,brush); timeLabel.Text=e.TimeLabel+" UTC";
            void Section(string title)
            {
                var text=new TextBlock { Text=title,FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,7,0,5) };
                text.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); detail.Children.Add(text);
            }
            Section("Event fields");
            if(meaning is not null) Section("Developer interpretation");
            if(meaning is not null) detail.Children.Add(Label(meaning.Description));
            foreach(var (label,value) in new (string,string)[] {
                ("Kind",e.Kind),("Code",e.CodeLabel),("Value",e.ValueLabel),("Sequence",e.Sequence.ToString()),
                ("Ordinal",e.Ordinal.ToString()),("Monotonic ns",e.MonotonicNs.ToString()) })
                AddField(label,value);
            Section("Source");
            foreach(var (label,value) in new (string,string)[] {
                ("Application",e.AppId),("Version",e.AppVersion),("Session",e.Session) })
                AddField(label,value);
            void AddField(string label,string value)
            {
                var row=new Grid { Margin=new Thickness(0,5,0,5) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(102) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
                var key=new TextBlock { Text=label,FontSize=13 }; key.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
                var val=new TextBlock { Text=value,TextWrapping=TextWrapping.Wrap,FontSize=13,Focusable=true,
                    FontFamily=new System.Windows.Media.FontFamily("Consolas") };
                var tip=new ToolTip { Content=value };
                tip.SetResourceReference(FrameworkElement.StyleProperty,"InspectorToolTip"); val.ToolTip=tip;
                AutomationProperties.SetName(val,label+" value");
                val.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush");
                var menu=new ContextMenu(); var copyValue=new MenuItem { Header="Copy value" };
                menu.SetResourceReference(FrameworkElement.StyleProperty,"InspectorContextMenu");
                copyValue.SetResourceReference(FrameworkElement.StyleProperty,"InspectorMenuItem");
                copyValue.Click+=(_,_)=> { try { Clipboard.SetText(value); StatusChanged?.Invoke("Value copied."); }
                    catch(System.Runtime.InteropServices.ExternalException) { StatusChanged?.Invoke("Clipboard is busy. Try again."); } };
                menu.Items.Add(copyValue); val.ContextMenu=menu;
                Grid.SetColumn(val,1); row.Children.Add(key); row.Children.Add(val); detail.Children.Add(row);
                var line=new Border { Height=1 }; line.SetResourceReference(Border.BackgroundProperty,"RowLineBrush"); detail.Children.Add(line);
            }
            raw.Show(e.Raw,true); copy.IsEnabled=true;
        }
        else
        {
            selectedCode.Text=""; severityIcon.Content=null; severityLabel.Text="No event selected"; severityLabel.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
            severityMark.SetResourceReference(Border.BackgroundProperty,"LineBrush"); timeLabel.Text="";
            detail.Children.Add(new TextBlock { Text="Select an event to inspect its fields.",TextWrapping=TextWrapping.Wrap }); raw.Show("",true); copy.IsEnabled=false;
        }
    }
}

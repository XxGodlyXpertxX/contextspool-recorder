using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ContextSpool.Diagnostics;
using Microsoft.Win32;

namespace ContextSpool.Controls;

public sealed partial class EventExplorer
{
    readonly Dictionary<string,CheckBox> levelChecks=new();
    readonly TextBox codeInput=new(), minInput=new(), maxInput=new(), fromInput=new(), toInput=new();
    readonly CheckBox labelSearch=new() { Content="Search developer labels" };
    readonly TextBlock filterSummary=new() { TextWrapping=TextWrapping.Wrap };
    readonly TextBlock advancedStatus=new() { TextWrapping=TextWrapping.Wrap };
    readonly TextBlock dictionaryStatus=new() { Text="No developer dictionary loaded",TextWrapping=TextWrapping.Wrap };
    readonly Button unloadDictionary=new() { Content="Unload dictionary",IsEnabled=false };
    readonly Button returnContext=new() { Content="Return to filters",Visibility=Visibility.Collapsed };
    readonly TextBlock contextStatus=new() { TextWrapping=TextWrapping.Wrap,Visibility=Visibility.Collapsed };
    readonly ComboBox contextSize=new() { ItemsSource=new[] { 2,5,10,25,50 },SelectedIndex=1,Width=65 };
    readonly Expander advanced=new() { Header="Advanced filters and dictionary",Margin=new Thickness(12,0,12,4) };
    DiagnosticFilter activeFilter=new();
    EventDictionary? eventDictionary;
    FailureNavigator? navigatorCache;
    ReportData? navigatorSource;
    string? navigatorSession;
    DiagnosticEvent? contextFocal;
    sealed record FilterView(DiagnosticFilter Filter,(int First,int Last)? Range,int Sort,bool Descending,ulong? Ordinal);
    FilterView? previousView;
    ulong? restoreOrdinal;
    int navigationGeneration;

    static void FieldInput(WrapPanel row,string name,TextBox input,string hint,double width)
    {
        var box=new StackPanel { Width=width,Margin=new Thickness(0,0,10,8) };
        box.Children.Add(new TextBlock { Text=name });
        input.ToolTip=hint; AutomationProperties.SetName(input,name); input.Margin=new Thickness(0,3,0,0);
        box.Children.Add(input); row.Children.Add(box);
    }
    void BuildAdvanced(StackPanel area)
    {
        AutomationProperties.SetName(advanced,"Advanced filters and dictionary");
        var panel=new StackPanel { Margin=new Thickness(8,8,0,0) };
        var checks=new WrapPanel { Margin=new Thickness(0,2,0,6) };
        panel.Children.Add(new TextBlock { Text="Severity levels",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,3) });
        foreach(string name in new[] { "Trace","Info","Warn","Error","Fatal" })
        {
            var check=new CheckBox { Content=name,IsChecked=true,Margin=new Thickness(0,0,12,4) };
            levelChecks.Add(name,check); checks.Children.Add(check);
        }
        var critical=new Button { Content="Errors + fatal",Margin=new Thickness(0,0,8,4) };
        critical.Click+=(_,_)=> { foreach(var p in levelChecks) p.Value.IsChecked=p.Key is "Error" or "Fatal"; };
        checks.Children.Add(critical); panel.Children.Add(checks);
        panel.Children.Add(new TextBlock { Text="Inclusive bounds",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,2,0,5) });
        var inputs=new WrapPanel();
        FieldInput(inputs,"Exact code",codeInput,"Unsigned decimal event code",110);
        FieldInput(inputs,"Minimum value",minInput,"Signed 64-bit decimal, inclusive",150);
        FieldInput(inputs,"Maximum value",maxInput,"Signed 64-bit decimal, inclusive",150);
        FieldInput(inputs,"From UTC",fromInput,"ISO 8601 UTC, e.g. 2026-01-01T00:00:00Z",200);
        FieldInput(inputs,"To UTC",toInput,"ISO 8601 UTC, inclusive",200);
        panel.Children.Add(inputs);
        var apply=new Button { Content="Apply advanced filters",HorizontalAlignment=HorizontalAlignment.Left };
        apply.Click+=async (_,_)=> {
            if(!ReadAdvanced(out var f)) return;
            activeFilter=f; SyncFilterControls();
            density.ClearRange(); await FilterAsync();
        };
        panel.Children.Add(apply);
        panel.Children.Add(new Border { Height=1,Margin=new Thickness(0,10,10,0) });
        ((Border)panel.Children[^1]).SetResourceReference(Border.BackgroundProperty,"RowLineBrush");
        panel.Children.Add(new TextBlock { Text="Local developer dictionary",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,8,0,4) });
        var dictionaryRow=new WrapPanel { Margin=new Thickness(0,2,0,0) };
        var load=new Button { Content="Load local dictionary",Margin=new Thickness(0,0,8,4) };
        load.ToolTip="Load a scoped event-code dictionary from a local JSON file.";
        labelSearch.ToolTip="Include matching developer labels in event searches when a dictionary is loaded.";
        AutomationProperties.SetHelpText(labelSearch,"Include labels from the loaded local dictionary in text searches.");
        unloadDictionary.Margin=new Thickness(0,0,8,4);
        load.Click+=async (_,_)=> {
            var dialog=new OpenFileDialog { Title="Load a local event dictionary",Filter="JSON dictionary (*.json)|*.json",CheckFileExists=true };
            if(dialog.ShowDialog(Window.GetWindow(this))!=true) return;
            try
            {
                var path=dialog.FileName;
                var parsed=await Task.Run(()=>EventDictionary.LoadLocal(path));
                eventDictionary=parsed; unloadDictionary.IsEnabled=true;
                dictionaryStatus.Text=$"Developer interpretations · {parsed.AppId} {parsed.AppVersion}";
                UpdateCodeDisplay(); await FilterAsync();
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
            { dictionaryStatus.Text="Dictionary could not be loaded. Check its format, size and local access. Previous dictionary retained."; }
        };
        unloadDictionary.Click+=async (_,_)=> {
            eventDictionary=null; unloadDictionary.IsEnabled=false; dictionaryStatus.Text="No developer dictionary loaded";
            UpdateCodeDisplay(); await FilterAsync();
        };
        labelSearch.Checked+=async (_,_)=> { if(!setting) { activeFilter=activeFilter with { SearchDictionary=true }; await FilterAsync(); } };
        labelSearch.Unchecked+=async (_,_)=> { if(!setting) { activeFilter=activeFilter with { SearchDictionary=false }; await FilterAsync(); } };
        dictionaryRow.Children.Add(load); dictionaryRow.Children.Add(unloadDictionary); dictionaryRow.Children.Add(labelSearch);
        panel.Children.Add(dictionaryRow); panel.Children.Add(dictionaryStatus);
        var columns=new WrapPanel { Margin=new Thickness(0,8,0,0) };
        columns.Children.Add(new TextBlock { Text="Visible columns · ",VerticalAlignment=VerticalAlignment.Center });
        int columnIndex=0;
        foreach(string title in new[] { "Time","Level","Kind","Code","Value" })
        {
            int i=columnIndex++;
            var check=new CheckBox { Content=title,IsChecked=true,Margin=new Thickness(0,0,8,0) };
            columnChecks.Add(check);
            check.Click+=(_,_)=> {
                if(columnChecks.All(c=>c.IsChecked!=true)) { check.IsChecked=true; return; }
                SetColumnVisible(i,check.IsChecked==true);
            };
            columns.Children.Add(check);
        }
        panel.Children.Add(columns);
        advancedScroll=new ScrollViewer { Content=panel,MaxHeight=210,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        advanced.Content=advancedScroll;
        area.Children.Add(advanced);
        var nav=new WrapPanel { Margin=new Thickness(12,2,12,4) };
        void Nav(string name,int direction)
        {
            var b=new Button { Content=name,Margin=new Thickness(0,0,6,4) };
            b.Click+=async (_,_)=>await NavigateFailure(direction); nav.Children.Add(b);
        }
        Nav("Previous failure",-1); Nav("Next failure",1); Nav("Latest failure",0);
        var context=new Button { Content="Show context",Margin=new Thickness(0,0,6,4) };
        context.Click+=async (_,_)=> {
            if(SelectedEvent is not { Level: "Error" or "Fatal" } focal)
            { advancedStatus.Text="Select an Error or Fatal event first."; return; }
            await ShowContext(focal);
        };
        nav.Children.Add(context); nav.Children.Add(contextSize);
        AutomationProperties.SetName(contextSize,"Context events on each side");
        contextSize.ToolTip="Maximum preceding and succeeding events in the same session";
        contextSize.SelectionChanged+=async (_,_)=> {
            if(contextFocal is { } focal && navigatorCache is { } navCache)
                await DisplayContext(navCache,focal);
        };
        returnContext.Click+=async (_,_)=> {
            if(previousView is not { } saved) return;
            ExitContext(); activeFilter=saved.Filter; sortColumn=saved.Sort; descending=saved.Descending;
            UpdateSortHeaders(); SyncFilterControls();
            if(saved.Range is { } r) density.SetRange(r.First,r.Last); else density.ClearRange();
            restoreOrdinal=saved.Ordinal; await FilterAsync();
        };
        nav.Children.Add(returnContext);
        // Reporter gives the review table priority and keeps navigation in Advanced.
        if(studio) area.Children.Add(nav); else panel.Children.Add(nav);
        area.Children.Add(contextStatus); area.Children.Add(filterSummary); area.Children.Add(advancedStatus);
        filterSummary.Margin=new Thickness(12,0,12,4); filterSummary.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        advancedStatus.Margin=new Thickness(12,0,12,4); advancedStatus.SetResourceReference(TextBlock.ForegroundProperty,"WarningBrush");
        contextStatus.Margin=new Thickness(12,0,12,4); contextStatus.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        PreviewKeyDown+=async (_,e)=> {
            if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control) { search.Focus(); search.SelectAll(); e.Handled=true; }
            else if(e.Key==Key.F8 && Keyboard.Modifiers==ModifierKeys.None) { e.Handled=true; await NavigateFailure(1); }
            else if(e.Key==Key.F8 && Keyboard.Modifiers==ModifierKeys.Shift) { e.Handled=true; await NavigateFailure(-1); }
            else if(e.Key==Key.R && Keyboard.Modifiers==ModifierKeys.Control) { e.Handled=true; reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            else if(e.Key==Key.C && Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)) { e.Handled=true; copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        };
    }
    readonly List<CheckBox> columnChecks=new();
    ScrollViewer? advancedScroll;
    void SetColumnVisible(int index,bool visible)
    {
        if(index>=view.Columns.Count) return;
        var column=view.Columns[index];
        changingColumnVisibility=true;
        try
        {
            if(!visible && column.Width>0) { hiddenWidths[index]=column.Width; column.Width=0; }
            else if(visible && column.Width==0) column.Width=hiddenWidths[index];
        }
        finally { changingColumnVisibility=false; }
        if(index<columnChecks.Count) columnChecks[index].IsChecked=visible;
    }
    sealed class MeaningConverter(EventDictionary dictionary) : IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,CultureInfo culture) =>
            value is DiagnosticEvent e && dictionary.Resolve(e) is { } m ? e.CodeLabel+" · "+m.Name :
            value is DiagnosticEvent row?row.CodeLabel:"";
        public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture) => throw new NotSupportedException();
    }
    void UpdateCodeDisplay()
    {
        if(view.Columns.Count<5) return;
        view.Columns[3].DisplayMemberBinding=eventDictionary is null?new Binding("CodeLabel"):
            new Binding(".") { Converter=new MeaningConverter(eventDictionary) };
        // Keep user-resized and hidden column widths intact when labels change.
        ShowSelected();
    }
    bool ReadAdvanced(out DiagnosticFilter filter)
    {
        filter=new();
        string code=codeInput.Text.Trim(), min=minInput.Text.Trim(), max=maxInput.Text.Trim(),
            from=fromInput.Text.Trim(), to=toInput.Text.Trim();
        uint? c=null; long? lo=null,hi=null; ulong? start=null,end=null;
        bool invalid=false;
        if(code.Length>0) { if(uint.TryParse(code,NumberStyles.None,CultureInfo.InvariantCulture,out uint n) && n>0) c=n; else invalid=true; }
        if(min.Length>0) { if(DiagnosticFilter.TryValue(min,out long n)) lo=n; else invalid=true; }
        if(max.Length>0) { if(DiagnosticFilter.TryValue(max,out long n)) hi=n; else invalid=true; }
        if(from.Length>0) { if(DiagnosticFilter.TryUtc(from,out ulong n)) start=n; else invalid=true; }
        if(to.Length>0) { if(DiagnosticFilter.TryUtc(to,out ulong n)) end=n; else invalid=true; }
        if(invalid || (lo.HasValue && hi.HasValue && lo>hi) || (start.HasValue && end.HasValue && start>end))
        { advancedStatus.Text="Check code, signed 64-bit values and explicit UTC bounds. Minimum must not exceed maximum."; return false; }
        SeveritySet levels=SeveritySet.None;
        foreach(var p in levelChecks) if(p.Value.IsChecked==true) levels|=DiagnosticFilter.Level(p.Key);
        filter=activeFilter with { Levels=levels,Code=c,MinValue=lo,MaxValue=hi,FromUtcMs=start,ToUtcMs=end };
        advancedStatus.Text=""; return true;
    }
    void ClearAdvanced()
    {
        activeFilter=activeFilter with { Levels=SeveritySet.All,Code=null,MinValue=null,MaxValue=null,FromUtcMs=null,ToUtcMs=null };
        SyncFilterControls();
        advancedStatus.Text="";
    }
    void SyncFilterControls()
    {
        bool wasSetting=setting; setting=true;
        search.Text=activeFilter.Search;
        kind.SelectedItem=activeFilter.Kind??"All kinds";
        session.SelectedItem=activeFilter.Session??"All sessions";
        string[] levels={"Trace","Info","Warn","Error","Fatal"};
        level.SelectedItem=levels.FirstOrDefault(n=>DiagnosticFilter.Level(n)==activeFilter.Levels)??
            (activeFilter.Levels==SeveritySet.All?"All levels":"Custom levels");
        foreach(var p in levelChecks) p.Value.IsChecked=(activeFilter.Levels & DiagnosticFilter.Level(p.Key))!=0;
        codeInput.Text=activeFilter.Code?.ToString(CultureInfo.InvariantCulture)??"";
        minInput.Text=activeFilter.MinValue?.ToString(CultureInfo.InvariantCulture)??"";
        maxInput.Text=activeFilter.MaxValue?.ToString(CultureInfo.InvariantCulture)??"";
        string Utc(ulong? ms)=>ms.HasValue?DateTimeOffset.FromUnixTimeMilliseconds((long)ms.Value).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'",CultureInfo.InvariantCulture):"";
        fromInput.Text=Utc(activeFilter.FromUtcMs); toInput.Text=Utc(activeFilter.ToUtcMs);
        labelSearch.IsChecked=activeFilter.SearchDictionary;
        setting=wasSetting;
    }
    void UpdateFilterSummary(DiagnosticFilter f,(int First,int Last)? range)
    {
        var parts=new List<string>();
        if(f.Session is not null) parts.Add("Selected session");
        if(f.Levels!=SeveritySet.All) parts.Add("Levels: "+f.Levels);
        if(f.Kind is not null) parts.Add(f.Kind);
        if(f.Code is not null) parts.Add("Code "+f.Code);
        if(f.MinValue is not null || f.MaxValue is not null) parts.Add($"Value {f.MinValue?.ToString()??"any"} … {f.MaxValue?.ToString()??"any"}");
        if(f.FromUtcMs is not null || f.ToUtcMs is not null) parts.Add("UTC range");
        if(f.Search.Length>0) parts.Add("Search active");
        if(range is not null) parts.Add("Timeline range");
        filterSummary.Text=parts.Count==0?"Filters · none":"Filters · "+string.Join(" · ",parts);
        filterSummary.Visibility=studio || parts.Count>0 ? Visibility.Visible : Visibility.Collapsed;
    }
    void ExitContext()
    {
        contextFocal=null; previousView=null; returnContext.Visibility=Visibility.Collapsed; contextStatus.Visibility=Visibility.Collapsed;
    }
    async Task<FailureNavigator?> GetNavigator()
    {
        var source=data; if(source is null) return null;
        string? scope=session.SelectedIndex>0?session.SelectedItem as string:null;
        if(navigatorCache is not null && navigatorSource==source && navigatorSession==scope) return navigatorCache;
        int generation=++navigationGeneration;
        var nav=await Task.Run(()=>new FailureNavigator(scope is null?source.Events:source.Events.Where(e=>e.Session==scope)));
        if(generation!=navigationGeneration || data!=source ||
            scope!=(session.SelectedIndex>0?session.SelectedItem as string:null)) return null;
        navigatorSource=source; navigatorSession=scope; return navigatorCache=nav;
    }
    async Task NavigateFailure(int direction)
    {
        var nav=await GetNavigator(); if(nav is null) return;
        var focal=nav.Find(contextFocal??SelectedEvent,direction);
        if(focal is null) { advancedStatus.Text="No further Error or Fatal event in this session scope."; return; }
        await DisplayContext(nav,focal);
    }
    async Task ShowContext(DiagnosticEvent focal)
    {
        var nav=await GetNavigator(); if(nav is not null) await DisplayContext(nav,focal);
    }
    Task DisplayContext(FailureNavigator nav,DiagnosticEvent focal)
    {
        if(contextFocal is null) previousView=new(activeFilter,density.Range,sortColumn,descending,SelectedEvent?.Ordinal);
        CancelFilter(); contextFocal=focal;
        var rows=nav.Context(focal,contextSize.SelectedItem is int radius?radius:5);
        density.ClearRange(); density.SetSeries(DensitySeries.Build(rows,CancellationToken.None));
        clearRange.Visibility=Visibility.Collapsed;
        list.ItemsSource=rows; list.SelectedItem=focal; list.ScrollIntoView(focal);
        count.Text=$"{rows.Count:N0} recorded context events";
        SetMetrics(rows.Count,rows.Count(e=>e.Level=="Warn"),rows.Count(e=>e.Level is "Error" or "Fatal"));
        contextStatus.Text=$"Focal failure · {focal.Level} · code {focal.CodeLabel} · {focal.TimeLabel} UTC. Context shows nearby records in the same session.";
        filterSummary.Text="Context mode · previous filters are suspended";
        filterSummary.Visibility=Visibility.Visible;
        contextStatus.Visibility=returnContext.Visibility=Visibility.Visible;
        emptyOverlay.Visibility=Visibility.Collapsed; advancedStatus.Text=""; return Task.CompletedTask;
    }
    public async Task ShowDiagnosticAsync(string severity,uint? code=null,ulong? ordinal=null)
    {
        activeFilter=new(SeveritySet.All,Code:code,Session:activeFilter.Session);
        if(severity!="All levels") activeFilter=activeFilter with {
            Levels=severity=="Critical"?SeveritySet.Critical:DiagnosticFilter.Level(severity) };
        SyncFilterControls(); advancedStatus.Text=""; density.ClearRange(); restoreOrdinal=ordinal; await FilterAsync();
    }
    public void FocusSearch() { search.Focus(); search.SelectAll(); }
    public void ResetFilters() => reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    public Task GoToFailureAsync(int direction) => NavigateFailure(direction);
    public void CopySelected() { if(copy.IsEnabled) copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
    public async Task SetDictionaryAsync(EventDictionary? dictionary)
    {
        eventDictionary=dictionary; unloadDictionary.IsEnabled=dictionary is not null;
        dictionaryStatus.Text=dictionary is null?"No developer dictionary loaded":
            $"Developer interpretations · {dictionary.AppId} {dictionary.AppVersion}";
        UpdateCodeDisplay(); await FilterAsync();
    }
    public void SetAdvancedExpanded(bool expanded) => advanced.IsExpanded=expanded;
    public void SetInspectorFormatted(bool formatted) { tabs.SelectedIndex=1; raw.SetFormatted(formatted); }
}

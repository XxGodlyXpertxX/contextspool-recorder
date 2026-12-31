using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Shell;
using ContextSpool.Controls;
using ContextSpool.Diagnostics;
using Microsoft.Win32;

namespace ContextSpool.Studio;

internal static class Program
{
    internal static readonly Stopwatch Startup=Stopwatch.StartNew();
    [STAThread]
    static void Main(string[] args)
    {
        _=Startup;
        var app=new Application();
        app.Run(new StudioWindow(args));
    }
}

public sealed class StudioWindow : Window
{
    readonly EventExplorer explorer=new(studio:true);
    readonly TextBlock status=new() { TextWrapping=TextWrapping.Wrap };
    readonly TabControl tabs=new();
    readonly SessionNavigator navigator=new();
    readonly OverviewView overview=new();
    readonly Grid workspace=new();
    readonly Grid pages=new();
    readonly ContentControl metadata=new();
    readonly ColumnDefinition navWidth=new() { Width=new GridLength(260),MinWidth=150,MaxWidth=360 };
    readonly ColumnDefinition navSplit=new() { Width=new GridLength(6) };
    readonly ColumnDefinition metaWidth=new() { Width=new GridLength(335) };
    readonly ContentControl detailsHost=new();
    bool automaticCollapse;
    double navRemember=260;
    ReportData? currentData;
    long currentFileBytes;
    int selectedSession;
    bool selectingSession;
    readonly Grid content=new();
    readonly StackPanel empty=new() { VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center };
    readonly Button open=new() { Content="_Open bundle", Style=null };
    readonly Button theme=new() { Content="◐",ToolTip="Switch to light theme",Width=36,Height=34,Padding=new Thickness(0) };
    readonly Button cancel=new() { Content="Cancel", Visibility=Visibility.Collapsed };
    Button? maximize;
    readonly TextBlock subtitle=new() { Text="No bundle open",TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=210,
        VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,0,0,0) };
    readonly TextBlock integrity=new() { Text="✓ Integrity verified",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0) };
    readonly TextBlock versionLabel=new() { VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0) };
    readonly FrameworkElement folderIcon=Theme.Icon("folder","MutedBrush",18);
    CancellationTokenSource? pending;
    readonly SemaphoreSlim openGate=new(1,1);
    int generation;
    bool dark=true;
    string? currentPath;
    readonly string[] args;
    readonly bool usePreferences;
    readonly string? preferencesDirectory;
    public StudioWindow(string[] args)
    {
        this.args=args;
        usePreferences=!args.Contains("--capture") && !args.Contains("--qualify") && !args.Contains("--isolated");
        int preferencesIndex=Array.IndexOf(args,"--preferences-dir");
        if(preferencesIndex>=0)
        {
            if(preferencesIndex+1>=args.Length || !Path.IsPathFullyQualified(args[preferencesIndex+1]))
                throw new ArgumentException("--preferences-dir requires an absolute directory.");
            preferencesDirectory=Path.GetFullPath(args[preferencesIndex+1]);
        }
        var preferences=usePreferences?StudioPreferences.Load(preferencesDirectory):new StudioPreferences();
        var workArea=new WindowWorkArea(this);
        SourceInitialized+=(_,_)=> {
            workArea.Attach(usePreferences?preferences.Placement:null);
            if(preferences.Maximized) WindowState=WindowState.Maximized;
        };
        dark=preferences.Dark;
        theme.ToolTip=dark?"Switch to light theme":"Switch to dark theme";
        if(args.Contains("--capture") || args.Contains("--qualify")) { ShowActivated=false; ShowInTaskbar=false; }
        Title="ContextSpool Studio"; MinWidth=760; MinHeight=540;
        Width=double.IsFinite(preferences.Width)?Math.Clamp(preferences.Width,760,Math.Max(760,SystemParameters.PrimaryScreenWidth)):1260;
        Height=double.IsFinite(preferences.Height)?Math.Clamp(preferences.Height,540,Math.Max(540,SystemParameters.PrimaryScreenHeight)):800;
        if(double.IsFinite(preferences.NavigationWidth) && preferences.NavigationWidth>=150 && preferences.NavigationWidth<=360)
            navRemember=preferences.NavigationWidth;
        navWidth.Width=new GridLength(navRemember);
        explorer.SetLayoutPreferences(preferences.InspectorWidth,preferences.Columns,preferences.ColumnVisibility);
        FontFamily=new FontFamily("Segoe UI"); FontSize=14;
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome {
            CaptionHeight=56, ResizeBorderThickness=SystemParameters.WindowResizeBorderThickness,
            GlassFrameThickness=new Thickness(0), UseAeroCaptionButtons=false, CornerRadius=new CornerRadius(0)
        });
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Theme.Apply(this,dark); SetResourceReference(BackgroundProperty,"CanvasBrush");
        Theme.WatchHighContrast(this,()=>dark);
        SetResourceReference(ForegroundProperty,"TextBrush");
        AllowDrop=true; Drop+=OnDrop; DragOver+=OnDragOver;
        AutomationProperties.SetName(this,"ContextSpool Studio");
        var root=new Grid();
        root.SetResourceReference(Panel.BackgroundProperty,"CanvasBrush");
        root.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        var header=new Grid { Margin=new Thickness(24,0,10,0),Height=56 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        var brand=new StackPanel { Orientation=Orientation.Horizontal };
        brand.Children.Add(Theme.Mark(36));
        var word=new StackPanel { Margin=new Thickness(10,0,0,0), VerticalAlignment=VerticalAlignment.Center };
        var studioVersion=typeof(StudioWindow).Assembly.GetName().Version?.ToString(3)??"unknown";
        word.Children.Add(new TextBlock { Text="ContextSpool Studio", FontSize=18, FontWeight=FontWeights.SemiBold,
            ToolTip="ContextSpool Studio "+studioVersion });
        var separator=new Border { Width=1,Height=24,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center };
        separator.SetResourceReference(Border.BackgroundProperty,"LineBrush"); brand.Children.Add(word); brand.Children.Add(separator);
        folderIcon.Margin=new Thickness(12,0,0,0); folderIcon.Visibility=Visibility.Collapsed; brand.Children.Add(folderIcon);
        subtitle.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); brand.Children.Add(subtitle);
        versionLabel.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); brand.Children.Add(versionLabel);
        integrity.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush"); integrity.Visibility=Visibility.Collapsed; brand.Children.Add(integrity);
        header.Children.Add(brand);
        var right=new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center };
        var offline=new TextBlock { Text="●  Offline", VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,16,0) };
        offline.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); right.Children.Add(offline);
        open.SetResourceReference(StyleProperty,"PrimaryButton");
        WindowChrome.SetIsHitTestVisibleInChrome(open,true); right.Children.Add(open);
        WindowChrome.SetIsHitTestVisibleInChrome(cancel,true); right.Children.Add(cancel);
        WindowChrome.SetIsHitTestVisibleInChrome(theme,true); theme.Margin=new Thickness(8,0,0,0);
        AutomationProperties.SetName(theme,dark?"Switch to light theme":"Switch to dark theme");
        right.Children.Add(theme);
        var divider=new Border { Width=1,Height=26,Margin=new Thickness(14,0,8,0) };
        divider.SetResourceReference(Border.BackgroundProperty,"LineBrush"); right.Children.Add(divider);
        var minimize=ChromeButton("Minimize","M 2,8 L 14,8",()=>SystemCommands.MinimizeWindow(this));
        maximize=ChromeButton("Maximize","M 2,2 L 14,2 14,14 2,14 Z",()=> {
            if(WindowState==WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        });
        var close=ChromeButton("Close","M 3,3 L 13,13 M 13,3 L 3,13",()=>SystemCommands.CloseWindow(this),true);
        right.Children.Add(minimize); right.Children.Add(maximize); right.Children.Add(close);
        Grid.SetColumn(right,1); header.Children.Add(right);
        var headBorder=new Border { Child=header, BorderThickness=new Thickness(0,0,0,1) };
        headBorder.SetResourceReference(Border.BorderBrushProperty,"LineBrush"); root.Children.Add(headBorder);
        var main=new Grid();
        main.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        tabs.SetResourceReference(StyleProperty,"NavigationTabs");
        foreach(string name in new[] { "Overview","Events","Report details" }) tabs.Items.Add(new TabItem { Header=name });
        main.Children.Add(tabs);
        var showInformation=new Button { Content="Report information",HorizontalAlignment=HorizontalAlignment.Right,
            Margin=new Thickness(0,2,8,2),Visibility=Visibility.Collapsed };
        var informationPopup=new Popup { PlacementTarget=showInformation,Placement=PlacementMode.Bottom,
            StaysOpen=false,AllowsTransparency=true };
        showInformation.Click+=(_,_)=> {
            if(currentData is null || currentPath is null) return;
            var frame=ReportViews.Frame(StudioViews.Metadata(currentData,currentPath,currentFileBytes,tabs.SelectedIndex==2));
            frame.Width=310; frame.MaxHeight=Math.Max(240,ActualHeight-120);
            informationPopup.Child=frame; informationPopup.IsOpen=true;
        };
        main.Children.Add(showInformation);
        main.Children.Add(informationPopup);
        workspace.ColumnDefinitions.Add(navWidth); workspace.ColumnDefinitions.Add(navSplit);
        workspace.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        workspace.Children.Add(navigator);
        var split=new GridSplitter { Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,
            VerticalAlignment=VerticalAlignment.Stretch,ResizeDirection=GridResizeDirection.Columns,
            ResizeBehavior=GridResizeBehavior.PreviousAndNext,Background=Brushes.Transparent };
        AutomationProperties.SetName(split,"Resize session navigation");
        Grid.SetColumn(split,1); workspace.Children.Add(split);
        pages.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        pages.ColumnDefinitions.Add(metaWidth);
        pages.Children.Add(overview); pages.Children.Add(explorer); pages.Children.Add(detailsHost);
        var metaFrame=new Border { BorderThickness=new Thickness(1,0,0,0),Child=metadata };
        metaFrame.SetResourceReference(Border.BorderBrushProperty,"RowLineBrush");
        Grid.SetColumn(metaFrame,1); pages.Children.Add(metaFrame);
        Grid.SetColumn(pages,2); workspace.Children.Add(pages);
        Grid.SetRow(workspace,1); main.Children.Add(workspace);
        content.Children.Add(main);
        int lastMetaPage=-1;
        void LayoutPage()
        {
            int i=tabs.SelectedIndex;
            overview.Visibility=i==0?Visibility.Visible:Visibility.Collapsed;
            explorer.Visibility=i==1?Visibility.Visible:Visibility.Collapsed;
            detailsHost.Visibility=i==2?Visibility.Visible:Visibility.Collapsed;
            bool showMeta=i!=1 && pages.ActualWidth>=900;
            showInformation.Visibility=i!=1 && !showMeta?Visibility.Visible:Visibility.Collapsed;
            if(showMeta || i==1) informationPopup.IsOpen=false;
            metaFrame.Visibility=showMeta?Visibility.Visible:Visibility.Collapsed;
            metaWidth.Width=new GridLength(showMeta?335:0);
            if(currentData is not null && currentPath is not null && i!=1 && lastMetaPage!=i)
                metadata.Content=StudioViews.Metadata(currentData,currentPath,currentFileBytes,i==2);
            lastMetaPage=i;
        }
        tabs.SelectionChanged+=(_,e)=> { if(e.OriginalSource==tabs) LayoutPage(); };
        pages.SizeChanged+=(_,_)=>LayoutPage();
        navigator.CollapsedChanged+=collapsed=> {
            if(collapsed) { if(navWidth.ActualWidth>100) navRemember=navWidth.ActualWidth; navWidth.MinWidth=0; navWidth.Width=new GridLength(38); navSplit.Width=new GridLength(0); }
            else { navWidth.MinWidth=150; navWidth.Width=new GridLength(navRemember); navSplit.Width=new GridLength(6); }
            split.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;
        };
        workspace.SizeChanged+=(_,e)=> {
            if(e.NewSize.Width<1050 && !navigator.Collapsed) { automaticCollapse=true; navigator.SetCollapsed(true); }
            else if(e.NewSize.Width>=1050 && automaticCollapse) { automaticCollapse=false; navigator.SetCollapsed(false); }
        };
        navigator.Selected+=async i=> { if(!selectingSession) await SelectSessionAsync(i); };
        overview.DiagnosticSelected+=async (level,code,ordinal)=> {
            tabs.SelectedIndex=1; await explorer.ShowDiagnosticAsync(level,code,ordinal);
        };
        overview.RangeSelected+=async (first,last)=> {
            tabs.SelectedIndex=1;
            await explorer.SetFiltersAsync("","All levels");
            await explorer.SelectSessionAsync(selectedSession);
            await explorer.SelectRangeAsync(first,last);
        };
        tabs.SelectedIndex=0; LayoutPage();
        empty.Children.Add(new TextBlock { Text="No bundle open", FontSize=22, FontWeight=FontWeights.SemiBold, HorizontalAlignment=HorizontalAlignment.Center });
        var hint=new TextBlock { Text="Choose a local ZIP or drop it into this window.", Margin=new Thickness(0,8,0,0) };
        hint.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); empty.Children.Add(hint);
        content.Children.Add(empty); main.Visibility=Visibility.Hidden;
        Grid.SetRow(content,1); root.Children.Add(content);
        var footer=new Border { BorderThickness=new Thickness(0,1,0,0), Padding=new Thickness(24,8,24,8) };
        footer.SetResourceReference(Border.BorderBrushProperty,"LineBrush");
        status.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); AutomationProperties.SetAutomationId(status,"WorkspaceStatus");
        status.Text="Ready · Local files only"; footer.Child=status; Grid.SetRow(footer,2); root.Children.Add(footer);
        Content=root;
        SizeChanged+=(_,e)=> {
            subtitle.Visibility=e.NewSize.Width>=1000?Visibility.Visible:Visibility.Collapsed;
            folderIcon.Visibility=currentPath is not null && e.NewSize.Width>=1000?Visibility.Visible:Visibility.Collapsed;
            versionLabel.Visibility=e.NewSize.Width>=1100?Visibility.Visible:Visibility.Collapsed;
            integrity.Visibility=currentPath is not null && e.NewSize.Width>=1100?Visibility.Visible:Visibility.Collapsed;
            offline.Visibility=e.NewSize.Width>=900?Visibility.Visible:Visibility.Collapsed;
        };
        StateChanged+=(_,_)=> {
            if(maximize is null) return;
            bool maximized=WindowState==WindowState.Maximized;
            string name=maximized?"Restore":"Maximize";
            maximize.ToolTip=name; AutomationProperties.SetName(maximize,name);
            if(maximize.Content is System.Windows.Shapes.Path icon)
                icon.Data=Geometry.Parse(maximized?"M 5,2 L 14,2 14,11 M 2,5 L 11,5 11,14 2,14 Z":"M 2,2 L 14,2 14,14 2,14 Z");
            root.Margin=new Thickness(0);
        };
        open.Click+=async (_,_)=> {
            var dialog=new OpenFileDialog { Title="Open a local ContextSpool bundle", Filter="ContextSpool bundle (*.zip)|*.zip", CheckFileExists=true };
            if(currentPath is not null) dialog.InitialDirectory=Path.GetDirectoryName(currentPath);
            if(dialog.ShowDialog(this)==true) await OpenAsync(dialog.FileName);
        };
        PreviewKeyDown+=async (_,e)=> {
            if(e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control) {
                e.Handled=true; open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            else if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control && currentData is not null) {
                e.Handled=true; tabs.SelectedIndex=1; explorer.FocusSearch(); }
            else if(tabs.SelectedIndex==1 && e.Key==Key.F8 && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift) {
                e.Handled=true; await explorer.GoToFailureAsync(Keyboard.Modifiers==ModifierKeys.Shift?-1:1); }
            else if(tabs.SelectedIndex==1 && e.Key==Key.R && Keyboard.Modifiers==ModifierKeys.Control) {
                e.Handled=true; explorer.ResetFilters(); }
            else if(tabs.SelectedIndex==1 && e.Key==Key.C && Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)) {
                e.Handled=true; explorer.CopySelected(); }
        };
        theme.Click+=(_,_)=>SetDark(!dark);
        cancel.Click+=(_,_)=> {
            generation++; pending?.Cancel(); cancel.Visibility=Visibility.Collapsed;
            status.Text="Opening cancelled.";
            integrity.Text=currentPath is null?"No bundle open":"Previous bundle verified";
            integrity.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
            if(currentPath is null) integrity.Visibility=Visibility.Collapsed;
        };
        explorer.StatusChanged+=s=>status.Text=s;
        navigator.StatusChanged+=s=>status.Text=s;
        Closing+=(_,_)=> {
            if(usePreferences)
            {
                var bounds=RestoreBounds;
                if(bounds.IsEmpty || !double.IsFinite(bounds.Width) || !double.IsFinite(bounds.Height))
                    bounds=new Rect(0,0,Width,Height);
                double navigation=navigator.Collapsed?navRemember:navWidth.ActualWidth;
                new StudioPreferences(dark,bounds.Width,bounds.Height,navigation,explorer.InspectorWidth,
                    explorer.ColumnWidths,WindowState==WindowState.Maximized,workArea.Capture(),explorer.ColumnVisibility).Save(preferencesDirectory);
            }
        };
        Closed+=(_,_)=> { generation++; pending?.Cancel(); };
        Loaded+=async (_,_)=> {
            StartupMs=Program.Startup.ElapsedMilliseconds;
            int i=Array.IndexOf(args,"--open");
            if(i>=0 && i+1<args.Length) await OpenAsync(args[i+1]);
            if(args.Contains("--capture") || args.Contains("--qualify")) await Evidence.RunAsync(this,args);
        };
    }
    Button ChromeButton(string name,string geometry,Action action,bool close=false)
    {
        var icon=new System.Windows.Shapes.Path { Data=Geometry.Parse(geometry), Width=16,Height=16,
            Stretch=Stretch.None,StrokeThickness=1.5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new Binding("Foreground") {
            RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(Button),1) });
        var button=new Button { Content=icon,ToolTip=name,Margin=new Thickness(1,0,1,0) };
        button.SetResourceReference(StyleProperty,close?"ChromeCloseButton":"ChromeButton");
        AutomationProperties.SetName(button,name); WindowChrome.SetIsHitTestVisibleInChrome(button,true);
        button.Click+=(_,_)=>action(); return button;
    }
    public async Task<bool> OpenAsync(string path)
    {
        var elapsed=Stopwatch.StartNew();
        pending?.Cancel(); int current=++generation;
        using var cts=new CancellationTokenSource(); pending=cts;
        cancel.Visibility=Visibility.Visible; status.Text="Verifying and reading the local bundle…";
        integrity.Text="Verifying…"; integrity.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        integrity.Visibility=ActualWidth>=1100?Visibility.Visible:Visibility.Collapsed;
        try
        {
            string full=LocalFiles.RequireZip(path);
            long fileBytes=new FileInfo(full).Length;
            if(fileBytes>192L*1024*1024) throw new InvalidDataException("Bundle exceeds the 192 MiB limit.");
            await openGate.WaitAsync(cts.Token);
            ReportData data;
            OverviewView.Model stagedOverview;
            try
            {
                (data,stagedOverview)=await Task.Run(()=> {
                    cts.Token.ThrowIfCancellationRequested();
                    ReportPayload payload;
                    // Release the native payloads before building the managed event index.
                    using (var bundle=BundleInspection.OpenCompact(full))
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        payload=ReportPayload.Read(bundle,cts.Token);
                    }
                    var loaded=ReportData.Load(payload,cts.Token);
                    return (loaded,OverviewView.Prepare(loaded,null,cts.Token));
                },cts.Token);
            }
            finally { openGate.Release(); }
            if(current!=generation || cts.IsCancellationRequested) return false;
            // Build the details panel before changing the published report identity.
            var details=new BundleDetailsView(); details.StatusChanged+=s=>status.Text=s; details.SetData(data);
            currentPath=full; currentData=data; currentFileBytes=fileBytes; selectedSession=0; TotalEvents=data.Events.Count;
            explorer.SetData(data);
            selectingSession=true;
            try { navigator.SetSessions(data); } finally { selectingSession=false; }
            detailsHost.Content=details; overview.Replace(data,null,stagedOverview);
            metadata.Content=StudioViews.Metadata(data,full,fileBytes,false);
            integrity.Text="✓ Integrity verified"; integrity.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
            subtitle.Text=Path.GetFileName(full); integrity.Visibility=ActualWidth>=1100?Visibility.Visible:Visibility.Collapsed;
            folderIcon.Visibility=ActualWidth>=1000?Visibility.Visible:Visibility.Collapsed;
            versionLabel.Text=data.Versions.Count==1?"App v"+data.Versions[0]:data.Versions.Count>1?"Multiple app versions":"";
            empty.Visibility=Visibility.Collapsed; content.Children[0].Visibility=Visibility.Visible; tabs.SelectedIndex=0;
            status.Text=$"{data.Events.Count:N0} events   |   Local read-only view";
            OpenDurationMs=elapsed.ElapsedMilliseconds;
            Theme.Reveal(tabs); return true;
        }
        catch(OperationCanceledException) { return false; }
        catch(Exception ex) when(ex is ContextSpoolException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            if(current==generation)
            {
                status.Text=ex switch {
                    InvalidDataException when ex.Message=="Bundle exceeds the 192 MiB limit."=>"Bundle exceeds the 192 MiB limit.",
                    ContextSpoolException=>"Invalid or unsupported bundle, or integrity validation failed.",
                    UnauthorizedAccessException=>"File access denied. Check permissions for the local bundle.",
                    IOException=>"Could not read the local file. Check that it exists and is accessible.",
                    _=>"Choose an absolute local ContextSpool ZIP." };
                integrity.Text=currentPath is null?"Validation failed":"Previous bundle verified";
                integrity.SetResourceReference(TextBlock.ForegroundProperty,currentPath is null?"ErrorBrush":"MutedBrush");
            }
            return false;
        }
        finally
        {
            if(ReferenceEquals(pending,cts)) pending=null;
            if(current==generation) cancel.Visibility=Visibility.Collapsed;
        }
    }
    public async Task ExerciseFiltersAsync(string query,string level) => await explorer.SetFiltersAsync(query,level);
    public Task ExerciseRangeAsync(int first,int last) => explorer.SelectRangeAsync(first,last);
    async Task SelectSessionAsync(int index)
    {
        var data=currentData; if(data is null) return;
        if(index<0 || index>data.Sessions.Count) return;
        selectedSession=index; selectingSession=true;
        try { navigator.Select(index); } finally { selectingSession=false; }
        await explorer.SelectSessionAsync(index);
        if(ReferenceEquals(data,currentData) && selectedSession==index) await overview.SetDataAsync(data,index==0?null:data.Sessions[index-1]);
    }
    public Task ExerciseSessionAsync(int index) => SelectSessionAsync(index);
    public int RealizedRows => explorer.RealizedRows;
    public int VisibleCount => explorer.VisibleCount;
    public int TotalEvents { get; private set; }
    public long StartupMs { get; private set; }
    public long OpenDurationMs { get; private set; }
    public void SetDark(bool value) { if(dark!=value) { dark=value; Theme.Apply(this,dark); theme.ToolTip=dark?"Switch to light theme":"Switch to dark theme";
        AutomationProperties.SetName(theme,dark?"Switch to light theme":"Switch to dark theme"); } }
    public string? CurrentPath => currentPath;
    public void ShowDetails(bool show) => tabs.SelectedIndex=show?2:1;
    public void ShowOverview() => tabs.SelectedIndex=0;
    internal void ScrollEvidenceInsights(double offset=550) => overview.ScrollToVerticalOffset(offset);
    internal void ShowEvidenceInspector(bool raw) => explorer.ShowRawInspector(raw);
    internal void SetEvidencePanels(bool compact) { navigator.SetCollapsed(compact); explorer.SetInspectorCollapsed(compact); }
    internal void ShowEvidenceReportTab(int index) => (detailsHost.Content as BundleDetailsView)?.SelectEvidenceTab(index);
    internal Task SetEvidenceDictionary(string path) => explorer.SetDictionaryAsync(EventDictionary.LoadLocal(path));
    internal void ShowEvidenceAdvanced(bool expanded) => explorer.SetAdvancedExpanded(expanded);
    internal Task ShowEvidenceCode(uint code) => explorer.ShowDiagnosticAsync("All levels",code);
    internal Task ShowEvidenceFailure(int direction) => explorer.GoToFailureAsync(direction);
    internal void ShowEvidenceFormatted() => explorer.SetInspectorFormatted(true);
    static string[]? DroppedFiles(DragEventArgs e) => e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
    void OnDragOver(object sender,DragEventArgs e) { e.Effects=DroppedFiles(e)?.Length==1?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; }
    async void OnDrop(object sender,DragEventArgs e) { var files=DroppedFiles(e); if(files?.Length==1) await OpenAsync(files[0]); e.Handled=true; }
}

using System.Windows;
using System.IO;
using System.Windows.Automation;
using System.Windows.Controls;
using ContextSpool.Controls;
using ContextSpool.Diagnostics;
using Microsoft.Win32;

namespace ContextSpool.Reporter;

/// <summary>Optional local review surface. Ownership transfers when SetSnapshotAsync is called.</summary>
public sealed class ReporterControl : UserControl, IDisposable
{
    readonly EventExplorer explorer=new(showInspector:false);
    readonly TextBlock status=new() { TextWrapping=TextWrapping.Wrap };
    readonly TextBlock digest=new() { TextWrapping=TextWrapping.Wrap };
    readonly RawReportView rawView=new();
    readonly StackPanel statistics=new();
    readonly StackPanel summaryPanel=new();
    readonly TextBox destination=new() { IsReadOnly=true,Text="No destination selected" };
    readonly Button browse=new() { Content="Browse",IsEnabled=false };
    readonly Button summaryToggle=new() { Content="Report summary",Visibility=Visibility.Collapsed };
    readonly ScrollViewer summaryScroll=new() { VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
    readonly Grid reviewGrid=new();
    readonly CheckBox consent=new() { Content="I reviewed this snapshot and approve its local export.", IsEnabled=false };
    readonly Button export=new() { Content="Export report", IsEnabled=false };
    readonly Button cancel=new() { Content="Cancel" };
    readonly ContentControl brand=new();
    readonly Grid layoutRoot=new() { Margin=new Thickness(20) };
    readonly TextBlock heading=new() { Text="Review diagnostic report",FontSize=26,FontWeight=FontWeights.SemiBold,
        Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center };
    Snapshot? snapshot;
    ReportData? report;
    CancellationTokenSource? loading;
    readonly SemaphoreSlim loadGate=new(1,1);
    int generation;
    bool exporting, disposed;
    bool darkTheme=true;
    public event Action<string>? ExportCompleted;
    public bool ReduceMotion { get; set; }
    public bool IsExporting => exporting;
    public string? InitialDirectory { get; set; }
    public bool Compact
    {
        get => layoutRoot.Margin.Left==12;
        set { layoutRoot.Margin=new Thickness(value?12:20); heading.FontSize=value?22:26; }
    }
    public ReporterControl()
    {
        Theme.Apply(this,true);
        Theme.WatchHighContrast(this,()=>darkTheme,()=>themeOverrides);
        FontFamily=new System.Windows.Media.FontFamily("Segoe UI"); FontSize=14;
        Background=(System.Windows.Media.Brush)FindResource("CanvasBrush");
        SetResourceReference(BackgroundProperty,"CanvasBrush");
        SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,"TextBrush");
        brand.Content=Theme.Mark(34);
        var root=layoutRoot;
        foreach(var h in new[] { GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto })
            root.RowDefinitions.Add(new RowDefinition { Height=h });
        var title=new StackPanel();
        var brandRow=new StackPanel { Orientation=Orientation.Horizontal };
        brandRow.Children.Add(brand);
        brandRow.Children.Add(new TextBlock { Text="ContextSpool Reporter",FontSize=18,FontWeight=FontWeights.SemiBold,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0) });
        title.Children.Add(brandRow); heading.Margin=new Thickness(0,12,0,0); title.Children.Add(heading);
        var sub=new TextBlock { Text="Review event values before exporting. Nothing is uploaded automatically.",TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,3,0,12) };
        sub.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); title.Children.Add(sub); root.Children.Add(title);
        reviewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        reviewGrid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(285) });
        reviewGrid.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        reviewGrid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        reviewGrid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        var left=new Grid();
        left.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        left.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        var included=new StackPanel { Margin=new Thickness(12) };
        included.Children.Add(new TextBlock { Text="What will be included",FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,4) });
        included.Children.Add(new TextBlock { Text="Timeline, event codes, values, timestamps, application labels, sessions and counters. Values and labels may contain sensitive information.",TextWrapping=TextWrapping.Wrap });
        var disclosure=ReportViews.Frame(included);
        disclosure.Margin=new Thickness(0,0,0,10); left.Children.Add(disclosure);
        var reviewTabs=new TabControl();
        reviewTabs.Items.Add(new TabItem { Header="Events",Content=explorer });
        reviewTabs.Items.Add(new TabItem { Header="Statistics",Content=new ScrollViewer { Content=statistics,VerticalScrollBarVisibility=ScrollBarVisibility.Auto } });
        reviewTabs.Items.Add(new TabItem { Header="Raw data",Content=rawView });
        Grid.SetRow(reviewTabs,1); left.Children.Add(reviewTabs); reviewGrid.Children.Add(left);
        summaryScroll.Content=summaryPanel;
        var summaryFrame=ReportViews.Frame(summaryScroll); summaryFrame.Margin=new Thickness(12,0,0,0);
        Grid.SetColumn(summaryFrame,1); reviewGrid.Children.Add(summaryFrame);
        Grid.SetRow(summaryToggle,1); reviewGrid.Children.Add(summaryToggle);
        summaryToggle.Click+=(_,_)=>summaryFrame.Visibility=summaryFrame.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        reviewGrid.SizeChanged+=(_,e)=> {
            bool narrow=e.NewSize.Width<950;
            reviewGrid.ColumnDefinitions[1].Width=new GridLength(narrow?0:285);
            Grid.SetColumn(summaryFrame,narrow?0:1); Grid.SetRow(summaryFrame,narrow?1:0);
            if(narrow) { Grid.SetColumnSpan(summaryFrame,2); summaryFrame.Margin=new Thickness(0,4,0,0);
                Grid.SetRow(summaryFrame,2);
                summaryFrame.MaxHeight=170; summaryToggle.Visibility=Visibility.Visible;
                if(summaryFrame.Visibility==Visibility.Visible && summaryToggle.Tag is null) summaryFrame.Visibility=Visibility.Collapsed;
                summaryToggle.Tag="narrow"; }
            else { Grid.SetRow(summaryFrame,0); Grid.SetColumnSpan(summaryFrame,1); summaryFrame.Margin=new Thickness(12,0,0,0); summaryFrame.MaxHeight=double.PositiveInfinity;
                summaryFrame.Visibility=Visibility.Visible; summaryToggle.Visibility=Visibility.Collapsed; summaryToggle.Tag=null; }
        };
        Grid.SetRow(reviewGrid,1); root.Children.Add(reviewGrid);
        var footer=new StackPanel { Margin=new Thickness(0,10,0,0) };
        var location=new DockPanel { Margin=new Thickness(0,0,0,8) };
        DockPanel.SetDock(browse,Dock.Right); browse.Margin=new Thickness(8,0,0,0); location.Children.Add(browse);
        location.Children.Add(destination); footer.Children.Add(new TextBlock { Text="Local destination",Margin=new Thickness(0,0,0,4) });
        footer.Children.Add(location);
        AutomationProperties.SetName(consent,"Approve the displayed snapshot digest");
        footer.Children.Add(consent);
        var actions=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,8,0,4) };
        export.SetResourceReference(StyleProperty,"PrimaryButton");
        actions.Children.Add(cancel); export.Margin=new Thickness(8,0,0,0); actions.Children.Add(export);
        footer.Children.Add(actions); footer.Children.Add(status);
        Grid.SetRow(footer,2); root.Children.Add(footer); Content=root;
        consent.Checked+=(_,_)=>UpdateButtons(); consent.Unchecked+=(_,_)=>UpdateButtons();
        cancel.Click+=(_,_)=>CancelReview();
        browse.Click+=(_,_)=>ChooseDestination();
        export.Click+=async (_,_)=>await ExportAsync();
        explorer.StatusChanged+=s=>status.Text=s;
        rawView.StatusChanged+=s=>status.Text=s;
        explorer.SelectionChanged+=rawView.SetEvent;
        status.Text="Waiting for a snapshot from the host application.";
    }
    /// <summary>Set an optional host logo. The host may also set FontFamily, FontSize and theme resources.</summary>
    public void SetBrand(object? logo) => brand.Content=logo;
    ResourceDictionary? themeOverrides;
    public void SetTheme(bool dark, ResourceDictionary? overrides=null)
    { darkTheme=dark; themeOverrides=overrides; Theme.Apply(this,dark,overrides); }
    void UpdateButtons()
    {
        consent.IsEnabled=report is not null && !exporting;
        browse.IsEnabled=report is not null && !exporting;
        export.IsEnabled=consent.IsChecked==true && snapshot is not null && !exporting && selectedPath is not null;
        cancel.IsEnabled=!exporting;
    }
    void ClearView()
    {
        report=null; consent.IsChecked=false; explorer.SetData(null);
        selectedPath=null; destination.Text="No destination selected"; digest.Text="";
        summaryPanel.Children.Clear(); statistics.Children.Clear(); rawView.SetData(null); UpdateButtons();
    }
    public async Task SetSnapshotAsync(Snapshot value, CancellationToken cancellationToken=default)
    {
        Dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(disposed,this);
        if(exporting) throw new InvalidOperationException("Wait for the current export to finish.");
        ArgumentNullException.ThrowIfNull(value);
        loading?.Cancel(); snapshot?.Dispose(); snapshot=null; ClearView();
        int current=++generation;
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        loading=cts; status.Text="Preparing the local review…";
        try
        {
            await loadGate.WaitAsync(cts.Token);
            ReportData result;
            try
            {
                result=await Task.Run(()=> {
                    cts.Token.ThrowIfCancellationRequested();
                    string m=value.Manifest, t=value.Timeline;
                    cts.Token.ThrowIfCancellationRequested();
                    return ReportData.Load(m,t,value.EventsJsonLines,value.StatisticsJson,cts.Token);
                },cts.Token);
            }
            finally { loadGate.Release(); }
            if(current!=generation || disposed || cts.IsCancellationRequested) { value.Dispose(); return; }
            snapshot=value; report=result;
            digest.Text="Snapshot SHA-256\n"+result.Digest;
            var apps=result.Applications.Count==0?"Unavailable":string.Join(", ",result.Applications);
            var versions=result.Versions.Count==0?"Unavailable":string.Join(", ",result.Versions);
            summaryPanel.Children.Add(ReportViews.Facts("Report summary",new[] {
                ("Application",apps),("Version",versions),("Retained events",result.Events.Count.ToString("N0")),
                ("Warnings",result.Warnings.ToString("N0")),("Errors",result.Errors.ToString("N0")),
                ("Fatal",result.Fatals.ToString("N0")),("Sessions",result.Sessions.Count.ToString("N0")),
                ("Output","Local ZIP") }));
            var excluded=new StackPanel { Margin=new Thickness(12,4,12,12) };
            excluded.Children.Add(new TextBlock { Text="Not collected by the recorder",FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6) });
            foreach(string item in new[] { "Raw memory dumps","Environment variables","Arbitrary text" })
            {
                var line=new TextBlock { Text="•  "+item,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,4) };
                line.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); excluded.Children.Add(line);
            }
            summaryPanel.Children.Add(excluded);
            digest.Margin=new Thickness(12); digest.FontSize=12; summaryPanel.Children.Add(digest);
            statistics.Children.Add(ReportViews.Facts("Recorder counters",ReportViews.Counters(result)));
            rawView.SetData(result);
            explorer.SetData(result); status.Text="Review the events and approve this exact snapshot to export.";
            UpdateButtons(); Theme.Reveal(explorer,ReduceMotion);
        }
        catch(OperationCanceledException) { value.Dispose(); if(current==generation && !disposed) status.Text="Review cancelled."; }
        catch(Exception ex) when(ex is InvalidDataException or ContextSpoolException or OverflowException or System.Runtime.InteropServices.ExternalException)
        { value.Dispose(); if(current==generation && !disposed) status.Text="Could not prepare the snapshot. Create a new snapshot and try again."; }
        finally { if(ReferenceEquals(loading,cts)) loading=null; }
    }
    public void CancelReview()
    {
        Dispatcher.VerifyAccess();
        if(exporting) return;
        generation++; loading?.Cancel(); snapshot?.Dispose(); snapshot=null; ClearView(); status.Text="Review cancelled.";
    }
    string? selectedPath;
    void ChooseDestination()
    {
        var dialog=new SaveFileDialog { Title="Export reviewed snapshot", Filter="ContextSpool bundle (*.zip)|*.zip",
            DefaultExt=".zip", AddExtension=true, OverwritePrompt=false, FileName="contextspool-report.zip" };
        try
        {
            // Host-supplied directories may contain mixed separators or have
            // disappeared. Normalize before passing them to the shell dialog.
            if(InitialDirectory is not null)
            {
                try { dialog.InitialDirectory=LocalFiles.RequireDirectory(InitialDirectory); }
                catch(Exception ex) when(ex is IOException or ArgumentException or UnauthorizedAccessException) { }
            }
            if(dialog.ShowDialog(Window.GetWindow(this))!=true) { status.Text="Destination selection cancelled."; return; }
            string path=LocalFiles.RequireZip(dialog.FileName);
            if(File.Exists(path)) { status.Text="Choose a new file. Existing files are never replaced."; return; }
            selectedPath=path; destination.Text=path; status.Text="Local destination selected."; UpdateButtons();
        }
        catch(Exception ex) when(ex is InvalidDataException or IOException or ArgumentException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        { status.Text="Choose an absolute local ZIP destination."; }
    }
    async Task ExportAsync()
    {
        if(snapshot is null || report is null || consent.IsChecked!=true || exporting || selectedPath is null) return;
        string path=selectedPath, expected=report.Digest;
        var owned=snapshot; exporting=true; UpdateButtons();
        status.Text="Exporting and verifying the local bundle…";
        try
        {
            await Task.Run(()=> {
                path=LocalFiles.RequireZip(path);
                using var approved=owned.Approve(expected);
                approved.Export(path);
                using var bundle=new BundleInspection(path);
                string actual=Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(bundle.Manifest)));
                if(actual!=expected) throw new InvalidDataException("Digest mismatch.");
            });
            if(!disposed) { status.Text="Export verified locally. The bundle has not been transmitted."; ExportCompleted?.Invoke(path); }
        }
        catch(Exception ex) when(ex is ContextSpoolException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        { if(!disposed) status.Text="Export or verification failed. Check that the destination is writable and the file does not already exist. If a file was created, inspect it before retrying."; }
        finally
        {
            exporting=false; consent.IsChecked=false;
            if(disposed) { owned.Dispose(); snapshot=null; }
            else UpdateButtons();
        }
    }
    public void Dispose()
    {
        Dispatcher.VerifyAccess();
        if(disposed) return;
        disposed=true; generation++; loading?.Cancel();
        if(!exporting) { snapshot?.Dispose(); snapshot=null; }
    }
}

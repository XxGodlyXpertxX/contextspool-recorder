using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ContextSpool.Controls;
using ContextSpool.Diagnostics;

namespace ContextSpool.Studio;

internal static class StudioViews
{
    internal static TextBlock Heading(string text,double size=22) => new() {
        Text=text,FontSize=size,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,10) };
    internal static TextBlock Muted(string text) {
        var t=new TextBlock { Text=text,TextWrapping=TextWrapping.Wrap };
        t.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush"); return t;
    }
    internal static Border Line(double top=12) {
        var line=new Border { Height=1,Margin=new Thickness(0,top,0,top) };
        line.SetResourceReference(Border.BackgroundProperty,"RowLineBrush"); return line;
    }
    internal static string Names(IReadOnlyList<string> values) => values.Count switch {
        0=>"Unavailable",1=>values[0],_=>string.Join(", ",values) };
    internal static FrameworkElement Metadata(ReportData data,string path,long fileBytes,bool disclosure)
    {
        var panel=new StackPanel { Margin=new Thickness(16) };
        panel.Children.Add(Heading(disclosure?"Report information":"Report summary",18)); panel.Children.Add(Line(4));
        foreach(var (label,value) in new (string,string)[] {
            ("Filename",Path.GetFileName(path)),("Format","contextspool.snapshot/1"),("File size",$"{fileBytes:N0} B"),
            ("Application",Names(data.Applications)),("Version",Names(data.Versions)),
            ("Sessions",$"{data.Sessions.Count:N0}"),("Integrity","✓ Verified"),("Access","Local read-only") })
        {
            var row=new Grid { Margin=new Thickness(0,7,0,7) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(85) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
            row.Children.Add(Muted(label));
            var v=new TextBlock { Text=value,TextWrapping=TextWrapping.Wrap,FontFamily=label=="Filename" ? new FontFamily("Consolas") : new FontFamily("Segoe UI") };
            if(label=="Integrity") v.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
            Grid.SetColumn(v,1); row.Children.Add(v); panel.Children.Add(row); panel.Children.Add(Line(0));
        }
        panel.Children.Add(Muted("Hashes verify content consistency. Sender identity remains unverified."));
        if(disclosure)
        {
            panel.Children.Add(Line()); panel.Children.Add(Heading("Data disclosure",18));
            panel.Children.Add(Muted("Manifest declares inclusion of structured events, timeline, and loss and recovery counters."));
            panel.Children.Add(new TextBlock { Text="Declared exclusions",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,3) });
            panel.Children.Add(Muted("Raw memory, environment variables and arbitrary text. Labels and numeric values may still be sensitive."));
        }
        return new ScrollViewer { Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
    }
}

internal sealed class OverviewView : ScrollViewer
{
    readonly StackPanel root=new() { Margin=new Thickness(18,16,18,16) };
    readonly DensityTimeline timeline=new();
    CancellationTokenSource? pending;
    public event Action<int,int>? RangeSelected;
    public event Action<string,uint?,ulong?>? DiagnosticSelected;
    public OverviewView()
    {
        Content=root; VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        timeline.RangeChanged+=()=> { if(timeline.Range is { } r) RangeSelected?.Invoke(r.First,r.Last); };
    }
    internal sealed record Model(Dictionary<string,int> Counts,int Total,DensitySeries Series,DiagnosticInsights Insights);
    internal static Model Prepare(ReportData data,string? session,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var insights=DiagnosticInsights.Build(data,session,token);
        return new Model(new Dictionary<string,int>(insights.LevelCounts),insights.Total,insights.Density,insights);
    }
    internal void Replace(ReportData data,string? session,Model result)
    {
        pending?.Cancel();
        Apply(data,session,result);
    }
    public async Task SetDataAsync(ReportData data,string? session)
    {
        pending?.Cancel(); using var cts=new CancellationTokenSource(); pending=cts;
        try
        {
            var result=await Task.Run(()=>Prepare(data,session,cts.Token),cts.Token);
            if(cts.IsCancellationRequested) return;
            Apply(data,session,result);
        }
        catch(OperationCanceledException) { }
        finally { if(ReferenceEquals(pending,cts)) pending=null; }
    }
    void Apply(ReportData data,string? session,Model result)
    {
        root.Children.Clear();
        root.Children.Add(StudioViews.Heading("Session overview"));
        root.Children.Add(StudioViews.Muted(session is null ? "Scope · All sessions" : "Selected session · "+session));
        var strip=new UniformGrid { Columns=4,Margin=new Thickness(0,14,0,0) };
        foreach(var (name,n,brush,icon) in new[] {
            ("Retained events",result.Total,"TextBrush","file"),
            ("Warnings",result.Counts.GetValueOrDefault("Warn"),"WarningBrush","warning"),
            ("Error / fatal",result.Counts.GetValueOrDefault("Error")+result.Counts.GetValueOrDefault("Fatal"),"ErrorBrush","error"),
            ("Sessions",session is null ? data.Sessions.Count : 1,"TextBrush","layers") })
        {
            var cell=new DockPanel { Margin=new Thickness(12,10,12,10) };
            var symbol=Theme.Icon(icon,brush,26); symbol.Margin=new Thickness(0,0,12,0);
            DockPanel.SetDock(symbol,Dock.Left); cell.Children.Add(symbol);
            var values=new StackPanel(); values.Children.Add(StudioViews.Muted(name));
            var value=StudioViews.Heading(n.ToString("N0"),24); value.Margin=new Thickness(0,4,0,0);
            value.SetResourceReference(TextBlock.ForegroundProperty,brush); values.Children.Add(value); cell.Children.Add(values);
            if(name is "Warnings" or "Error / fatal")
            {
                var button=new Button { Content=cell,Padding=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,
                    ToolTip="Open matching events" };
                button.Click+=(_,_)=>DiagnosticSelected?.Invoke(name=="Warnings"?"Warn":"Critical",null,null);
                strip.Children.Add(button);
            }
            else strip.Children.Add(cell);
        }
        root.Children.Add(ReportViews.Frame(strip)); root.Children.Add(StudioViews.Line());
        root.Children.Add(StudioViews.Heading("Event density",18));
        root.Children.Add(StudioViews.Muted("Events per UTC interval · select a range to open Events"));
        timeline.ClearRange(); timeline.SetSeries(result.Series); root.Children.Add(timeline);
        root.Children.Add(SeverityPalette.Legend());
        root.Children.Add(StudioViews.Muted("Bucket color shows its highest severity. Counts include every event in the interval."));
        root.Children.Add(StudioViews.Line());
        var columns=new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
        var breakdown=new StackPanel { Margin=new Thickness(0,0,12,0) };
        breakdown.Children.Add(StudioViews.Heading("Event breakdown",18));
        foreach(string level in new[] { "Trace","Info","Warn","Error","Fatal" })
        {
            int n=result.Counts.GetValueOrDefault(level);
            double pct=result.Total==0 ? 0 : 100d*n/result.Total;
            var row=new StackPanel { Margin=new Thickness(0,5,0,5) };
            var label=new TextBlock { Text=$"{level}   {n:N0}   {pct:F1}%" };
            label.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush"); row.Children.Add(label);
            var track=new Grid { Height=5,Margin=new Thickness(0,5,0,0) };
            track.SetResourceReference(Panel.BackgroundProperty,"RowLineBrush");
            track.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(Math.Max(0,pct),GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(Math.Max(0,100-pct),GridUnitType.Star) });
            var bar=new Border();
            bar.SetResourceReference(Border.BackgroundProperty,SeverityPalette.BrushKey(level));
            track.Children.Add(bar); row.Children.Add(track); breakdown.Children.Add(row);
        }
        columns.Children.Add(breakdown);
        var counters=new StackPanel { Margin=new Thickness(12,0,0,0) };
        counters.Children.Add(StudioViews.Heading("Recording statistics",18));
        counters.Children.Add(StudioViews.Muted("Snapshot recorder counters · not filtered by session"));
        foreach(var (label,value) in ReportViews.Counters(data))
        {
            var row=new DockPanel { Margin=new Thickness(0,5,0,5) };
            var v=new TextBlock { Text=value,FontFamily=new FontFamily("Consolas") };
            v.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush");
            DockPanel.SetDock(v,Dock.Right); row.Children.Add(v);
            var key=new TextBlock { Text=label }; key.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush"); row.Children.Add(key);
            counters.Children.Add(row); counters.Children.Add(StudioViews.Line(0));
        }
        Grid.SetColumn(counters,1); columns.Children.Add(counters); root.Children.Add(columns);
        root.Children.Add(StudioViews.Line());
        root.Children.Add(StudioViews.Heading("Diagnostic insights",18));
        var insights=result.Insights;
        if(insights.First is { } first && insights.Last is { } last)
        {
            root.Children.Add(StudioViews.Muted($"Recorded span · {last-first:N0} ms · {DensitySeries.Time(first)} – {DensitySeries.Time(last)} UTC"));
            if(insights.BusiestBucket is int bucket && insights.Density.BucketBounds(bucket) is { } bounds)
            {
                var busiest=new Button { Content=$"Busiest interval · {insights.Density.Counts[bucket]:N0} events · {DensitySeries.Time(bounds.First)} UTC",
                    HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,6,0,4) };
                busiest.Click+=(_,_)=>RangeSelected?.Invoke(bucket,bucket); root.Children.Add(busiest);
            }
            root.Children.Add(StudioViews.Muted("Empty intervals do not establish event loss. Recorded loss counters appear above."));
            root.Children.Add(StudioViews.Heading("Frequent warning and failure codes",16));
            var frequent=new WrapPanel { Margin=new Thickness(0,3,0,8) };
            root.Children.Add(frequent);
            foreach(var item in insights.Frequent)
            {
                var b=new Button { Content=$"{item.Level} · Code {item.Code} · {item.Count:N0}",HorizontalAlignment=HorizontalAlignment.Left,
                    Margin=new Thickness(0,0,6,5),ToolTip="Open events with this severity and code" };
                b.Click+=(_,_)=>DiagnosticSelected?.Invoke(item.Level,item.Code,null); frequent.Children.Add(b);
            }
            root.Children.Add(StudioViews.Heading("Recent critical events",16));
            var recent=new WrapPanel { Margin=new Thickness(0,3,0,8) };
            root.Children.Add(recent);
            foreach(var e in insights.RecentCritical)
            {
                var b=new Button { Content=$"{e.Level} · Code {e.Code} · {e.TimeLabel} UTC",HorizontalAlignment=HorizontalAlignment.Left,
                    Margin=new Thickness(0,0,6,5),ToolTip="Open this recorded event" };
                b.Click+=(_,_)=>DiagnosticSelected?.Invoke(e.Level,e.Code,e.Ordinal); recent.Children.Add(b);
            }
        }
        else root.Children.Add(StudioViews.Muted("No recorded events in this scope."));
    }
}

internal sealed class BundleDetailsView : ScrollViewer
{
    internal void SelectEvidenceTab(int index) => tabs.SelectedIndex=index;
    readonly StackPanel root=new() { Margin=new Thickness(18,16,18,16) };
    readonly TabControl tabs=new();
    readonly RawTextPreview text=new() { Height=300 };
    readonly Button copyVisible=new() { Content="Copy visible text" };
    internal event Action<string>? StatusChanged;
    readonly TextBlock pageLabel=new() { VerticalAlignment=VerticalAlignment.Center };
    readonly Button prev=new() { Content="Previous" }, next=new() { Content="Next" };
    readonly Button copyHash=new() { Content="Copy hash" };
    sealed record BundleFile(string Name,string Size,string Hash,string ShortHash,string Status);
    readonly ListView files=new() { MaxHeight=210 };
    ReportData? data;
    string[] hashes=Array.Empty<string>();
    int offset, page;
    internal BundleDetailsView()
    {
        Content=root; VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        AutomationProperties.SetName(text,"Read-only report text");
        SizeChanged+=(_,e)=>text.Height=Math.Clamp(e.NewSize.Height-440,260,600);
        AutomationProperties.SetName(files,"Bundle contents");
        var table=new GridView();
        foreach(var (label,binding,width) in new[] { ("File","Name",145d),("Size","Size",95d),
            ("SHA-256","ShortHash",175d),("Status","Status",105d) })
            table.Columns.Add(new GridViewColumn { Header=label,DisplayMemberBinding=new System.Windows.Data.Binding(binding),Width=width });
        files.View=table;
    }
    internal void SetData(ReportData value)
    {
        data=value; root.Children.Clear();
        root.Children.Add(StudioViews.Heading("Report details"));
        root.Children.Add(StudioViews.Muted("Read-only diagnostic bundle"));
        root.Children.Add(StudioViews.Line());
        var integrityPanel=new DockPanel { Margin=new Thickness(14) };
        var icon=Theme.Icon("file","AccentBrush",28); icon.Margin=new Thickness(0,0,12,0);
        DockPanel.SetDock(icon,Dock.Left); integrityPanel.Children.Add(icon);
        var integrityText=new StackPanel();
        var integrityTitle=StudioViews.Heading("All declared payload hashes match",18);
        integrityTitle.Margin=new Thickness(0,0,0,3);
        integrityTitle.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
        integrityText.Children.Add(integrityTitle);
        integrityText.Children.Add(StudioViews.Muted("Integrity does not establish sender identity."));
        integrityPanel.Children.Add(integrityText); root.Children.Add(ReportViews.Frame(integrityPanel));
        root.Children.Add(StudioViews.Line());
        root.Children.Add(StudioViews.Heading("Bundle contents",18));
        using var manifest=JsonDocument.Parse(value.ManifestJson);
        var rows=new List<(string Name,ulong Bytes,string Hash,string Status)> {
            ("manifest.json",(ulong)Encoding.UTF8.GetByteCount(value.ManifestJson),value.Digest,"Local hash") };
        foreach(var f in manifest.RootElement.GetProperty("files").EnumerateArray())
            rows.Add((f.GetProperty("name").GetString()!,f.GetProperty("bytes").GetUInt64(),
                f.GetProperty("sha256").GetString()!,"✓ Verified"));
        hashes=rows.Select(r=>r.Hash).ToArray();
        files.ItemsSource=rows.Select(r=>new BundleFile(r.Name,$"{r.Bytes:N0} B",r.Hash,r.Hash[..12]+"…",r.Status)).ToArray();
        files.SelectionChanged+=(_,_)=> {
            if(files.SelectedIndex>=0 && files.SelectedIndex<hashes.Length) files.ToolTip=hashes[files.SelectedIndex];
        };
        files.SelectedIndex=0; root.Children.Add(files);
        root.Children.Add(StudioViews.Line());
        var holder=new StackPanel();
        tabs.Items.Clear();
        foreach(string name in new[] { "Manifest","Events","Timeline","Statistics" })
            tabs.Items.Add(new TabItem { Header=name });
        tabs.Height=40; holder.Children.Add(tabs);
        var tools=new WrapPanel { Margin=new Thickness(0,8,0,8) };
        var copy=copyVisible;
        var copyManifest=new Button { Content="Copy manifest" };
        foreach(var b in new[] { prev,next,copy,copyManifest,copyHash }) { b.Margin=new Thickness(0,0,6,0); tools.Children.Add(b); }
        tools.Children.Add(pageLabel); holder.Children.Add(tools); holder.Children.Add(text); root.Children.Add(holder);
        tabs.SelectionChanged+=TabChanged;
        prev.Click+=(_,_)=>Move(-1); next.Click+=(_,_)=>Move(1);
        copy.Click+=(_,_)=>Copy(text.DisplayText);
        copyManifest.Click+=(_,_)=>Copy(data?.ManifestJson ?? "");
        copyHash.Click+=(_,_)=> { if(files.SelectedIndex>=0 && files.SelectedIndex<hashes.Length) Copy(hashes[files.SelectedIndex]); };
        tabs.SelectedIndex=0; ResetPage();
    }
    void Copy(string value)
    {
        if(value.Length==0) { StatusChanged?.Invoke("No text to copy."); return; }
        try { Clipboard.SetText(value); StatusChanged?.Invoke("Report text copied."); }
        catch(System.Runtime.InteropServices.ExternalException) { StatusChanged?.Invoke("Clipboard is busy. Try again."); }
    }
    void TabChanged(object sender,SelectionChangedEventArgs e) { if(e.OriginalSource==tabs) ResetPage(); }
    void ResetPage() { offset=0; page=0; Refresh(); }
    void Refresh()
    {
        if(data is null) return;
        string pageText;
        int end;
        if(tabs.SelectedIndex is 1 or 2)
        {
            var page=data.PayloadPage(tabs.SelectedIndex==2,offset);
            pageText=page.Text; end=page.End;
        }
        else { pageText=tabs.SelectedIndex==3?data.StatisticsJson:data.ManifestJson; end=pageText.Length; }
        text.Show(pageText,tabs.SelectedIndex!=2);
        prev.IsEnabled=page>0; next.IsEnabled=tabs.SelectedIndex is 1 or 2 && end<data.PayloadLength(tabs.SelectedIndex==2);
        copyVisible.Content=tabs.SelectedIndex is 1 or 2?"Copy visible page":"Copy visible text";
        copyVisible.IsEnabled=end>offset;
        pageLabel.Text=tabs.SelectedIndex is 1 or 2 ? $"Page {page+1}" : "";
    }
    void Move(int direction)
    {
        if(data is null) return;
        if(direction>0) { offset+=text.SourceText.Length; page++; }
        else if(page>0) {
            offset=data.PreviousPayloadPage(tabs.SelectedIndex==2,offset); page--;
        }
        Refresh();
    }
}

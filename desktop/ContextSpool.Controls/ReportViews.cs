using System.Windows;
using System.Windows.Controls;
using ContextSpool.Diagnostics;

namespace ContextSpool.Controls;

public static class ReportViews
{
    public static FrameworkElement Facts(string title,IEnumerable<(string Label,string Value)> values)
    {
        var panel=new StackPanel { Margin=new Thickness(12) };
        panel.Children.Add(new TextBlock { Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,10) });
        foreach(var (label,value) in values)
        {
            var row=new Grid { Margin=new Thickness(0,6,0,6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
            var key=new TextBlock { Text=label,TextWrapping=TextWrapping.Wrap };
            key.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
            var val=new TextBlock { Text=value,TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold };
            Grid.SetColumn(val,1); row.Children.Add(key); row.Children.Add(val); panel.Children.Add(row);
            var line=new Border { Height=1 }; line.SetResourceReference(Border.BackgroundProperty,"RowLineBrush"); panel.Children.Add(line);
        }
        return panel;
    }
    public static IEnumerable<(string,string)> Summary(ReportData data) => new[] {
        ("Retained events",$"{data.Events.Count:N0}"),("Warnings",$"{data.Warnings:N0}"),
        ("Errors",$"{data.Errors:N0}"),("Fatal",$"{data.Fatals:N0}"),("Sessions",$"{data.Sessions.Count:N0}") };
    public static IEnumerable<(string,string)> Counters(ReportData data)
    {
        var s=data.Statistics;
        return new[] { ("Accepted",$"{s.Accepted:N0}"),("Dropped",$"{s.Dropped:N0}"),("Rejected",$"{s.Rejected:N0}"),
            ("Persisted",$"{s.Persisted:N0}"),("Overwritten",$"{s.Overwritten:N0}"),("Recovered",$"{s.Recovered:N0}"),
            ("Corrupt",$"{s.Corrupt:N0}"),("Synced",$"{s.Synced:N0}") };
    }
    public static Border Frame(UIElement child)
    {
        var frame=new Border { Child=child,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7) };
        frame.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");
        frame.SetResourceReference(Border.BorderBrushProperty,"RowLineBrush"); return frame;
    }
}

/// <summary>Bounded raw views for the manifest, counters and currently selected event.</summary>
public sealed class RawReportView : UserControl
{
    readonly ComboBox source=new() { MinWidth=150,HorizontalAlignment=HorizontalAlignment.Left };
    readonly RawTextPreview text=new();
    ReportData? data;
    DiagnosticEvent? selected;
    readonly Button copy=new() { Content="Copy visible text",IsEnabled=false };
    public event Action<string>? StatusChanged;
    public RawReportView()
    {
        var root=new DockPanel { Margin=new Thickness(12) };
        source.ItemsSource=new[] {"Selected event","Manifest","Statistics"}; source.SelectedIndex=0;
        source.Margin=new Thickness(0,0,0,10);
        System.Windows.Automation.AutomationProperties.SetName(source,"Raw data source");
        System.Windows.Automation.AutomationProperties.SetName(text,"Raw structured data");
        var toolbar=new DockPanel { Margin=new Thickness(0,0,0,8) };
        DockPanel.SetDock(copy,Dock.Right); toolbar.Children.Add(copy);
        copy.Margin=new Thickness(8,0,0,0); toolbar.Children.Add(source);
        source.Margin=new Thickness(0); DockPanel.SetDock(toolbar,Dock.Top);
        root.Children.Add(toolbar); root.Children.Add(text); Content=root;
        copy.Click+=(_,_)=> {
            if(text.SourceText.Length==0) { StatusChanged?.Invoke("No data to copy."); return; }
            try { Clipboard.SetText(text.DisplayText); StatusChanged?.Invoke("Report text copied."); }
            catch(System.Runtime.InteropServices.ExternalException) { StatusChanged?.Invoke("Clipboard is busy. Try again."); }
        };
        source.SelectionChanged+=(_,_)=>Refresh();
    }
    public void SetData(ReportData? value) { data=value; selected=null; Refresh(); }
    public void SetEvent(DiagnosticEvent? value) { selected=value; if(source.SelectedIndex==0) Refresh(); }
    void Refresh()
    {
        text.Show(source.SelectedIndex switch {
            1=>data?.ManifestJson ?? "", 2=>data?.StatisticsJson ?? "", _=>selected?.Raw ?? "" },true);
        copy.IsEnabled=text.SourceText.Length!=0;
    }
}

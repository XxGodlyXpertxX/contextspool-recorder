using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ContextSpool;
using ContextSpool.Diagnostics;
using ContextSpool.Examples;
using Microsoft.Win32;

namespace ContextSpool.CustomHost;

internal static class Program
{
    [STAThread]
    static void Main() => new Application().Run(new HostWindow());
}

// This host has no reference to Reporter or its visual components.
public sealed class HostWindow : Window
{
    readonly TextBox review=new() { IsReadOnly=true,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
    readonly CheckBox consent=new() { Content="Approve this exact synthetic snapshot",IsEnabled=false };
    readonly Button create=new() { Content="Create synthetic snapshot" }, export=new() { Content="Choose local destination",IsEnabled=false };
    readonly TextBlock status=new() { TextWrapping=TextWrapping.Wrap };
    SyntheticSession? session;
    Snapshot? snapshot;
    string? digest;
    bool busy;
    public HostWindow()
    {
        Title="Custom diagnostic host"; Width=820; Height=650;
        var root=new DockPanel { Margin=new Thickness(20) };
        var actions=new StackPanel();
        actions.Children.Add(create); actions.Children.Add(consent); actions.Children.Add(export); actions.Children.Add(status);
        DockPanel.SetDock(actions,Dock.Bottom); root.Children.Add(actions);
        var header=new TextBlock { Text="Host-owned diagnostic review",FontSize=24,Margin=new Thickness(0,0,0,10) };
        DockPanel.SetDock(header,Dock.Top); root.Children.Add(header); root.Children.Add(review); Content=root;
        create.Click+=async (_,_)=> {
            busy=true; create.IsEnabled=false; consent.IsChecked=false; consent.IsEnabled=false; export.IsEnabled=false; digest=null;
            snapshot?.Dispose(); session?.Dispose(); snapshot=null; session=null;
            try
            {
                session=await Task.Run(SyntheticSession.Create); snapshot=session.TakeSnapshot();
                var owned=snapshot;
                var data=await Task.Run(()=>ReportData.Load(owned.Manifest,owned.Timeline,owned.EventsJsonLines,owned.StatisticsJson));
                digest=data.Digest;
                review.Text="Included: structured events, timeline and counters. Excluded: raw memory, environment variables and arbitrary text.\\n\\nSHA-256: "+digest+
                    "\\n\\n"+data.StatisticsJson+"\\n\\n"+string.Join("\\n",data.Events.Select(e=>e.Raw));
                consent.IsEnabled=true; status.Text="Review the snapshot before choosing a destination.";
            }
            catch(Exception ex) { status.Text="Could not prepare the synthetic review. "+ex.Message; }
            finally { busy=false; create.IsEnabled=true; }
        };
        consent.Checked+=(_,_)=>export.IsEnabled=!busy && digest is not null;
        consent.Unchecked+=(_,_)=>export.IsEnabled=false;
        export.Click+=async (_,_)=> {
            if(snapshot is null || digest is null || consent.IsChecked!=true) return;
            var dialog=new SaveFileDialog { Filter="ContextSpool bundle (*.zip)|*.zip",DefaultExt=".zip",OverwritePrompt=false };
            if(dialog.ShowDialog(this)!=true) return;
            busy=true; create.IsEnabled=false; consent.IsEnabled=false; export.IsEnabled=false;
            var owned=snapshot; var expected=digest;
            try
            {
                await Task.Run(()=> {
                    string path=LocalFiles.RequireZip(dialog.FileName);
                    using var approved=owned.Approve(expected); approved.Export(path);
                    using var bundle=new BundleInspection(path);
                    if(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(bundle.Manifest)))!=expected)
                        throw new InvalidDataException("Digest mismatch.");
                });
                status.Text="Local export verified.";
            }
            catch(Exception ex) when(ex is ContextSpoolException or IOException or UnauthorizedAccessException or ArgumentException)
            { status.Text="Export or verification failed. Check the destination and existing file. Inspect any created file before retrying."; }
            finally { busy=false; create.IsEnabled=true; consent.IsEnabled=true; consent.IsChecked=false; }
        };
        Closing+=(_,e)=> { if(busy) e.Cancel=true; };
        Closed+=(_,_)=> { snapshot?.Dispose(); session?.Dispose(); };
    }
}

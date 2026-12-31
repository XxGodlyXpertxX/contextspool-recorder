using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ContextSpool.Studio;

internal static class Evidence
{
    static string? Option(string[] args,string key)
    {
        int i=Array.IndexOf(args,key);
        return i>=0 && i+1<args.Length ? args[i+1] : null;
    }
    static async Task Idle(StudioWindow window)
    {
        window.UpdateLayout();
        await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        await Task.Delay(180);
    }
    static BitmapSource Render(StudioWindow window,double scale=1)
    {
        var root=(FrameworkElement)window.Content;
        int w=(int)Math.Ceiling(root.ActualWidth*scale), h=(int)Math.Ceiling(root.ActualHeight*scale);
        var bitmap=new RenderTargetBitmap(w,h,96*scale,96*scale,PixelFormats.Pbgra32);
        bitmap.Render(root); bitmap.Freeze(); return bitmap;
    }
    static void Png(BitmapSource frame,string path)
    {
        var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(frame));
        using var stream=File.Create(path); encoder.Save(stream);
    }
    public static async Task RunAsync(StudioWindow window,string[] args)
    {
        string? capture=Option(args,"--capture"), qualify=Option(args,"--qualify");
        try
        {
            if(capture is not null)
            {
                Directory.CreateDirectory(capture);
                // Capture the resting visual state without a pointer hovering over window chrome.
                window.IsHitTestVisible=false;
                await Idle(window);
                if(window.CurrentPath is null)
                {
                    Png(Render(window),Path.Combine(capture,"studio-no-report.png"));
                    window.Close(); return;
                }
                window.ShowOverview();
                Png(Render(window),Path.Combine(capture,"studio-initial-overview.png"));
                if(window.TotalEvents>1)
                {
                    await window.ExerciseSessionAsync(1); await Idle(window);
                    Png(Render(window),Path.Combine(capture,"studio-overview-session.png"));
                    await window.ExerciseSessionAsync(0);
                }
                var frames=new List<BitmapSource>();
                foreach(bool dark in new[] { true,false })
                {
                    window.SetDark(dark);
                    foreach(string view in new[] { "overview","events","report-details" })
                    {
                        if(view=="overview") window.ShowOverview();
                        else window.ShowDetails(view=="report-details");
                        await Idle(window);
                        var frame=Render(window);
                        Png(frame,Path.Combine(capture,$"studio-{view}-{(dark?"dark":"light")}.png"));
                        frames.Add(frame);
                    }
                }
                window.SetDark(true);
                window.ShowDetails(false);
                foreach(string level in new[] { "Warn","Error","Fatal" })
                {
                    await window.ExerciseFiltersAsync("",level);
                    window.ShowEvidenceInspector(false); await Idle(window);
                    Png(Render(window),Path.Combine(capture,$"studio-events-{level.ToLowerInvariant()}.png"));
                }
                window.ShowEvidenceInspector(true); await Idle(window);
                Png(Render(window),Path.Combine(capture,"studio-events-raw-json.png"));
                window.ShowEvidenceInspector(false);
                window.SetEvidencePanels(true); await Idle(window);
                Png(Render(window),Path.Combine(capture,"studio-events-compact-panels.png"));
                window.SetEvidencePanels(false); await Idle(window);
                await window.ExerciseFiltersAsync("","All levels");
                window.ShowDetails(true);
                for(int i=0;i<4;i++)
                {
                    window.ShowEvidenceReportTab(i); await Idle(window);
                    Png(Render(window),Path.Combine(capture,$"studio-report-{new[] {"manifest","events","timeline","statistics"}[i]}.png"));
                }
                window.ShowOverview();
                foreach(var (width,height) in new[] { (760,540),(1260,800),(1920,1080) })
                {
                    window.Width=width; window.Height=height; await Idle(window);
                    Png(Render(window),Path.Combine(capture,$"studio-size-{width}x{height}.png"));
                }
                window.Width=1260; window.Height=800; await Idle(window);
                foreach(double scale in new[] { 1d,1.25,1.5,2d })
                {
                    Png(Render(window,scale),Path.Combine(capture,$"studio-raster-{scale*100:0}.png"));
                }
                var dpi=VisualTreeHelper.GetDpi(window);
                File.WriteAllText(Path.Combine(capture,"capture-environment.json"),JsonSerializer.Serialize(new {
                    utc=DateTimeOffset.UtcNow,actualDpiX=dpi.PixelsPerInchX,actualDpiY=dpi.PixelsPerInchY,
                    primaryScreenWidth=SystemParameters.PrimaryScreenWidth,primaryScreenHeight=SystemParameters.PrimaryScreenHeight,
                    highContrast=SystemParameters.HighContrast,
                    note="WPF client visual rendered from the running window. Raster scales are simulated, not OS DPI changes."
                },new JsonSerializerOptions { WriteIndented=true }));
                window.ShowDetails(false);
                await window.ExerciseFiltersAsync("","Warn"); await Idle(window); frames.Add(Render(window));
                window.ShowDetails(false); await window.ExerciseSessionAsync(1); await Idle(window); frames.Add(Render(window));
                Png(frames[^1],Path.Combine(capture,"studio-session-selection.png"));
                await window.ExerciseRangeAsync(0,31); await Idle(window); frames.Add(Render(window));
                Png(frames[^1],Path.Combine(capture,"studio-timeline-filter.png"));
                await window.ExerciseFiltersAsync("no-matching-synthetic-code","All levels"); await Idle(window);
                Png(Render(window),Path.Combine(capture,"studio-no-results.png"));
                string corrupt=Path.Combine(capture,Guid.NewGuid().ToString("N")+".zip");
                try { File.WriteAllText(corrupt,"Synthetic invalid ZIP"); await window.OpenAsync(corrupt); }
                finally { if(File.Exists(corrupt)) File.Delete(corrupt); }
                await Idle(window);
                Png(Render(window),Path.Combine(capture,"studio-file-error.png"));
                await window.ExerciseFiltersAsync("","All levels");
                string? dictionary=Option(args,"--dictionary");
                if(dictionary is not null)
                {
                    var demo=new List<BitmapSource>();
                    if(window.CurrentPath is { } current) await window.OpenAsync(current);
                    window.ShowDetails(false); await window.SetEvidenceDictionary(dictionary);
                    await window.ShowEvidenceCode(120); window.ShowEvidenceAdvanced(true); await Idle(window);
                    var frame=Render(window); demo.Add(frame);
                    Png(frame,Path.Combine(capture,"phase42-dictionary-filters.png"));
                    window.ShowEvidenceAdvanced(false); await Idle(window);
                    frame=Render(window); demo.Add(frame);
                    Png(frame,Path.Combine(capture,"phase42-dictionary-label.png"));
                    await window.ShowEvidenceFailure(0); await Idle(window);
                    frame=Render(window); demo.Add(frame);
                    Png(frame,Path.Combine(capture,"phase42-failure-context.png"));
                    window.ShowEvidenceFormatted(); await Idle(window);
                    frame=Render(window); demo.Add(frame);
                    Png(frame,Path.Combine(capture,"phase42-formatted-json.png"));
                    window.ShowOverview(); await Idle(window);
                    window.ScrollEvidenceInsights(); await Idle(window);
                    Png(Render(window),Path.Combine(capture,"phase42-overview-insights.png"));
                    window.ScrollEvidenceInsights(10000); await Idle(window);
                    Png(Render(window),Path.Combine(capture,"phase42-recent-critical.png"));
                    var animation=new GifBitmapEncoder();
                    foreach(var f in demo)
                    {
                        var metadata=new BitmapMetadata("gif"); metadata.SetQuery("/grctlext/Delay",(ushort)150);
                        animation.Frames.Add(BitmapFrame.Create(f,null,metadata,null));
                    }
                    using var demoFile=File.Create(Path.Combine(capture,"phase42-dictionary-failure-demo.gif"));
                    animation.Save(demoFile);
                }
                var gif=new GifBitmapEncoder();
                foreach(var frame in frames)
                {
                    var metadata=new BitmapMetadata("gif");
                    metadata.SetQuery("/grctlext/Delay",(ushort)120);
                    gif.Frames.Add(BitmapFrame.Create(frame,null,metadata,null));
                }
                using var output=File.Create(Path.Combine(capture,"studio-walkthrough.gif")); gif.Save(output);
            }
            if(qualify is not null)
            {
                if(window.CurrentPath is null) throw new InvalidOperationException("A valid bundle must be opened for qualification.");
                var firstEvents=Stopwatch.StartNew();
                window.ShowDetails(false);
                await Idle(window); firstEvents.Stop();
                if(args.Contains("--maximum") && window.TotalEvents!=ContextSpool.Diagnostics.ReportData.MaxEvents)
                    throw new InvalidOperationException("Maximum fixture event count differs from the supported limit.");
                long startupMs=window.StartupMs, initialOpenMs=window.OpenDurationMs;
                var measurements=new List<object>();
                var process=Process.GetCurrentProcess();
                foreach(var (width,height,scale) in new[] { (960,640,1d),(1260,800,1.5),(1440,900,2d) })
                {
                    window.Width=width; window.Height=height;
                    window.SetDark(scale!=1.5); await window.ExerciseFiltersAsync("","All levels"); await Idle(window);
                    var watch=Stopwatch.StartNew();
                    var frame=Render(window,scale); watch.Stop(); process.Refresh();
                    if(window.RealizedRows<1 || window.RealizedRows>500)
                        throw new InvalidOperationException("Event list virtualization failed.");
                    measurements.Add(new { width,height,renderScale=scale,frame.PixelWidth,frame.PixelHeight,
                        renderMs=watch.ElapsedMilliseconds,window.RealizedRows,workingSet=process.WorkingSet64,handles=process.HandleCount });
                }
                var openTimes=new List<long>();
                var interaction=Stopwatch.StartNew();
                await window.ExerciseFiltersAsync("","Warn"); interaction.Stop();
                long severityFilterMs=interaction.ElapsedMilliseconds;
                interaction.Restart(); await window.ExerciseFiltersAsync("100","All levels"); interaction.Stop();
                long searchMs=interaction.ElapsedMilliseconds;
                if(window.CurrentPath is string path)
                {
                    var rapid=Enumerable.Range(0,6).Select(_=>window.OpenAsync(path)).ToArray();
                    var outcomes=await Task.WhenAll(rapid);
                    if(!outcomes[^1]) throw new InvalidOperationException("Latest rapid open failed.");
                    await window.ExerciseFiltersAsync("no-matching-synthetic-code","");
                    if(window.VisibleCount!=0) throw new InvalidOperationException("Empty search failed.");
                    await window.ExerciseFiltersAsync("","Warn");
                    if(window.VisibleCount==0) throw new InvalidOperationException("Severity filter failed.");
                    await window.ExerciseFiltersAsync("","All levels");
                    await window.ExerciseRangeAsync(0,31);
                    if(window.VisibleCount<=0 || window.VisibleCount>window.TotalEvents)
                        throw new InvalidOperationException("Density range selection failed.");
                    await window.ExerciseSessionAsync(1);
                    if(window.VisibleCount<=0) throw new InvalidOperationException("Session selection failed.");
                    await window.ExerciseSessionAsync(0);
                    for(int i=0;i<5;i++)
                    {
                        var watch=Stopwatch.StartNew();
                        bool ok=await window.OpenAsync(path);
                        await window.ExerciseFiltersAsync(i%2==0?"Warn":"","All levels");
                        if(!ok) throw new InvalidOperationException("Repeated open failed.");
                        openTimes.Add(watch.ElapsedMilliseconds);
                    }
                }
                process.Refresh();
                File.WriteAllText(qualify,JsonSerializer.Serialize(new { window.TotalEvents,startupMs,initialOpenMs,
                    firstEventsDisplayMs=firstEvents.ElapsedMilliseconds,
                    severityFilterMs,searchMs,process.PeakWorkingSet64,finalHandles=process.HandleCount,measurements,openAndFilterMs=openTimes,
                    note="Render scales simulate raster output. OS DPI and screen reader require separate qualification." },
                    new JsonSerializerOptions { WriteIndented=true }));
            }
            window.Close();
        }
        catch(Exception ex)
        {
            string? dir=capture ?? (qualify is null ? null : Path.GetDirectoryName(qualify));
            if(dir is not null) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir,"evidence-error.txt"),ex.ToString()); }
            Application.Current.Shutdown(1);
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;
using ContextSpool.Examples;
using ContextSpool.Reporter;
using ContextSpool.Controls;

namespace ContextSpool.Demo;

internal static class Program
{
    [STAThread]
    static void Main(string[] args) => new Application().Run(new DemoWindow(args));
}

public sealed class DemoWindow : Window
{
    readonly ReporterControl reporter=new();
    readonly Button create=new() { Content="Create synthetic snapshot", Margin=new Thickness(16,8,16,0), HorizontalAlignment=HorizontalAlignment.Left };
    readonly Button theme=new() { Content="Light theme",Margin=new Thickness(0,8,16,0) };
    SyntheticSession? session;
    bool busy;
    bool dark=true;
    public DemoWindow(string[] args)
    {
        Title="ContextSpool Reporter example"; Width=1200; Height=820; MinWidth=760; MinHeight=600;
        FontFamily=new System.Windows.Media.FontFamily("Segoe UI"); FontSize=14;
        Theme.Apply(this,true); SetResourceReference(BackgroundProperty,"CanvasBrush");
        create.SetResourceReference(StyleProperty,"PrimaryButton");
        SetResourceReference(ForegroundProperty,"TextBrush");
        int index=Array.IndexOf(args,"--destination-directory");
        if(index>=0 && index+1<args.Length) reporter.InitialDirectory=args[index+1];
        var root=new DockPanel();
        var actions=new StackPanel { Orientation=Orientation.Horizontal };
        actions.Children.Add(create); actions.Children.Add(theme);
        DockPanel.SetDock(actions,Dock.Top); root.Children.Add(actions); root.Children.Add(reporter); Content=root;
        theme.Click+=(_,_)=>SetTheme(!dark);
        create.Click+=async (_,_)=>await CreateAsync();
        int interaction=Array.IndexOf(args,"--interaction-evidence");
        if(interaction>=0 && interaction+1<args.Length)
        {
            string directory=args[interaction+1];
            reporter.AddHandler(ToggleButton.CheckedEvent,new RoutedEventHandler(async (_,_)=> {
                await SaveInteractionAsync(directory,"reporter-consent.png");
            }));
            reporter.ExportCompleted+=async _=>await SaveInteractionAsync(directory,"reporter-export-verified.png");
        }
        int capture=Array.IndexOf(args,"--capture");
        if(capture>=0 && capture+1<args.Length)
        {
            ShowActivated=false; ShowInTaskbar=false;
            Loaded+=async (_,_)=> {
                try {
                    await CreateAsync();
                    Directory.CreateDirectory(args[capture+1]);
                    foreach(bool mode in new[] { true,false })
                    {
                        SetTheme(mode);
                        await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                        await Task.Delay(200);
                        var visual=(FrameworkElement)Content;
                        int w=(int)Math.Ceiling(visual.ActualWidth), h=(int)Math.Ceiling(visual.ActualHeight);
                        var full=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); full.Render(visual);
                        int top=(int)Math.Floor(reporter.TranslatePoint(new Point(0,0),visual).Y);
                        var bitmap=new CroppedBitmap(full,new Int32Rect(0,top,w,h-top));
                        var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
                        using var stream=File.Create(Path.Combine(args[capture+1],$"reporter-{(mode?"dark":"light")}.png"));
                        png.Save(stream);
                    }
                    Close();
                } catch(Exception ex) {
                    File.WriteAllText(Path.Combine(args[capture+1],"reporter-capture-error.txt"),ex.ToString());
                    Environment.ExitCode=1; Close();
                }
            };
        }
        Closing+=(_,e)=> { if(busy || reporter.IsExporting) e.Cancel=true; };
        Closed+=(_,_)=> { reporter.Dispose(); session?.Dispose(); };
    }
    void SetTheme(bool value)
    {
        dark=value; Theme.Apply(this,dark); reporter.SetTheme(dark);
        theme.Content=dark?"Light theme":"Dark theme";
    }
    async Task SaveInteractionAsync(string directory,string name)
    {
        await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        Directory.CreateDirectory(directory);
        var visual=(FrameworkElement)Content;
        int w=(int)Math.Ceiling(visual.ActualWidth), h=(int)Math.Ceiling(visual.ActualHeight);
        var full=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); full.Render(visual);
        // Capture the consent and result controls without the local destination path.
        int top=Math.Max(0,h-108);
        var crop=new CroppedBitmap(full,new Int32Rect(0,top,Math.Min(w,700),h-top));
        var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(crop));
        using var stream=File.Create(Path.Combine(directory,name)); png.Save(stream);
    }
    async Task CreateAsync()
    {
            busy=true; create.IsEnabled=false; reporter.IsEnabled=false;
            SyntheticSession? fresh=null;
            try
            {
                fresh=await Task.Run(SyntheticSession.Create);
                await reporter.SetSnapshotAsync(fresh.TakeSnapshot());
                session?.Dispose(); session=fresh; fresh=null;
            }
            catch(Exception ex) { MessageBox.Show(this,"Could not create the synthetic snapshot. "+ex.Message,"Example",MessageBoxButton.OK,MessageBoxImage.Warning); }
            finally { fresh?.Dispose(); busy=false; create.IsEnabled=true; reporter.IsEnabled=true; }
    }
}

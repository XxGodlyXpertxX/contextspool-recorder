using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ContextSpool.Controls;

internal static class Program
{
    static byte[] Render(int size)
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()) dc.DrawImage(BrandArtwork.Image,new Rect(0,0,size,size));
        var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=new MemoryStream(); encoder.Save(stream); return stream.ToArray();
    }
    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length!=2) { Console.Error.WriteLine("Pass the branding directory and application ICO path."); return 2; }
        Directory.CreateDirectory(args[0]);
        File.WriteAllBytes(Path.Combine(args[0],"contextspool-mark-1024.png"),Render(1024));
        int[] sizes={16,24,32,48,64,128,256};
        var frames=sizes.Select(Render).ToArray();
        using var stream=new MemoryStream();
        using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
        {
            writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++)
            {
                writer.Write((byte)(sizes[i]%256)); writer.Write((byte)(sizes[i]%256));
                writer.Write((byte)0); writer.Write((byte)0); writer.Write((ushort)1); writer.Write((ushort)32);
                writer.Write(frames[i].Length); writer.Write(offset); offset+=frames[i].Length;
            }
            foreach(var frame in frames) writer.Write(frame);
        }
        byte[] ico=stream.ToArray();
        File.WriteAllBytes(Path.Combine(args[0],"contextspool.ico"),ico);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
        File.WriteAllBytes(args[1],ico);
        return 0;
    }
}

using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;

namespace ContextSpool.Controls;

/// <summary>Renders the bundled, reviewed SVG subset used by the application identity.</summary>
public static class BrandArtwork
{
    static readonly DrawingImage image=Create();
    public static ImageSource Image => image;
    static DrawingImage Create()
    {
        using var stream=typeof(BrandArtwork).Assembly.GetManifestResourceStream("ContextSpool.Brand.svg")
            ?? throw new InvalidOperationException("Missing embedded brand artwork.");
        using var reader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null });
        var root=XDocument.Load(reader).Root!;
        XNamespace ns="http://www.w3.org/2000/svg";
        static double Number(XAttribute? a) => double.Parse(a?.Value ?? "0",CultureInfo.InvariantCulture);
        var gradients=new Dictionary<string,Brush>(StringComparer.Ordinal);
        foreach(var g in root.Descendants(ns+"linearGradient"))
        {
            var brush=new LinearGradientBrush { MappingMode=BrushMappingMode.Absolute,
                StartPoint=new Point(Number(g.Attribute("x1")),Number(g.Attribute("y1"))),
                EndPoint=new Point(Number(g.Attribute("x2")),Number(g.Attribute("y2"))) };
            foreach(var stop in g.Elements(ns+"stop"))
                brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(stop.Attribute("stop-color")!.Value)!,
                    Number(stop.Attribute("offset"))));
            brush.Freeze(); gradients.Add(g.Attribute("id")!.Value,brush);
        }
        Brush? Paint(string? value)
        {
            if(value is null or "none") return null;
            if(value.StartsWith("url(#",StringComparison.Ordinal) && value.EndsWith(')'))
                return gradients[value[5..^1]];
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)!); brush.Freeze(); return brush;
        }
        var group=new DrawingGroup();
        using(var dc=group.Open())
        {
            // Transparent bounds preserve the square view box at every output size.
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(84,130,1024,1024));
            foreach(var path in root.Elements(ns+"path"))
            {
                var geometry=Geometry.Parse(path.Attribute("d")!.Value);
                var fill=Paint(path.Attribute("fill")?.Value);
                var stroke=Paint(path.Attribute("stroke")?.Value);
                Pen? pen=stroke is null ? null : new Pen(stroke,Number(path.Attribute("stroke-width"))) {
                    LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Flat,EndLineCap=PenLineCap.Flat };
                dc.DrawGeometry(fill,pen,geometry);
            }
        }
        group.Transform=new TranslateTransform(-84,-130); group.Freeze();
        var result=new DrawingImage(group); result.Freeze(); return result;
    }
}

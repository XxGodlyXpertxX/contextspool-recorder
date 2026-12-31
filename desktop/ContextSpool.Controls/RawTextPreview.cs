using System.Text.RegularExpressions;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ContextSpool.Controls;

/// <summary>Read-only, bounded syntax presentation. Exact source is kept for explicit copy actions.</summary>
public sealed class RawTextPreview : Grid
{
    const int MaxHighlightChars=32768;
    const int MaxHighlightTokens=4000;
    static readonly Regex Tokens=new(
        @"(?<string>""(?:\\.|[^""\\])*"")|(?<number>-?[0-9]+(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)|(?<literal>\b(?:true|false|null)\b)",
        RegexOptions.CultureInvariant|RegexOptions.NonBacktracking,
        TimeSpan.FromMilliseconds(100));
    readonly TextBox plain=new() {
        IsReadOnly=true, AcceptsReturn=true, TextWrapping=TextWrapping.Wrap,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        FontFamily=new FontFamily("Consolas"),FontSize=13,Padding=new Thickness(12)
    };
    readonly RichTextBox rich=new() {
        IsReadOnly=true,IsDocumentEnabled=false, FontFamily=new FontFamily("Consolas"),
        FontSize=13, Padding=new Thickness(10),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled
    };
    readonly CheckBox format=new() { Content="Formatted JSON" }, wrap=new() { Content="Word wrap",IsChecked=false };
    readonly TextBox find=new() { Width=120,ToolTip="Find in the displayed page" };
    readonly TextBlock feedback=new() { VerticalAlignment=VerticalAlignment.Center };
    readonly TextBlock numbers=new() { FontFamily=new FontFamily("Consolas"),FontSize=13,LineHeight=19,TextAlignment=TextAlignment.Right };
    readonly ScrollViewer gutter=new() { Width=38,HorizontalAlignment=HorizontalAlignment.Left,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,IsHitTestVisible=false };
    string source="";
    string display="";
    bool jsonSource, rendering;
    public string SourceText=>source;
    public string DisplayText=>display;
    public string? FormattedText { get; private set; }
    public bool IsPlainText=>plain.Visibility==Visibility.Visible;
    public void SetFormatted(bool enabled) { if(format.IsEnabled) format.IsChecked=enabled; }
    public RawTextPreview()
    {
        RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        var tools=new WrapPanel { Margin=new Thickness(0,4,0,4) };
        var next=new Button { Content="Find next",Margin=new Thickness(4,0,4,0) };
        var original=new Button { Content="Copy original",Margin=new Thickness(4,0,4,0) };
        var formatted=new Button { Content="Copy formatted",Margin=new Thickness(4,0,4,0),IsEnabled=false };
        var options=new WrapPanel { Margin=new Thickness(0,0,8,5) };
        format.Margin=new Thickness(0,0,8,0); options.Children.Add(format); options.Children.Add(wrap);
        var searchTools=new WrapPanel { Margin=new Thickness(0,0,8,5) };
        searchTools.Children.Add(new TextBlock { Text="Find",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0) });
        searchTools.Children.Add(find); searchTools.Children.Add(next);
        var copyTools=new WrapPanel { Margin=new Thickness(0,0,8,5) };
        original.Margin=new Thickness(0,0,4,0); formatted.Margin=new Thickness(0,0,4,0);
        copyTools.Children.Add(original); copyTools.Children.Add(formatted);
        foreach(UIElement c in new UIElement[] { options,searchTools,copyTools,feedback }) tools.Children.Add(c);
        Children.Add(tools);
        AutomationProperties.SetName(find,"Find in displayed page");
        format.Checked+=(_,_)=>RenderSource(); format.Unchecked+=(_,_)=>RenderSource();
        wrap.Checked+=(_,_)=>RenderSource(); wrap.Unchecked+=(_,_)=>RenderSource();
        next.Click+=(_,_)=>FindNext();
        find.KeyDown+=(_,e)=> { if(e.Key==System.Windows.Input.Key.Enter) { FindNext(); e.Handled=true; } };
        original.Click+=(_,_)=>Copy(source);
        formatted.Click+=(_,_)=>Copy(FormattedText);
        format.Tag=formatted;
        gutter.Content=numbers; Grid.SetRow(gutter,1); gutter.Margin=new Thickness(0,10,0,0);
        numbers.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        Grid.SetRow(plain,1); Grid.SetRow(rich,1);
        plain.Margin=rich.Margin=new Thickness(42,0,0,0);
        plain.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((_,e)=>gutter.ScrollToVerticalOffset(e.VerticalOffset)));
        rich.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((_,e)=>gutter.ScrollToVerticalOffset(e.VerticalOffset)));
        rich.SetResourceReference(Control.BackgroundProperty,"SurfaceBrush");
        rich.SetResourceReference(Control.ForegroundProperty,"TextBrush");
        rich.SetResourceReference(Control.BorderBrushProperty,"RowLineBrush");
        rich.BorderThickness=new Thickness(1);
        AutomationProperties.SetName(plain,"Read-only source text");
        AutomationProperties.SetName(rich,"Read-only syntax highlighted source text");
        Children.Add(plain); Children.Add(rich); Children.Add(gutter);
        rich.Visibility=Visibility.Collapsed;
    }
    public void Show(string value,bool json)
    {
        source=value; jsonSource=json; RenderSource();
    }
    void Copy(string? value)
    {
        if(string.IsNullOrEmpty(value)) { feedback.Text="No text to copy."; return; }
        try { Clipboard.SetText(value); feedback.Text="Copied."; }
        catch(System.Runtime.InteropServices.ExternalException) { feedback.Text="Clipboard is busy. Try again."; }
    }
    void FindNext()
    {
        if(find.Text.Length==0) return;
        int start=IsPlainText?plain.SelectionStart+plain.SelectionLength:0;
        int index=display.IndexOf(find.Text,start,StringComparison.OrdinalIgnoreCase);
        if(index<0 && start>0) index=display.IndexOf(find.Text,StringComparison.OrdinalIgnoreCase);
        if(index<0) { feedback.Text="No match on this page."; return; }
        // Use the plain editor for exact selection without constructing extra document runs.
        ShowPlain(); plain.Focus(); plain.Select(index,find.Text.Length); plain.ScrollToLine(plain.GetLineIndexFromCharacterIndex(index));
        feedback.Text="Match found.";
    }
    void RenderSource()
    {
        if(rendering) return;
        rendering=true;
        try
        {
            FormattedText=null;
            if(jsonSource && source.Length>0 && source.Length<=MaxHighlightChars)
            {
                try
                {
                    using var doc=JsonDocument.Parse(source,new JsonDocumentOptions { MaxDepth=16 });
                    using var bytes=new MemoryStream();
                    using(var writer=new Utf8JsonWriter(bytes,new JsonWriterOptions { Indented=true })) doc.RootElement.WriteTo(writer);
                    if(bytes.Length<=MaxHighlightChars) FormattedText=Encoding.UTF8.GetString(bytes.ToArray());
                }
                catch(JsonException) { }
            }
            format.IsEnabled=FormattedText is not null;
            if(format.Tag is Button b) b.IsEnabled=FormattedText is not null;
            display=format.IsChecked==true && FormattedText is not null?FormattedText:source;
            plain.TextWrapping=wrap.IsChecked==true?TextWrapping.Wrap:TextWrapping.NoWrap;
            plain.HorizontalScrollBarVisibility=wrap.IsChecked==true?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
            rich.HorizontalScrollBarVisibility=wrap.IsChecked==true?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
            int lines=1+display.Count(c=>c=='\n');
            bool showNumbers=display.Length>0 && display.Length<=MaxHighlightChars && lines<=1000 && wrap.IsChecked!=true;
            gutter.Visibility=showNumbers?Visibility.Visible:Visibility.Collapsed;
            plain.Margin=rich.Margin=new Thickness(showNumbers?42:0,0,0,0);
            numbers.Text=showNumbers?string.Join("\n",Enumerable.Range(1,lines)):"";
            feedback.Text="";
            RenderDisplay(display,jsonSource);
        }
        finally { rendering=false; }
    }
    void RenderDisplay(string value,bool json)
    {
        // Bound WPF's Run count and keep plain text for large pages or non-JSON.
        if(!json || value.Length>MaxHighlightChars || value.Length==0 || SystemParameters.HighContrast)
        { ShowPlain(); return; }
        int longest=0, current=0;
        foreach(char c in value)
        {
            if(c=='\n') { longest=Math.Max(longest,current); current=0; }
            else current++;
        }
        longest=Math.Max(longest,current);
        // Very long lines are better served by the bounded plain-text editor.
        if(wrap.IsChecked!=true && longest>1000) { ShowPlain(); return; }
        try
        {
            var matches=Tokens.Matches(value);
            if(matches.Count>MaxHighlightTokens) { ShowPlain(); return; }
            var paragraph=new Paragraph { Margin=new Thickness(0),LineHeight=19 };
            int start=0;
            foreach(Match match in matches)
            {
                Add(value[start..match.Index],"TextBrush");
                int after=match.Index+match.Length;
                string brush;
                if(match.Groups["string"].Success)
                {
                    int look=after;
                    while(look<value.Length && char.IsWhiteSpace(value[look])) look++;
                    brush=look<value.Length && value[look]==':' ? "JsonKeyBrush":"JsonStringBrush";
                }
                else brush=match.Groups["number"].Success?"JsonNumberBrush":"JsonLiteralBrush";
                Add(match.Value,brush);
                start=after;
            }
            Add(value[start..],"TextBrush");
            var document=new FlowDocument(paragraph) {
                PagePadding=new Thickness(2),FontFamily=new FontFamily("Consolas"),FontSize=13,
                PageWidth=wrap.IsChecked==true?double.NaN:Math.Max(200,longest*9+24)
            };
            rich.Document=document;
            plain.Text=""; plain.Visibility=Visibility.Collapsed;
            rich.Visibility=Visibility.Visible;
            rich.ScrollToHome();
            void Add(string token,string brush)
            {
                if(token.Length==0) return;
                var run=new Run(token);
                run.SetResourceReference(TextElement.ForegroundProperty,brush);
                paragraph.Inlines.Add(run);
            }
        }
        catch(RegexMatchTimeoutException) { ShowPlain(); }
    }
    void ShowPlain()
    {
        rich.Document=new FlowDocument(); rich.Visibility=Visibility.Collapsed;
        plain.Text=display; plain.Visibility=Visibility.Visible; plain.ScrollToHome();
    }
}

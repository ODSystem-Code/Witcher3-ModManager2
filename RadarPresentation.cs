using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using static WitcherWerkstatt.MainWindow;

namespace WitcherWerkstatt;

// Presentation only. Never infer an overlap here: all input comes from RadarCompare.
internal sealed record RadarGroup(RadarOverlap First, RadarOverlap[] Overlaps)
{
    internal string Title => $"{First.Left} · {First.Right}";
    internal string? InstalledProvider => First.InstalledProvider;
    internal (string Name,string Url)[] Sources =>
        new[]{(First.Left,First.SourceLeft),(First.Right,First.SourceRight)}
            .DistinctBy(source=>source.Item2).ToArray();
    internal string ProviderText => L("Bereits vorhanden in: ","Already provided by: ","已包含于：") + InstalledProvider;
    internal string Description => string.Join(Environment.NewLine,
        new[]{Title}
            .Concat(InstalledProvider is null ? [] : new[]{ProviderText})
            .Concat(Overlaps.SelectMany(o=>o.Note.Length==0?new[]{"• "+o.Feature}:new[]{"• "+o.Feature,"  "+o.Note}))
            .Concat(Sources.Select(s=>s.Url)));

    internal static RadarGroup[] Group(IEnumerable<RadarOverlap> overlaps) => overlaps
        .GroupBy(o =>
        {
            // Order-independent pair identity, including exact display/version labels.
            var a=(o.SourceLeft,o.Left);
            var b=(o.SourceRight,o.Right);
            var comparison=string.CompareOrdinal(a.Item1,b.Item1);
            if(comparison==0)comparison=string.CompareOrdinal(a.Item2,b.Item2);
            return comparison<=0?(a,b,o.InstalledProvider):(b,a,o.InstalledProvider);
        })
        .Select(g=>new RadarGroup(g.First(),g.ToArray())).ToArray();
}

public partial class MainWindow
{
    internal StackPanel RadarGroupView(RadarGroup[] groups)
    {
        var ink=(Brush)Resources["Ink"];
        var soft=(Brush)Resources["Soft"];
        var yellow=(Brush)Resources["Yellow"];
        var result=new StackPanel();
        TextBlock Text(string text,Brush brush,double size=13)=>new()
        {Text=text,Foreground=brush,FontSize=size,TextWrapping=TextWrapping.Wrap};
        foreach(var group in groups)
        {
            var content=new StackPanel();
            var heading=Text(group.Title,yellow,14);
            heading.FontWeight=FontWeights.SemiBold;
            heading.Margin=new Thickness(0,0,0,8);
            content.Children.Add(heading);
            if(group.InstalledProvider is not null)
            {
                var provider=Text(group.ProviderText,ink);
                provider.Margin=new Thickness(0,0,0,8);
                content.Children.Add(provider);
            }
            foreach(var overlap in group.Overlaps)
            {
                var row=new DockPanel{Margin=new Thickness(0,0,0,8)};
                var bullet=Text("•",yellow);
                bullet.Width=16;
                DockPanel.SetDock(bullet,Dock.Left);
                row.Children.Add(bullet);
                var details=new StackPanel();
                var feature=Text(overlap.Feature,ink);
                feature.FontWeight=FontWeights.SemiBold;
                details.Children.Add(feature);
                if(overlap.Note.Length>0)
                {
                    var note=Text(overlap.Note,soft);
                    note.Margin=new Thickness(0,3,0,0);
                    details.Children.Add(note);
                }
                row.Children.Add(details);
                content.Children.Add(row);
            }
            var sources=new TextBlock{Foreground=soft,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)};
            sources.Inlines.Add(new Run(L("Nexus Mods: ","Nexus Mods: ","Nexus Mods：")));
            bool first=true;
            foreach(var source in group.Sources)
            {
                if(!first)sources.Inlines.Add(new Run("  ·  "));
                first=false;
                sources.Inlines.Add(RadarSourceLink(source.Name,source.Url,yellow));
            }
            content.Children.Add(sources);
            result.Children.Add(new Border{Child=content,Background=(Brush)Resources["Ground"],
                BorderBrush=(Brush)Resources["Edge"],BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(6),Padding=new Thickness(12),Margin=new Thickness(0,4,0,8)});
        }
        return result;
    }

    private Hyperlink RadarSourceLink(string name,string url,Brush brush)
    {
        var link=new Hyperlink(new Run(name)){Foreground=brush,NavigateUri=new Uri(url,UriKind.Absolute),ToolTip=url};
        link.RequestNavigate+=(_,e)=>{e.Handled=true;Run(()=>Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri){UseShellExecute=true}));};
        return link;
    }

    internal RichTextBox RadarPreview(RadarGroup[] groups,string intro,string fileChanges)
    {
        var ink=(Brush)Resources["Ink"];
        var soft=(Brush)Resources["Soft"];
        var yellow=(Brush)Resources["Yellow"];
        var doc=new FlowDocument{PagePadding=new Thickness(10,7,10,7),FontFamily=new FontFamily("Segoe UI"),
            FontSize=13,Foreground=ink};
        Paragraph Para(string value,Brush brush, bool bold=false)=>new(new Run(value))
        {Foreground=brush,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,6)};
        doc.Blocks.Add(Para(L("Mod-Radar · Bestätigte gemeinsame Funktionen","Mod Radar · Confirmed shared features","模组雷达 · 已确认的共同功能"),yellow,true));
        doc.Blocks.Add(Para(intro,soft));
        foreach(var group in groups)
        {
            var heading=Para(group.Title,yellow,true);
            heading.Margin=new Thickness(0,8,0,5);
            doc.Blocks.Add(heading);
            if(group.InstalledProvider is not null)doc.Blocks.Add(Para(group.ProviderText,ink,true));
            foreach(var overlap in group.Overlaps)
            {
                var feature=Para("• "+overlap.Feature,ink,true);
                feature.Margin=new Thickness(10,2,0,3);
                doc.Blocks.Add(feature);
                if(overlap.Note.Length>0)
                {
                    var note=Para(overlap.Note,soft);
                    note.Margin=new Thickness(24,0,0,6);
                    doc.Blocks.Add(note);
                }
            }
            var sources=Para("Nexus Mods: ",soft);
            bool first=true;
            foreach(var source in group.Sources)
            {
                if(!first)sources.Inlines.Add(new Run("  ·  "));
                first=false;
                sources.Inlines.Add(RadarSourceLink(source.Name,source.Url,yellow));
            }
            doc.Blocks.Add(sources);
        }
        doc.Blocks.Add(Para(L("Dateiänderungen","File changes","文件变更"),yellow,true));
        doc.Blocks.Add(Para(fileChanges,ink));
        return new RichTextBox(doc){IsReadOnly=true,IsDocumentEnabled=true,Background=(Brush)Resources["Ground"],
            Foreground=ink,BorderBrush=(Brush)Resources["Edge"],BorderThickness=new Thickness(1),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    }
}

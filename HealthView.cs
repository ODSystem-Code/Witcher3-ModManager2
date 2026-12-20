using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.Diagnostics;
using Microsoft.Win32;

namespace WitcherWerkstatt;

public partial class MainWindow
{
    private static string HealthTitle=>L("Systemprüfung","System check","系统检查");
    private int healthGeneration;
    private async void CheckHealth(Window? dialog=null)
    {
        int generation=++healthGeneration;
        var current=engine;
        if(dialog!=null)dialog.Content=new TextBlock{Text=L("Prüfung läuft …","Checking…","正在检查…"),Margin=new Thickness(28)};
        Finding[] findings;
        try{findings=await Task.Run(current.Inspect);}
        catch(Exception ex){findings=[new(HealthTitle,L("Prüfung unvollständig","Check incomplete","检查未完成"),[ex.GetType().Name+" · "+L("Pfade und Konfigurationsdateien prüfen.","Check paths and configuration.","请检查路径及配置。")],true)];}
        if(generation!=healthGeneration||current!=engine)return;
        int n=findings.Count(f=>f.Warning);
        HealthNav.Content=HealthTitle+(n>0?"   ·   "+n:"");
        if(dialog!=null&&dialog.IsVisible)dialog.Content=HealthView(dialog,findings);
    }
    private void OpenHealth(object sender,RoutedEventArgs e)
    {
        var window=Dialog(HealthTitle,Math.Min(800,SystemParameters.WorkArea.Width),Math.Min(690,SystemParameters.WorkArea.Height));
        window.MinWidth=590;window.MinHeight=410;
        window.Loaded+=(_,_)=>CheckHealth(window);
        window.ShowDialog();
    }

    internal FrameworkElement HealthView(Window window,Finding[] findings)
    {
        var soft=(Brush)Resources["Soft"];
        var ink=(Brush)Resources["Ink"];
        var copper=(Brush)Resources["Copper"];
        var yellow=(Brush)Resources["Yellow"];
        var green=(Brush)Resources["Green"];
        var panel=(Brush)Resources["Panel"];
        var root=new DockPanel{Background=(Brush)Resources["Ground"]};
        TextBlock Text(string text,Brush brush,double size=13)=>new(){Text=text,Foreground=brush,FontSize=size,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        Button Btn(string name,Action action,bool primary=false)
        {
            var b=new Button{Content=name,Margin=new Thickness(0,0,8,0)};
            if(primary)b.Style=(Style)Resources["Primary"];
            b.Click+=(_,_)=>{try{action();}catch(Exception ex){MessageBox.Show(window,ex.Message,HealthTitle);}};
            return b;
        }
        void Dock(UIElement child,Dock where){DockPanel.SetDock(child,where);root.Children.Add(child);}
        var issues=findings.Count(f=>f.Warning);
        var head=new DockPanel{Margin=new Thickness(24,22,24,17)};
        Dock(head,System.Windows.Controls.Dock.Top);
        var indicator=Text(issues==0?L("Keine Hinweise","No alerts","无提示"):issues+L(" zu prüfen"," to review"," 项待检查"),issues>0?yellow:green,15);
        DockPanel.SetDock(indicator,System.Windows.Controls.Dock.Right);
        head.Children.Add(indicator);
        var title=Text(HealthTitle,ink,28);
        title.FontFamily=new FontFamily("Georgia");head.Children.Add(title);
        var footer=new WrapPanel{Margin=new Thickness(24,12,16,20)};
        Dock(footer,System.Windows.Controls.Dock.Bottom);
        footer.Children.Add(Btn(L("Erneut prüfen","Check again","重新检查"),()=>CheckHealth(window),true));
        footer.Children.Add(Btn(L("Bericht speichern","Save report","保存报告"),()=>{
            var picker=new SaveFileDialog{FileName="ModManager2-"+DateTime.Now.ToString("yyyy-MM-dd-HHmm")+".txt",Filter="Text (*.txt)|*.txt"};
            if(picker.ShowDialog(window)==true)File.WriteAllLines(picker.FileName,new[]{HealthTitle+" · "+DateTime.Now.ToString("g"),""}.Concat(findings.SelectMany(f=>new[]{(f.Warning?"! ":"")+f.Title+" · "+f.Summary}.Concat(f.ReportNotes.Select(n=>"  "+n)).Append(""))));
        }));
        var stack=new StackPanel{Margin=new Thickness(24,0,20,0)};
        var viewport=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        root.Children.Add(viewport);
        var historyTitle=L("Reparaturverlauf","Repair history","修复记录");
        var historyPanel=new StackPanel{Margin=new Thickness(24,0,20,0)};
        Button toggle=null!;
        void ShowHistory()
        {
            bool open=viewport.Content==stack;
            viewport.Content=open?historyPanel:stack;
            viewport.ScrollToTop();
            toggle.Content=open?L("Zurück zur Prüfung","Back to checks","返回检查"):historyTitle;
            title.Text=open?historyTitle:HealthTitle;
            indicator.Visibility=open?Visibility.Collapsed:Visibility.Visible;
            footer.Children[1].Visibility=open?Visibility.Collapsed:Visibility.Visible;
            if(!open)return;
            historyPanel.Children.Clear();
            historyPanel.Children.Add(Text(L("Die letzten 10 Reparaturversuche · Neueste zuerst","Last 10 repair attempts · Newest first","最近 10 次修复 · 最新在前"),soft));
            RepairReport[] records;
            try { records=engine.History(); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                historyPanel.Children.Add(Text(L("Verlauf konnte nicht gelesen werden.","Could not read history.","无法读取记录。"),copper));
                return;
            }
            if(records.Length==0)historyPanel.Children.Add(Text(L("Noch keine Reparaturen aufgezeichnet.","No repairs recorded yet.","尚无修复记录。"),soft));
            foreach(var report in records)
            {
                var body=new StackPanel();
                var card=new Border{Child=body,Background=panel,BorderBrush=(Brush)Resources["Edge"],BorderThickness=new Thickness(1),
                    CornerRadius=new CornerRadius(7),Margin=new Thickness(0,8,0,0)};
                var row=new DockPanel();
                var when=Text(report.When.ToLocalTime().ToString("dd.MM.yyyy   HH:mm:ss"),soft,12);
                when.Width=158;row.Children.Add(when);
                var arrow=Text("＋",soft);
                DockPanel.SetDock(arrow,System.Windows.Controls.Dock.Right);row.Children.Add(arrow);
                var result=Text(report.Success?L("Erfolgreich","Successful","成功"):L("Fehlgeschlagen","Failed","失败"),report.Success?green:copper);
                result.Margin=new Thickness(8,0,16,0);DockPanel.SetDock(result,System.Windows.Controls.Dock.Right);row.Children.Add(result);
                var first=report.Items[0];
                var headline=first.Mod??first.File;
                if(report.Items.Length>1)headline+="   ·   "+report.Items.Length+L(" Dateien"," files"," 个文件");
                var label=Text(headline,ink,14);label.FontWeight=FontWeights.SemiBold;row.Children.Add(label);
                var details=new StackPanel{Margin=new Thickness(15,0,14,12),Visibility=Visibility.Collapsed};
                var summary=Btn("",()=>{
                    bool expand=details.Visibility==Visibility.Collapsed;
                    details.Visibility=expand?Visibility.Visible:Visibility.Collapsed;
                    arrow.Text=expand?"−":"＋";
                    if(expand && details.Children.Count==0)
                    {
                        foreach(var group in report.Items.GroupBy(i=>i.Mod))
                        {
                            details.Children.Add(Text(group.Key??L("Systemdatei","System file","系统文件"),copper));
                            var paths=Text(string.Join(Environment.NewLine,group.Select(i=>i.File)),soft);
                            paths.Margin=new Thickness(0,3,0,6);details.Children.Add(paths);
                        }
                        if(!report.Success)details.Children.Add(Text(report.Error??"—",copper));
                    }
                });
                summary.Content=row;summary.Margin=new Thickness(0);summary.Padding=new Thickness(15,12,10,12);
                summary.HorizontalContentAlignment=HorizontalAlignment.Stretch;summary.Background=Brushes.Transparent;summary.BorderThickness=new Thickness(0);
                body.Children.Add(summary);body.Children.Add(details);historyPanel.Children.Add(card);
            }
        }
        toggle=Btn(historyTitle,ShowHistory);
        footer.Children.Add(toggle);
        if(engine.ReportWriteFailed)
            stack.Children.Add(Text(L("Der letzte Reparaturbericht konnte nicht gespeichert werden.","Could not save the latest repair report.","无法保存最近的修复报告。"),copper));
        foreach(var f in findings.OrderByDescending(f=>f.Warning))
        {
            var card=new Border{Margin=new Thickness(0,0,0,5),CornerRadius=new CornerRadius(7),BorderThickness=new Thickness(1),
                BorderBrush=f.Warning?copper:(Brush)Resources["Edge"],Background=panel};
            var body=new StackPanel();card.Child=body;
            var inner=new StackPanel{Margin=new Thickness(39,0,16,14),Visibility=Visibility.Collapsed};
            var row=new DockPanel{LastChildFill=true};
            bool expandable=f.Notes.Length>0||f.Fix!=null||f.RadarGroups is { Length: > 0 };
            var marker=Text(f.Warning?"!":"·",f.Warning?yellow:soft,17);marker.Width=24;
            row.Children.Add(marker);
            var arrow=Text(expandable?"＋":"",soft);arrow.Width=22;DockPanel.SetDock(arrow,System.Windows.Controls.Dock.Right);row.Children.Add(arrow);
            var summary=Text(f.Summary,f.Warning?yellow:soft);summary.Margin=new Thickness(8,0,12,0);
            DockPanel.SetDock(summary,System.Windows.Controls.Dock.Right);row.Children.Add(summary);
            var label=Text(f.Title,ink,14);label.FontWeight=FontWeights.SemiBold;row.Children.Add(label);
            var button=Btn("",()=>{bool open=inner.Visibility==Visibility.Visible;inner.Visibility=open?Visibility.Collapsed:Visibility.Visible;arrow.Text=open?"＋":"−";});
            button.Content=row;button.Background=Brushes.Transparent;button.BorderThickness=new Thickness(0);button.Margin=new Thickness(0);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(15,9,10,9);
            button.IsHitTestVisible=button.Focusable=expandable;
            body.Children.Add(button);body.Children.Add(inner);
            foreach(var note in f.Notes){var line=Text(note,soft);line.Margin=new Thickness(0,2,0,4);inner.Children.Add(line);}
            if(f.RadarGroups is { Length: > 0 } groups)inner.Children.Add(RadarGroupView(groups));
            if(f.Restore is Plan restore)
            {
                var preview=Btn(L("Reparaturvorschau","Preview changes","预览修复"),()=>{
                    if(Confirm(restore,owner:window)==null)return;
                    engine.Apply(restore);
                    Refresh(skipHealth:true);
                    CheckHealth(window);
                });
                preview.HorizontalAlignment=HorizontalAlignment.Left;
                preview.IsEnabled=!engine.Hunting;
                inner.Children.Add(preview);
                if(engine.Hunting)inner.Children.Add(Text(L("Zuerst Hexersinne beenden.","Finish Witcher Senses first.","请先结束诊断。"),soft));
            }
            if(f.Fix is Repair fix)
            {
                var preview=Btn(L("Reparaturvorschau","Preview changes","预览修复"),()=>{
                    var box=Dialog(L("Reparaturvorschau","Preview changes","预览修复"),620,480);
                    box.Owner=window;
                    var layout=new DockPanel{Margin=new Thickness(20)};
                    var description=Text(Path.GetFileName(fix.File)+"   ·   "+fix.Differences.Length+"\n"+L("Vor der Änderung wird das Original gesichert.","The original will be backed up first.","修改前将备份原文件。"),ink,15);
                    description.Margin=new Thickness(0,0,0,15);DockPanel.SetDock(description,System.Windows.Controls.Dock.Top);layout.Children.Add(description);
                    var buttons=new WrapPanel{Margin=new Thickness(0,12,0,0)};
                    buttons.Children.Add(Btn(L("Abbrechen","Cancel","取消"),box.Close));
                    buttons.Children.Add(Btn(L("Sichern und anwenden","Back up and apply","备份并应用"),()=>box.DialogResult=true,true));
                    DockPanel.SetDock(buttons,System.Windows.Controls.Dock.Bottom);layout.Children.Add(buttons);
                    layout.Children.Add(new ScrollViewer{Content=Text(string.Join("\n",fix.Differences),soft,14),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
                    box.Content=layout;
                    if(box.ShowDialog()!=true)return;
                    var path=engine.RepairHealth(fix);
                    Refresh(skipHealth:true);CheckHealth(window);
                    if(MessageBox.Show(window,L("Änderung gespeichert. Sicherungsordner öffnen?","Applied. Open backup folder?","已保存。打开备份文件夹？"),HealthTitle,MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
                });
                preview.HorizontalAlignment=HorizontalAlignment.Left;preview.IsEnabled=!engine.Hunting;
                inner.Children.Add(preview);
                if(engine.Hunting)inner.Children.Add(Text(L("Zuerst Hexersinne beenden.","Finish Witcher Senses first.","请先结束诊断。"),soft));
            }
            stack.Children.Add(card);
        }
        return root;
    }
}

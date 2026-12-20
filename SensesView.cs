using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.IO;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

public partial class MainWindow
{
    internal static string L(string de,string en,string zh) => UiText.Current.Code switch { "en" => en, "zh-CN" => zh, _ => de };
    private static string Senses => L("Hexersinne","Witcher Senses","猎魔人感官");
    private void HuntLabel()
    {
        HuntNav.Content = "◇   " + Senses + (engine.Hunting ? "   ●" : "");
        LaunchButton.Content = engine.Hunting ? L("Zur Diagnose","Open diagnosis","打开诊断") : T("Spiel starten");
        if (engine.Hunting) Footer.Text = L("Hexersinne · Diagnose gespeichert","Diagnosis saved","诊断已保存");
    }
    private bool HuntBlock()
    {
        if (!engine.Hunting) return false;
        MessageBox.Show(this,L("Bitte zuerst die Diagnose unter Hexersinne beenden.","Finish Witcher Senses first.","请先结束诊断。"),Senses);
        Refresh();
        return true;
    }

    private void OpenHunt(object sender,RoutedEventArgs e) => Run(() =>
    {
        engine.Recover();
        var dialog = Dialog(Senses, Math.Min(1010,SystemParameters.WorkArea.Width), Math.Min(770,SystemParameters.WorkArea.Height));
        dialog.MinWidth = 750;
        dialog.MinHeight = 560;
        dialog.Content = HuntView(dialog,engine.CurrentHunt());
        dialog.ShowDialog();
        Refresh();
    });

    internal FrameworkElement HuntView(Window window,Hunt? h)
    {
        var setup = h == null;
        var done = h?.Done == true;
        var paused = h?.Paused == true;
        var items = h?.Mods ?? engine.Candidates();
        var root = new DockPanel { Background = (Brush)Resources["Ground"], LastChildFill = true };
        var copper = (Brush)Resources["Copper"];
        var yellow = (Brush)Resources["Yellow"];
        var soft = (Brush)Resources["Soft"];
        var green = (Brush)Resources["Green"];
        var ink = (Brush)Resources["Ink"];
        static Brush Paint(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
        TextBlock Text(string text,double size=13,Brush? color=null,bool bold=false) => new() {
            Text=text, FontSize=size, Foreground=color??ink, FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap, VerticalAlignment=VerticalAlignment.Center };
        Border Card(UIElement child,Thickness margin) => new() { Background=(Brush)Resources["Panel"], BorderBrush=(Brush)Resources["Edge"],
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Child=child,Margin=margin,Padding=new Thickness(17) };
        void Dock(DockPanel parent,UIElement child,Dock side=System.Windows.Controls.Dock.Top)
        { DockPanel.SetDock(child,side);parent.Children.Add(child); }
        Button Button(string label,Action click,bool primary=false)
        {
            var b=new Button { Content=label, Margin=new Thickness(0,3,7,3),Padding=new Thickness(13,9,13,9) };
            if(primary) b.Style=(Style)Resources["Primary"];
            b.Click+=(_,_)=>{try { click(); } catch(Exception ex){ MessageBox.Show(window,ex.Message,Senses); }};
            return b;
        }
        var header=new DockPanel();
        var hero=Card(header,new Thickness(22,20,22,12));
        hero.Background=new LinearGradientBrush(Color.FromRgb(36,32,28),Color.FromRgb(25,26,27),0);
        hero.BorderBrush=Paint("#735039");
        Dock(root,hero);
        var eye=new Grid { Width=98,Height=88,Margin=new Thickness(0,0,20,0) };
        var emblem=new Canvas { Width=96,Height=86 };
        void Line(string d,string stroke,double width=1,string? fill=null)
        {
            emblem.Children.Add(new System.Windows.Shapes.Path { Data=Geometry.Parse(d),Stroke=Paint(stroke),StrokeThickness=width,Fill=fill==null?null:Paint(fill) });
        }
        Line("M48,4 A39,39 0 1 1 47.99,4 M48,10 A33,33 0 1 1 47.99,10","#B97950");
        Line("M48,0 L52,7 48,14 44,7 Z M48,86 L52,79 48,72 44,79 Z M0,43 H12 M84,43 H96","#B97950",1,"#B97950");
        Line("M10,43 Q48,5 86,43 Q48,81 10,43 Z","#F4C542",1.8,"#1A160D");
        Line("M48,26 A17,17 0 1 1 47.99,26","#F4C542",1,"#B97950");
        Line("M48,26 Q37,43 48,60 Q59,43 48,26 Z","#1A160D",1,"#101011");
        Line("M39,36 L42,33","#F4F1EB",3);
        eye.Children.Add(emblem); Dock(header,eye,System.Windows.Controls.Dock.Left);
        var badge=new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(20,0,8,0) };
        var number=Text((h?.Pool.Length??items.Length).ToString(),31,copper,true);
        number.HorizontalAlignment=HorizontalAlignment.Center;
        badge.Children.Add(number);
        badge.Children.Add(Text(setup?L("ausgewählt","selected","已选"):L("im Fokus","in focus","排查中"),12,soft));
        Dock(header,badge,System.Windows.Controls.Dock.Right);
        var title=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
        title.Children.Add(Text(L("GEFÜHRTE FEHLERSUCHE","GUIDED DIAGNOSIS","引导式诊断"),11,copper,true));
        var heading=Text(Senses,32);
        heading.FontFamily=new FontFamily("Georgia");title.Children.Add(heading);
        title.Children.Add(Text(setup?L("Wähle die Mods für deinen ersten Kontrolltest.","Select mods for the initial control test.","选择要进行对照测试的模组。"):
            done?L("Ausgangskonfiguration wiederhergestellt","Original setup restored","原配置已恢复"):
            paused?L("Pausiert · Ausgangskonfiguration wiederhergestellt","Paused · Original setup restored","已暂停，原配置已恢复"):
            L("Testlauf ","Test run ","测试 ")+(h!.History.Length+1)+"   /   "+h.Active.Length+L(" Gruppen aktiv"," groups active"," 组启用"),14,soft));
        header.Children.Add(title);
        var bottom=new DockPanel{Margin=new Thickness(22,0,15,16)};
        Dock(root,bottom,System.Windows.Controls.Dock.Bottom);
        var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var status=Text("",12,copper);
        Dock(bottom,status);bottom.Children.Add(buttons);
        bool running=false;
        async void Step(Func<Hunt?> work)
        {
            if(running)return;
            running=true;
            root.IsEnabled=false;
            status.Text=L("Sicherung und Konfiguration werden geprüft …","Checking backup and configuration…","正在检查备份和配置…");
            System.ComponentModel.CancelEventHandler guard=(_,args)=>args.Cancel=true;
            window.Closing+=guard;
            try
            {
                var next=await Task.Run(work);
                running=false;
                window.Closing-=guard;
                if(next==null) window.Close();
                else window.Content=HuntView(window,next);
            }
            catch(Exception ex){status.Text=ex.Message;}
            finally {window.Closing-=guard;root.IsEnabled=true;running=false;}
        }
        var main=new Grid { Margin=new Thickness(22,0,22,12) };
        main.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.37,GridUnitType.Star)});
        main.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        root.Children.Add(main);
        var left=new DockPanel();
        main.Children.Add(Card(left,new Thickness(0,0,6,0)));
        var info=new StackPanel();
        var right=Card(new ScrollViewer{Content=info,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},new Thickness(6,0,0,0));
        Grid.SetColumn(right,1);main.Children.Add(right);
        void Note(string label,string body,Brush? shade=null)
        {
            info.Children.Add(Text(label,15,shade??copper,true));
            var p=Text(body,13,soft);p.LineHeight=19;p.Margin=new Thickness(0,4,4,15);info.Children.Add(p);
        }
        var list=new StackPanel();
        var scroll=new ScrollViewer { Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        var choices=new List<(HuntMod Mod,CheckBox Box,TextBox Group)>();
        if(h!=null && !h.Outside)
        {
            var meter=new Grid{Height=5,Margin=new Thickness(0,2,0,12),Background=Paint("#343231")};
            meter.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(h.Pool.Length,GridUnitType.Star)});
            meter.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(items.Length-h.Pool.Length,GridUnitType.Star)});
            meter.Children.Add(new Border{Background=yellow,CornerRadius=new CornerRadius(2)});
            Dock(left,Text(L("Noch im Fokus   ","Still in focus   ","仍在排查   ")+h.Pool.Length+" / "+items.Length,12,soft));
            Dock(left,meter);
        }
        var caption=Text(setup?L("Mod-Auswahl","Mod selection","选择模组"):done?L("Ergebnis","Result","结果"):L("Testaufstellung","Test configuration","测试配置"),19,ink,true);
        caption.Margin=new Thickness(0,0,0,6);Dock(left,caption);
        if(setup)
        {
            var tools=new WrapPanel { Margin=new Thickness(0,8,0,5) };
            tools.Children.Add(Button(L("Alle","All","全部"),()=>choices.ForEach(c=>c.Box.IsChecked=true)));
            tools.Children.Add(Button(L("Keine","None","清空"),()=>choices.ForEach(c=>c.Box.IsChecked=false)));
            var filter=new TextBox{Width=156,Height=32,ToolTip=L("Mods filtern","Filter mods","筛选模组")};
            filter.TextChanged+=(_,_)=>{for(int j=0;j<choices.Count;j++)list.Children[j].Visibility=choices[j].Mod.Name.Contains(filter.Text,StringComparison.OrdinalIgnoreCase)?Visibility.Visible:Visibility.Collapsed;};
            tools.Children.Add(Text(L("  Suche   ","  Search   ","  搜索   "),12,soft));tools.Children.Add(filter);
            Dock(left,tools);
            var labels=new DockPanel{Margin=new Thickness(0,4,0,6)};
            var groupHeader=Text(L("Gruppe","Group","分组"),12,copper,true);
            groupHeader.Width=72;
            Dock(labels,groupHeader,System.Windows.Controls.Dock.Right);
            labels.Children.Add(Text(L("Zuletzt geänderte Ordner zuerst","Newest folders first","按文件夹修改时间排序"),12,soft));
            Dock(left,labels);
            Note(L("01   Fehler nachstellen","01   Reproduce the issue","01   重现问题"),L("Starte nur mit einem reproduzierbaren Fehler. Der erste Lauf schaltet alle ausgewählten Mod-Ordner aus. Danach grenzt du den Fehler mit Ja oder Nein ein.","Start with a repeatable issue. The first run disables all selected mod folders. Answer yes or no after each test.","仅测试可重现的问题。首轮禁用所有选中目录，之后每次回答是否仍出现问题。"));
            Note(L("02   Abhängigkeiten","02   Dependencies","02   依赖关系"),L("Gib zusammengehörigen Mods dieselbe Gruppennummer. Lass benötigte Grundlagen aktiv, indem du sie abwählst. Paketordner bleiben zusammen.","Give related mods the same group number. Uncheck required frameworks to keep them active. Package folders stay together.","给依赖项填写相同组号，取消勾选需始终启用的基础模组。包内目录保持一组。"));
            Note(L("03   Sicherung vor dem Start","03   Backup before testing","03   测试前备份"),L("mods.settings und lokale Spielstände werden einmal gesichert. Nutze einen Testspielstand und speichere nicht über deinen Fortschritt.","Backs up mods.settings and local saves once. Use a test save and avoid overwriting progress.","备份 mods.settings 和本地存档一次。请用测试存档，避免覆盖进度。"),green);
        }
        left.Children.Add(scroll);
        var start=Button(L("Sichern & Test beginnen","Back up & start","备份并开始"),()=>{
            var selected=choices.Where(c=>c.Box.IsChecked==true).GroupBy(c=>c.Group.Text.Trim()==""?"#"+choices.IndexOf(c):"g"+c.Group.Text.Trim())
                .Select(g=>new HuntMod(string.Join(" + ",g.Select(c=>c.Mod.Name)),g.SelectMany(c=>c.Mod.Folders).ToArray(),g.Max(c=>c.Mod.Changed))).ToArray();
            if(selected.Length>0) Step(()=>engine.StartHunt(selected));
        },true);
        void Count(){int n=choices.Count(c=>c.Box.IsChecked==true);number.Text=n.ToString();start.IsEnabled=n>0;}
        for(int i=0;i<items.Length;i++)
        {
            var m=items[i];
            if(done) continue;
            var line=new DockPanel { Background= i%2==0?Paint("#202122"):Paint("#18191A"), Margin=new Thickness(0,2,2,0), MinHeight=41, ToolTip=string.Join("\n",m.Folders) };
            if(setup)
            {
                var box=new CheckBox { Style=(Style)Resources["ModStatusCheckBox"], IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,10,0) };
                var group=new TextBox{Width=54,MaxLength=6,Margin=new Thickness(6,4,5,4),Padding=new Thickness(4),ToolTip=L("Gemeinsame Gruppe","Shared group","分组")};
                choices.Add((m,box,group));
                box.Checked+=(_,_)=>Count();box.Unchecked+=(_,_)=>Count();
                Dock(line,box,System.Windows.Controls.Dock.Left);Dock(line,group,System.Windows.Controls.Dock.Right);
            }
            else if(!done)
            {
                bool on=h!.Active.Contains(i);
                var tag=Text(on?T("Aktiv"):T("Inaktiv"),12,on?green:soft);
                tag.Margin=new Thickness(6,0,9,0);Dock(line,tag,System.Windows.Controls.Dock.Right);
            }
            var name=Text(m.Name,13,done?copper:ink,true);name.Margin=new Thickness(7,5,2,5);
            line.Children.Add(name);list.Children.Add(line);
        }
        if(setup)
        {
            Count();
            if(Directory.Exists(engine.HuntRoot))
                buttons.Children.Add(Button(L("Sicherungen","Backups","备份"),()=>Process.Start(new ProcessStartInfo(engine.HuntRoot){UseShellExecute=true})));
            if(items.Length==0)list.Children.Add(Text(L("Keine aktiven Mod-Ordner gefunden.","No active mod folders found.","未找到启用的模组目录。")));
            buttons.Children.Add(Button(T("Abbrechen"),window.Close));buttons.Children.Add(start);
        }
        else
        {
            var session=h!;
            void ActionStep(string action)=>Step(()=>engine.Advance(session,action));
            buttons.Children.Add(Button(done||paused?L("Beenden","Finish","结束"):L("Wiederherstellen & beenden","Restore & finish","恢复并结束"),()=>{
                var external=done||paused ? null : engine.ExternalSettings(session);
                if(external==null||MessageBox.Show(window,L("mods.settings wurde extern geändert. Externe Fassung sichern und den ursprünglichen Stand wiederherstellen?","External changes detected. Save the external copy and restore the original?","检测到外部修改，备份后恢复原配置？"),Senses,MessageBoxButton.YesNo)==MessageBoxResult.Yes)Step(()=>engine.Advance(session,"end",external));
            }));
            if(done)
            {
                if(session.Outside)
                {
                    number.Text="—";
                    list.Children.Add(Text(L("Der Fehler tritt auch ohne die ausgewählten Mods auf.","The issue persists without the selection.","禁用选中的模组后问题仍存在。"),16,copper));
                }
                Note(L("Befund","Findings","结果"),session.Outside?L("Prüfe verbleibende Mods, zusammengeführte Skripte und Spieldateien.","Check remaining mods, merged scripts and game files.","请检查剩余模组、合并脚本和游戏文件。"):
                    L("Verdacht nach deinen Antworten. Bestätige das Ergebnis mit einem Gegenversuch. Mehrere Einträge können auf einen Konflikt hinweisen.","Suspects based on your answers. Confirm with a separate test. Multiple entries may indicate a conflict.","根据回答推测，请另行复测。多个条目可能冲突。"));
                foreach(var idx in session.Outside?Array.Empty<int>():session.Pool)
                {
                var suspects=mods.Where(m=>m.Folders.Intersect(items[idx].Folders,StringComparer.OrdinalIgnoreCase).Any()).ToArray();
                if(suspects.Length==0) list.Children.Add(Text(items[idx].Name,15,copper));
                foreach(var mod in suspects)
                {
                    var address=NexusAddress(mod);
                    var id=address?.Segments[3].TrimEnd('/');
                    var version=OnlineFile(mod,id)?.Version;
                    var row=new WrapPanel{Margin=new Thickness(0,8,0,4)};
                    var entry=new StackPanel();
                    entry.Children.Add(Text(mod.DisplayName,17,copper,true));
                    entry.Children.Add(Text(T("Installiert: {0}",mod.VersionText)+(version==null?"":"   ·   Nexus "+version),13,soft));
                    if(address!=null)row.Children.Add(Button("Nexus ↗",()=>OpenNexusPage(address.AbsoluteUri)));
                    if(mod.CanToggle && mod.Enabled)row.Children.Add(Button(T("Deaktivieren"),()=>{
                        engine.Advance(session,"end");window.Close();Refresh();
                        var live=mods.FirstOrDefault(x=>x.Receipt==mod.Receipt && x.ExistingKey==mod.ExistingKey && x.Name==mod.Name);
                        if(live?.Enabled==true)ToggleMod(live);
                    }));
                    entry.Children.Add(row);list.Children.Add(Card(entry,new Thickness(0,8,6,0)));
                }
                }
            }
            else if(paused)
            {
                Note(L("Pause","Paused","暂停"),L("Die Liste zeigt den nächsten Test. Deine ursprüngliche Auswahl ist derzeit aktiv.","The list shows the next test. Your original setup is active now.","列表显示下一次测试，当前已恢复原配置。"));
                buttons.Children.Add(Button(L("Fortsetzen","Resume","继续"),()=>ActionStep("resume"),true));
            }
            else
            {
                Note(L("Tritt derselbe Fehler auf?","Does the same issue occur?","同样的问题是否仍出现？"),L("Starte das Spiel und wiederhole dieselbe Situation. Beende das Spiel, bevor du antwortest. Bei einem neuen Fehler pausiere und prüfe die Abhängigkeiten.","Repeat the same situation. Close the game before answering. If a different error occurs, pause and check dependencies.","重现同一场景，退出游戏后回答。出现新错误时请暂停并检查依赖。"));
                buttons.Children.Add(Button(L("Pause","Pause","暂停"),()=>ActionStep("pause")));
                buttons.Children.Add(Button(T("Spiel starten"),()=>{if(!engine.Hunting || engine.HuntChanged(session))throw new IOException("mods.settings geändert");Launch(engine.Where.Exe);},true));
                buttons.Children.Add(Button(L("Ja, Fehler bleibt","Yes, still occurs","问题仍在"),()=>ActionStep("yes")));
                buttons.Children.Add(Button(L("Nein, Fehler weg","No, resolved","问题消失"),()=>ActionStep("no")));
                Note(L("Sitzung gespeichert","Session saved","会话已保存"),L("Schließen behält den Test aktiv. „Pause“ stellt deine Einstellungen bis zur Fortsetzung wieder her.","Closing leaves the test active. Pause restores your settings until you resume.","关闭后仍保留测试配置。暂停会恢复原设置。"),green);
            }
            var folder=Path.Combine(engine.HuntRoot,Path.GetFileName(session.Backup));
            info.Children.Add(Text(File.Exists(Path.Combine(folder,"gamesaves.zip"))?
                L("Lokale Spielstände gesichert","Local saves backed up","本地存档已备份"):
                L("Kein lokaler Spielstandordner gefunden","Local save folder not found","未找到本地存档目录"),12,soft));
            info.Children.Add(Button(L("Sicherung öffnen","Open backup","打开备份"),()=>Process.Start(new ProcessStartInfo(folder){UseShellExecute=true})));
            if(session.History.Length>0)
            {
                if(!paused) info.Children.Add(Button(L("Letzte Antwort zurücknehmen","Undo last answer","撤销上次回答"),()=>ActionStep("back")));
                var history=Text(L("TESTVERLAUF","HISTORY","测试记录"),11,copper,true);
                history.Margin=new Thickness(0,12,0,6);info.Children.Add(history);
                for(int j=session.History.Length-1;j>=0;j--)
                {
                    var entry=session.History[j];
                    var label=Text($"{j+1:00}     {entry.Active.Length} / {items.Length}     "+(entry.Failed?L("Fehler bleibt","Still occurs","仍有问题"):L("Fehler weg","Resolved","已消失")),13,entry.Failed?copper:green);
                    label.FontFamily=new FontFamily("Consolas");label.Margin=new Thickness(0,2,0,3);label.ToolTip=string.Join("\n",entry.Active.Select(x=>items[x].Name));info.Children.Add(label);
                }
            }
        }
        var warning=Text(L("Nur Mod-Ordner über mods.settings. DLLs, DLCs, mod.io und MergedFiles bleiben unverändert. Bestehende Script-Merges können das Ergebnis beeinflussen. Während der Tests keine neuen Merges erstellen.","Only mod folders via mods.settings. DLLs, DLCs, mod.io and MergedFiles stay unchanged. Existing merges may affect results. Do not merge during tests.","只通过 mods.settings 控制模组目录。DLL、DLC、mod.io 和 MergedFiles 保持原状。现有合并可能影响结果，测试时请勿重新合并。"),12,soft);
        warning.Margin=new Thickness(0,12,0,0);info.Children.Add(warning);
        return root;
    }
}

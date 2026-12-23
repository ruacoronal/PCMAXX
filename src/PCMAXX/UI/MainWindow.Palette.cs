using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PCMAXX
{
    // Klavye kısayolları ve Ctrl+K ile açılan hızlı komut penceresi
    public sealed partial class MainWindow
    {
        private sealed class Command
        {
            public string Name { get; set; }
            public string Hint { get; set; }        // Sağda yazan kısayol ya da tür
            public ImageSource Icon { get; set; }
            public string Words = "";               // Adında geçmeyen ama aranabilecek sözcükler
            public Func<bool> Available = () => true;
            public Action Run;
        }

        private List<Command> commands;

        private void InitializePalette()
        {
            RadioButton[] order = { NavHome, NavUpdates, NavProblems, NavDrivers, NavBackup, NavCleaner, NavApps, NavDisk, NavPerformance };
            string[] words = { Lang.T("ana sayfa"), Lang.T("driver güncelle"), Lang.T("onar hata aygıt"), Lang.T("driver"), Lang.T("kopyala geri yükle format"), Lang.T("temizle çöp önbellek"), Lang.T("program kaldır sil uygulama"), Lang.T("klasör boyut yer"), Lang.T("hız başlangıç pil güç") };
            commands = order.Select((nav, i) => Page(nav, "Ctrl+" + (i + 1), words[i])).ToList();
            commands.Add(Page(NavSystem, Lang.T("Sayfa"), Lang.T("donanım işlemci anakart bios bellek ram ekran seri")));
            commands.Add(Page(NavNetwork, Lang.T("Sayfa"), Lang.T("internet bağlantı wifi")));
            commands.Add(Page(NavHistory, Lang.T("Sayfa"), Lang.T("kayıt işlemler")));
            commands.Add(Page(NavSettings, Lang.T("Sayfa"), Lang.T("tema renk tercih")));
            Add(Lang.T("Hızlı tarama"), "F5", "quick", Lang.T("tara sürücü"), () => !busy, async () => await Scan(false));
            Add(Lang.T("Detaylı tarama"), "Ctrl+F5", "full", Lang.T("tara hepsi bütün"), () => !busy, async () => await Scan(true));
            Add(Lang.T("Gereksiz dosyaları göster"), Lang.T("Temizleyici"), "broom", Lang.T("temp önbellek çerez tarayıcı"), null, () => OpenCleaner(TabJunk));
            Add(Lang.T("Kopuk cihazları ve eski sürücüleri göster"), Lang.T("Temizleyici"), "drivers", Lang.T("hayalet paket"), null, () => OpenCleaner(TabDevices));
            Add(Lang.T("Büyük dosyaları göster"), Lang.T("Temizleyici"), "document", Lang.T("yer disk"), () => !tools.OtherAccount, () => OpenCleaner(TabLarge));
            Add(Lang.T("Yinelenen dosyaları göster"), Lang.T("Temizleyici"), "duplicate", Lang.T("kopya aynı çift"), () => !tools.OtherAccount, () => OpenCleaner(TabDuplicates));
            Add(Lang.T("Varsayılan uygulamaları göster"), Lang.T("Uygulamalar"), "apps", Lang.T("tarayıcı pdf aç dosya türü"), () => !tools.OtherAccount, () => { NavApps.IsChecked = true; TabDefaults.IsChecked = true; });
            Add(Lang.T("Disk sağlığını göster"), Lang.T("Sistem bilgisi"), "storage", Lang.T("smart sıcaklık ömür hız testi ssd"), null, () => { NavSystem.IsChecked = true; TabDisks.IsChecked = true; });
            Add(Lang.T("İnternet hızını ölç"), Lang.T("Ağ"), "quick", Lang.T("speedtest indirme yükleme ping"), null, () => { NavNetwork.IsChecked = true; TabInternet.IsChecked = true; });
            Add(Lang.T("Bağlantı sorununu çöz"), Lang.T("Ağ"), "repair", Lang.T("internet yok onar wifi kopuyor"), null, () => { NavNetwork.IsChecked = true; TabTest.IsChecked = true; });
            Add(Lang.T("Bildirim ayarlarını aç"), Lang.T("Ayarlar"), "schedule", Lang.T("otomatik tarama saat zamanla"), null, () => { NavSettings.IsChecked = true; NoticeChoices.BringIntoView(); });
            Add(Lang.T("DNS sunucularını karşılaştır"), Lang.T("Ağ"), "globe", Lang.T("hız gecikme"), null, () => { NavNetwork.IsChecked = true; TabDns.IsChecked = true; });
            Add(Lang.T("Açık bağlantıları göster"), Lang.T("Ağ"), "network", Lang.T("program adres port"), null, () => { NavNetwork.IsChecked = true; TabConnections.IsChecked = true; });
            Add(Lang.T("Çökme geçmişini göster"), Lang.T("Geçmiş"), "bug", Lang.T("mavi ekran kapanma hata minidump"), null, () => { NavHistory.IsChecked = true; TabCrashes.IsChecked = true; });
            Add(Lang.T("Sürücü değişikliklerini göster"), Lang.T("Geçmiş"), "drivers", Lang.T("zaman çizelgesi sürüm"), null, () => { NavHistory.IsChecked = true; TabTimeline.IsChecked = true; });
            Add(Lang.T("Başlangıç görevlerini ve hizmetleri göster"), Lang.T("Performans"), "schedule", Lang.T("açılış servis zamanlanmış"), null, () => { NavPerformance.IsChecked = true; TabStartTasks.IsChecked = true; });
            Add(Lang.T("Programları güncelle"), Lang.T("Uygulamalar"), "sync", Lang.T("winget yeni sürüm yükselt uygulama"), null, OpenAppUpdates);
            Add(Lang.T("PCMAXX kurulumu"), Lang.T("Ayarlar"), "install", Lang.T("setup kısayol masaüstü"), null, ShowSetup);
            Add(Lang.T("Sürücülerde ara"), "Ctrl+F", "search", Lang.T("bul driver"), null, SearchDrivers);
            Add(Lang.T("Sürücü raporu kaydet"), Lang.T("İşlem"), "document", Lang.T("html liste"), () => !busy && scanned, async () => await SaveReport());
            Add(Lang.T("Koyu temaya geç"), Lang.T("Görünüm"), "settings", Lang.T("gece karanlık"), () => !Theme.Dark, () => ChooseTheme(ThemeChoice.Dark));
            Add(Lang.T("Açık temaya geç"), Lang.T("Görünüm"), "settings", Lang.T("gündüz beyaz"), () => Theme.Dark, () => ChooseTheme(ThemeChoice.Light));
            Add(Lang.T("Aygıt Yöneticisi'ni aç"), "Windows", "component", Lang.T("cihaz devmgmt"), null, () => Start("mmc.exe", "devmgmt.msc"));
            Add(Lang.T("Sistem Geri Yükleme'yi aç"), "Windows", "restore", Lang.T("nokta geri al"), null, () => Start("rstrui.exe", ""));
            Add(Lang.T("Bilgisayarı yeniden başlat"), "Windows", "sync", Lang.T("kapat reboot"), () => !busy, async () => await Restart());

            PaletteButton.Click += delegate { OpenPalette(); };
            PaletteBox.TextChanged += delegate { FilterPalette(); };
            PaletteList.PreviewMouseLeftButtonUp += (sender, e) =>
            {
                FrameworkElement source = e.OriginalSource as FrameworkElement;
                if (source != null && source.DataContext is Command) RunCommand((Command)source.DataContext);
            };
            Palette.MouseLeftButtonDown += (sender, e) => { if (e.OriginalSource == Palette) ClosePalette(); };
            PreviewKeyDown += OnShortcut;
        }

        private Command Page(RadioButton nav, string hint, string words)
        {
            Panel content = (Panel)nav.Content;
            return new Command
            {
                Name = content.Children.OfType<TextBlock>().Last().Text,
                Hint = hint,
                Icon = ((Image)content.Children[0]).Source,
                Words = words,
                Run = () => nav.IsChecked = true
            };
        }

        private void Add(string name, string hint, string icon, string words, Func<bool> available, Action run)
        {
            commands.Add(new Command { Name = name, Hint = hint, Icon = Icons.Get(icon), Words = words, Available = available ?? (() => true), Run = run });
        }

        private void ChooseTheme(ThemeChoice theme)
        {
            settings.Theme = theme;
            ApplyTheme(true);
            SaveSettings();
            ShowSettings();
        }

        private void SearchDrivers()
        {
            NavDrivers.IsChecked = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { SearchBox.Focus(); SearchBox.SelectAll(); }));
        }

        private void ShowSetup()
        {
            NavSettings.IsChecked = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { InstallPanel.BringIntoView(); InstallSection.BringIntoView(); }));
        }

        private void OpenPalette()
        {
            if (dialogResult != null) return;
            Palette.Visibility = Visibility.Visible;
            PaletteBox.Text = "";
            FilterPalette();
            Motion.Enter(PaletteFrame);
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { PaletteBox.Focus(); }));
        }

        private void ClosePalette()
        {
            Palette.Visibility = Visibility.Collapsed;
        }

        // Yazılan her sözcük adda ya da anahtar sözcüklerde geçmelidir. Adı öyle başlayanlar öne gelir.
        private void FilterPalette()
        {
            string text = PaletteBox.Text.Trim();
            string[] parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<Command> found = commands.Where(c => c.Available() && parts.All(p => Contains(c.Name + " " + c.Words, p)))
                .OrderBy(c => text != "" && c.Name.StartsWith(text, true, Lang.Culture) ? 0 : parts.All(p => Contains(c.Name, p)) ? 1 : 2).ToList();
            PaletteList.ItemsSource = found;
            PaletteList.SelectedIndex = found.Count > 0 ? 0 : -1;
            PaletteEmpty.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (found.Count > 0) PaletteList.ScrollIntoView(found[0]);
        }

        private void RunCommand(Command command)
        {
            ClosePalette();
            command.Run();
        }

        private void OnShortcut(object sender, KeyEventArgs e)
        {
            bool control = Keyboard.Modifiers == ModifierKeys.Control, plain = Keyboard.Modifiers == ModifierKeys.None;
            e.Handled = true;
            if (dialogResult != null)
            {
                if (e.Key == Key.Escape) CloseDialog(false); else e.Handled = false;
            }
            else if (control && e.Key == Key.K)
            {
                if (Palette.IsVisible) ClosePalette(); else OpenPalette();
            }
            else if (Palette.IsVisible) e.Handled = OnPaletteKey(e.Key);
            else if (plain && e.Key == Key.F5) RunIfAvailable(Lang.T("Hızlı tarama"));
            else if (control && e.Key == Key.F5) RunIfAvailable(Lang.T("Detaylı tarama"));
            else if (control && e.Key == Key.F && NavApps.IsChecked == true) { AppSearch.Focus(); AppSearch.SelectAll(); }
            else if (control && e.Key == Key.F) SearchDrivers();
            else if (control && e.Key >= Key.D1 && e.Key <= Key.D9) commands[e.Key - Key.D1].Run();
            else if (plain && e.Key == Key.Escape && DriverPanel.IsVisible) CloseDriver();
            else e.Handled = false;
        }

        private void RunIfAvailable(string name)
        {
            Command command = commands.First(c => c.Name == name);
            if (command.Available()) command.Run();
        }

        private bool OnPaletteKey(Key key)
        {
            int count = PaletteList.Items.Count;
            if (key == Key.Escape) ClosePalette();
            else if (key == Key.Enter && PaletteList.SelectedItem != null) RunCommand((Command)PaletteList.SelectedItem);
            else if ((key == Key.Down || key == Key.Up) && count > 0)
            {
                PaletteList.SelectedIndex = (PaletteList.SelectedIndex + (key == Key.Down ? 1 : count - 1)) % count;
                PaletteList.ScrollIntoView(PaletteList.SelectedItem);
            }
            else return key == Key.Tab;    // Odak aramada kalır
            return true;
        }
    }
}

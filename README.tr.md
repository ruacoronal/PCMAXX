<p align="center"><img src="docs/logo.png" width="96" alt=""></p>
<h1 align="center">PCMAXX</h1>
<p align="center">Windows için sürücü güncelleme, temizlik ve bakım programı.<br><a href="README.md">English</a></p>

![Genel bakış](docs/tr/genel-bakis.png)

## Neler yapar

| | |
|---|---|
| **Güncellemeler** | Sürücüleri Windows Update'ten bulur ve kurar. Önce geri yükleme noktası oluşturur, isterseniz eski sürücüyü de yedekler. İstemediğiniz sürümü atlayabilirsiniz. |
| **Sorun giderici** | Çalışmayan cihazları nedeniyle gösterir ve onarmayı dener. Ses, internet, Bluetooth, yazıcı ve Windows Update için hızlı onarım sunar. |
| **Kurulu sürücüler** | Sürücüyü geri alır, yedekler, cihazı yeniden başlatır ya da devre dışı bırakır. HTML rapor kaydeder. |
| **Yedekleme** | Üçüncü taraf sürücülerin hepsini bir klasöre kopyalar ve oradan geri yükler. Ayarlar'da seçili yedek klasöründeki yedekleri listeler; başka yerdekiler klasörü seçilerek yüklenir. |
| **Temizleyici** | Tarayıcı ve Windows artıklarını, kopuk cihazları, eski sürücü paketlerini, büyük ve yinelenen dosyaları temizler. |
| **Uygulamalar** | Kurulu programların yeni sürümlerini Microsoft'un winget aracıyla bulur ve seçtiklerinizi günceller. Programları boyuta ve tarihe göre sıralar, kendi kaldırıcılarıyla kaldırır. Ardından geride kalmış olabilecek klasörleri gösterir. Bağlantı ve dosyalarınızı hangi uygulamanın açtığını gösterir, değiştirmek için Windows Ayarları'nın ilgili sayfasını açar. |
| **Disk analizi** | Hangi klasörün ne kadar yer kapladığını harita ve liste olarak gösterir. |
| **Performans** | Canlı işlemci, bellek ve ağ grafikleri, pil ve disk sağlığı, güç modu. Başlangıç programları, zamanlanmış görevler ve başka yayıncıların hizmetleri kapatılıp yeniden açılabilir. |
| **Sistem bilgisi** | İşlemci, anakart, BIOS, bellek modülleri ve boş yuvalar, ekran kartı, ekranlar ve diskler. Disklerin sıcaklığı, kalan ömrü ve isteğe bağlı hız testi. Kopyalanabilir ya da HTML olarak kaydedilebilir; seri numaraları istenmedikçe gizlidir. |
| **Ağ** | Yönlendiriciyi, interneti, DNS'i ve web sitelerini ayrı ayrı dener, internet hızını ölçer, DNS sunucularını karşılaştırır, hangi programın nereye bağlı olduğunu gösterir. Bozulan bağlantıyı adım adım düzeltmeyi dener. |
| **Geçmiş** | Yapılan işlemler, hangi sürücünün ne zaman hangi sürüme geçtiği, mavi ekranlar ve çökmeler sade açıklamalarıyla. |

**Hızlı tarama** yalnızca sürücülere bakar, **detaylı tarama** bütün konuları denetler. `Ctrl+K` ile bütün sayfa ve işlemler aranabilir. **Zamanlanmış tarama** sabah, öğlen ya da akşam bilgisayara bakar ve sonucu bildirir; kurulumda ya da Ayarlar'da seçilir. Kapalı gelen **haftalık bakım**, sürücüleri tarar ve yalnızca seçtiğiniz zararsız bölümleri temizler. Sürücü kurmaz, pilde ve tam ekranda çalışmaz.

| | |
|---|---|
| ![Disk analizi](docs/tr/disk.png) | ![Yinelenen dosyalar](docs/tr/yinelenenler.png) |
| ![Sistem bilgisi](docs/tr/sistem.png) | ![Çökme geçmişi](docs/tr/cokmeler.png) |
| ![Bildirim](docs/tr/bildirim.png) | ![İnternet hızı](docs/tr/ag-hiz.png) |
| ![Uygulamalar](docs/tr/apps.png) | ![Koyu tema](docs/tr/koyu-performance.png) |

## Gereksinimler

- Windows 10 (1903) ya da Windows 11, 64 bit
- Cihaz onarma, devre dışı bırakma ve silme için Windows 10 sürüm 2004 ya da daha yenisi
- .NET Framework 4.8 (bu Windows sürümlerinde yüklü gelir)
- Türkçe ve İngilizce. Dil Windows'a göre seçilir: Türkçeyse Türkçe, başka bir dilse İngilizce. Ayarlar'dan da değiştirilebilir.
- Sürücü ve cihazları kurmak, geri yüklemek, onarmak ve kaldırmak, zamanlanmış görev ve hizmetleri kapatıp açmak için yönetici izni. İzin verilmezse bu işlemler kapalı kalır; tarama, kendi artık dosyalarınızı silme, dosya ve yedekleri Geri Dönüşüm Kutusu'na taşıma ve başka programların kaldırıcısını açma çalışır.

`PCMAXX.exe` kurulmadan çalışır. `PCMAXX-Setup.exe` aynı dosyadır: adı sayesinde kurulum penceresiyle açılır, PCMAXX'i Program Files'a kurar, Başlat menüsüne ve Windows'un program listesine ekler. İkisi de dijital olarak imzalı olmadığı için Windows SmartScreen uyarı gösterebilir.

Pencere açmadan kurmak ve kaldırmak için yönetici olarak:

```powershell
Start-Process .\PCMAXX-Setup.exe "/kur /sessiz" -Wait -PassThru
Start-Process "$env:ProgramFiles\PCMAXX\PCMAXX.exe" "/kaldir /sessiz" -Wait -PassThru
```

Kaldırırken `/ayarlarisil` eklenirse ayarlar da silinir. Bu yalnızca oturumu açan kullanıcının kendi hesabıyla olur; SYSTEM gibi başka bir hesapla hiçbir şey kaldırılmaz ve 1625 döner. Çıkış kodları: 0 tamam, 740 yönetici izni gerekli, 1618 PCMAXX açık: kaldırırken bu oturumdaki herhangi bir kopya (kurulmadan açılan da) ve başka oturumlardaki kurulu kopya, kurarken kurulu kopya (arka plan taraması kendiliğinden kapatılır, sayılmaz), 1625 kullanıcının ayarlarına ulaşılamıyor, 1638 daha yenisi kurulu, 1603 hata.

## Güvenlik ve gizlilik

- Sürücüler yalnızca Windows Update'ten gelir. Programın kendi sunucusu yoktur ve kullanım verisi toplamaz.
- Program güncellemeleri Microsoft'un winget aracını kullanır. O sekmeyi açtığınızda ya da detaylı tarama yaptığınızda winget sürüm listesini Microsoft'tan okur; güncellerken kurulum dosyasını listedeki yapımcı adresinden indirir ve kurmadan önce denetler. Bunun için winget (Microsoft Store'daki "Uygulama Yükleyicisi") gerekir. PCMAXX bir programın eski sürümüne dönemez. Kurulum adımı yalnızca sahte kurulumlarla denendi; önce tek bir programla başlayın.
- Yeni PCMAXX sürümüne ancak "PCMAXX'i güncel tut" açıksa ya da düğmeye basarsanız bakar. O zaman GitHub'daki son sürümü okur. Onaylarsanız dosyayı GitHub'dan indirir, GitHub'ın bildirdiği SHA-256 değeriyle karşılaştırır ve kendini yeniler. Bu, bozulan ve değiştirilen indirmelere karşı korur; GitHub hesabını ele geçiren birine karşı korumaz.
- Ağ sayfası yalnızca siz bir test başlatınca istek gönderir: yönlendiricinize, DNS sunucularınıza, 1.1.1.1 ya da 8.8.8.8 adresine, Microsoft'un bağlantı denetimi sayfasına; karşılaştırmada ayrıca Cloudflare, Google, Quad9 ve OpenDNS sunucularına; hız testinde Cloudflare ile en çok 400 MB rastgele veri alınıp verilir.
- Zamanlanmış tarama yalnızca okur, hiçbir şey kurmaz. Yeni sürümleri Windows Update'e, winget'e ve açtıysanız GitHub'a sorar. Bildirim penceresini PCMAXX çizer; bu yüzden Windows'un "Rahatsız etmeyin" ayarı onu gizlemez. Yerine "Bugün sustur"u ya da Ayarlar'ı kullanın.
- Çökmelerin nedenleri kesin değildir, Windows'un yazdıklarına dayanan olasılıklardır.
- Silmeden önce onay ister; açtıysanız haftalık bakım bunun dışındadır. Büyük ve yinelenen dosyalar Geri Dönüşüm Kutusu'na gider, her yinelenen dosyadan en az bir kopya bırakılır.
- Kaldırılan programdan kalan klasörler adlarından bulunur, başka bir programın kayıt defteri girdisinin gösterdiği klasörler listelenmez. İki tür program böyle tanınamaz: klasörünü bildirmeyen MSI programları ve kayıt bırakmayan taşınabilir programlar. **Taşımadan önce klasörün içine bakın.** Hiçbiri seçili gelmez, seçtikleriniz Geri Dönüşüm Kutusu'na gider.
- **Temizleyicinin öbür bölümleri kalıcı olarak siler.** Çerezler, geçmiş ve Geri Dönüşüm Kutusu bu yüzden seçili gelmez.
- Kayıtlı parolalara dokunmaz, klasör bağlantılarını izlemez, açık tarayıcının dosyalarını silmez.
- Kayıt defteri temizliği ve "RAM hızlandırma" yoktur. İkisinin de ölçülebilir bir yararı olmaz.
- Ayarlar ve işlem geçmişi `%LOCALAPPDATA%\PCMAXX\ayarlar.xml` dosyasında, çalıştırılan komutların kaydı yanındaki `kayit.txt` dosyasında, taramalarda görülen sürücü sürümleri `suruculer.xml` dosyasında durur. Hiçbiri bilgisayardan çıkmaz.
- Kapattığınız hizmetin eski başlangıç türü kayıt defterinde `HKLM\SOFTWARE\PCMAXX.KapatilanHizmetler` altında saklanır. PCMAXX kaldırılınca da orada kalır; eski hallerini istiyorsanız hizmetleri önce yeniden açın.

Sürücü değiştirmek her zaman bir miktar risk taşır. Geri yükleme noktası seçeneğini açık bırakın ve önemli dosyalarınızı ayrıca yedekleyin.

## Derleme

```powershell
.\build.ps1
```

Bu komut programı derler, testleri çalıştırır ve kök klasöre `PCMAXX.exe` ile `PCMAXX-Setup.exe` koyar. Visual Studio varsa onun MSBuild'i, yoksa Windows'la gelen derleyici kullanılır. Ek paket indirilmez. Visual Studio'da `PCMAXX.sln` dosyasını açabilirsiniz.

Betik çalıştırma kapalıysa: `powershell -ExecutionPolicy Bypass -File build.ps1`

## Klasörler

```
src/PCMAXX/
  Models/      Listelerde gösterilen veriler
  Services/    Windows ile konuşan kod; arayüzü bilmez
  UI/          Pencere, sayfalar, çizim denetimleri ve temalar
  Languages/   İngilizce çeviri (en.po)
  Assets/      Simgeler, 3D animasyonlar ve logonun yazı tipi
tests/PCMAXX.Tests/
  Fakes/       Hiçbir şeyi değiştirmeyen sahte hizmetler
  Services/    Hizmet testleri (yalnızca geçici klasörlerde çalışır)
  UI/          Gerçek pencereyi sahte hizmetlerle kullanan testler
```

Katkı kuralları [CONTRIBUTING.tr.md](CONTRIBUTING.tr.md), değişiklikler [CHANGELOG.tr.md](CHANGELOG.tr.md) dosyasında.

## Lisans

[MIT](LICENSE). Simge, animasyon ve yazı tipinin kaynakları: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

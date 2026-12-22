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
| **Yedekleme** | Üçüncü taraf sürücülerin hepsini bir klasöre kopyalar ve oradan geri yükler. |
| **Temizleyici** | Tarayıcı ve Windows artıklarını, kopuk cihazları, eski sürücü paketlerini, büyük ve yinelenen dosyaları temizler. |
| **Uygulamalar** | Kurulu programları boyuta ve tarihe göre sıralar, kendi kaldırıcılarıyla kaldırır. Bağlantı ve dosyalarınızı hangi uygulamanın açtığını gösterir, değiştirmek için Windows Ayarları'nın ilgili sayfasını açar. |
| **Disk analizi** | Hangi klasörün ne kadar yer kapladığını harita ve liste olarak gösterir. |
| **Performans** | Canlı işlemci, bellek ve ağ grafikleri, pil ve disk sağlığı, güç modu, başlangıç programları. |

**Hızlı tarama** yalnızca sürücülere bakar, **detaylı tarama** bütün konuları denetler. `Ctrl+K` ile bütün sayfa ve işlemler aranabilir.

| | |
|---|---|
| ![Disk analizi](docs/tr/disk.png) | ![Yinelenen dosyalar](docs/tr/yinelenenler.png) |
| ![Uygulamalar](docs/tr/apps.png) | ![Koyu tema](docs/tr/koyu-performance.png) |

## Gereksinimler

- Windows 10 (1903) ya da Windows 11, 64 bit
- .NET Framework 4.8 (bu Windows sürümlerinde yüklü gelir)
- Türkçe ve İngilizce. Dil Windows'a göre seçilir: Türkçeyse Türkçe, başka bir dilse İngilizce. Ayarlar'dan da değiştirilebilir.
- Kurma, silme ve onarma için yönetici izni. İzin verilmezse program yalnızca okuyan haliyle açılır.

`PCMAXX.exe` kurulmadan çalışır. `PCMAXX-Setup.exe` aynı dosyadır: adı sayesinde kurulum penceresiyle açılır, PCMAXX'i Program Files'a kurar, Başlat menüsüne ve Windows'un program listesine ekler. İkisi de dijital olarak imzalı olmadığı için Windows SmartScreen uyarı gösterebilir.

## Güvenlik ve gizlilik

- Sürücüler yalnızca Windows Update'ten gelir. Programın kendi sunucusu yoktur ve kullanım verisi toplamaz.
- Silmeden önce onay ister. Büyük ve yinelenen dosyalar Geri Dönüşüm Kutusu'na gider, her yinelenen dosyadan en az bir kopya bırakılır.
- **Temizleyicinin öbür bölümleri kalıcı olarak siler.** Çerezler, geçmiş ve Geri Dönüşüm Kutusu bu yüzden seçili gelmez.
- Kayıtlı parolalara dokunmaz, klasör bağlantılarını izlemez, açık tarayıcının dosyalarını silmez.
- Kayıt defteri temizliği ve "RAM hızlandırma" yoktur. İkisinin de ölçülebilir bir yararı olmaz.
- Ayarlar ve işlem geçmişi `%LOCALAPPDATA%\PCMAXX\ayarlar.xml` dosyasında durur.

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

Katkı kuralları [CONTRIBUTING.md](CONTRIBUTING.md), değişiklikler [CHANGELOG.md](CHANGELOG.md) dosyasında.

## Lisans

[MIT](LICENSE). Simge, animasyon ve yazı tipinin kaynakları: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

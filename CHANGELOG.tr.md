# Değişiklikler

[English](CHANGELOG.md)

Biçim [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/), sürüm numaraları [Semantic Versioning](https://semver.org/lang/tr/) kurallarına uyar.

## [6.6.0] - 2026-12-23

### Eklendi
- Seçtiğiniz saatlerde otomatik tarama: sabah, öğlen ve akşam. Nelere bakılacağını siz seçersiniz: yeni sürücüler, program güncellemeleri, çalışmayan cihazlar, disk sağlığı ve boş yer, çökmeler. Bildirim her taramada, yalnızca yenilik varsa ya da hiç gelmez; hangisini istediğinizi seçersiniz.
- PCMAXX'in kendi bildirim penceresi: bulunanlar, her biri için açılacak sayfa, "1 saat sonra" ve "Bugün sustur". Odağı almaz; oyun, film ya da sunu tam ekrandayken bekler.
- Bu seçenekler kurulumda sorulur, sonradan Ayarlar'dan değiştirilebilir. Ayarlar'da örnek bildirim de gösterilebilir.
- PCMAXX kendini güncelleyebiliyor: yeni sürümü GitHub'da bulur, indirir, GitHub'ın bildirdiği SHA-256 değeriyle denetler ve yeni sürümüyle yeniden açılır. Yeni sürüm açılamazsa eskisine döner. Sormadan kurmaz. Bu sürümden itibaren çalışır.
- Ağ sayfasında internet hız testi: indirme, yükleme ve gecikme.
- İnternet bağlantısı için "Sorunu çöz": DNS önbelleğini boşaltır, yeni adres ister, ağ kartlarını yeniden başlatır; her adımdan sonra bakar ve düzelince durur. "Ağı sıfırla" ayrı bir son çaredir.

### Düzeltildi
- Program güncellemeleri: okunamayan tek satır, ondan sonraki programları gizliyordu. Artık yalnızca o satır atlanıyor ve listenin eksik olduğu yazıyor.
- Program güncellemeleri: bir kurulum bilgisayarı yeniden başlatırken sıradaki başlatılmıyor. Uzun süren kurulumda yeniden başlatma önerilmiyor, bitince gerçek sonucu gösteriliyor.
- Program güncellemeleri: yalnızca size kurulu programlar yönetici olarak değil, sizin hesabınızla güncelleniyor. winget'in ayrıca seçilmesini istediği programlar seçili gelmiyor.
- winget yalnızca Windows'un korunan klasöründen ve geçerli Microsoft imzası varsa çalıştırılıyor.
- Programlara bakılamadığında genel bakış artık bakılmış gibi yazmıyor.

### Değişti
- Önceden açılmış otomatik tarama, siz Ayarlar'dan değiştirene kadar yine yalnızca öğlen sürücülere bakar ve yalnızca yenilik varsa bildirir.

## [6.5.0] - 2026-12-23

### Eklendi
- Uygulamalar sayfasında program güncellemeleri: kurulu programların yeni sürümlerini Microsoft'un winget aracıyla bulur ve seçtiklerinizi sırayla günceller. Güncellenemeyenlerin nedenini gösterir, süren kurulum bitince durdurulabilir. Kurulum dosyaları yapımcılarından iner ve winget kurmadan önce onları denetler. Kurulum adımı yalnızca sahte kurulumlarla denendi.
- Detaylı tarama programların yeni sürümlerine de bakar; genel bakışta kartı vardır.

## [6.4.1] - 2026-12-23

### Düzeltildi
- Kaldırılan programdan kalan klasörler: program doğrudan `D:\Oyunlar` gibi bir klasöre kurulmuşsa içindeki her şeyle birlikte o klasör önerilebiliyordu. Artık yalnızca adı programınkiyle eşleşen klasörler öneriliyor. Taşınmış Belgeler, Masaüstü ve İndirilenler gibi klasörler, yedek klasörü ve başka bir programın kayıt defteri girdisinin gösterdiği klasörler önerilmiyor.
- Liste açıkken program yeniden kurulursa klasörü yine taşınabiliyordu. Her klasör için taşımadan hemen önce yeniden bakılıyor.
- Windows Güvenlik Merkezi'ne kayıtlı bütün güvenlik yazılımları başlangıç listesinde kilitli. Zamanlanmış görev kapatılırken de onay isteniyor.
- Kapatılan hizmetin eski başlangıç türü, hizmet değişmeden önce diske yazdırılıyor.
- On dakika içinde art arda gelen çökmeler tek kayıt görünüyordu.
- Bir işlemden sonra sürücü listesinin yenilenmesi, son iki tarama arasındaki farkı siliyordu.
- Kurulumda otomatik tarama görevi taşınamazsa haftalık bakım görevi de eski yerde kalıyordu.

## [6.4.0] - 2026-12-23

### Eklendi
- Sistem bilgisi sayfası: bilgisayar, Windows, işlemci, anakart, BIOS, bellek modülleri ve boş yuvalar, ekran kartı, ekranlar, diskler. Kopyalanabilir ya da HTML olarak kaydedilebilir. Seri numaraları istenmedikçe ne ekranda ne kopyada görünür.
- Disk sağlığı: sıcaklık, kalan ömür, çalışma süresi, yazılan veri ve hatalar. İsteğe bağlı hız testi kendi 1 GB'lık geçici dosyasını kullanır, durdurulabilir ve dosyayı siler.
- Geçmiş sayfasında çökmeler: mavi ekranlar, beklenmedik kapanmalar ve sürücü çökmeleri, kodun sade açıklamasıyla. Şüpheli sürücü biliniyorsa ilgili aygıta geçilebilir.
- Geçmiş sayfasında sürücü değişiklikleri: hangi sürücü ne zaman hangi sürüme geçti ve son iki tarama arasında ne değişti.
- Başlangıç bölümünde zamanlanmış görevler ve başka yayıncıların hizmetleri. Kapatılan hizmet durdurulmaz, elle başlatmaya alınır ve eski haline döndürülebilir. Windows'un parçaları gösterilmez; güvenlik yazılımları ve yayıncısı bilinmeyen hizmetler kilitlidir.
- Ağ sayfası: adım adım bağlantı testi, DNS sunucularının hız karşılaştırması ve programların açık bağlantıları.
- Haftalık bakım. Kapalı gelir; sürücüleri tarar ve yalnızca seçilen zararsız bölümleri temizler. Sürücü kurmaz, pilde ve tam ekranda çalışmaz.
- Program kaldırıldıktan sonra geride kalmış olabilecek klasörler gösterilir. Hiçbiri seçili gelmez, seçilenler Geri Dönüşüm Kutusu'na gider.

### Değişti
- Başlangıç programları arasındaki güvenlik yazılımları artık kapatılamıyor.
- Kenar çubuğunun satırları biraz sıklaştı, bütün sayfalar kaydırmadan görünüyor.

## [6.3.0] - Ayrıca yayınlanmadı, 6.4.0 ile geldi

### Eklendi
- Yedekleme sayfasında eldeki yedeklerin listesi: yükleme, klasörü açma ve Geri Dönüşüm Kutusu'na taşıma.
- İsteğe bağlı yeni sürüm denetimi. Kapalı gelir, yalnızca GitHub'daki son sürüm numarasını okur.
- Pencere açmayan kurulum ve kaldırma (`/kur /sessiz`, `/kaldir /sessiz`). Kaldırırken ayarlar da silinebilir.
- Kayıt dosyası: çalıştırılan Windows komutları, sonuçları ve hatalar. Yalnızca bilgisayarda durur.
- Bir işlem yarıda kaldıysa sonraki açılışta bildirilir. İşlem sürerken bilgisayar kendiliğinden uykuya geçmez ve Windows'un kapanması durdurulur. Süresinde bitmeyen bir Windows komutu arkada sürüyorsa koruma o bitene kadar, en çok 30 dakika daha kalır. Kapağı kapatmak, güç düğmesine basmak ya da pilin bitmesi engellenemez. Başka programlar kaldırılırken bu koruma yoktur: işi PCMAXX değil, programın kendi kaldırıcısı yapar.
- Yüksek karşıtlık teması, ekran okuyucu için satırdaki öğeyi söyleyen düğme adları, monitöre göre ölçekleme.

### Değişti
- "Tümünü seç" ve sayılar artık aygıt yazılımını ve kurulu olandan eski sürücüleri kapsamıyor. Onayda sürücülerin adı yazıyor.
- Pille çalışırken aygıt yazılımı güncellenmiyor, yedekten yüklenmiyor ve geri alınmıyor. Fiş işlem başlamadan ya da indirme sırasında çekilirse de kurulmuyor. PCMAXX, bekleyen aygıt yazılımı varken bilgisayarı pille yeniden başlatmıyor; program kapanıp açılsa da bunu hatırlıyor. Windows'un kendi yeniden başlatma düğmesi engellenmiyor.
- Tamamlanan yedekler işaretleniyor. İşareti olmayan eski yedekler listede kalıyor ama doğrulanamadığı yazıyor; başka sürücü klasörleri ayrı gösteriliyor ve silinemiyor.
- Tarihler karar veremiyorsa sürüm numaraları karşılaştırılıyor, daha eski sürüm önerilmiyor.
- Kurulamayan sürücüler ve nedenleri geçmişe ve kayıt dosyasına yazılıyor.
- Güncellemeden sonra cihazın çalışıp çalışmadığına bakılıyor. Geri alınan sürüm yeniden önerilmiyor.
- Son 30 günde ya da bilinmeyen bir tarihte değiştirilmiş sürücü paketleri seçili gelmiyor, silinirse önce yedekleniyor.
- Geri alınamayan işlemlerin onayında odak Vazgeç düğmesinde.

### Düzeltildi
- İnternet önbelleği temizliği, Outlook'ta açılan eklerin ve Office belgelerinin geçici kopyalarını silebiliyordu.
- Yeniden başlatma bekleyen bir güncelleme varken güncelleme dosyaları silinebiliyordu.
- Yedekten yükleme, hiçbir sürücü kurulmadığında da başarılı diyordu ve geri yükleme noktası oluşturmuyordu.
- Cihaz onarımı klavye, fare, USB ve depolama aygıtlarını kaldırabiliyordu, komutların hata kodlarını yok sayıyordu.
- Arka plan taraması, o sırada değiştirilen ayarların üstüne yazabiliyordu. Kilitli ayar dosyası varsayılanlarla değiştiriliyordu.
- Zamanlanmış görev, başka programların değiştirebileceği geçici bir dosyadan kuruluyordu.
- Yönetici izni başka bir hesapla verildiğinde o hesabın dosyaları temizleniyordu.
- Takılan bir Windows komutu programı süresiz bekletiyordu. Yalnızca okuyan komutlar durduruluyor; sürücü kuran ya da silenler yarıda kesilmiyor, kalan işler durup yeniden başlatma isteniyor.
- Arkada süren bir sürücü komutunun üstüne ikinci bir sürücü işi başlatılabiliyordu; program yeniden açılınca süren komut unutuluyordu.
- Windows Update'in "OtherHardware" dediği aygıt yazılımları sıradan sürücü gibi seçili geliyordu.
- Oturumu açan hesap anlaşılamadığında aynı hesap sayılıyordu. 20 karakterden uzun hesap adları da artık tanınıyor.
- Sessiz kaldırma, başka bir hesabın ayarlarını silip başarılı olduğunu bildirebiliyordu. Program kurulu değilken istenen ayarları silmiyordu.
- Başka bir oturumda açık olan PCMAXX görülmüyordu; açık programın üstüne sessiz kurulum 1618 yerine 1603 döndürüyordu.
- Otomatik taramanın penceresi olmayan kopyası kurulumu ve kaldırmayı durdurabiliyordu. Artık kendiliğinden kapatılıyor.
- Eski Windows 10 sürümlerinde desteklenmeyen işlemler "bir şey bulunamadı" diye görünüyordu.

## [6.2.0] - 2026-12-22

### Eklendi
- Kurulum: `PCMAXX-Setup.exe` ya da Ayarlar > Kurulum. Program Files'a kurar, Başlat menüsüne ve Windows'un program listesine ekler, oradan kaldırılabilir.
- Uygulamalar sayfasında varsayılan uygulamalar: tarayıcı, e-posta ve sekiz dosya türü.
- PCMAXX yazısı için Zen Dots yazı tipi.

### Düzeltildi
- İngilizce arayüzde işlem geçmişi okunmuyor ve sonraki kayıtta siliniyordu.

## [6.1.0] - 2026-12-22

### Eklendi
- İngilizce arayüz. Dil Windows'a göre seçilir, Ayarlar'dan değiştirilebilir.

### Değişti
- Zamanlanmış görevin adı "PCMAXX" oldu. Eski adlı görev, otomatik tarama ayarı değiştirilince kaldırılır.

## [6.0.0] - 2026-12-22

### Eklendi
- Uygulamalar: kurulu programları listeleme, sıralama ve kaldırma.
- Disk analizi: klasör haritası ve büyüklük sırasına göre liste.
- Temizleyicide yinelenen dosyalar. Her dosyadan en az bir kopya kalır.
- Performans sayfasında pil sağlığı.
- `Ctrl+K` ile açılan komut arama penceresi ve sayfalar için `Ctrl+1`-`Ctrl+9` kısayolları.
- Otomatik testler, derleme betiği ve GitHub Actions akışı.

### Değişti
- Kenar çubuğu konulara göre gruplandı. Seçili sayfa küçük pencerede de görünür kalıyor.
- Aramalar i/ı ve ş/s gibi harf farklarını önemsemiyor.
- Kod `Models`, `Services` ve `UI` olarak ayrıldı, WPF projesine dönüştü.

## [5.0.0] - 2026-12-22

### Eklendi
- Hızlı ve detaylı tarama, genel bakışta ilgili sayfaya götüren kartlar.
- PCMAXX adı ve logosu. Eski ayarlar kendiliğinden taşınır.

## [4.0.0]

### Eklendi
- Sistem ve tarayıcı temizliği, büyük dosyalar.
- Sürücü geri alma, tek sürücü yedeği, geçmiş, rapor, canlı grafikler.
- Ayarlar: koyu tema, vurgu rengi, zamanlanmış tarama.

## [3.0.0]

### Eklendi
- Açık renkli cam arayüz ve 3D animasyonlar.
- Kopuk cihaz ve eski sürücü temizliği, sorun giderici, performans sayfası.

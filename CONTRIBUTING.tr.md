# Katkıda bulunma

[English](CONTRIBUTING.md)

1. Hata ve öneriler için önce bir issue açın. Büyük değişikliklere başlamadan konuşmak iki tarafın da zamanını korur.
2. Kendi dalınızda çalışın, değişikliği küçük tutun.
3. `.\build.ps1` hatasız bitmeli. Derleyici uyarıları hata sayılır.
4. Davranış değişiyorsa test ekleyin ve [CHANGELOG.md](CHANGELOG.md) (İngilizce) ve [CHANGELOG.tr.md](CHANGELOG.tr.md) dosyalarına birer satır yazın.

## Kod kuralları

- **C# 5.** Proje, Windows'la gelen derleyiciyle de derlenebilmeli. `$""`, `?.`, `nameof` ve `out var` kullanmayın.
- **Paket yok.** NuGet bağımlılığı eklemeyin.
- `Services` arayüzü bilmez. Kullanıcının göreceği hatalar `UserException` ile, ne yapılacağını söyleyen bir cümleyle bildirilir.
- Bilgisayarı değiştiren her yöntem `virtual` olmalı ve `tests/PCMAXX.Tests/Fakes` içinde karşılığı bulunmalı.
- Windows komutları, hizmetler, zamanlanmış görevler, olay günlüğü ve WMI kayıtları, diskler, ağ, saat ve özel klasörler yalnızca `Platform` üzerinden kullanılır. Testlerdeki `FakePlatform` beklenmeyen her komutta testi düşürür. Yalnızca okuyan komutlar `Commands.Run` ile çalışır, süre dolunca durdurulur; sistemi değiştirenler `Commands.Change` ile çalışır ve yarıda kesilmez.
- Dile duyarlı karşılaştırmalara dikkat: Türkçede `I` ile `i` ayrı harflerdir. Teknik metinlerde `Ordinal` ya da `CultureInvariant` kullanın.
- Sınıf ve yöntem adları İngilizce, açıklamalar Türkçedir.

## Arayüz metinleri

Metinler kodda Türkçe yazılır: C#'ta `Lang.T("{0} dosya", sayı)`, XAML'de `{l:T 'Ayarlar'}`. İngilizceleri `src/PCMAXX/Languages/en.po` dosyasındadır:

```
msgid "{0} dosya"
msgstr "{0} {0:file|files}"
```

`{0:file|files}` sayı 1 ise ilk, değilse ikinci sözcüğü yazar. Çevirisi unutulan metin testlerde hata verir. Cümleleri parçalardan birleştirmeyin, sözcük sırası dile göre değişir.

## Testler

```powershell
$tests = ".\tests\PCMAXX.Tests\bin\Release\PCMAXX.Tests.exe"
& $tests                             # hepsi
& $tests Duplicate                   # adında "Duplicate" geçenler
& $tests --culture=en-US             # İngilizce Windows ayarıyla
& $tests --machine                   # ayrıca bu bilgisayarı okuyanlar
& $tests --screenshots goruntuler    # örnek verilerle ekran görüntüleri (--english: İngilizce)
```

Testler sürücü kurmaz, program kaldırmaz, kendi geçici klasörleri dışında dosya silmez. Yeni testler de bu kurala uymalı.

## Animasyon dosyaları

`Assets/Clips/*.clip` dosyaları 3D modellerden önceden çizilmiş karelerdir. Biçimi `UI/Clips.cs` okur.

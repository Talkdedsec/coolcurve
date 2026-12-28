<div align="center">

<img src="assets/coolcurve.png" width="112" alt="CoolCurve logosu: beş kanatlı yeşil fan">

# CoolCurve

**Laptopunun fanı senin dediğin gibi dönsün.**<br>
Sessiz, Dengeli veya Serin'i seç, kendi eğrini çiz ya da işi laptopa bırak.

[![Derleme](https://github.com/Talkdedsec/coolcurve/actions/workflows/build.yml/badge.svg)](https://github.com/Talkdedsec/coolcurve/actions/workflows/build.yml)
[![Sürüm](https://img.shields.io/github/v/release/Talkdedsec/coolcurve?label=s%C3%BCr%C3%BCm&color=b6ff00&labelColor=141414)](https://github.com/Talkdedsec/coolcurve/releases/latest)
![Windows x64](https://img.shields.io/badge/Windows-x64-b6ff00?labelColor=141414)
![.NET 10](https://img.shields.io/badge/.NET-10-b6ff00?labelColor=141414)
[![MIT lisansı](https://img.shields.io/badge/lisans-MIT-b6ff00?labelColor=141414)](LICENSE)

[**İndir**](https://github.com/Talkdedsec/coolcurve/releases/latest) · [**Eğriyi sitede dene**](https://talkdedsec.github.io/coolcurve/) · [Bende çalışır mı?](#laptopumda-çalışır-mı) · [Sorular](#sık-sorulanlar) · [English](README.md)

<img src="docs/img/window.tr.png" width="860" alt="CoolCurve penceresi: solda sıcaklıklar, fan hızları ve son beş dakika, sağda fan modları ve eğri">

</div>

## Neden CoolCurve

- **Tek tık yeter.** Otomatik'ten Tam hız'a altı seçenek var. Adres ya da tablo doldurmazsın.
- **Eğrin senin kalır.** Beş noktayı sürüklersin. Hazır ayar denemek eğrini silmez.
- **Fanı geri verir.** Çıkışta, hatada veya sensör yanıt vermeyince işi yeniden laptop devralır.
- **Yer kaplamaz.** Saatin yanında duran 750 KB'lık tek dosya. Hesap ve veri toplama yok, internete bağlanmaz.

## Başlangıç

1. [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64) kur ya da şunu çalıştır:

   ```powershell
   winget install Microsoft.DotNet.DesktopRuntime.10
   ```

2. [Son sürümden](https://github.com/Talkdedsec/coolcurve/releases/latest) `coolcurve.exe` dosyasını indir ve kalıcı bir klasöre koy. Kurulum programı yok.
3. Aç ve yönetici iznini ver. Windows fan kontrolüne yalnız böyle izin verir.
4. Bir mod seç. Seçene kadar CoolCurve yalnız okuma yapar.

> [!NOTE]
> Dosya henüz imzalı değil, bu yüzden Windows SmartScreen uyarı gösterebilir. Her sürümde dosyanın SHA-256 özeti yazar, istersen programı [kendin de derleyebilirsin](#kendin-derle).

## Modunu seç

| Mod | Ne yapar |
|---|---|
| **Otomatik** | Fanları laptop kendisi yönetir |
| **Sessiz** | Geç hızlanır. Daha az ses, biraz daha sıcak |
| **Dengeli** | Ses ve sıcaklık arasında orta yol |
| **Serin** | Erken hızlanır. Daha serin ama daha sesli |
| **Tam hız** | Fanlar sürekli en yüksek hızda |
| **Özel** | Kendi eğrin |

<img src="docs/img/presets.tr.svg" width="760" alt="Sessiz, Dengeli ve Serin ayarlarında sıcaklığa göre fan hızı. Üçü de 90 derecenin üstünde tam hıza çıkar.">

## Ek özellikler

<img align="right" src="docs/img/settings.tr.png" width="300" alt="CoolCurve ayarlar bölümü">

Hepsi **Ayarlar** içinde:

- **Windows ile başlat**: doğrudan saatin yanında açılır
- **Pilde Sessiz'e geç**: şarja takınca eski moduna döner
- **95° olunca uyar**: işlemci o sıcaklıkta kalırsa haber verir
- **Ctrl+Alt+F ile mod değiştir**: her programın içinden çalışır
- **Türkçe veya İngilizce**

Saatin yanındaki simge işlemci sıcaklığını gösterir. Sağ tıklayınca pencereyi açmadan mod değiştirirsin.

<br clear="right">

## Laptopumda çalışır mı?

| Laptop | Ne gerekir | Durum |
|---|---|---|
| **Uniwill / Tongfang kasalar**: bazı Monster, XMG ve Tuxedo modelleri | Hiçbir şey, kendiliğinden bulunur | ✅ Monster Abra A5 V19.3 üzerinde geliştirildi |
| **Diğer laptoplar** | Tam modeline ait bir profil ve PawnIO sürücüsü | 🧪 Deneysel, yalnız benzetimle denendi |

Öğrenmenin en kısa yolu programı açmak. Laptopun tanınmazsa CoolCurve bunu söyler ve hiçbir şey yazmaz.

<details>
<summary><b>Başka bir laptopta profil kullanmak</b></summary>

<br>

1. [PawnIO](https://pawnio.eu) sürücüsünü kur.
2. `LpcACPIEC.bin` modülünü `%APPDATA%\coolcurve` klasörüne koy.
3. CoolCurve'de **Laptop profili aç** düğmesine bas ve tam modelin için yapılmış CoolCurve `.json` veya NBFC `.xml` dosyasını seç.

Sürücü de profiller de CoolCurve ile gelmez.

> [!WARNING]
> Donanımda hangi adreslere yazılacağını profil belirler. Yanlış modelin profili fanı durdurabilir. İlk seferde sıcaklığı izle, tuhaf bir şey görürsen Otomatik'e dön.

</details>

## Laptopunu nasıl korur

- Sen bir mod seçmeden hiçbir şey yazılmaz.
- Eğrinin her sıcaklıkta bir alt sınırı vardır ve sıcaklık arttıkça hız düşmez.
- 90° üstünde fanlar her zaman tam hızda çalışır.
- Laptop sıcakken fan eğriye uymazsa ya da sıcaklık okunamazsa kontrol laptopa döner.
- Uniwill kasalarda yalnız kısa ve sabit bir adres listesine yazılabilir. [src/Ec.cs](src/Ec.cs) içindeki `Ec.CanWrite` bölümüne bakabilirsin.

**Windows programı zorla kapatırsa** Uniwill laptop eğriyi kendi izlemeyi sürdürür, çünkü eğri laptopun denetleyicisinde durur. Profille çalışan laptop ise CoolCurve yeniden açılana ya da laptop yeniden başlayana kadar son fan hızında kalır.

## Sık sorulanlar

<details>
<summary><b>Başka bir fan programıyla birlikte kullanabilir miyim?</b></summary>

Hayır. Aynı fana yazan iki program birbirini bozar. Önce diğerini kapat.
</details>

<details>
<summary><b>İlk eğri neden uzun sürüyor?</b></summary>

Eğri laptopun denetleyicisine değer değer yazılır. İlk seferde yarım dakika sürebilir.
</details>

<details>
<summary><b>Laptopu yavaşlatır mı?</b></summary>

Sensörleri iki saniyede bir okur. Pencere kapalı ve mod Otomatik ise altı saniyede bir okur. Deneme modunda, pencere kapalıyken yaklaşık 14 MB bellek kullandı, işlemci kullanımı sıfıra yakındı.
</details>

<details>
<summary><b>Nasıl kaldırırım?</b></summary>

**Windows ile başlat** ayarını kapat, saatin yanındaki simgeden **Çıkış**'ı seç, sonra `coolcurve.exe` dosyasını ve `%APPDATA%\coolcurve` klasörünü sil.
</details>

<details>
<summary><b>Laptopumda çalışmadı. Ne göndereyim?</b></summary>

Laptopunun tam modelini ve CoolCurve'ün gösterdiği mesajı yazarak [bir issue aç](https://github.com/Talkdedsec/coolcurve/issues). Güvenlik açığı bulduysan [SECURITY.md](SECURITY.md) dosyasındaki yolu izle.
</details>

## Kendin derle

.NET 10 SDK gerekir.

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

Donanıma dokunmadan deneyebilirsin:

```powershell
dotnet build
bin\Debug\net10.0-windows\coolcurve.exe --selftest rapor.txt   # testler, sonuç rapor.txt içinde
bin\Debug\net10.0-windows\coolcurve.exe --demo                 # uydurma bir laptopla arayüz
```

## Kaynaklar

Uniwill adresleri herkese açık [tuxedo-drivers](https://github.com/tuxedocomputers/tuxedo-drivers) kaynağıyla karşılaştırıldı. CoolCurve [NBFC](https://github.com/hirschmann/nbfc)'den esinlendi ve onun profil düzenini okuyabilir, ama içinde NBFC kodu veya profili yoktur.

---

<div align="center">

<a href="https://talkdedsec.com"><img src="docs/img/talkdedsec.png" width="72" alt="Talkdedsec"></a>

**Talkdedsec** tarafından yapıldı<br>
[talkdedsec.com](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec) · [MIT Lisansı](LICENSE)

</div>

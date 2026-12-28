<img src="assets/coolcurve.png" width="96" alt="CoolCurve logosu">

# CoolCurve

Windows laptoplar için fan kontrolü. Sessiz, Dengeli veya Serin'i seç, kendi eğrini çiz ya da işi laptopa bırak. Türkçe ve İngilizce. [English](README.md)

![CoolCurve penceresi](docs/img/window.tr.png)

## Özellikler

- Tek tıkla seçim: Otomatik, Sessiz, Dengeli, Serin, Tam hız ve kendi eğrin
- Canlı sıcaklık, fan hızı ve son beş dakikanın grafiği
- İsteğe bağlı: pilde Sessiz'e geçip şarjda geri dönme, 95°'de uyarı, Ctrl+Alt+F ile mod değiştirme, Windows ile başlama
- Saatin yanında çalışır; hesap ve veri toplama yok

## Desteklenen laptoplar

| Laptop | Nasıl | Durum |
|---|---|---|
| Uniwill / Tongfang kasalar (bazı Monster, XMG ve Tuxedo modelleri) | Kendiliğinden bulunur, sürücü gerekmez | Monster Abra A5 V19.3 üzerinde geliştirildi |
| Diğerleri | Modeline ait profili aç: CoolCurve `.json` veya NBFC `.xml` | Deneysel, yalnız benzetimle denendi |

Profil için [PawnIO](https://pawnio.eu) sürücüsü ve `%APPDATA%\coolcurve` içinde `LpcACPIEC.bin` modülü gerekir. İkisi de, laptop profilleri de CoolCurve ile gelmez.

## Güvenlik

- Sen bir mod seçmeden donanıma hiçbir şey yazılmaz.
- Eğri en düşük hızın altına inmez, 90° üstünde fanlar her zaman tam hızda çalışır.
- Çıkışta, sıcaklık okunamayınca ve fan yanıt vermeyince fanlar otomatiğe döner.
- Windows programı zorla kapatırsa Uniwill laptop eğriyi kendi izlemeyi sürdürür. Profille çalışan laptop ise CoolCurve yeniden açılana ya da laptop yeniden başlayana kadar son hızda kalır.
- Yanlış modelin profili fanı durdurabilir. Yalnız kendi modelin için yapılmış profili kullan.
- Başka bir fan programıyla birlikte çalıştırma.

## Derleme

.NET 10 SDK gerekir.

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

Donanımsız test: `dotnet build`, ardından `coolcurve.exe --selftest rapor.txt`. Donanımsız arayüz: `coolcurve.exe --demo`.

## Kaynaklar

Uniwill adresleri herkese açık [tuxedo-drivers](https://github.com/tuxedocomputers/tuxedo-drivers) kaynağıyla karşılaştırıldı. CoolCurve içinde NBFC kodu veya profili yoktur, yalnız aynı dosya düzenini okur.

[Site](https://talkdedsec.github.io/coolcurve/) · [talkdedsec.com](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec) · MIT Lisansı

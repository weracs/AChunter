[![English](https://img.shields.io/badge/lang-English-blue)](README.md)

# ACHunter

SamRewritten'in (Steam başarım yöneticisi) hafif sistemler için C# ile yeniden yazımı.

- **Hedef:** Windows 10/11 (x64), .NET Framework 4.8
- **Arayüz:** WinForms - hızlı açılır, ek çalışma zamanı gerektirmez
- **Steam erişimi:** `steamclient64.dll` üzerinden doğrudan; oyunu başlatmaya gerek yok

## Özellikler

- Tam Steam kütüphanesi (~30 bin uygulama), arama ve filtreler
- Oyun başına başarım listesi: ikonlar, nadirlik yüzdeleri, arama ve sıralama
- Tek tek veya toplu başarım açma/kapatma
- Kütüphane genelinde toplu işlem (aç, kapat, sadece eksikler, sayıları güncelle)
- İstatistik düzenleme (int / float)
- Zamanlanmış açma (seçilen süreye yayarak)
- Değişiklik geçmişi ve tek tıkla geri alma
- Yedekleme, geri yükleme ve JSON içe/dışa aktarma
- Arkadaştan başarım durumu kopyalama
- Idle modu: uygulamayı başlatmadan "oynanıyor" görünme
- Açık/koyu tema, Türkçe/İngilizce arayüz, tepsi desteği, klavye kısayolları
- Komut satırı aracı (`achunter-cli.exe`)

## Gereksinimler

- Windows 10 veya 11 (64-bit)
- .NET Framework 4.8 (Windows 10/11'de hazır gelir)
- Steam istemcisi açık ve oturum açılmış olmalı

## Derleme

PowerShell'de:

```powershell
.\build.ps1
```

Çıktı: `build\ACHunter.exe` (arayüz) ve `build\achunter-cli.exe` (komut satırı).
`tools\roslyn` altındaki Roslyn derleyicisi kullanılır; başka bir kurulum gerekmez.
`tools\roslyn` yoksa önce `.\tools\get-roslyn.ps1` çalıştır.

Kurulum paketi (Inno Setup 6/7):

```powershell
ISCC.exe installer.iss
```

Sonuç: `dist\ACHunter-Setup-1.0.0.exe`.

## Veri dosyaları

Uygulama `%APPDATA%\ACHunter` altında çalışır:

- `appnames.tsv` - uygulama adları önbelleği
- `counts.tsv` - oyun başına açılan/toplam başarım sayıları
- `icons\<appid>\` - başarım ikonları (Steam CDN'inden bir kez indirilir)
- `settings.json` - tema, son oyun, pencere boyutu
- `backups\` - JSON yedekleri
- `history.json`, `schedule.json` - geri alma geçmişi ve zamanlanmış açmalar
- `crash.log` - bir hata olursa ayrıntılar

## Proje yapısı

```
src\Core   - Steam erişimi, VDF/şema ayrıştırma, yedekleme, ayarlar (paylaşılan kütüphane)
src\Cli    - komut satırı arayüzü
src\Gui    - WinForms arayüzü
```

Mimari notları için `docs\DEVELOPMENT.md` dosyasına bak.

## Lisans

GPL-3.0. SamRewritten (PaulCombal ve katkıda bulunanlar) ile Gibbed'in
SteamAchievementManager projesinden ilham almıştır.

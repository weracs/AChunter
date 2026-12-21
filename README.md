# ACHunter

SamRewritten'in (Steam başarım yöneticisi) hafif sistemler için C# ile yeniden yazımı.

- **Hedef:** Windows 7 SP1+ / Windows 10 / Windows 11, .NET Framework 4.8
- **Arayüz:** WinForms (hafif, hızlı açılır)
- **Steam erişimi:** `steamclient64.dll` üzerinden doğrudan (oyunu başlatmaya gerek yok)

## Özellikler (hedef)

- [x] Tam Steam kütüphanesi (sahip olunan ~30 bin uygulama, `GetSubscribedApps`)
- [x] Oyun kütüphanesini listeleme (kurulu oyunlar + başarım şeması olan oyunlar)
- [x] Başarımları listeleme, tek tek açma/kapatma
- [x] Toplu açma/kapatma (tümü / seçilenler)
- [x] Kütüphane genelinde toplu işlem (tüm oyunlarda sırayla aç/kapat, ilerleme + durdurma)
- [x] İstatistik düzenleme (int / float)
- [x] Yedekleme, geri yükleme, içe/dışa aktarma (JSON)
- [x] Komut satırı aracı (CLI: games, schema, ach, unlock, lock, stats, diag)
- [x] Açık/koyu tema
- [x] Başarım ikonları, arama/sıralama, nadirlik yüzdeleri
- [x] Kütüphane listesinde başarım rozetleri ve çoklu oyun seçimi
- [x] Ayarların hatırlanması, tepsiye küçültme, klavye kısayolları
- [x] Değişiklik geçmişi ve geri alma
- [x] Zamanlanmış başarım açma
- [x] Arkadaştan açılım durumlarını kopyalama
- [ ] Oyunu "oynanıyor" gibi gösterme (idle)
- [ ] Türkçe/İngilizce arayüz çevirisi
- [x] İstek listesi yardımcısı: uygulamanın açtığı Chromium penceresinden otomatik
      çerez alma, hesap adı onayı, hız sınırı + üst limit ile toplu ekleme

## İstek listesi özelliği hakkında

Steam istek listesi Valve'nin sunucularında tutulur ve ekleme için resmî bir API
yoktur; mağaza sitesinin oturum çereziyle çalışan `addtowishlist` uç noktası
kullanılır. "Steam'deki her şeyi" eklemek teknik olarak mümkün olsa da yüz binlerce
istek Valve sunucularına yük bindirir ve hesabın kısıtlanmasına yol açabilir.
Bu yüzden ACHunter'da:

- Kaynak olarak mağaza araması (tür, etiket, fiyat, indirim, çıkış tarihi) veya
  bir appid listesi kullanılır,
- Eklenmeden önce önizleme ve onay gösterilir,
- İstekler arasında bekleme ve bir çalıştırma için üst limit uygulanır.

## Veri dosyalari

Uygulama `%APPDATA%\ACHunter` altinda calisir:

- `appnames.tsv` - uygulama adlari onbellegi (Steam'den bir kez alinir)
- `counts.tsv` - oyun basina acilan/toplam basarim sayilari
- `icons\<appid>\` - basarim ikonlari (Steam CDN'inden bir kez indirilir)
- `settings.json` - tema, son oyun, pencere boyutu
- `backups\` - JSON yedekleri
- `crash.log` - bir hata olursa ayrintilar

## Derleme

PowerShell'de:

```powershell
.\build.ps1
```

Çıktı: `build\ACHunter.exe` (arayüz) ve `build\achunter-cli.exe` (komut satırı).

Derleyici olarak projeye gömülü Roslyn (`tools\roslyn`) kullanılır; ek kurulum gerekmez.

## Yapı

```
src\Core   - Steam erişimi, VDF/şema ayrıştırma, yedekleme (paylaşılan kütüphane)
src\Cli    - komut satırı arayüzü
src\Gui    - WinForms arayüzü
```

## Lisans

GPL-3.0. Bu proje SamRewritten (PaulCombal ve katkıda bulunanlar) ile
Gibbed'in SteamAchievementManager projesinden ilham almıştır.

# Tasarım — NumberLink (Hashi türü)

> Durum: ONAYLANDI (2026-12-16). `[S#]` ile işaretli yerler hâlâ açık sorudur
> (bkz. en alttaki "Açık Sorular"). Açık soru cevaplanmadan o kısım kodlanmaz.

## 1. Oyun

- Hashi türü düşünme oyunu. Sayılı hücreler yatay/dikey köprülerle bağlanır.
- Hücredeki sayı, o hücreye bağlanması gereken köprü sayısıdır.
- İki hücre arasında en fazla 2 köprü.
- Tüm hücrelerin kalan sayısı 0 olduğunda bulmaca biter.
- His hedefi: "Bir tane daha çözeyim, zaten acelem yok."
- Platformlar: Android, iOS, Web (WebGL). Dikey ekran.

## 2. Akış

- Bulmaca bitince aynı ekranda yenisi gelir. Kazanma ekranı, süre, kaybetme ve
  seviye numarası yoktur.
- Son köprü ile yeni bulmacanın gelişi arasında sabit bekleme: `GameConfig`,
  varsayılan **0.5 sn**.

### 2.1 Sıra (dalgalı zorluk)

- Zorluk deseni sabittir ve 30 adımda bir tekrar eder:
  `KKKOOZ KOZ KOOZ KOZ KOOZ KOZ KOOZ KOZ`
  (K = kolay, O = orta, Z = zor → 10 K, 12 O, 8 Z). Desen
  `Assets/LevelGenerator/Data/LevelGeneratorConfig.asset`'tedir; generator kaydederken
  `PuzzleSet.difficultyPattern`'a yazar, oyun oradan okur.
- **İlk oynanış:** kuyruklar setin sırasıyla başlar; set, desenin ilk 6 adımı
  3×3, 3×3, 4×4, 4×4, 4×4, 4×4 olacak şekilde dizilmiştir. Hepsi çözülürse ilk
  30 bulmaca setteki sırayla gelir. Bir kuyruk boşalınca karıştırılarak dolar.
- Her zorluğun **kendi kuyruğu** vardır. Desendeki sıradaki harf, o zorluğun
  kuyruğunun başındaki bulmacayı getirir.
- Kuyruklar kendi içinde karıştırılır; zorluk deseni hiç değişmez.
- Bir zorluğun kuyruğu boşalınca o zorluğun bulmacaları yeniden karıştırılıp
  kuyruğa konur.
- Son oynanan bulmaca (çözülen **ya da atlanan**) hemen tekrar gelmez: kuyrukta
  başka bulmaca varsa önce o gelir.
- Atlanan bulmaca kendi zorluk kuyruğunun **sonuna** gider.
- Bulmaca bitişi ile yeni bulmaca arasındaki geçişte (0.5 sn) "Atla" yok sayılır.
- Kuyruk durumu ve desendeki konum kaydedilir.

### 2.2 Puan

| Zorluk | Taban puan |
|--------|-----------:|
| Kolay  | 100 |
| Orta   | 200 |
| Zor    | 350 |

- Ekranda gösterilen puan **mevcut serinin puanıdır**. "Atla" ile 0'a döner.
- Atlamak puan vermez.

### 2.3 Kombo

- Seri: "Atla"ya basılmadan art arda çözülen bulmaca sayısı (yeni çözülen dahil).
- Çarpan = `1 + 0.1 × (seri − 1)`, en fazla `2.0` (11. çözümde tavana ulaşır).
- Kazanılan puan = `taban × çarpan`. Yuvarlama hatası olmasın diye tamsayıyla
  hesaplanır: `taban × (10 + min(seri − 1, 10)) / 10`. Taban puanlar 10'un katı
  olduğu için sonuç her zaman tam sayıdır (ör. 350 × 1.3 = 455).
- **Sıfırlayan:** yalnızca "Atla" (seri ve seri puanı 0 olur).
- **Sıfırlamayan:** köprü silmek, oyunu kapatıp açmak.
- Kombo yalnızca `GameConfig`'ten (Inspector) kapatılabilir; oyun içi ayar yok.
  Kombo kapalıyken çarpan her zaman 1'dir; seri sayımı, seri puanı ve rekor aynı
  şekilde işler.

### 2.4 Rekor

- Rekor = tek bir seride ("Atla"ya kadar) toplanan en yüksek puan.
- "Rekor kırıldı" her seride **bir kez**, seri puanı rekoru ilk geçtiği anda
  bildirilir. Sonraki artışlarda yalnızca rekor değeri güncellenir.
- Önceki rekor 0 ise (ilk oyun) "Rekor kırıldı" bildirilmez; rekor değeri yine
  güncellenir.

### 2.5 Kayıt (kaldığı yerden devam)

- Kaydedilenler: mevcut bulmacanın kimliği, yerleştirilmiş köprüler, seri puanı,
  seri, rekor, bu seride rekorun kırılıp kırılmadığı, desendeki konum,
  zorluk kuyrukları.
- Her değişiklikte (köprü ekle/sil, çözüm, atla) kaydedilir.
- Yöntem: `PlayerPrefs` içinde tek bir JSON (Android/iOS/WebGL'de çalışır),
  içinde sürüm alanı bulunur.
- Kayıtta bulmaca setinin izi (`setHash`) de tutulur. Set değişmişse (yeni
  bulmacalar kaydedilmiş) eski kayıt uyarıyla silinir, oyun hata vermeden temiz
  başlar (puan, seri ve rekor dahil). Bozuk ya da eski sürüm kayıt da aynı şekilde.
- Kayıt doğrulaması (`Dogrula/Kayit`) gerçek kayda dokunmaz, ayrı anahtar kullanır.

### 2.6 Ayarlanabilir sayılar

- Tüm sayılar (taban puanlar, çarpan adımı, çarpan tavanı, kombo açık/kapalı,
  dokunma eşikleri, köprü dokunma toleransı, sürükleme eşikleri (§3), yeni bulmaca bekleme
  süresi, zorluk deseni, tahta bandı) **tek bir ScriptableObject**'te
  (`GameConfig`) durur ve Inspector'dan değiştirilir. Kodda sabit sayı olmaz.

## 2.7 HUD

- Dikey ekran; CanvasScaler referans çözünürlüğü 1080×1920, Match 0.5; safe area
  gözetilir.
- Tahta ekranın ortasındaki yaklaşık **%60'lık dikey bantta** durur. Üst bantta
  Puan, Rekor ve Kombo; alt bantta Atla düğmesi.
- Kamera tahtayı hem genişliğe hem yüksekliğe göre bu banda sığdırır: güvenli
  alanın %20–%80'i (HUD bantlarının arası), yanlardan %4 pay
  (`GameConfig.boardBand*`). Ekran/güvenli alan değişince yeniden sığdırır.
- Metinler Türkçe: **Puan**, **Rekor**, **Atla**. Şimdilik Türkçe özel harf
  (ç, ğ, ı, İ, ö, ş, ü) gerektirmeyen metinler kullanılır (font atlası henüz
  doğrulanmadı).
- Kombo göstergesi yalnızca seri ≥ 2 iken görünür ve çarpanı gösterir (ör. x1.3).
  Kombo kapalıysa hiç görünmez.
- Zorluk rozeti yok.
- Rekor kırılınca rekor metni parlar.
- Atla: seri 0 ise tek dokunuş. Seri > 0 ise iki dokunuş: ilk dokunuşta düğme
  yazısı 2 sn boyunca "Emin misin?" olur; bu sürede ikinci dokunuş atlar, süre
  dolarsa yazı "Atla"ya döner.
- Renkler: mevcut renkler korunur.
- Ses: sonraki tur.

## 3. Kontrol

- **Sürükle** (hücreden komşu hücreye) = köprü ekle: 0→1→2. 2'den sonra sürükleme
  köprüyü değiştirmez; iki uç yumuşakça reddedilir (`AlreadyMax`, 2026-12-16).
  (Eski kodda 2'den sonra 0'a dönüyordu; kaldırılır.)
- **Köprüye dokun** = o iki hücre arasındaki bağlantıyı tamamen sil (çift köprü de
  tek dokunuşta gider).
- **Sayısı 0 olan uca köprü eklenmez:** sayısı 0 olan uç görsel olarak sallanır;
  iki uç da 0 ise ikisi de sallanır. Ceza yoktur.
- **Kesişen köprü eklenmez:** iki uç da sallanır. Ceza yoktur.
- Sallanma yalnızca görseldir; cihaz titreşimi yoktur.
- Kaldırılanlar: hücreye dokununca tüm köprülerini silme; boşluğa dokununca 4
  yöne silme.
- Sayı artık eksiye düşemez; eski "yanlış" (kırmızı) hücre durumu gereksizleşir.
- Uygulama (Adım H):
  - Hücrede **kalan** köprü sayısı yazar; 0 olunca hücre tamamlanmış rengine döner.
  - Sürükleme hissi (2026-12-16, B seçeneği; değerler `GameConfig`, aralık = hücre
    aralığı, mm `Screen.dpi` ile):
    - **Tutma:** en yakın kutu merkezine ±`pressRadiusCells` (0.5) içinde basış o
      kutuyu tutar; bitişik kutular arasında ölü bölge yok. Kutunun kendisine
      (±`cellGuardCells`, 0.25) basış hemen "tutuldu"dur.
    - **Dokunma mı sürükleme mi:** hareket dokunmatikte `tapMaxDistanceMm` (3 mm),
      farede `tapMaxDistancePixels` (8 px) eşiğini **bir kez** geçerse o hareket
      sürüklemedir; geri dönmez. Başlangıca dönüp bırakmak yalnızca iptaldir, asla
      köprü silmez.
    - **Yön:** basıştan max(`directionStartCells` 0.09, `directionStartMm` 1.5 mm)
      uzaklaşınca baskın eksen kilitlenir. Diğer eksene geçmek için o eksen
      `directionSwitchRatio` (1.5 kat ≈ 56°) büyük olmalı. Bu mesafenin içine
      dönünce yön çözülür.
    - **Yapışma:** kilitli yönde max(`snapEnterCells` 0.38, `snapEnterMm` 4 mm)
      ilerleyince önizleme o yöndeki ilk kutuya yapışır (hedefe varmak gerekmez,
      uzak kutuda da). `snapExitCells` (0.26) altına inince bırakır.
    - **Bırakma:** yön ve yapışma bırakma noktasından yeniden hesaplanmaz
      (parmak kalkarken kayma etkisiz); yalnızca yapışmamış harekette kilitli yöndeki
      ilerleme sayılır (hızlı fiske: parmak son ara kareden sonra da ilerler,
      2026-12-16). Yapışıksa köprü kurulur. Kural dışı hedefe
      (sıfır, kesişme, zaten 2) eşiği geçip bırakmak denemedir: ret geri bildirimi.
      Aksi hâlde iptal.
    - **Önizleme:** dokunma eşiği geçilmeden görünmez; kutunun kenarından başlayıp
      parmağı birebir izler (yumuşatma yok); yapışınca hedefe uzanır. Komşusuz ya
      da kural dışı yönde kenardan en fazla `deadEndMaxCells` (0.35) uzar.
    - **Görüntü** (`DragPreview`, `Cell`; değerler `GameConfig` "Sürükleme görüntüsü"):
      arama hâlinde köprü renginde, 0.12 aralık kalın, %40 opak; yapışınca 100 ms
      (OutQuint) içinde hedefe uzanır, köprü kalınlığına ve %85 opaklığa geçer;
      ikinci köprüye yapışınca çift çizgi gösterir (mevcut tek çizgi o sırada
      yalnızca görüntüde gizlenir). Kural dışı yön soluk mercan (%50), kırmızı yok.
      Yön değişimi 60 ms, iptal geri çekilmesi 100 ms. Kurulan köprü 110 ms'de
      1.15 kalınlıktan oturur; silinen köprü 110 ms'de incelip söner (InCubic).
    - Animasyon kuralı: hiçbir animasyon girdiyi bekletmez; kural anında değişir,
      görüntü arkadan gelir. Yeni sürükleme, köprü değişimi ya da bulmaca değişimi
      yarım kalan görüntüyü hemen bitirir/siler. Titreşim yok.
    - `Input.multiTouchEnabled = false`: ikinci parmak sürüklemeyi bozmaz.
    - Doğrulama: `Tools/NumberLink/Dogrula/Surukleme (Play)`.
  - Dokunma: eşiği geçmeyen basış. Basış kutunun kendisindeyse bir şey olmaz;
    değilse köprü çizgisine en fazla `bridgeTapTolerance` (0.4 aralık) uzaklıktaki
    en yakın köprü silinir (iki paralel köprü arası 1 aralık, alanlar çakışmaz).
  - UI (ör. Atla) üstünde başlayan basış tahtaya gitmez. Kutular hiçbir zaman UI
    girdisi yakalamaz: `Cell.prefab`'ın Canvas'ında `GraphicRaycaster` yok, sayı
    yazısında Raycast Target kapalı (2026-12-16; önceden sayısı görünen kutunun
    üstünden başlayan basış UI sayılıp düşüyordu). Doğrulama:
    `Tools/NumberLink/Dogrula/Kutu Girdisi (Play)`.
  - Geçiş (0.5 sn) sırasında tahta girdisi ve Atla yok sayılır.
  - Kayıt her ekle/sil/çözüm/atla sonrası yazılır; çözümde sıradaki bulmaca
    hemen kaydedilir (bekleme sırasında kapanırsa oradan devam eder).

## 4. Bulmacalar

Üretim, zorluk tanımları, kalite kuralları ve generator sahnesi:
[LevelGenerator.md](LevelGenerator.md).

## 5. Doğrulama

- Test paketi eklenmez. Kurallar, puan ve üretici; editör menüsünden çalışan
  doğrulama komutlarıyla denetlenir (`Tools/NumberLink/...`). Sonuç konsola
  yazılır.

## 6. Kapsam dışı

İpucu, menü, günün bulmacası, tema, istatistik, reklam, tam üretici sahnesi,
cihaz titreşimi.

## 7. Mevcut koddan devralınan durum

- Adım H (2026-12-16) ile eski `LevelData`, eski köprü/silme kodu, sol/alt köprü
  nesneleri ve collider'lar kaldırıldı; tek kural sistemi `HashiBoard`.
- Eski Input Manager kullanılıyor (`activeInputHandler: 0`); dokunma, fare
  emülasyonuyla çalışıyor.

## 8. Açık Sorular

- Şu an yok.

Cevaplananlar (2026-12-16): S1 b, S2 a, S3 b, S4 a, S5 a, S6 (yeni dağılım ve
desen), S7 a, S8 a, S9 b, S10 a, S11 a, S12 a (0.5 sn), S13 a, S14 b, S15 a,
S16, S17.

## Notlar

- 2026-12-16 — Claude: Belgenin ilk taslağı yazıldı. Açık sorular sahipten
  bekleniyor. Antigravity'den istek yok.
- 2026-12-16 — Claude: Sahibin cevapları işlendi (dağılım 10/12/8, desen, kuyruk
  modeli, seri puanı, görsel sallanma, test paketi yok). Yeni açık soru: S13.
- 2026-12-16 — Claude: S13–S17 cevapları işlendi (atlanan da hemen tekrar
  gelmez, ilk rekorda bildirim yok, HUD kuralları, %60 tahta bandı).
- 2026-12-16 — Claude: Üretici kalite filtresi, yeni desen, ilk 6 bulmaca boyutu
  işlendi; 30 bulmaca kaydedildi. Adım H/I: kontrol ve akış uygulandı (§3).
- 2026-12-16 — Claude: Sürükleme hissi (B seçeneği) girdi mantığı §3'e işlendi:
  ±0.5 tutma alanı, geri dönmeyen dokunma/sürükleme kararı, yön kilidi ve
  histerezis, 0.38/0.26 yapışma, bırakmada kilitli hedef, üçüncü köprüde ret.
- 2026-12-16 — Claude: Sürükleme görüntüsü (önizleme renkleri, yapışma, çift çizgi,
  köprü belirme/silme animasyonları) §3'e işlendi.
- 2026-12-16 — Claude: Telefon testi Sorun 1 düzeltildi: kutunun üstünden başlayan
  sürükleme UI sayılıp düşüyordu (sayı yazısı Raycast Target + kutu Canvas'ında
  GraphicRaycaster). İkisi de kaldırıldı; Atla UI olarak kalır (§3).
- 2026-12-16 — Claude: Telefon testi Sorun 2 düzeltildi: 40–60 ms fiskelerde parmak
  son ara kareden hemen sonra kalkınca bırakma noktası işlenmiyor, son ara karedeki
  ilerleme yapışma eşiğinin altında kalırsa köprü kayboluyordu (geçici günlükle
  kesinleşti). Bırakmada kilitli yöndeki ilerleme sayılır (§3 Bırakma).

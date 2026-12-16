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

### 2.6 Ayarlanabilir sayılar

- Tüm sayılar (taban puanlar, çarpan adımı, çarpan tavanı, kombo açık/kapalı,
  dokunma eşiği, köprü dokunma toleransı, en kısa sürükleme, yeni bulmaca bekleme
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
  hiçbir şey değiştirmez. (Eski kodda 2'den sonra 0'a dönüyordu; kaldırılır.)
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
  - Sürükleme, basılan hücreden en az `dragMinCells` (0.5) aralık baskın yönde
    gidince o yöndeki ilk adaya köprü ekler. Basış hücrenin biraz dışından da
    (aralığın ¼'ü) başlar.
  - Dokunma: `tapMaxDistancePixels` (20 px) içinde kalan basış. Hücrenin üstündeyse
    bir şey olmaz; değilse köprü çizgisine en fazla `bridgeTapTolerance` (0.4
    aralık) uzaklıktaki en yakın köprü silinir (iki paralel köprü arası 1 aralık,
    alanlar çakışmaz).
  - UI (ör. Atla) üstünde başlayan basış tahtaya gitmez.
  - Geçiş (0.5 sn) sırasında tahta girdisi ve Atla yok sayılır.
  - Kayıt her ekle/sil/çözüm/atla sonrası yazılır; çözümde sıradaki bulmaca
    hemen kaydedilir (bekleme sırasında kapanırsa oradan devam eder).

## 4. Bulmacalar

- 30 adet: **10 kolay, 12 orta, 8 zor**. Yalnızca **kare** ızgara, 3×3 ile 5×5 arası.
- Kayıtlı set: `Assets/LevelGenerator/Data/PuzzleSet.asset` (`Tools/NumberLink/LevelGenerator/Uret ve
  Kaydet`; kotalar dolmaz ya da doğrulama geçmezse kaydetmez).
- **Kalite filtresi** (sahip kararı, 2026-12-16):
  - Dört kenar satır/sütununun her birinde en az bir ada.
  - En az ada: 3×3 → 5, 4×4 → 7, 5×5 → 9 (2n−1).
  - Çözümde çift köprülü bağlantıların oranı en fazla %70.
- Aday azsa deneme sayısı 10 katına kadar artırılır; kota yine dolmazsa üretici
  durur, eşikleri kendiliğinden değiştirmez.
- Küçük üretici + çözücü: saf C#, seed'li, `System.Random`, Unity API'si
  kullanmaz, editörde bir menüden çalışır. Oyun çalışırken üretim yapılmaz.
- Üretim iki aşamalıdır: önce sayılar raporlanır (zorluk başına kaç aday bulundu,
  teknik dağılımı); asset **sahibin onayından sonra** kaydedilir.
- Zor bulmaca yetmezse eşikler kendiliğinden değiştirilmez; sahibe sorulur.
- **Boyut kotaları** (sahip kararı, 2026-12-16):

  | Zorluk | 3×3 | 4×4 | 5×5 |
  |--------|-----|-----|-----|
  | Kolay (10) | 3 | 4 | 3 |
  | Orta (12)  | – | 6 | 6 |
  | Zor (8)    | – | 4 | 4 |

  Zor bulmacada 3×3 yoktur.
- **İlk oyun:** 1–2. bulmaca 3×3, 3–6. bulmaca 4×4; sonrası kotalara göre
  karışık (üretici sıralar, çalışma anındaki kuyruk ilk açılışta set sırasını
  kullanır).
- **Farklı yerleşim:** seçilen 30 bulmacanın hiçbiri aynı dolu/boş hücre
  desenini paylaşmaz (desen de 8 simetriyle kanonik anahtara çevrilir).
  Doldurulamazsa üretici bunu raporlar, kendiliğinden gevşetmez.
- **Kabul şartı:**
  1. Yalnızca sayı kuralları (en fazla 2 köprü, kesişme yasağı dahil) ile
     **tek çözüm** vardır. Tek parça kuralı çözümde kullanılmaz.
  2. O tek çözüm **tek parça bağlıdır**.
  - Tek parça kuralı oyuncuya anlatılmaz.
- Döndürülmüş/aynalanmış kopyalar elenir: her bulmacanın 8 simetri dönüşümünden
  sözlük sırasında en küçüğü "kanonik anahtar" olur; aynı anahtar ikinci kez
  kabul edilmez.

### 4.1 Zorluk ölçümü (geçici olarak kabul edildi)

Çözücü, insanın kullandığı teknikleri kolaydan zora sırayla dener; bulmacayı
bitirmek için gereken **en zor teknik** ve **adım sayısı** zorluğu belirler.

| Seviye | Teknik |
|--------|--------|
| T1 | Doyma: kalan sayı = komşulara kalan kapasite → hepsi zorunlu. |
| T2 | En az bir: kalan sayı, diğer komşuların kapasitesinden büyükse o komşuya en az 1 köprü zorunlu. |
| T3 | Kesişme çıkarımı: bir köprü, zorunlu bir köprüyü keseceği için elenir. |
| T4 | Deneme: bir varsayımın çelişkiye yol açtığını göstermek (tek seviye derinlik). |

- **Kolay:** yalnız T1–T2 yeter.
- **Orta:** T3 gerekir. (T1–T2 ile çok adım eşiği `MediumMinSteps` üretici ayarında var; şu an 0 = kapalı.)
- **Zor:** T4 gerekir.
- Ek ölçüler (eşitlikte sıralama için): ada sayısı, T4 kullanım sayısı.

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

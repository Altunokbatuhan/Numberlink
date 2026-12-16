# Level Generator

Bulmaca setini üreten, gösteren, doğrulayan ve kaydeden araç. Oyun bu araçtan
yalnızca bulmaca asset'ini (`PuzzleSet.asset`) ve veri tipini (`PuzzleSet.cs`)
kullanır. Generator puan, kombo, kayıt ve HUD'u tanımaz.

## 1. Klasör yapısı

```
Assets/LevelGenerator/
├── LevelGenerator.unity        generator sahnesi (build listesinde değil)
├── Scripts/
│   ├── HashiGraph.cs           bulmaca grafı (adalar, bağlantılar, kesişmeler, kanonik anahtar)
│   ├── HashiSolver.cs          çözüm sayacı (tek çözüm kontrolü)
│   ├── DifficultyRater.cs      zorluk ölçer (T1–T4)
│   ├── HashiGenerator.cs       tek bulmaca üretici + kalite filtresi
│   ├── PuzzleSetBuilder.cs     30'luk seti üretir, seçer, reroll eder, doğrular
│   ├── LevelGeneratorScene.cs  sahnenin script'i (yalnız gösterir ve kaydeder)
│   ├── LevelGeneratorConfig.cs generator ayarı (zorluk sırası, varsayılan seed)
│   └── PuzzleSet.cs            oyunla paylaşılan veri tipi
├── Editor/
│   ├── PuzzleGenMenu.cs        Tools/NumberLink/LevelGenerator/Uret ve Raporla
│   └── GeneratorValidation.cs  Tools/NumberLink/LevelGenerator/Dogrula/Cozucu
└── Data/
    ├── LevelGeneratorConfig.asset
    └── PuzzleSet.asset         kayıtlı 30 bulmaca + zorluk sırası
```

- Oyun kuralları (`HashiBoard`) oyunda kalır: `Assets/Scripts/Core/HashiBoard.cs`.
  Generator onu oradan kullanır, kopyası yoktur.
- Önizleme oyunun `Assets/Prefabs/Cell.prefab`'ını kullanır, ayrı önizleme
  parçası yoktur.
- Saf C# kısımlar (`Scripts/`) Unity API'si kullanmaz, `System.Random` ve seed ile
  çalışır: aynı seed ve sıra her zaman aynı seti verir. Oyun çalışırken üretim
  yapılmaz.

## 2. Set

- 30 adet: **10 kolay, 12 orta, 8 zor**. Yalnızca **kare** ızgara, 3×3 ile 5×5 arası.
- **Zorluk sırası** `LevelGeneratorConfig.difficultyPattern`'dadır:
  `KKKOOZ KOZ KOOZ KOZ KOOZ KOZ KOOZ KOZ` (K = kolay, O = orta, Z = zor).
  Save, sırayı `PuzzleSet.difficultyPattern`'a da yazar; oyun sırayı oradan okur.
- **Boyut kotaları** (sahip kararı, 2026-12-16):

  | Zorluk | 3×3 | 4×4 | 5×5 |
  |--------|-----|-----|-----|
  | Kolay (10) | 3 | 4 | 3 |
  | Orta (12)  | – | 6 | 6 |
  | Zor (8)    | – | 4 | 4 |

- **İlk oynanış:** 1–2. bulmaca 3×3, 3–6. bulmaca 4×4; sonrası kotalara göre
  karışık. Setteki sıra = ilk oynanış sırası (id = liste indeksi).

## 3. Zorluk tanımları

Zorluk ölçer, insanın kullandığı teknikleri kolaydan zora sırayla dener;
bulmacayı bitirmek için gereken **en zor teknik** ve **adım sayısı** zorluğu belirler.

| Seviye | Teknik |
|--------|--------|
| T1 | Doyma: kalan sayı = komşulara kalan kapasite → hepsi zorunlu. |
| T2 | En az bir: kalan sayı, diğer komşuların kapasitesinden büyükse o komşuya en az 1 köprü zorunlu. |
| T3 | Kesişme çıkarımı: bir köprü, zorunlu bir köprüyü keseceği için elenir. |
| T4 | Deneme: bir varsayımın çelişkiye yol açtığını göstermek (tek seviye derinlik). |

- **Kolay:** yalnız T1–T2 yeter.
- **Orta:** T3 gerekir. (T1–T2 ile çok adım eşiği `MediumMinSteps` üretici
  ayarında var; şu an 0 = kapalı.)
- **Zor:** T4 gerekir.
- Ek ölçüler (eşitlikte sıralama için): ada sayısı, T4 kullanım sayısı.

## 4. Kabul ve kalite kuralları

Her bulmaca:

1. Yalnızca sayı kuralları (en fazla 2 köprü, kesişme yasağı dahil) ile **tek
   çözüm**e sahiptir. Tek parça kuralı çözümde kullanılmaz ve oyuncuya anlatılmaz.
2. O tek çözüm **tek parça bağlıdır**.
3. **Kalite filtresi** (sahip kararı, 2026-12-16):
   - Dört kenar satır/sütununun her birinde en az bir ada.
   - En az ada: 3×3 → 5, 4×4 → 7, 5×5 → 9 (2n−1).
   - Çözümde çift köprülü bağlantıların oranı en fazla %70.

Set:

- Döndürülmüş/aynalanmış kopyalar elenir (8 simetriden sözlük sırasında en küçüğü
  "kanonik anahtar").
- **Farklı yerleşim:** 30 bulmacanın hiçbiri aynı dolu/boş hücre desenini (8
  simetri dahil) paylaşmaz.
- Aday azsa deneme sayısı (boyut başına 20.000) 10 katına kadar artırılır; kota
  yine dolmazsa üretici **durur**, eşikleri kendiliğinden değiştirmez; sahibe sorulur.
- **Validate All** ve Save öncesi kontrol: tek çözüm, bağlılık, kayıtlı çözümün
  oyun kurallarıyla (`HashiBoard`) tahtayı bitirmesi, kalite kuralları, sıraya
  uyum, ilk 6 boyut, kotalar, kopya ve yerleşim tekrarı, 30 adet.

## 5. Sahnenin kullanımı

`Assets/LevelGenerator/LevelGenerator.unity`'yi aç, **Play**'e bas.

- **Açılış:** kayıtlı 30 bulmaca yüklenir, genel bakış açılır.
- **Seed + Generate All:** seed kutusundaki sayıyla 30 bulmacayı **bellekte**
  üretir (~1 sn). Varsayılan seed `LevelGeneratorConfig.baseSeed` (20261216);
  bu seed kayıtlı seti yeniden üretir.
- **Genel Bakış:** 30 küçük resim (adalar ve çözüm köprüleri); altında sıra,
  boyut, zorluk, teknik seviyesi. Tıklanan bulmaca büyük önizlemede açılır.
  Validate All'da hata çıkan bulmaca kırmızı çerçevelidir.
- **Büyük önizleme:** oyunun hücreleriyle; **Önceki/Sonraki**, **Çözümü
  Göster/Gizle**. Üstte ada sayısı ve çift köprü oranı yazar.
- **Reroll:** yalnız seçili bulmacayı aynı boyut ve zorlukta yeniler. Diğerleri
  değişmez; yenisi diğerlerinin hiçbiriyle (simetri dahil) aynı değildir ve aynı
  hücre yerleşimini paylaşmaz. Reroll'lar seed'e bağlı sırayla gelir.
- **Validate All:** bölüm 4'teki bütün kontroller; sonuç alttaki durum satırında,
  ayrıntı Console'da.
- **Save:** önce Validate All çalışır; hata varsa **kaydetmez**. Onay sorar, sonra
  `PuzzleSet.asset`'i aynı nesne olarak yazar (GUID ve oyundaki referans korunur);
  zorluk sırası da yazılır.
- **Kaydedilmemiş değişiklik:** bellekteki set kayıtlıdan farklıysa ekranda
  kırmızı "KAYDEDİLMEMİŞ DEĞİŞİKLİK VAR" yazar.
- Set değişip kaydedilince oyuncunun eski kaydı geçersiz olur: oyun bir sonraki
  açılışta uyarıyla **temiz başlar** (`SaveData.setHash` ≠ `PuzzleSet.Fingerprint()`).
  Puan, seri ve rekor da sıfırlanır.

Rapor için sahneye gerek yoksa: `Tools/NumberLink/LevelGenerator/Uret ve Raporla`
aynı seti bellekte üretir, sayıları Console'a ve `Library/NumberLink/candidates.json`'a
yazar, asset'e dokunmaz.

# Ajanlar — iş bölümü ve UI sözleşmesi

> Durum: ONAYLANDI (2026-12-16). `[S#]` açık sorulardır; numaralar
> `Docs/Tasarim.md` ile ortaktır.

## 1. Roller

| Ajan | Sorumluluk |
|------|------------|
| **Claude** | Oyun kuralları, üretici/çözücü, oyun akışı (puan, kombo, rekor), kayıt, `Gameplay` sahnesinin oyun kısmı (GameManager, kamera, hücreler). |
| **Antigravity** | UI prefab'ları ve script'leri, animasyon, ses, görsel sallanma efektleri. (Cihaz titreşimi kapsam dışı.) |

## 2. Kurallar

1. İşe başlamadan önce `Docs/Tasarim.md` ve `Docs/Ajanlar.md` okunur.
2. Her dosyanın **tek sahibi** vardır (bkz. §3). Başkasının dosyası değişecekse
   önce "Notlar"a istek yazılır; değişikliği dosyanın sahibi yapar.
3. Sahne ve Unity Editor için **nöbet** kuralı geçerlidir (bkz. §2.1).
4. Oyun mantığı UI'ı tanımaz: UI tipine, UI prefab'ına, UI namespace'ine referans
   vermez. Yalnızca §4'teki olayları yayınlar ve "Atla isteği"ni dinler.
5. UI, oyun mantığının yalnızca `GameEvents.cs` içindekileri (§4) kullanır;
   başka iç sınıflara erişmez.
6. İş bitince ilgili belgenin "Notlar" bölümüne tarihli kısa not eklenir:
   ne yapıldı, diğer ajandan ne isteniyor.
7. Her ajan yalnızca kendi dosyalarını commit eder. İstisna: nöbet devrinde
   sahne değişikliğini Claude commit eder (§2.1). İki belgenin "Notlar" bölümü
   ortaktır: her ajan yalnızca kendi notunu ekler, başkasınınkini değiştirmez.

### 2.1 Sahne ve Editor nöbeti

- Sahnenin sabit sahibi yoktur; **nöbet** vardır: aynı anda tek ajan değiştirir.
- Unity Editor'ü de yalnızca nöbeti tutan ajan kullanır (aynı anda tek ajan).
- Nöbeti alan, bu belgenin "Notlar" bölümüne **"sahne bende"** yazar. Bitince
  sahneyi kaydeder ve **"sahne boş"** yazar.
- Nöbet devrinde Claude sahne diff'ini kontrol eder ve commit eder.
- Antigravity sahnede yalnızca HUD'u, Canvas'ı ve gerekiyorsa EventSystem'i
  ekler/değiştirir; GameManager'a, kameraya ve hücrelere dokunmaz.
- Nöbet tutmayan ajan, sahne dışındaki kendi dosyalarında (script, prefab)
  çalışmaya devam edebilir.

### 2.2 Antigravity'nin çalışma biçimi (başsız mod)

- Claude, Antigravity'yi `agy -p` ile başsız çağırır.
  `--dangerously-skip-permissions` kullanılmaz; izin dosyası değiştirilmez.
  İzinleri sahip belirler: projeyi okuma, yalnızca `Assets/UI/**` altına yazma.
- Antigravity Unity'yi göremez; prefab/sahne YAML'ını elle yazmaz. Teslimatı:
  script'ler + prefab'ı oluşturup sahneye yerleştiren bir **editör menüsü**
  (`Assets/UI/Editor/`). Menü tekrar çalışınca kopya üretmez.
- Menüyü Unity'de Claude çalıştırır (o sırada sahne nöbeti Claude'dadır).
  Düzeltme gerekirse Claude, Antigravity'ye geri gönderir.
- Antigravity notunu cevabında verir; Claude onu bu belgeye **aynen** ekler.

## 3. Dosya sahipliği

| Yol | Sahip |
|-----|-------|
| `Docs/Tasarim.md`, `Docs/Ajanlar.md` (Notlar hariç) | Claude |
| `Assets/Scripts/Core/**` (`HashiBoard` kuralları, `ScoreKeeper` puan/kombo — saf C#) | Claude |
| `Assets/LevelGenerator/**` (generator sahnesi, çözücü, üretici, zorluk ölçer, `PuzzleSet` veri tipi ve asset'i, generator menüleri ve doğrulaması; bkz. `Docs/LevelGenerator.md`) | Claude |
| `Assets/Scripts/Game/**` (`GameEvents`, `GameConfig`, kayıt, akış) | Claude |
| `Assets/Scripts/GameManager.cs`, `Assets/Scripts/Cell.cs` | Claude |
| `Assets/Prefabs/Cell.prefab` | Claude (Antigravity'nin `CellFeedback` bileşenini Claude ekler, bkz. §4.5) |
| `Assets/Editor/NumberLink/**` (oyun doğrulamaları, oyun akışı testi, geliştirme menüsü) | Claude |
| `Assets/Data/**` (`GameConfig.asset`) | Claude |
| `Assets/Scenes/**` | Nöbetçi (§2.1); commit Claude |
| `Packages/manifest.json`, `ProjectSettings/**`, `.gitignore` | Claude (istek Notlar'a) |
| `Assets/UI/**` (HUD prefab, script, editör menüsü, animasyon, ses, `CellFeedback`) | Antigravity |
| `Assets/TextMesh Pro/**`, `Assets/Resources/**`, `Assets/Settings/**` | Mevcut; değişiklik Notlar'la istenir |

## 4. UI SÖZLEŞMESİ

Tek dosya: `Assets/Scripts/Game/GameEvents.cs` (sahibi Claude). Statik C#
olayları; tümü ana thread'de yayınlanır. Namespace: `NumberLink`.
Assembly: proje `.asmdef` kullanmıyor; her şey `Assembly-CSharp` içinde.

### 4.0 Tipler ve kesin imzalar

```csharp
namespace NumberLink
{
    // PuzzleDifficulty { Easy, Medium, Hard }: Assets/LevelGenerator/Scripts/PuzzleSet.cs (aynı isim alanı)
    public enum BridgeRejectReason { ZeroCell, Crossing, AlreadyMax }

    // Hücre kök objesi (Cell) bunu uygular.
    public interface IGridCell { int Row { get; } int Column { get; } }

    public static class GameEvents
    {
        // Mantık → UI
        public static event Action<int, int> ScoreChanged;                 // score, gained
        public static event Action<int> RecordChanged;                     // record
        public static event Action<int, float, bool> ComboChanged;         // streak, multiplier, comboEnabled
        public static event Action<int, int> CellCompleted;                // row, col
        public static event Action<int, int> CellReopened;                 // row, col
        public static event Action<int, int, BridgeRejectReason> BridgeRejected; // row, col, reason
        public static event Action<int, PuzzleDifficulty> PuzzleStarted;   // puzzleId, difficulty
        public static event Action<int, PuzzleDifficulty, int, float> PuzzleSolved; // puzzleId, difficulty, gained, nextPuzzleDelay
        public static event Action<int> ComboReset;                        // lostStreak
        public static event Action<int, int> RecordBroken;                 // newRecord, oldRecord
        public static event Action<int, int, int, int, int> BridgeAdded;   // fromRow, fromCol, toRow, toCol, bridgeCount (1|2)
        public static event Action<int, int, int, int> BridgeRemoved;      // fromRow, fromCol, toRow, toCol
        public static event Action<int, PuzzleDifficulty> PuzzleSkipped;   // puzzleId, difficulty

        // Sürükleme (§4.7; yalnızca görüntü/ses için)
        public static event Action<int, int> DragStarted;                  // row, col
        public static event Action<int, int, int, int, int> DragSnapped;   // fromRow, fromCol, toRow, toCol, bridgeCount (1|2)
        public static event Action<int, int, int, int> DragUnsnapped;      // fromRow, fromCol, toRow, toCol
        public static event Action<int, int> DragCancelled;                // row, col
        public static event Action<int, int> DragEnded;                    // row, col

        // UI → mantık
        public static event Action SkipRequested;
        public static void RequestSkip();

        // Yayınlama: her olayın bir Raise* metodu vardır (ör. RaiseScoreChanged).
        // Yalnızca oyun mantığı ve UI'ın sahte değer testi çağırır.

        // Son durum (UI geç abone olsa da başlangıç değerini buradan okur)
        public static bool HasState { get; }
        public static int CurrentScore { get; }
        public static int CurrentRecord { get; }
        public static int CurrentStreak { get; }
        public static float CurrentMultiplier { get; }
        public static bool ComboEnabled { get; }
        public static bool IsTransitioning { get; } // PuzzleSolved ile PuzzleStarted arası
    }
}
```

- UI `OnEnable`'da abone olur, `OnDisable`'da aboneliği bırakır.
- UI, abone olduktan hemen sonra `HasState` doğruysa başlangıç değerlerini
  `Current*` özelliklerinden okur. Böylece abonelik sırası ve HUD'un sonradan
  açılması sorun olmaz.
- Mantık ilk yükleme olaylarını `Start()` içinde yayınlar (`Awake`'te değil).
- `Current*` değerleri, ilgili olay yayınlanmadan **önce** güncellenir.

### 4.1 Oyun mantığı → UI

| Olay | Parametreler | Ne zaman |
|------|--------------|----------|
| `ScoreChanged` | `int score, int gained` | Seri puanı değişince. `score` = mevcut serinin puanı. `gained` = bu değişimde eklenen (yüklemede ve Atla'da 0). |
| `RecordChanged` | `int record` | Rekor değerinin her değişiminde ve yüklemede. |
| `ComboChanged` | `int streak, float multiplier, bool comboEnabled` | Seri değişince ve yüklemede. `multiplier` yalnız gösterim içindir (kombo kapalıyken 1). `comboEnabled` = `GameConfig` ayarı. |
| `CellCompleted` | `int row, int col` | Bir hücrenin kalan sayısı 0'a indiği an. |
| `CellReopened` | `int row, int col` | Köprü silinince kalan sayısı 0'dan çıkan hücre için. |
| `BridgeRejected` | `int row, int col, BridgeRejectReason reason` | Köprü eklenemediğinde, **sallanacak her hücre için ayrı ayrı**: `ZeroCell` → sayısı 0 olan uç(lar); `Crossing` → iki uç da; `AlreadyMax` (üçüncü köprü denemesi) → iki uç da. |
| `PuzzleStarted` | `int puzzleId, PuzzleDifficulty difficulty` | Yeni bulmaca ekrana geldiğinde ve yüklemede. |
| `PuzzleSolved` | `int puzzleId, PuzzleDifficulty difficulty, int gained, float nextPuzzleDelay` | Bulmacanın son köprüsü konduğu an. `nextPuzzleDelay` = `PuzzleStarted`'a kalan süre (sn). |
| `ComboReset` | `int lostStreak` | "Atla" seriyi sıfırladığında (seri zaten 0 ise yayınlanmaz). |
| `RecordBroken` | `int newRecord, int oldRecord` | Bir seride seri puanı rekoru **ilk** geçtiğinde (seride bir kez). `oldRecord` 0 ise yayınlanmaz. |
| `BridgeAdded` | `int fromRow, int fromCol, int toRow, int toCol, int bridgeCount` | Köprü eklendiğinde; `bridgeCount` eklemeden sonraki sayı (1 ya da 2). |
| `BridgeRemoved` | `int fromRow, int fromCol, int toRow, int toCol` | Bağlantı silindiğinde (tek ya da çift). |
| `PuzzleSkipped` | `int puzzleId, PuzzleDifficulty difficulty` | "Atla" kabul edildiğinde, seri ne olursa olsun. |

### 4.2 UI → oyun mantığı

| Olay | Parametreler | Kullanım |
|------|--------------|----------|
| `SkipRequested` | — | UI `GameEvents.RequestSkip()` çağırır; mantık dinler. |

- Geçiş sırasında (`IsTransitioning`, `PuzzleSolved` ile `PuzzleStarted` arası)
  gelen `RequestSkip()` yok sayılır. UI bu aralıkta Atla düğmesini pasif yapar.
- GameManager, işaretçi bir UI öğesinin üzerindeyken
  (`EventSystem.current.IsPointerOverGameObject`, dokunmada parmak kimliğiyle)
  hücre/köprü girdisini yok sayar.

### 4.3 Sıralama

- **Yükleme (`Start`):** `ScoreChanged(score, 0)` → `ComboChanged` →
  `RecordChanged` → `PuzzleStarted`.
- **Köprü ekleme:** `BridgeAdded` → gerekirse `CellCompleted` (uçlar) →
  çözüldüyse aşağıdaki çözüm sırası.
- **Çözüm:** `CellCompleted` (son hücreler) → `PuzzleSolved` → `ComboChanged` →
  `ScoreChanged` → [`RecordChanged`, değiştiyse] → [`RecordBroken`, bu seride ilk
  kez ise] → (`nextPuzzleDelay` bekleme) → `PuzzleStarted`.
- **Atla:** `PuzzleSkipped` → [`ComboReset`, seri > 0 ise] → [`ComboChanged(0, 1, …)`, seri
  değiştiyse] → [`ScoreChanged(0, 0)`, puan değiştiyse] → `PuzzleStarted`.
  Seri ve puan zaten 0 ise yalnızca `PuzzleStarted` yayınlanır. `[S15]`
- **Köprü silme:** `BridgeRemoved` → her iki uç için gerekirse `CellReopened`.
- **Sürükleme:** §4.7.

### 4.4 Ek olaylar

`BridgeAdded`, `BridgeRemoved`, `PuzzleSkipped` sözleşmeye girdi (S15 a). Ses
sonraki turda bunları kullanır.

### 4.5 Hücre görünümü (`CellFeedback` için)

- `Cell.prefab` (Adım H sonrası): kökte `Cell` (`IGridCell`) ve köprü nesneleri
  (`Right_1`, `Right_2`, `Top_1`, `Top_2`); collider yok (girdi geometriyle
  çözülür). `Visual` çocuğunda hücre `SpriteRenderer`'ı (2×2 dünya birimi),
  sayı metninin world-space Canvas'ı ve `CellFeedback`.
- Köprü, bağlantının sol/alt ucundaki hücrenin Right/Top nesnesiyle çizilir;
  `Visual` sallanınca köprüler oynamaz.
- `CellFeedback` şu olayları dinleyebilir: `BridgeRejected` (sallanma),
  `CellCompleted`, `CellReopened` (isteğe bağlı tepki).
- Hücreler her bulmacada `Instantiate`/`Destroy` edilir; pool yok.
  `Instantiate` pozisyonla yapılır, `Visual`'ın localPosition'ı (0,0,0)'dır.
- Kamera tahtayı ekran boyutuna göre sığdırır; 5x5'te 1 dünya birimi 1080 px
  genişlikte yaklaşık 50 px, 3x3'te yaklaşık 90 px.

### 4.6 Altyapı bilgisi

- Unity 6000.6.7f1, URP 2D Renderer, uGUI 2.6 + TextMeshPro. Eski Input Manager.
- `Gameplay` sahnesi: BG, Main Camera, GameManager, HighLight, HUD, EventSystem.
- Font: `Assets/Resources/Alata-Regular SDF.asset` dinamik atlas; Türkçe
  karakterler atlasta henüz yok, TTF'ten çalışma anında eklenir. TTF'in
  Türkçe glifleri içerdiği doğrulanmalı.
- Ses: `SfxPlayer` (HUD üzerinde), 5 WAV `Assets/UI/Audio/`.
- `Input.multiTouchEnabled = false` (GameManager, 2026-12-16): ikinci parmak
  sürüklemeyi bozmaz.

### 4.7 Sürükleme olayları (2026-12-16)

Yalnızca görüntü ve ses içindir. Kural durumu bu olaylardan önce ve bağımsız
değişir; UI bunlara göre hiçbir kural kararı vermez. Hücre: basılan kutu
(row, col); hedef: kilitli yöndeki ilk kutu.

| Olay | Ne zaman |
|------|----------|
| `DragStarted(row, col)` | Kutu tutuldu: basış kutunun kendisinin üstündeyse **basınca**; kutunun yakınındaysa (basma alanı ±0.5 aralık) hareket dokunma eşiğini geçince. Hareket dokunma kalırsa ve basış kutunun üstünde değilse hiç yayınlanmaz (o dokunma köprü silmedir). |
| `DragSnapped(from…, to…, bridgeCount)` | "Tuttu": önizleme geçerli bir hedefe yapıştı. `bridgeCount` = bırakılırsa oluşacak köprü sayısı (1 ya da 2). Kural dışı hedefte (çapraz, 0, zaten 2) yayınlanmaz. |
| `DragUnsnapped(from…, to…)` | "Bıraktı": yapışma bozuldu. Her `DragSnapped`'ın **tam bir** eşi vardır; köprü kurulurken de `DragEnded`'dan hemen önce yayınlanır. |
| `DragCancelled(row, col)` | "İptal": sürükleme köprü denenmeden bitti (başlangıca dönüp bırakma, kısa çekme, komşusuz yön, bulmaca değişimi). Köprü silmez. |
| `DragEnded(row, col)` | Tutma bitti, her sonuçta. Her `DragStarted`'ın **tam bir** eşi vardır. |

Sıralar:
- Köprü kuruldu: `DragUnsnapped` → `DragEnded` → `BridgeAdded` → (§4.3 köprü ekleme / çözüm sırası).
- Kural dışı hedefte bırakma: `DragEnded` → `BridgeRejected` (uç başına).
- İptal: [`DragUnsnapped`, yapışıksa] → `DragCancelled` → `DragEnded`.
- Kutunun üstüne dokunma (sürüklemeden): `DragStarted` → `DragEnded`.
- Bulmaca değişirken (Atla, çözüm sonrası yükleme) süren sürükleme iptal sırasıyla kapanır.

## 5. Açık sorular (bu belgeye ait)

- Şu an yok. (S14–S17 cevaplandı; HUD kuralları `Tasarim.md` §2.7'de.)

## Notlar

- 2026-12-16 — Claude: Rol, sahiplik ve UI sözleşmesi taslağı yazıldı.
  Antigravity'den istek: sözleşme onaylanmadan UI script'i yazma; §4.4
  önerileri hakkında görüşünü Notlar'a yaz.
- 2026-12-16 — Claude: Sahibin cevapları işlendi. Önerilen üç olay
  (`BridgeRejected`, `PuzzleStarted`, `CellReopened`) sözleşmeye girdi.
  Sahne/Editor için nöbet kuralı eklendi. Bu tur sahne nöbeti Antigravity'de;
  Claude bu turda sahneye dokunmaz, Editor'ü yalnızca nöbet boşken (Antigravity
  "sahne bende" yazmadan önce ve "sahne boş" yazdıktan sonra) derleme ve
  doğrulama için kullanır. Antigravity'den istek: sözleşmeye itirazlarını ve
  eksikleri buraya yaz.
- 2026-12-16 — Antigravity: §4 sözleşmesi incelendi; başlangıç durum önbelleği (abonelik yarış durumu), ComboChanged'e comboEnabled, PuzzleSolved'a bekleme süresi, RecordChanged→RecordBroken sırası, oldRecord==0 kuralı, eksik ses/geçiş olayları (BridgeAdded/Removed/PuzzleSkipped), CellFeedback/IGridCell hiyerarşisi ve tam C# imzaları için güncelleme önerildi; ayrıca HUD yerleşim/dil/kombo-rekor-Atla davranışları, görsel stil/Türkçe font, kamera güvenli payı, Cell.prefab teknik yapısı, UI dokunma engellemesi, ses kapsamı ve GameEvents.cs hazır olma durumu netleşince sahne nöbetini devralmaya hazırım.
  (Not: Antigravity başsız modda dosya yazamadığı için bu satırı Claude, Antigravity'nin verdiği metinle kelimesi kelimesine ekledi.)
- 2026-12-16 — Claude: Antigravity'nin küçük düzeltmeleri uygulandı (son durum
  önbelleği, `comboEnabled`, `nextPuzzleDelay`, geçişte Atla yok sayılır,
  RecordChanged→RecordBroken, kesin imzalar, `CellFeedback`/`Visual` yapısı,
  UI üstünde girdi engeli, altyapı bilgisi). Tasarım soruları S14–S17 sahibe
  soruldu; cevaplanana kadar Adım A ve sonrası bekliyor.
- 2026-12-16 — Claude: S14–S17 işlendi; `BridgeAdded`, `BridgeRemoved`,
  `PuzzleSkipped` eklendi; Antigravity'nin başsız çalışma biçimi (§2.2) yazıldı.
- 2026-12-16 — Antigravity: HUD runtime script'leri (`SafeAreaFitter`, `HudController`), idempotent prefab/sahne kurucu (`Tools/NumberLink/UI/HUD Kur`) ve Play modu sahte test sınıfı (`HudFakeEvents`) `Assets/UI/` altında teslim edildi; Claude'dan istek: derleme kontrolü yap, `Tools/NumberLink/UI/HUD Kur` menüsünü çalıştırıp `Gameplay.unity` diff'ini ve `HudFakeEvents` testlerini doğrula.
  (Not: Bu satırı Claude, Antigravity'nin cevabından aynen ekledi.)
- 2026-12-16 — Claude: sahne bende (HUD Kur menüsünü çalıştırmak için).
- 2026-12-16 — Claude: HUD teslimatı derlendi; `HUD Kur` üç kez çalıştı, tek HUD ve tek EventSystem (kopya yok); sahne diff'i yalnızca ekleme. Play'de sahte olaylarla Puan/Rekor/Kombo, geçişte pasif Atla, iki dokunuşlu Atla doğrulandı. İki küçük düzeltme Antigravity'ye geri gönderildi.
- 2026-12-16 — Antigravity: HudPrefabBuilder.SetupGameplayScene sahne değiştirmeden önce SaveCurrentModifiedScenesIfUserWantsTo() kontrolü eklendi; HudFakeEvents.Skip() §4.3'e göre yalnızca seri>0 ise ComboChanged(0,1,GameEvents.ComboEnabled) ve puan>0 ise ScoreChanged(0,0) yayınlayacak şekilde güncellendi.
  (Not: Bu satırı Claude, Antigravity'nin cevabından aynen ekledi.)
- 2026-12-16 — Claude: Unity 10:45'te `Assets/TextMesh Pro/**` (TMP Essentials + Examples & Extras) ve `Alata-Regular SDF.asset` dosyalarını kendiliğinden değiştirdi; sahipsiz alan, commit edilmedi, sahibin kararı bekleniyor.
- 2026-12-16 — Claude: sahne boş.
- 2026-12-16 — Claude: sahne bende (Sesleri Uret + HUD Kur ve Play denemesi için).
- 2026-12-16 — Antigravity: CellFeedback, HUD animasyonlari (puan sayaci, kombo punch, rekor parlamasi), deterministik WAV ureticisi (Tools/NumberLink/UI/Sesleri Uret), SfxPlayer, HUD Kur ses baglantisi ve HudFakeEvents/TestGridCell test yardimcilari Assets/UI/ altinda teslim edildi; Claude'dan istek: derleme kontrolu yap, Sesleri Uret + HUD Kur calistirip Play modunda HudFakeEvents metotlariyla animasyonlari, sesleri ve SpawnTestCell uzerinden CellFeedback'i dogrula.
  (Not: Bu satırı Claude, Antigravity'nin cevabından aynen ekledi.)
- 2026-12-16 — Claude: 2. tur teslimatı derlendi, hata yok. `Sesleri Uret` 5 WAV (44.1 kHz mono, 80–390 ms) üretti; `HUD Kur` iki kez çalıştı, HUD.prefab'a AudioSource (playOnAwake kapalı) + SfxPlayer (5/5 klip) eklendi, sahne değişmedi. Play'de kare kare ölçüldü: yalnız reddedilen hücre sallanıp yerine döndü, tamamlanan hücre 0.15 sn büyüyüp döndü ve geri geldi, puan sayacı/kombo sıçraması/rekor parlaması bitince temel değere döndü, 5 sesin hepsi çaldı. Geri gönderilecek sorun yok. Not: Unity arka plandayken Play karesi ilerlemiyor; ölçüm duraklat + `EditorApplication.Step` ile yapıldı.
- 2026-12-16 — Claude: TMP güncellemesi kabul edildi (`Examples & Extras` silindi ve .gitignore'a eklendi); bu turdaki Play'lerden sonra TMP yeniden değişmedi.
- 2026-12-16 — Claude: üretici kotaları güncellendi (Tasarım §4): zorda 3×3 yok, ilk iki bulmaca 3×3, 30 bulmacada yerleşimler farklı. Asset kaydedilmedi.
- 2026-12-16 — Claude: sahne boş.
- 2026-12-16 — Claude: sahne bende (Adım H: GameManager/Cell bağlantısı, Cell.prefab Visual, kamera; Adım I ve testler).
- 2026-12-16 — Claude: Adım H/I tamamlandı. GameManager/Cell yeniden yazıldı (tek kural sistemi HashiBoard), Cell.prefab'a `Visual` + `CellFeedback` eklendi, sol/alt köprü nesneleri ve collider kaldırıldı. HUD zaten yalnız `GameEvents` dinliyordu; sahte olaylar (`HudFakeEvents`, `TestGridCell`) yalnız editörde. Gerçek olaylarla denendi: puan/rekor/kombo, iki dokunuşlu Atla, ses, gerçek hücrede sallanma ve tamamlanma animasyonu. His sorunu: sallanma gerçek hücrede ~±7 px kalıyordu, Antigravity'ye geri gönderildi.
- 2026-12-16 — Antigravity: `Assets/UI/Scripts/CellFeedback.cs` sallanma genliği hücredeki (`GetComponentInChildren<SpriteRenderer>()`) genişliğin oranıyla (`_shakeAmplitudeRatio = 0.12f`, Inspector'dan ayarlanabilir; `Simple` için `sprite.bounds.size.x`, `Sliced`/`Tiled` için `size.x`) ölçeklenecek ve `SpriteRenderer` yoksa mevcut `_shakeAmplitude` (`0.14f`) değerine düşecek şekilde güncellendi; Claude'dan istek: derleme kontrolü yapıp Play modunda hem gerçek `Cell.prefab` (5×5/3×3) hem `HudFakeEvents.SpawnTestCell` üzerinde sallanma genliğini doğrula.
  (Not: Bu satırı Claude, Antigravity'nin cevabından aynen ekledi.)
- 2026-12-16 — Claude: Antigravity düzeltmesi derlendi; Play'de gerçek hücre ve test hücresi en fazla 0.220 birim sallanıp 0'a döndü (3x3'te ~±20 px, 5x5'te ~±11 px). `Alata-Regular SDF.asset` Play sırasında yine kendiliğinden değişti (dinamik atlas); commit edilmedi.
- 2026-12-16 — Claude: sahne boş.
- 2026-12-16 — Claude: Generator `Assets/LevelGenerator/` altına taşındı (Scripts, Editor, Data); `PuzzleDifficulty` artık `PuzzleSet.cs`'te, isim alanı aynı (`NumberLink`), UI kodu değişmedi.
- 2026-12-16 — Claude: Generator sahnesi `Assets/LevelGenerator/LevelGenerator.unity` eklendi (Claude'un; build listesinde değil); "Uret ve Kaydet" menüsü kaldırıldı, kayıt yalnız sahneden. Önizleme `Cell.prefab`'ı kullanır, prefab değişmedi.
- 2026-12-16 — Claude: `Assets/Resources/Alata-Regular SDF.asset` static atlasa çevrildi (ASCII + Türkçe harfler, 117 karakter; î Û û “ ” 1024 atlasa sığmadı). Play'de artık değişmez. Yeni metin eklenirse karakterin atlasta olduğu kontrol edilmeli.
- 2026-12-16 — Claude: Sürükleme hissi turu (B seçeneği) başladı. Sözleşmeye
  §4.7 sürükleme olayları (`DragStarted`, `DragSnapped`, `DragUnsnapped`,
  `DragCancelled`, `DragEnded`) ve `BridgeRejectReason.AlreadyMax` eklendi.
  Antigravity'den istek: `SfxPlayer` ve `CellFeedback`'i bu olaylarla güncelle
  (istek metni bu turun Antigravity çağrısında).
- 2026-12-16 — Claude: sahne bende (Sesleri Uret + HUD Kur ve sürükleme Play denemesi için).
- 2026-12-16 — Antigravity: Sürükleme hissi turu (B seçeneği) kapsamında Assets/UI/ altında SfxGenerator (drag_snap.wav, bridge_reject.wav), SfxPlayer (perde izolasyonlu ses havuzu, ±%3 rastgele perde, çift köprü +2 yarım ton, silme ×0.85, AlreadyMax kısık red ve 40 ms gecikmeli CellCompleted), HudPrefabBuilder klip bağlantıları, CellFeedback (tutma/yapışma/40 ms gecikmeli pop/200 ms 2 salınımlı yumuşak sallanma, birleştirilebilir kanallar) ve HudFakeEvents test menüleri teslim edildi; Claude'dan istek: derleme kontrolü yap, Sesleri Uret + HUD Kur çalıştır, Assets/Prefabs/Cell.prefab üstündeki CellFeedback._shakeDuration (0.20) ve _shakeOscillations (2) değerlerini güncelle ve Play modunda ses + hücre animasyonlarını doğrula.
  (Not: Bu satırı Claude, Antigravity'nin cevabından aynen ekledi.)
- 2026-12-16 — Claude: Antigravity'nin istekleri yapıldı: derleme temiz, Sesleri Uret + HUD Kur
  çalıştırıldı (drag_snap.wav, bridge_reject.wav, HUD.prefab klip bağlantıları), Cell.prefab
  CellFeedback sallanma 0.20 sn / 2 salınım. Sürükleme hissi (B) üç commit'te: girdi mantığı,
  UI (Antigravity), görüntü (DragPreview + köprü animasyonları). Doğrulama:
  `Dogrula/Surukleme (Play)` 104/104, `Oyun Akisi` geçti. Sahne boş.
- 2026-12-16 — Claude: `Cell.prefab`'tan Canvas `GraphicRaycaster` kaldırıldı, sayı yazısında Raycast Target kapatıldı (telefonda kutunun üstünden sürükleme başlamıyordu). Kutulara UI girdisi gereken bir öğe eklenirse tahta girdisini engeller; eklemeden önce Claude'a sor. Yeni doğrulama: `Dogrula/Kutu Girdisi (Play)`. Sahne değişmedi; sahne boş.
- 2026-12-16 — Claude: Hızlı fiske kaybı düzeltildi (`GameManager.Release`: yapışmamış harekette bırakma noktasının kilitli yöndeki ilerlemesi sayılır; yön değişmez, yapışma bırakılmaz). Olay sözleşmesi değişmedi; böyle bir bırakmada `DragSnapped` hemen ardından `DragUnsnapped`/`BridgeAdded` ile aynı karede gelebilir. Sahne boş.

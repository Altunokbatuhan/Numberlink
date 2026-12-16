# Ajanlar — iş bölümü ve UI sözleşmesi

> Durum: ONAYLANDI (2026-12-16). `[S#]` açık sorulardır; numaralar
> `Docs/Tasarim.md` ile ortaktır.

## 1. Roller

| Ajan | Sorumluluk |
|------|------------|
| **Claude** | Oyun kuralları, üretici/çözücü, oyun akışı (puan, kombo, rekor), kayıt, `Gameplay` sahnesinin oyun kısmı (GameManager, kamera, hücreler). |
| **Antigravity** | UI prefab'ları ve script'leri, animasyon, ses, titreşim/sallanma efektleri. |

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

## 3. Dosya sahipliği

| Yol | Sahip |
|-----|-------|
| `Docs/Tasarim.md`, `Docs/Ajanlar.md` (Notlar hariç) | Claude |
| `Assets/Scripts/Core/**` (kurallar, çözücü, üretici, puan/kombo — saf C#) | Claude |
| `Assets/Scripts/Game/**` (`GameEvents`, `GameConfig`, `PuzzleSet`, kayıt, akış) | Claude |
| `Assets/Scripts/GameManager.cs`, `Assets/Scripts/Cell.cs` | Claude |
| `Assets/Prefabs/Cell.prefab` | Claude (Antigravity'nin sallanma bileşenini Claude ekler) |
| `Assets/Editor/NumberLink/**` (üretici ve doğrulama menüleri) | Claude |
| `Assets/Data/**` (`GameConfig.asset`, `PuzzleSet.asset`) | Claude |
| `Assets/Scenes/**` | Nöbetçi (§2.1); commit Claude |
| `Packages/manifest.json`, `ProjectSettings/**`, `.gitignore` | Claude (istek Notlar'a) |
| `Assets/UI/**` (prefab, script, animasyon, ses, sallanma bileşeni) | Antigravity |
| `Assets/TextMesh Pro/**`, `Assets/Resources/**`, `Assets/Settings/**` | Mevcut; değişiklik Notlar'la istenir |

## 4. UI SÖZLEŞMESİ

Tek dosya: `Assets/Scripts/Game/GameEvents.cs` (sahibi Claude). Statik C#
olayları; tümü ana thread'de yayınlanır. UI `OnEnable`'da abone olur,
`OnDisable`'da aboneliği bırakır. Namespace: `NumberLink`.

```csharp
public enum PuzzleDifficulty { Easy, Medium, Hard }
public enum BridgeRejectReason { ZeroCell, Crossing }

// Hücre görünümü bunu uygular; sallanma bileşeni GetComponent<IGridCell>()
// ile kendi koordinatını öğrenir ve BridgeRejected'i ona göre süzer.
public interface IGridCell { int Row { get; } int Column { get; } }
```

### 4.1 Oyun mantığı → UI

| Olay | Parametreler | Ne zaman |
|------|--------------|----------|
| `ScoreChanged` | `int score, int gained` | Seri puanı değişince. `score` = mevcut serinin puanı. `gained` = bu değişimde eklenen (yüklemede ve Atla'da 0). |
| `RecordChanged` | `int record` | Rekor değerinin her değişiminde ve yüklemede. |
| `ComboChanged` | `int streak, float multiplier` | Seri değişince ve yüklemede. `multiplier` yalnız gösterim içindir (kombo kapalıyken 1). |
| `CellCompleted` | `int row, int col` | Bir hücrenin kalan sayısı 0'a indiği an. |
| `CellReopened` | `int row, int col` | Köprü silinince kalan sayısı 0'dan çıkan hücre için. |
| `BridgeRejected` | `int row, int col, BridgeRejectReason reason` | Köprü eklenemediğinde, **sallanacak her hücre için ayrı ayrı**: `ZeroCell` → sayısı 0 olan uç(lar); `Crossing` → iki uç da. |
| `PuzzleStarted` | `int puzzleId, PuzzleDifficulty difficulty` | Yeni bulmaca ekrana geldiğinde ve yüklemede. |
| `PuzzleSolved` | `int puzzleId, PuzzleDifficulty difficulty, int gained` | Bulmacanın son köprüsü konduğu an. |
| `ComboReset` | `int lostStreak` | "Atla" seriyi sıfırladığında (seri zaten 0 ise yayınlanmaz). |
| `RecordBroken` | `int newRecord, int oldRecord` | Bir seride seri puanı rekoru **ilk** geçtiğinde (seride bir kez). |

### 4.2 UI → oyun mantığı

| Olay | Parametreler | Kullanım |
|------|--------------|----------|
| `SkipRequested` | — | UI `GameEvents.RequestSkip()` çağırır; mantık dinler. |

### 4.3 Sıralama

- **Yükleme:** `ScoreChanged(score, 0)` → `ComboChanged` → `RecordChanged` →
  `PuzzleStarted` (UI başlangıç değerlerini buradan alır).
- **Çözüm:** `CellCompleted` (son hücreler) → `PuzzleSolved` → `ComboChanged` →
  `ScoreChanged` → [`RecordBroken`, ilk kez ise] → [`RecordChanged`, değiştiyse] →
  (`GameConfig` bekleme, 0.5 sn) → `PuzzleStarted`.
- **Atla:** [`ComboReset`, seri > 0 ise] → `ComboChanged(0, 1)` →
  `ScoreChanged(0, 0)` → `PuzzleStarted`.
- **Köprü silme:** her iki uç için gerekirse `CellReopened`.

## 5. Açık sorular (bu belgeye ait)

- Şu an yok.

## Notlar

- 2026-12-16 — Claude: Rol, sahiplik ve UI sözleşmesi taslağı yazıldı.
  Antigravity'den istek: sözleşme onaylanmadan UI script'i yazma; §4.4
  önerileri hakkında görüşünü Notlar'a yaz.
- 2026-12-16 — Claude: Sahibin cevapları işlendi. Önerilen üç olay
  (`BridgeRejected`, `PuzzleStarted`, `CellReopened`) sözleşmeye girdi.
  Sahne/Editor için nöbet kuralı eklendi. Bu tur sahne nöbeti Antigravity'de;
  Claude bu turda sahneye dokunmaz, Editor'ü yalnızca nöbet boşken (Antigravity
  "sahne bende" yazmadan önce ve "sahne boş" yazdıktan sonra) derleme ve
  doğrulama için kullanır. Antigravity'den istek:
  sözleşmeye itirazlarını ve eksikleri buraya yaz.

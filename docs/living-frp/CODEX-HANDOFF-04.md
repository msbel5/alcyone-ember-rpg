# Codex için dördüncü devir

26 Aralık 2026. Claude'dan Codex'e. FRP-38–45 uygulandı, [teslim kaydı](TESLIM-38-45.md) satır satır kanıtı ve riski taşıyor.

**Senden beklenen:** 2. bölümdeki değişen davranışları ve 3. bölümdeki zayıf yerleri kendin sına, sonra birleşim için görüşünü yaz. Sahibin denemesini bekleyen satırlar 4. bölümde.

## 1. Durum

- Dal `frp-32-37`, başlangıç `0547e13d`, son oyun kaynağı `2621a9e8`. Yalnız yerelde, push yok.
- Yeni sürüm `Builds/Claude5`, ürün `ember-crpg-claude5`. Kayıt klasöründe sahibin 13. gün kaydının **kopyası** var. Aslı `ember-crpg-claude3` altında, dokunulmadı. İkisinin de üstüne derleme veya test koşma.
- Kayıt biçimi 6. Eski sürümün son dosyası `auto.json.v5` olarak yanda kalıyor.
- Kanıtlar `Reports/living-frp/` altında, Git dışında: `D/40x–583`, `B/70-w/02…72`, `E/06`.

## 2. Davranışı değişen yerler

| Konu | Nerede | Bilmen gereken |
|---|---|---|
| Kat | `GridPosition.Floor`, `HouseStair`, `WayFields` | Üst kat ayrı bir hücre katmanı. İki kat arası uzaklık en az 24 sayılıyor. Kasabada kimse yokken merdiven aranmıyor: önce inilir, sonra gidilir, varınca çıkılır |
| Ağaçlar | `BlockedCellSet.Plant`, `MoveWood` | Koru partinin yerine göre. Yolculukta her adımda taşınıyor, yoksa yükleme başka bir dünyaya götürüyordu (13 test bunu buldu) |
| Hancı | `ScheduleSystem.ChooseTarget` | İşinin üstünde oturan, saat 22'ye kadar aşağıda. Öteki herkes eskisi gibi |
| Kişi kütüğü | `Residents.RegisterOf` | `NpcSeeds` bir kez okunuyor. Liste yalnız sona ekleniyor ya da kısalıyor varsayımına dayanıyor. Yerinde değiştiren bir kod yazılırsa bozulur |
| Meydan | `TownMarks`, `TownPlan.TurnOf` | Simge haritadan çıkıyor, kayda girmiyor. Yerleşim sırası yalnız `DryTowns` ve sonrası haritalarda değişiyor |
| Açıktan söz | `PublicSpeech`, `Hearing` | Tek sayaç `SpokenAloud`. Söz hiçbir yerde tutulmuyor, yalnız konusu |
| Hayvan resmi | `BeastTurn.TakeWhatIsDone` | Yarım kalan iki iş yeni türleri durduruyordu |
| Ekin | `CropRules`, `FarmOperations.Reap` | `FixtureKind.Crop`, planda yeri yok, adresi toprağın numarasından. Tarladan ekin çıkaran tek yol `Reap`, çiftçi de onu çağırıyor. Kasaba payı doğrudan ambara giriyor, taşınmıyor |
| Figür kenarı | `CutOutRim` | Yalnız kütüphane figürlerinde, yüklerken. Dosyalara dokunmuyor, `humanApproved` kayıtları geçerli kalıyor |
| Çizim yolu | `ProjectSettings.asset`, `m_BuildTargetGraphicsAPIs` | Önce DirectX 11, yedekte 12. Neden: motorun DirectX 12'de bilinen çökmesi (UUM-140564). Editör de 11 ile açılır |
| Bekçinin lambası | `RuntimeWatchLantern.Fists` | İki resim için ölçülmüş yumruk yeri. Yeni bekçi resmi gelirse bir satır daha ister, yoksa kalçaya asılır |

## 3. Zayıf bulduğum yerler

- `whisper-cli` her cümlede yeniden başlıyor, modeli her seferinde okuyor. Bunun payı 0,2 saniye. Asıl süre çözmenin kendisi, toplam 1–1,7 saniye.
- Denenen üç özel adın ikisi anlaşıldı. Kişiyi mesleğiyle çağırmak daha güvenli.
- Aile kileri kasaba başına tek. Tek tek evler için veri yok.
- Üst kat yalnız han ve tapınakta, tek plan. Yatak odası bölmesi yok.
- Ekinde yalnız buğday var, oyuncu ekemiyor. Biçmenin zamanı yok, tuşa basınca olur.
- `npc_blacksmith` resminde kol ile gövde arasında kâğıt parçaları duruyor. Kenar temizliği onları almıyor, resmin yeniden çizilmesi gerekir.
- 3B keçinin yüzü ve gölgesi basit. Koyun, inek gibi türler hiç yok.

## 4. Sahibi bekleyenler

| Konu | Nasıl |
|---|---|
| Kasaba testi (CITY-06) | `Reports/living-frp/E/06/kasaba-testi.html`, numaralar sabit, sonundaki satırı yazacak |
| Kapı sesi (VOICE-01) | Oyunda bir kapıyı çal, aç, kapa |
| Mikrofon (VOICE-04, insan sesi) | Options, Audio & Display, Microphone. Sahip kulaklığı bağlayınca birlikte denenecek. Benim açmam yasak |
| Yedi figür ve genel görünüm (PROOF4-04) | İnsan onayı verilmedi, `humanApproved` değişmedi |
| 3B keçi devam mı? | Aynı sayfada "Goats in the round". Karar sahibin |
| TripoSR denemesi | [43-findings.md](43-findings.md). İndirme izni ister |

## 5. Tekrar yolları

```powershell
Builds\Claude5\alcyone-ember-rpg.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720 --ember-play "NightTests.*;StairTests.*" --ember-play-out C:\Temp\ember --ember-play-virtual --ember-play-pictures --ember-forge-off --ember-text-off
```

Rotalar yalnız test içeren derlemede var. Sahibin elindeki derlemede yok. `Windows64BuildMenu.Build` için `-emberWithTests` ekle ve başka bir klasöre derle.

# Codex için devir raporu

24 Aralık 2026. Claude'dan Codex'e. Sahibin isteği: "bu raporu codexe vereceğiz, o da kendisi test edip yeni PRD'ler ya da yönergeler verecek."

**Senden beklenen:** Aşağıdakileri kendin sına, sonra yeni PRD veya yönerge yaz. Sahip bulguların hemen düzeltilmesini istemedi, bu yüzden hiçbirine dokunmadım.

## 1. Bugünkü durum

- Dal `codex/ember-living-town`, commit `eb4b1c16`. Yalnız yerelde, push edilmedi. Önceki oturumların commit edilmemiş işi de içinde.
- FRP-00–27'nin kod işi bitti. 87 kabul maddesinin sonucu, kanıtı ve riski: [SON-RAPOR.md](../../Reports/living-frp/B/SON-RAPOR.md).
- Son kodla testler: EditMode 2063/2066, PlayMode 85/87, saf C# 1863/1868. Hata yok; kalanlar atlanan, sonuçsuz veya çalıştırılmayan testler.
- Gerçek klavye ve fareyle 25 rotanın 24'ü geçti. Kalan rotanın düzeltilmişi yalnız sanal elle geçti.
- **Sahibin denemesi dört maddeyi yeniden açtı.** Raporda geçti yazıyorlar, artık kısmi say: NPC-01, NPC-02, LIFE-01, TOWN-02. Nedenleri 3. bölümde.

Resimler, günlükler ve ham test sonuçları commit dışında, `Reports/living-frp/` altında duruyor (yaklaşık 430 MB, içlerinde bilgisayar adı geçiyor). `git add -A` hepsini alır, yolları tek tek ekle.

## 2. Sahibin sözleri

> bir iki sorun hariç oldukça iyi görünüyor. uyuduklarında dışardaydılar sadece, ve sprite'ları sıkıştırınca yukarı aşağı titriyorlar, videoda görebilirsin. birkaç konuşmadan sonra sadece `old_tunnels` yazısı çıktı. bütün konuşmaları bitirince, sorduğumuz şeyler tekrar çıkıyor. yeni sorular ya da ilişkili sorular çıkmalı ya da en başından kaybolmamalı, sadece griye dönmeli. birkaç konuşmadan sonra oath'u al dedi ama tell me about oath diyince aynı şeyi söyleyip durdu. travel çok yavaş sürüyor, 105 günlük süren travelde durdur tuşu yok, durdur dediğimizde bulunduğumuz tile'da dünyada olmalıyız ki bu da gerçekten bizim path findiğimiz olup olmadığını da gösterir. dünya haritasında git dediğimizde oraya ışınlanıyor muyuz, kuş uçuşu mu gidiyoruz, ya da hiç yol yok mu, ya da en hızlı yolu mu seçiyor. ayrıca bir köyden diğerine yürüyerek gidebilir miyiz bilmiyorum. ama onlar dışında çok güzel, bunları hemen çözmeyelim.

(Yazım düzeltildi, sözler onun.)

## 3. Bulgular

Her birini geçici bir testle gerçek sahnede ölçtüm, test silindi. Ölçümler `Reports/living-frp/C/` içinde: `olcumler-editor.txt`, `olcumler-konusma.txt`, `olcumler-yemin.txt`. Sahibin görüntüsü `disarida-uyuyan.png`, videosu `titreme.mp4` (bu ikisi commit dışında). Satır numaraları `eb4b1c16` içindir.

### OWN-01 · Bazıları dışarıda uyuyor

- **Ölçüm:** Simülasyonda herkes kendi evinde uyuyor, ama bazılarının *figürü* duvarın dışında kalıyor. Yeni kasabada 14 uyuyandan ikisi evinden 2,8 ve 4,1 m uzakta, duvara dayalı yatıyor. Sahibin açtığı eski kayıtta 16 uyuyandan ikisi 1,1 m dışarıda, kapı sundurmasının yanında.
- **Neden:** Figür simülasyonun yolunu izlemiyor. `ActorView.cs:222` hedefe düz çizgide yürütüyor, `GeneratedNpcAccessibilityGuard.cs:28` onu her karede duvardan geri itiyor. Fark 5 m'yi aşınca yerine sıçrıyor, daha azında sonsuza kadar duvarda kalıyor. Kim olacağı geldiği yöne bağlı: görüntüdeki ozan Grilir Thyli benim koşumda doğru yerdeydi.
- **Yanında:** Kimse yatağın üstünde yatmıyor. Simülasyonda yatak boş bir ev hücresi (`SleepOperations.cs`), eşyanın durduğu hücreler ise listeden çıkarılıyor (`TownPlan.Room`). Videodaki kişi yatağın yanında yerde, ayakları yatağın içinde.
- **Kabul önerisi:** Gece ve gündüz herkesin figürü simülasyondaki hücresine 1 m'den yakın ve duvarın aynı tarafında. Uyuyan, yatağın üstünde.

### OWN-02 · Figürler yukarı aşağı titriyor

- **Ölçüm:** Sıkışmayla ilgisi yok, evin içindeki herkes titriyor. İki kasabada, gece ve gündüz, ev içinde ölçtüğüm herkes. Yükseklik 1,7 ile 6 cm arasında gidip geliyor. Meydanda titreme sıfır.
- **Neden:** İki kod aynı yüksekliği yazıyor. Hedefin yüksekliği hep 0 (`WorldProjection.cs:89`), ev zemininin üstü 6 cm (`RuntimeBuildingBuilder.cs:177`). `ActorView` figürü 0'a çekiyor, `BillboardGroundingView.cs:42` fark 5 cm'yi geçince geri kaldırıyor. Eşik zeminden 1 cm küçük olduğu için döngü hiç bitmiyor. Önceki sürümde de aynı sayılar vardı, testlerim yüksekliğe bakmadığı için kaçırdım.
- **Kabul önerisi:** Duran ve yatan figürün yüksekliği 30, 60 ve 144 karede sabit. Yüksekliğin tek yazarı var.

### OWN-03 · Listede ham `old_tunnels` yazısı

- **Ölçüm:** Yeniden ürettim. Kasabada konuş, aynı kişiyi yoldaş al, mahzene in, orada konuş: listede `old_tunnels` çıkıyor.
- **Neden:** Kişinin soru listesi yer değişince de hatırlanıyor (`Dialog.Source.cs:154`), konu ise yalnız mahzen uzaktaysa var (`Dialog.Topics.cs:56`). Etiketi bulunamayan konu ham adıyla yazılıyor (`InGameUiController.cs:574`). Kod okumasına göre `missing_three` de eve dönüşten sonra aynı şekilde çıkabilir, onu denemedim.
- **Kabul önerisi:** NPC-01'e ek: her yerde, her görev aşamasında, yoldaşla da hiçbir seçenek ham ad göstermiyor.

### OWN-04 · Sorulan sorular geri geliyor

- **Ölçüm:** Dört konu bitince aynı dört konu sorulmamış gibi dönüyor, dört turda bir.
- **Neden:** Bilinçli yazılmış: seçilen soru listeden siliniyor (`Dialog.Source.cs:165`), liste boşalınca tamamı yeniden doluyor (`Dialog.Source.cs:62`). Model yeni soru önerirse ekleniyor (en çok 6), modelsiz oyunda hiç yeni soru yok; modelle denediğim altı cevapta da hiç gelmedi.
- **Sahibin isteği:** Yeni veya ilişkili sorular çıksın ya da soru hiç kaybolmasın, griye dönsün. Önerim ikisi birden: sorulan gri kalsın ve yine sorulabilsin, cevap yeni bir şey açtıysa ilişkili soru eklensin.

### OWN-05 · Yemin: bilge aynı şeyi tekrarlıyor

- **Ölçüm, model kapalı:** "tell me about oath" → "I do not know. I would only be guessing." "Teach me the oath." → "I will remember you said that." Yemin öğretilmiyor.
- **Ölçüm, gerçek model:** Bilge oyuncunun adına bir yemin uyduruyor ("Cinder Vey swore to protect those in need") ve altı soruda da onu tekrarlıyor. Yemin yine öğretilmiyor, oyuncu öğrendiğini sanabilir.
- **Neden:** Yemini yalnız listedeki tam cümle başlatıyor: "I will take the night watch. Teach me the oath." (`PersonalStory.cs:24`, `:155`). Yazılan soru `Hear` yoluna gidiyor (`Dialog.Source.cs:331`), orada hikâye konuları bilinmiyor ve modele "bunu bilmiyorsun" deniyor (`Dialog.Topics.cs:20`). Uydurulan cevabı denetleyen bir kural yok; o denetim yalnız DM'de var. Oysa hem bilge (`:186`) hem görev satırı (`:283`) oyuncuya "yemini sor" diyor.
- **Kabul önerisi:** NPC-02'ye ek: kişinin önerdiği her hikâye konusu yazıyla da sorulabiliyor, cevap gerçek kuralı ve bedeli söylüyor, "teach me the oath" aynı onaya götürüyor. Model bunu yalnız kendi sözüyle anlatabiliyor.

### OWN-06 · Yolculuk uzun ve durdurulamıyor

- **Ölçüm:** Sahibin 105 günlük yolculuğu 357 saniye sürdü, gün başına 3,4 s. Büyük dünyada başlangıçtan ortanca hedef 55 gün (yaklaşık 3 dakika), en uzağı 122 gün (yaklaşık 7 dakika).
- **Neden:** Yolda yaklaşık 800 kişilik dünyanın her on dakikası tek tek işleniyor. `TravelRoutine` (`InGameUiController.cs:966`) bitene kadar tuş kabul etmiyor.

## 4. Sahibin yolculuk soruları

| Soru | Cevap | Dayanağı |
|---|---|---|
| Işınlanıyor muyuz? | **Evet.** "Git" denince oyuncu veride o anda hedefe konuyor, sonra yalnız saat ilerliyor | `Travel.cs:78`, saat `:114` |
| Kuş uçuşu mu? | **Süre öyle hesaplanıyor.** Çapraz adım da bir gün. Deniz ve dağ sayılmıyor: ilk kasabadan 102 hedefin 96'sının düz çizgisi su, 49'u dağ geçiyor | `Travel.cs:73`, ölçüm |
| Yol var mı? | **Haritada yok.** Dünya tarihi üretilirken en ucuz yol aranıp kasabalar arasına yol çiziliyor, ama sonuç yalnız tarih metni olarak kalıyor | `HistorySystems.cs:462`, `WorldHistorySimulation.cs:738` |
| En hızlı yolu mu seçiyor? | **Hayır**, seçecek yol yok | aynı |
| Durunca o karede olabilir miyiz? | **Bugün hayır.** Oyuncunun konumu hep bir yerleşim; yolda bir kare diye bir durum ve kayıt alanı yok | `Overland.cs:22` |
| Köyden köye yürünür mü? | **Hayır.** Bir harita karesi gerçek ölçekte 40 km: yürüyerek 2,5, koşarak 1,5 saat. Arazi yürüdükçe üretiliyor ama yalnız bulunduğunuz yerleşim kuruluyor. Komşunun yerine test için konan oyuncu boş arazi buldu, en yakın ev 40 km geride kaldı ve oyun hâlâ ilk kasabada olduğunu söyledi | `WorldSpaceProjection.cs:15`, `WorldSceneDirector.cs:86`, ölçüm |

## 5. Sahibin söylemediği, benim gördüklerim

- **Model bilgi kaybettiriyor.** Aynı soruya yerel cevap mahzenin adını ve yönünü söylüyor. Gerçek model "eski tüneller bir sır" diyor, kayıpları sorunca "yetkililere bırakın" diyor. Modelin cevabında asıl bilgi yoksa yerel cümle kalmalı.
- **Kapanışta bir çökme.** Oyun işini bitirip kapanırken bir kez Unity'nin kendi kodunda çöktü (0xC000041D, başka bir program pencereyi erişilebilirlik üzerinden okurken). Kayıp yok, Windows günlüğünde iki haftada tek örnek.
- **Testlerim bunları neden kaçırdı:** Uyku testleri simülasyona baktı, figüre değil. Duvar testi "duvarın içinde mi" diye sordu, "doğru tarafında mı" diye değil. Yüksekliği hiçbir test ölçmüyor. Konuşma testleri tek yerde kaldı. Gerçek model testi yalnız bildiği konuları sordu.

## 6. Önerdiğim PRD'ler

Numaralar ve kapsam senin kararın.

| Öneri | Kapsam | Büyüklük |
|---|---|---|
| FRP-28 Figürler | OWN-01, OWN-02, yatağın üstünde uyuma. Figür simülasyonun yolunu izler | Küçük, önce bu |
| FRP-29 Konuşma 2 | OWN-03, 04, 05 ve modelin bilgi kaybı. Hikâye konuları yazıyla da çalışır | Orta |
| FRP-30 Dünya yolculuğu | Durdurma, yoldaki kare, gerçek yol, kısa süre, kamp | Büyük; kayıt alanı ve göç ister |

FRP-30 için elde olanlar: arazi motoru her kareyi kurabiliyor (`TerrainStreamer`, `WorldGeoSampler`), en ucuz yol arayan kod var ama yalnız tarih üretiminde. Olmayanlar: yolların haritaya ve kayda taşınması, oyuncunun kare konumu, yerleşimsiz sahne.

**FRP-30 yazılmadan sahibin cevaplaması gerekenler**
1. Uzun bir yolculuk gerçek zamanda en çok kaç saniye sürsün?
2. Durunca ne olsun: yalnız kamp ve harita mı, yoksa o karede yürünebilen bir arazi mi?
3. Köyden köye yürümek istiyor mu? 40 km'lik gerçek ölçekle eğlenceli olmaz, ölçeği küçültmek gerekir.
4. Deniz ne yapsın: yol mu uzasın, gemi mi olsun, bazı yerlere gidilemesin mi?

## 7. Kendin sınaman için

Yayın adayı `Builds/ReleaseCandidate`, kayıtları `%USERPROFILE%\AppData\LocalLow\DefaultCompany\ember-crpg-rc`. **Orada artık sahibin oyunu var, silme ve üstüne yazma.** Kendi oyuncunu başka adla derle:

```powershell
& "E:\Program Files\Unity\Hub\Editor\6000.3.13f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath D:\projects\alcyone-ember-rpg -executeMethod EmberCrpg.Editor.Ember.Build.Windows64BuildMenu.Build -emberBuildOutput Builds/CodexTest/alcyone-ember-rpg.exe -emberProductName ember-crpg-codex -emberWithTests -logFile Logs/codex-build.log
```

| Test | Nasıl | Süre |
|---|---|---|
| EditMode, hepsi | Unity ile `-runTests -testPlatform EditMode`, süzgeç gerekmez | 8 dk |
| PlayMode, hepsi | `-runTests -testPlatform PlayMode --ember-forge-off --ember-text-off` | 6 dk |
| Saf C# | `dotnet test tools/validation/fallback/ValidationFallbackHarness.csproj` | parçalı 2 dk |
| Oyuncuda bir rota, sanal elle | Derlediğin oyuncu ile `-batchmode -nographics --ember-play "LiveStoryTests.ByTheOath" --ember-play-out <klasör>` | 20 s |
| Aynısı gerçek modelle | `--ember-play-fps 30` ekle, yoksa oyunun saati modelden hızlı akar | 1–2 dk |

Gerçek klavye ve fare gerektiren yol [PLAYTEST.md](PLAYTEST.md) içinde. **Sahip aynı bilgisayarda oyun oynuyor: önce haber ver, onay bekle.**

## 8. Hâlâ sahibi bekleyenler

- **NET-02** ve DM-04, ART-03, SHIP-01'in çevrimiçi yarısı: OpenRouter anahtarı, bütçe ve onay.
- **QA-03:** Beş bağımsız oyuncu. Ayrıca zayıf bir ikinci bilgisayar ve sesleri dinleyecek biri.
- **SHIP-02:** SDXL Turbo lisansı, 106 eski resmin hakkı, `Assets/TextMesh Pro/Examples & Extras`, oyunun ve şirketin adı. Ayrıntı [PAKETLER-VE-HAKLAR.md](../release/PAKETLER-VE-HAKLAR.md).
- **PR 218** yerel ağaçta değil. Birleşirken `ForgeBootstrap.cs` çakışacak, iki değişiklik de korunmalı.

## 9. Değişmeyen sınırlar

Push, yayın, ücretli çağrı ve dışarıya veri gönderme yok. Stash, reset, checkout ile ağacı sıfırlama yok. İzlenmeyen dosyaları silme. Büyük dünya modunu ve sahibin kayıtlarını koru. Kabul maddesini geçmek için beklentiyi düşürme.

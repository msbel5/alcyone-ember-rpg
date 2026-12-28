# Ember · 46–53 uygulama ve kabul kaydı

Yerel dal `frp-32-37`. İlk devralınan sürüm `5d072b6d`. Kullanıcının kişisel verileri ve eski ürün klasörleri bu koşulara dahil edilmedi. [Devam sayacı](DEVAM-07.md) ve [açık işler](CODEX-HANDOFF-07.md).

## Sonuç

Yerel main için ileri sarma uygun. Oyun kodu `1ce87834` üstünde seçili .NET 371/371, Unity EditMode 316/316 ve PlayMode 13/13 geçti. Son Windows test oyuncusu `1de2492a` ile iki sabit dünya 2/2, ayrı menü, görev ve final grubu 14/14. Bu üç büyük dünya aynı rotanın farklı başlangıçları. Açık görsel ve donanım kabulleri, gerçek mikrofon, çevrimiçi hizmet, insan testleri ve dağıtım hakları nedeniyle yayın onayı verilmedi.

## Devreden kanıt

Önceki uygulamanın yerel ham sonuçları `Reports/living-frp/D/` altındaki XML dosyalarında, Windows rotaları `Reports/living-frp/B/70-w/` içinde. Aşağıdaki başlangıçların hepsi bu çalışmada yeniden koşturulmadı. `830-broad.xml` içinde 1546 geçti, 2 atlandı. Bu sonuç FRP-49 öncesine ait.

| Kabul | Uygulama ve ilk başarısızlık | Denetlenen kanıt |
|---|---|---|
| SAFE-01, SAFE-02, SAFE-03 | fc40899a, yuva sahipliği, ilk yedek ve kesinti. 800-red 10 hata | 802-green 27/27. 801-green'de bir test hatası da kayıtlı |
| SAFE-04, SAFE-05 | fc40899a, aynı boyutta başka haritayı yeniden kullanma ve menüden silme | 201-save içinde silme ve yeniden yükleme geçti |
| JOB-01, JOB-02 | 98de8a5a, kaybolan hedef ve yanlış işveren. 809-red üç hata | 810-work 48/48 |
| JOB-03, JOB-04, JOB-05 | c1bdb8a3, gerçek ambar, yaralı ve keçi. 811-needs yedi hata | 812-needs 31/31, 820-needs 25/25. 202–208-work başarısız, 209-work başarılı |
| END-01, END-02, END-03 | 5d072b6d, son mühür, kaçış, bedel ve savaş. 825-last dokuz hata | 821-duel-before, 825-duel ve 830-broad. Yeni hedefli r7core içinde Warden düelloları |
| END-04 | 5d072b6d, kalkıştan eve kadar büyük dünya | 212-last savaşçı, 213-large büyücü ve 215-large Warrior. Hazırlanmış son oda ile menüden başlayan rota ayrı |
| UI6-05 | 1f94c848, konuşmacının kaybolması. 805-red ve 807-red | 808-green 13/13. Sesin insan tarafından dinlenmesi ayrı |

## Bu tur

| Kabul | Değişiklik | Kanıt ve kalan iş |
|---|---|---|
| REACT-01, REACT-02, REACT-03, REACT-04 | dfe54322 ve be4400ff. Tanıklık ve işitme ayrımı, alarm, telafi, dükkân sahibi. Boş alarm özeti eski dünyayı değiştirmiyor | 836-near içindeki üç hata giderildi. r7near 156/156, r7core 220/220. Sıfırdan tüm olay kombinasyonları ölçülmedi |
| REACT-05 | İlk iki rotada tanık altyazısı kayboldu, sonra çekingen ev sahibi sabah hasarı bulamadı. Bildirim sırası ve gözlem düzeltildi | r7alarm1, r7alarm4 ve r7alarm5. Son PlayMode 2/2 |
| BODY-01, BODY-02, BODY-03 | c82a57d7. 22/26 m geçişi, iskelet, taşıma kolu, oturma, kupa ve çekiç. Model gerektirmeyen parametrik gövde | Her kaynak, temas ve tutuşta 5 cm sınırı ile tüm kuşanma durumları açık |
| BODY-04 | Aynalanmayan hazır gövdeler, dal, eşya ve Forge girdisi. Eski hayalet görseli ret listesinde | Sanatçı onayı ve Forge karşılaştırması açık |
| BODY-05, BODY-06, BODY-07 | Hafif, otomatik ve isteğe bağlı yerel üretim. Otomatik seçim çizim özellikleri ve belleğe bakıyor | Otomatik seçimde 40 görünür kişiyle ölçüm ve düşük bellek uyarısı eklendi. Yeterli sayıda kişi ekranda değilse ilk açılış referans deneyi, tam kimlik sayımı ve cihaz matrisi açık |
| FOE-01, FOE-02 | b632b36e. Isırma, ağ, dokunma ve sıçrama hazırlığı. Zar mevcut dövüş yolunda. Ağ 1,4 saniye ve birikmiyor | r7core ve r7ui2. 15/30/60 Hz ritim, duraklama ve tek temas testleri. Bütün engel, ölüm, yükleme ve savunma kombinasyonları ölçülmedi |
| FOE-03, FOE-04 | Görsel uyarı, saldırı pozu, ağ çizgisi ve ses ipucu | Tüm açılardan temas ve bağımsız insan deneyi açık |
| UI6-01 | aaeeacb9, klavyeyle sayfa geçişi, çift Enter koruması, bekleyen üretimin ayrılması | İki oyunun tamamının sadece klavyeyle bitirilmesi ayrıca doğrulanacak |
| UI6-02 | Açılış metni karakterle saklanır. Kayıtlı tarih filtrelenerek beşer satır gösterilir. Başlangıç kasabasına bağlantı yolculuk başlatmaz | r7ui2 107/107 içinde eski tarih sıralaması, yükleme ve sayfa testi. Eski kayıtta bulunmayan anlatı uydurulmaz |
| UI6-03 | Geçici X harfi yerine seçimli taslak geri alınır. Kayıt sınırında tuş bırakılana kadar bekler | Hazır ses ve gerçek mikrofon birbirinden ayrı tutuldu |
| UI6-04 | Oda için zamanı, ücreti ve kalan parayı gösteren tek kullanımlık teklif | r7ui2 çift harcama ve iptal testi |
| PERF6-01, PERF6-03 | Otomatik gövde ve hafif kip ayrı | 1600×900, 3 × 60 saniye, yükleme ve düşük bellek matrisi halen açık |
| PERF6-02 | Kare başına tek hücre dizini, komşuların kimliğe göre sıralanması | Aşağıdaki ölçüm. Gerçek sahne FPS sonucu olarak kullanılmaz |
| PERF6-04, PERF6-05 | Ürün ve komutlar aşağıda | Akış ve açık kalan maddeler devam belgesinde |

### Birinci Windows ve PlayMode dönüşü

İlk Windows derlemesi 15.164.476.878 bayt, ayrı ürün `ember-crpg-codex-r7`, `Logs/r7build.log`. 1280×720 sanal girdileriyle `r7player` 6/8. İki cam, kayıp keçi ve iki X testi geçti. Bekçi, hancı ve demircide 2–27 metre gidiş dönüş ve hafif kipe geçişin durum testi geçti. Aynı isimli son kare, kip değişiminden sonra kaydedildiği için görsel kanıt sayılmadı. Yakalama zamanlaması düzeltildi. Başlangıç Enter ve son mühür yolunda takılma görüldü. `r7play` 10/11, Enter başarısız. Sonraki denemelerde her ikisi de geçti.

### İkinci derleme · f166b9c6

Aynı eylem yeni sayfaya tekrar gönderilmesin diye Enter ve fare aynı işlevi çağırıyor. Sahne çıkışında önceki saldırı hazırlığı bırakılıyor. Sıçramanın son anında hedef şeridi yeniden denetleniyor. Hayaletin yönü ve hatalı gövde önbelleği kontrol ediliyor. Tek başına bu düzeltmeler ilk mühür takılmasının kesin sebebini kanıtlamaz.

- .NET · r7pure2.trx 370/370, atlama yok.
- PlayMode · r7play2.xml 13/13, atlama yok. İki cam, kalabalıkta dört rota, klavye, 11 sayfa, keçi, seçimli taslak, konuşma sırasında X, kaybolan konuşmacı ve bedelli mühür yolu.
- Windows · r7build2.log 15.164.481.362 bayt. Ürün kimliği `ember-crpg-codex-r7`. Ayrı sanal girişler, -batchmode -nographics. Bu koşu ekran görüntüsü, fiziksel klavye veya insan mikrofonu kullanmaz.

### Yol, ikinci oyuncu ve son düzeltme

- `Logs/r7repeat/routes.txt` içinde X ile ses kesimi ve hemen ardından bedelli son, 30 FPS, 2/2. Sanal giriş ve hazır ses kullanıldı.
- `Logs/r7road/routes.txt` ayrı koşuda üç defa 105 gün. Varışla birlikte 23,0 / 21,1 / 21,3 sn. Yol boyunca en yavaş kare 114 / 77 / 77 ms. 999 parametresi en uzak varışın seçicisi. Gerçek yol 287,2 gün, 54,4 sn hareket ve 55,1 sn varış dahil. En yavaş yol karesi 167 ms. Karar süreleri hariç. Başka Unity testi veya derleme eşzamanlı çalıştırılmadı. Kare süresi ölçümü oyuncunun fiziksel tuşundan ekrana gecikmenin doğrudan ölçümü sayılmaz.
- `Logs/r7batch/routes.txt` 13/14. Kısa oyunun iki sonu ve hazır finalin iki sonu geçti. Büyük dünyada 45. gün okuyucunun yanında bir haydutla karşılaşma başladı. Savaşın dinlenmeyi engellemesi kurala uygundu. Koruma alanı büyüyen mahalleleri kapsamıyordu. Aynı anda `r7editlast.xml` içinde 306/307, özel yatak için yanlış ret mesajı.
- `1ce87834` koruma alanını yerleşim planına bağladı. Eve ve işe aynı nokta atanması tek başına birini mahzen yaratığı saydırmıyor. Açık arazide kovalamaca, kanun takibi ve başlamış savaş korunuyor. Yatakta önce eylem kuralının açıklaması, uygunsa oda teklifinin denetimi uygulanıyor. Uyku veya mücadele testlerinin kabul koşulları gevşetilmedi.

### Üçüncü sürüm · 1ce87834

- `Logs/r7pure3.trx` .NET 371/371 ve `Logs/r7edit3.xml` Unity EditMode 316/316. İkisinde de atlama yok. Önceki özel yatak ret hatası kapandı. Üçüncü EditMode filtresinde ayrıca FightTests, HostilePursuit ve AdventureStage var. Aynı oyun kodundaki son PlayMode tekrarı r7play3.xml 13/13 geçti. Gerçek kullanıcı sesi ve fiziksel tuş deneyi yapılmadı.
- `Logs/r7batch3/routes.txt` 13/14. İkinci rastgele başlangıçta kalabalık şehirdeki okuyucu ilk görüş alanının dışındaydı. Sürücü onu görür görmez çağırmaya çalışıyordu. Yeni sürücü görev satırındaki yön ve mesafeyi izleyerek sokağa yürür. Görünürlük sınırı, kapılar ve konuşma mesafesi korunur. Oyuncu veya karakter taşınmaz.

### Aynı tohumla son deneme

`Logs/r7build4.log` ayrı test oyuncusu ve `Logs/r7batch4/routes.txt`. Son değişiklik yalnız `LargeStoryTests` içinde. Menü, karakter, gerçek yolculuk, üç bakır, tanık, mühür, son dövüş ve eve dönüş denetlenir. İki deneme de Warden’ı yendi. Son ekranın ardından açılan seviye sayfasını ilk sürücü kapatamadı. Sürücü şimdi aynı seviye dağıtımını final ödülünde de yapıyor. Tohum, karakter ekranında ayarlanır. Görüş mesafesi uzatılmaz ve görünmeyen karakterin konumu okunmaz.

```powershell
& ./Builds/Recheck07/alcyone-ember-rpg.exe -batchmode -nographics --ember-play "LargeStoryTests.ReadersInLargeTowns*" --ember-play-out "$PWD/Logs/recheck-two-towns" --ember-play-virtual --ember-text-off --ember-forge-off -logFile "$PWD/Logs/recheck-two-towns.log"
```

- `821211d0` ve `Logs/r7batch5/routes.txt`. 2360783818 eve döndü. 1800134721 yol sorusu çizilirken haritanın “Go on with the map” ipucunu düğme sanıp durdu. Oyun ekranında seçenek henüz yoktu.
- `1de2492a` sanal girdiyi numaralı yol seçeneklerine bağlar. Oyun kuralları ve doğrulama koşulları değişmedi.

### Son Windows sürümü · 1de2492a

`Logs/r7build6.log` başarıyla tamamlandı. `Builds/CodexR7/alcyone-ember-rpg.exe` 15.164.483.410 baytlık test derlemesinin giriş noktası. Yerel modeller kapalı. Fiziksel giriş ve görüntü yerine sanal tuş ve fare olayları ile ekrandaki metinler ve oyun durumu kullanıldı.

`Logs/r7batch6/routes.txt` iki başlangıçta da menüden karakter yaratımına, üç bakıra, okuyucuya ve Warden savaşına gitti. Son ödülün ardından eve dönüldü. Denetim ilk yerleşimin kimliğini, dördüncü bölümü ve hikâye kaydının korunduğunu birlikte doğruladı.

| Tohum | Geçen süre | Eve dönüş | Karakter |
|---|---|---|---|
| 2360783818 | 96 sn | 71. gün | Seviye 4, 63/63 can, 640 altın |
| 1800134721 | 92 sn | 73. gün | Seviye 4, 58/58 can, 640 altın |

Bu süreler hızlandırılmış otomasyon süreleridir. Oyuncunun macerayı bitirme süresini göstermez.

`Logs/r7final/routes.txt` aynı üründe ayrıca 14/14 geçti. Dört menü ve kayıt rotası, keçi işi, iki gece alarmı, iki X denemesi, hazır son odada iki çözüm, kısa oyunda iki son ve bu kez rastgele tohum 852587276 ile menüden Warden savaşına ve 64. gün eve dönüş. Bu koşuda oda hazırlığı olan rotalar ve baştan sona gidilen rota ayrıdır. Tek bir kayıtta sırayla iş, kayıt yükleme ve suç oynandığı iddia edilmez.

### Yakınlık döngüsü

`Logs/r7core.xml` içinde StreetMatchesEveryPairAtConstantDensityWithoutPerFrameGarbage. Aynı genişlikte uzayan sentetik sokakta eski geniş tarama ile konum sonuçları eşit. On ısınmış tekrar, sahne çizimi ve diğer simülasyon sistemleri hariç.

| Kişi | Aday | Kişi başına | Tahsis | Ortalama ms |
|---|---|---|---|---|
| 40 | 963 | 24,08 | 0 B | 0,428 |
| 100 | 3244 | 32,44 | 0 B | 1,479 |
| 400 | 15330 | 38,33 | 0 B | 7,394 |

### Kanıtların yeniden üretimi

Unity 6000.3.13f1. Yerel kayıtlar `Logs/r7*.xml`, `Logs/r7pure*.trx` ve test oyuncusunun rota çıktılarına yazıldı. Tekrarlar ve örtüşen testler toplanmaz. Önceki koşuların çıktılarını korumak için tekrar çalıştırırken yeni çıktı adı ve ürün seç.

```powershell
dotnet test tools/validation/fallback/ValidationFallbackHarness.csproj --no-restore --filter "FullyQualifiedName~Combat|FullyQualifiedName~CharacterCreation|FullyQualifiedName~WorldSave|FullyQualifiedName~Interaction|FullyQualifiedName~NpcMemory|FullyQualifiedName~Quest|FullyQualifiedName~WorldTickDigest|FullyQualifiedName~Figure|FullyQualifiedName~NightWatch|FullyQualifiedName~FileSave"
& $unity -batchmode -nographics -projectPath $PWD -runTests -testPlatform EditMode -testFilter "Tavern_;JournalSourceTests;FieldOwnershipRegistryTests;LiveFightRulesTests;PersonalSpaceTests;CharacterCreation;FirstReactionTests;FigureSculptorTests;FigureReview;StaticPromptCatalog;PlayableLoopCraftQuestTests" -testResults "$PWD/Logs/recheck-edit.xml" --ember-forge-off --ember-text-off -logFile Logs/recheck-edit.log
& $unity -batchmode -nographics -projectPath $PWD -quit -executeMethod EmberCrpg.Editor.Ember.Build.Windows64BuildMenu.Build -emberBuildOutput Builds/Recheck07/alcyone-ember-rpg.exe -emberProductName ember-crpg-recheck07 -emberWithTests -logFile Logs/recheck-build.log
```

```powershell
& $unity -batchmode -nographics -projectPath $PWD -runTests -testPlatform PlayMode -testFilter "MenuTests.CreationKeys_EnterOnce_EscapeAndKeepTheName;VoiceTests.HoldingX_PreservesAFullOrSelectedDraft;AlarmTests;PersonalSpaceRoutes;SoundTests.AVoice_EndsWithTheTalk_WithTheDanger_AndWithTheScene;WorkTests;VoiceTests.WhileThePlayerSpeaks_NobodyElseDoes;LastWatchRoutes.ByWhatOneLeavesInTheStone;MenuTests.FromTheMenu_ThroughElevenSteps_TheSameCharacterArrives" -testResults "$PWD/Logs/recheck-play.xml" --ember-forge-off --ember-text-off -logFile Logs/recheck-play.log
& $unity -batchmode -nographics -projectPath $PWD -runTests -testPlatform EditMode -testFilter "FieldOwnershipRegistryTests;WorldTickDigestGoldenTests;FirstReactionTests;DeedRulesTests;PaidWorkTests;ItemIdentityTests;FileSaveRepositoryTests;SaveSlotRepositoryTests;PersonalSpaceTests;BeastBodyTests;FigureSculptorTests;FoeRhythmTests;NightWatchTests;ActionPhase;Chunking;AVoice;WorkTests;LiveFightRulesTests;Warden;Finale;JournalSourceTests;CharacterCreation;Tavern;WorkNeed;LostGoat;SafeSlot;PlayableLoopCraftQuestTests;FigureReview;StaticPromptCatalog;SafeSave;WorldSaveMapper;Deed;Fixture;CrowdFrame;Sculpture;WorkOffer;WorldSaveOwnership;QuestProof;JournalSourceTests;FightTests;HostilePursuit;AdventureStage" -testResults "$PWD/Logs/recheck-broad.xml" --ember-forge-off --ember-text-off -logFile Logs/recheck-broad.log
& ./Builds/Recheck07/alcyone-ember-rpg.exe -batchmode -nographics --ember-play "MenuTests.CreationKeys_EnterOnce_EscapeAndKeepTheName;MenuTests.FromTheMenu_ThroughElevenSteps_TheSameCharacterArrives;MenuTests.ADeletedGame_IsGone_AndNothingElseIs;MenuTests.TheHistoryOfALargeWorld_CanBeSkippedAtOnce;WorkTests.*;AlarmTests.*;VoiceTests.HoldingX_PreservesAFullOrSelectedDraft;VoiceTests.WhileThePlayerSpeaks_NobodyElseDoes;LastWatchRoutes.ByWhatOneLeavesInTheStone;LastWatchRoutes.ByTheBlade(warrior);LiveStoryTests.ByTheOath(typed);LiveStoryTests.ByTheBlade(warrior);LargeStoryTests.FromTheMenu_ToTheWarden_AndHome(Warrior)" --ember-play-out "$PWD/Logs/recheck-routes" --ember-play-virtual --ember-text-off --ember-forge-off -logFile "$PWD/Logs/recheck-routes.log"
```

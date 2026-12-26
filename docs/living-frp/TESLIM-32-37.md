# FRP-32 – FRP-37 teslim kaydı

[İnceleme](REVIEW-03.md) · [Uygulama kuralları](ENGINEERING-03.md) · [Kabul turu](37-proof-and-runtime.md) · [Codex'e devir](CODEX-HANDOFF-03.md)

25 Aralık 2026. Yerel dal `frp-32-37`, başlangıç `cead5c29`, son oyun kaynağı `c765d49c`. Push yok, PR yok.

**Ortak bilgiler.** Windows 11, RTX 3070 8 GB, Unity 6000.3.13f1. Test oyuncusu `Builds/Claude3`, ürün `ember-crpg-claude3`, kendi kayıt klasörü, son derleme 311. `WTest`, `ReleaseCandidate` ve sahibin kayıtlarına dokunulmadı. "Sanal girdi" tuşların oyunun içinden gönderildiği, gerçek fare ve klavyeye dokunulmadığı anlamına gelir. Koşular sürerken kartta ikinci bir oyun açıktı. Kanıt yolları `Reports/living-frp/` altındadır ve Git'te yoktur.

Durumlar: **PASS** geçti, **FAIL** düştü, **BLOCKED** dış koşul bekliyor, **NOT RUN** denenmedi.

## Bir bakışta

| PRD | Sonuç | Açık kalan |
|---|---|---|
| FRP-32 evler ve figürler | HOUSE-01–05 ve FIG-01–02 PASS | Kapı sesi, insan sanat onayı, çizilecek 7 figür |
| FRP-33 eylemler | ACT3-01–06 PASS | Doğallık için insan değerlendirmesi |
| FRP-34 mallar ve hayvanlar | GOODS-01–03 ve LIFE3-01–03 PASS | Yok |
| FRP-35 yerleşimler | CITY-01–05 ve CITY-07 PASS | CITY-06 sahibin gözünü bekliyor |
| FRP-36 yolda karşılaşma | MEET-01–05 PASS | Deniz hatlarında araba yok |
| FRP-37 kanıt ve bellek | 37A, 37B ve PROOF-01–07 PASS | Yok |
| Gerçek fare ve klavye | 27 rota PASS, 2 rota FAIL | İkisi de test elinden ve ölçütten, oyunda hata yok (aşağıda) |

## Son koşular, hepsi aynı oyun kaynağından

Derleme 311 `c765d49c`'den yapıldı. Sonraki `4d9fc2fc` yalnız model çalıştırıcısı olmayan derlemenin yedek sınıfına bir satır ekler, oyunun kendi derlemesi değişmez. .NET koşusu onunla yapıldı.

| Katman | Sonuç | Kanıt |
|---|---|---|
| Kural testleri (Unity EditMode) | **2 592** testin 2 585'i geçti, **düşen 0**. 5'i atlandı, 2'si sonuçsuz: beşi model dosyası istiyor, biri arabasız bir eski kayıt, biri emekli bir belge | `D/300-*.xml` |
| Oyuncu, 1920×1080 | **54/54 PASS**, 494 s | `B/70-w/20-final-1920/routes.txt` |
| Oyuncu, 1600×900 | **59/59 PASS**, 785 s: iki son, savaş, yol, girdi, mahzen, şehir, on kasaba | `B/70-w/21-final-1600/routes.txt` |
| Oyuncu, 1280×720 | **16/16 PASS**, 151 s | `B/70-w/22-final-1280/routes.txt` |
| Uzun yolculuklar, tek başına | 12 testin 11'i **PASS**, 1'i **FAIL**: 7 günlük yolda tek kare 264 ms sürdü, sınır 200. Aynı yol art arda 6 kez koşulunca 6/6, 48–68 ms | `B/70-w/23-final-roads`, `25-seven` |
| Oyuncu, yerel metin modeli açık | **13/13 PASS**. Aynı listede iki bellek testi düştü, çünkü resim modelini kapalı başlatmıştım. Doğru ayarla ayrı koşu **2/2** (`26-final-room`) | `B/70-w/24-final-voice/routes.txt` |
| .NET takımı | 2 008 testin 2 003'ü koştu ve **hepsi geçti**. Yol ve dayanıklılık grupları yalnız Unity'de | `D/301-net-*.trx` |
| Dış çağrı | Bütün oyuncu koşularında **sıfır** | Aynı klasörlerdeki çıktılar |

## Commit'ler

| Commit | İş |
|---|---|
| `31181fa7`, `785ef750` | FRP-32A evler, geçitler, pencereler, doğru yüzden çizim |
| `1f56cc4d`, `89f49410` | FRP-32C figürler, metinler, gece görünümü |
| `1c9596fa` | FRP-33, FRP-32B ve FRP-34. Tek commit, çünkü mal kuralları FRP-33'ün sahiplik kuralı üstüne kurulu ve ikisi aynı dosyalarda yazıldı |
| `c84e519e`, `49863e6d` | FRP-33E konuşma: kuralın bildiğini yalnız kural söyler |
| `c765d49c` | FRP-34C fareler ve kediler |
| `00615715` | FRP-35 yerleşimler |
| `99d8216f`, `e19165b8`, `ec4766a8`, `9117b89a` | FRP-36 yol saati, karşılaşmalar, haberin eve varması |
| `97594600`, `4d9fc2fc`, `e5cc725e`, `be21bef5` | FRP-37 bellek sınırı, bağımsız sayım, görüntülerden çıkanlar |

## FRP-32 · Evler ve figürler

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| HOUSE-01 | Yan oda geçidinde pencere duruyordu. Üç büyük dünyada 469 yan, 193 arka oda geçidi kapalıydı | Duvar, geçit, pencere ve yürüyüş yolu tek tariften okunuyor (`HouseShape`). Yan odalar yatak odası, işlik ya da kiler | `HouseShapeTests.WhatIsBuilt…` 3 büyük, 2 küçük dünya: **11 069 ev**, 2 822 yan oda, 3 091 arka oda, 33 207 pencere, 154 940 hücre, 13 891 yol. Çelişki 0, ortak düzlem 0. **PASS** | `D/201-red.xml`, `D/300-a.xml` | Yerleşimin altındaki arazi hâlâ düz |
| HOUSE-02 | Eşik ve zemin aynı düzlemde titriyordu. Benim FRP-32A çizimim de bütün ev kutularını içi dışına çiziyordu (aşağıda) | Eşik tahtadan alçak, sokaktan yüksek. Basamak yalnız eğim varsa var. Kutular doğru yüzünden çiziliyor | `HouseTests.EveryKindOfRoom…` 2 tohum, WASD ile gir ve çık. `TheDoorstep_…` kuru ve yağmurlu, üç açı. **PASS**, gerçek klavyeyle de | `20-final-1920`, `31-hand-town` | Yok |
| HOUSE-03 | Kapı eşiğinde tedavi seçeneği görünüyor, komut hiçbir şey denetlemiyordu (TUR-05) | Hizmet için doğru oda, orada duran görevli ve mesai gerekiyor. Para el değiştirirken yeniden soruluyor | `HouseServicesTests` 5. `ThingsTests.WhatIsServedInside…` tapınak, han, dükkân: duvarın dışında E ve yazıyla para ve can değişmiyor, içeride değişiyor. **PASS** | aynı | Hanın içi kalabalıkken yatak önerisi, önünde kimse durmayan yöne dönünce geliyor. Yatağa bakıp E de aynı işi görüyor |
| HOUSE-04 | Kapı yaklaşınca açılıyordu, kanat gidip geliyordu | Kapıyı tuş, izin ya da oradan geçen kişi açıyor. Durumu kayıtta | `DoorTests` 4 rota: yaklaşma sıfır açılma, aç/kapa, yükleme, geçen kişi, yabancı kapısı. **PASS** | aynı | Ses için **BLOCKED**: hakları belgeli kayıt yok, kapı sessiz |
| HOUSE-05 | Pencere yalnız süstü | Duvarda gerçek açıklık. Işık, evde biri uyanıkken yanıyor | `HouseTests.AWindow_…` gündüz, akşam, gece ve içeriden. `ALightBurns_WhereSomebodyIsUp`. **PASS** | aynı, `window-*.png` | Yok |
| FIG-01 | 46 figürün 13'ü bozuktu: dört çizme, üçüncü el, elektro gitar. Yürürken figür aynalanıyor, elde beyaz silah izi kalıyordu | 13 figür gerekçesiyle havuzdan çıktı, yerine aynı kişiye hep aynı figür veriliyor. Ayna ve beyaz iz kaldırıldı. Kurt kod ile çizilen gövde aldı | `FigureReviewTests` 2, `WhateverIsCarried…` 15 kişi, her biri en az 11 dönüş. **PASS** | `E/03/figurler-kullanilan.jpg`, `figurler-reddedilen.jpg` | İnsan onayı NOT RUN, `humanApproved` değişmedi. Çizilecek: ozan (2), zanaatçı, dilenci, demirci, şövalye, büyücü |
| FIG-02 | DM metni "in an ancient mythology world" diyordu, uyarı ve E etiketi üst üste geliyordu | DM'e dünya türü değil arazi söyleniyor. Bildirim, etiket, nişangâh ve savaş satırı ayrı yerlerde | `TheKindOfWorld_…` 5, `ScreensFitTests`, `EveryButtonTests`. Menü, tedavi, bildirim ve mahzen savaşı üç çözünürlükte. **PASS** | `20`, `21`, `22` | Sanat onayı NOT RUN |

## FRP-33 · Eylemler ve sonuçları

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| ACT3-01 | E ile yazı ayrı yollardaydı | İkisi aynı komutta bitiyor (`DeedRules`). Menzil, sahip, bedel ve zar uygulama anında yeniden okunuyor | `ByKeyAndInWords…` kapı çalma ve zorlama, `WhatHasNoRule…`, `WhatIsNotHere_CannotBeTouched`. **PASS** | `D/300-b.xml` | Yok |
| ACT3-02 | Codex'in listesinde 5/20 | Cümleden fiil, nesne ve miktar okunuyor | Listedeki **20/20**, yeniden yazılmış **19/20** gerçekten oluyor. 28 sohbet cümlesi hiçbir şey başlatmıyor. **PASS** | `D/281-words.xml` | Olmayan: "I tell the guard a lie to get through". Yalnız İngilizce |
| ACT3-03 | Kapı kavramı yoktu | Çal, sor, anahtar, maymuncuk, zorla. Görülen, yalnız duyulan ve sonradan fark edilen suç ayrı | `AStrangersDoor…`, `ABreakIn_Seen_Heard_AndNeither…`, `TheHousehold_MissesWhatIsGone…`, `ANoise_GetsTheSleepersUp`. **PASS** | aynı | Yok |
| ACT3-04 | Sandık açılmıyordu | Eşya tek yerde ve aynı kimlikle | `ChestPackFloorChest…` (iki kez Enter, fazla miktar, yükleme), `AFullPack_TakesNothing…`, `ThingsTests.AChest…`. **PASS** | aynı | Yok |
| ACT3-05 | Etiketi olup işi olmayan hedefler | Her hedefin eylem sayfası, olmayanın yanında nedeni | Yanlış anahtar, dolu sıra, kirli kuyu, kırık cam, uzak kapı, başkasının yatağı: EditMode. Oyuncuda model kapalı ve yerel model açık birer tur. **PASS** | `20-final-1920`, `24-final-voice` | Dolu yatak yalnız "senin değil" diye geri çevriliyor |
| ACT3-06 | Aynı cümle iki kez geliyordu. Son turda gerçek model açıkken kişi önce yahniyi sevmediğini, sonra sevdiğini söyledi | Beğeni, ortak geçmiş ve haber yalnız kuraldan, beklemeden. Modelin yarım kalan cümlesi atılıyor. Yazılan soru artık hatırlanıyor | `ThreeTrades…` üç meslek, iki buluşma, arada yükleme, gerçek model. `WhatTheRulesKnow_IsSaidOnce…`. **PASS** | `24-final-voice`, `E/03/ornek-cevaplar.md` | Doğallık için insan değerlendirmesi NOT RUN |

## FRP-34 · Mallar ve hayvanlar

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| GOODS-01 | Bütün dünyanın tek tezgâhı ve kasası vardı | Her satıcının kendi malı ve kasası | `TwoTradersOfOneTown…`, `AWagon_GoesThereAndBack_AndFillsTheCounters`, `ATraderOnTheRoad…IsTheSameInTheNextTown`. Toplam her adımda aynı. **PASS** | `D/300-*.xml` | Yok |
| GOODS-02 | Mal yalnız listedeydi | Raflar gerçek yığını gösteriyor | `TheShelf_ShowsTheRealHeap…` 21 türün 21'i, `TheLastPiece_IsGoneFromTheShelf`, `WhoeverIsNotThere_TradesNothing`. **PASS** | `20-final-1920` | Yok |
| GOODS-03 | – | Eski ortak kasa bir satıcıya bir kez geçiyor | `TheOldTill_IsMovedOnce` üç kez aç ve kaydet. **PASS** | `D/300-b.xml` | Yok |
| LIFE3-01 | Son turda bulundu: meydandaki masa fareyi ambara iki adım kala durduruyor, kedi orada saat başı birini yakalıyordu. Kasabada hiç hırsızlık olmuyordu | Yaklaşabildiği kadar yaklaşan fare alıyor, sonra deliğinde kalıyor. Yakalayan kedi yarım gün uyuyor | `TownAnimalsTests` iki gün: 7 hırsızlık, 3 yakalama, her kaybın faresi belli, boş ambar eksiye düşmüyor. Kemirilmiş çuval sahnede çıkıyor. **PASS** | `D/300-a.xml`, `20-final-1920` | Kasaba başına günde 3–4 birim kayıp. Ekonomi testleri geçiyor, uzun oyun izlenmeli |
| LIFE3-02 | Hayvanın gövdesi yoktu | Dünyadaki her hayvana tek gövde | `TheAnimalsOfTwoPlaces…` gündüz, gece, üç gidiş dönüş, yükleme, ürken kedi. **PASS** | `20-final-1920` | Yok |
| LIFE3-03 | – | Resimler arka planda çiziliyor (ilk 1,4 s → 0,2 s) | Üç dönüşte bellekteki ağ sayısı 372, 372, 372. Kasabada yürüyüş yarısı 6,9 → 7,2 ms, %95'i 8,0 → 10,3 ms. **PASS** | `B/70-w/01-houses`, `10-town` | İkinci ölçümde yanda bir editör çalışıyordu |

## FRP-35 · Yerleşimler

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| CITY-01 | Ev sayısı nüfusa bakmıyordu: 76 160 kişilik kentte 41 ev | Plan nüfus, meslek, yol, su, iklim ve tarihten büyüyor. Sekiz yerleşim biçimi | Üç tohum, 292 yerleşim, 9 953 ev, yatağı kişisinden az olan yer 0. `EveryShape_HoldsEveryFamily…` 160 plan. **PASS** | `E/03/yerlesim-*.md`, öncesi `yerlesim-once-*.txt` | Tablodaki nüfus bölgenin payı. Çocuklar sayılıyor, gövdeleri yok |
| CITY-02 | İki yer aynı karede olunca biri kayboluyordu | Plan kareyle değil yerleşim kimliğiyle soruluyor | `TwoPlacesOfOneTile_AreTwoPlaces`. **PASS** | `D/300-a.xml` | Eski kayıtta karenin ikinci yeri eski planı taşır |
| CITY-03 | – | Aynı olgular aynı kasaba | `TheSameFacts_GiveTheSameTown…`, `TheSameWorld_HasTheSamePeople…`. **PASS** | aynı | Yok |
| CITY-04 | Tarih yalnız metindi, geleceğe olay yazılıyordu | Yağma, göç, kıtlık ve iktidar kasabaya geçiyor | `TwoPasts_LeaveTwoTowns`, `NothingOfThePast_LiesAhead…`. **PASS** | aynı | İlişkiler bugünkü olaylardan değil tarihten geliyor |
| CITY-05 | – | Eski dünya eski planında kalıyor | `AnOldSave_KeepsItsStreets…`, `AStreetWakes…`, `BedsKeepTheirCells…`, `SomebodyOfTheStreet_IsTheSameAfterALoad`. **PASS** | aynı, `21-final-1600` | Eski kayıtlardaki ileri tarihli olay satırları yerinde duruyor |
| CITY-06 | Kasabalar birbirinin kalıbıydı | Biçim, duvar, çatı, renk, sınır ve nişane ayrılıyor | On kasaba, dört açı, 40 resim üretildi. Ayırt edilebilirlik kararı sahibin: **NOT RUN** | `21-final-1600/*-town-*.png` | Ben ayırt edebildim, bu kanıt sayılmaz |
| CITY-07 | – | Kasaba oyuncunun çevresinde kuruluyor | 900 kişi, 218 ev: 32 gövde, 16–54 döşenmiş ev, 531–553 MB, dönüşte gövde sayısı aynı. Yürüyüş yarısı 14,8 ms, %95'i 33 ms. **PASS** | `21-final-1600` | Şehre girerken 1,4–1,9 s, geri dönerken 0,3–0,7 s süren yükleme kareleri var |

## FRP-36 · Yolda karşılaşma

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| MEET-01 | Yol olayı yalnız düğmeydi | "Dur ve karşıla": kişi sahnede, konuşuluyor, yardım ediliyor | `MeetingTests.ARider…`, `AFaceInTheHarbour…`, `AWound_IsDressedOnce…`, `StoppingAndGoingOn…`. Yardım edilen kişi bunu evinde anlatıyor. **PASS** | `21-final-1600` | Yara, bakılana kadar kalır |
| MEET-02 | – | Arabanın bir sürücüsü, malı ve kesesi var | `AWagon_IsStoppedAt_TradedWith_AndRobbed`, `ATraderOnTheRoad…`. **PASS** | aynı | Sürücü gece gündüz arabasının yanında. Vaat edilen yük satılmaz |
| MEET-03 | Issızda işlenen suç hemen şehirde duyuluyordu | Çığlığı kimse duymaz. Sağ kalan evine varınca anlatır, ölü anlatmaz | `WhoeverIsStruckOnTheRoad…` 2, `TheDeadTellNothing…`, `InTheHarbour_TheWatchHearsItAtOnce`, `ADriverStruckDown…` 2. **PASS** | `D/300-road-b.xml` | Sürücüsü ölen araba ve hattı kalıcı olarak durur |
| MEET-04 | Harita erzakı tam gün bölerek sayıyor, gemi tarifesi kayıyordu | Şafaklar sayılıyor, gemi gününde kalkıyor, fazla ücret yalnız onayla | `RoadClockTests` 15. **PASS** | `D/300-road-a.xml` | Yok |
| MEET-05 | – | Aynı koşulda aynı olay | 1–287 gün en çok 49,5 s. Kamp, dur, yükle: `RoadTests` 16. İki son: `LiveStoryTests` 5. **PASS** | `23-final-roads` | Deniz hatlarında araba karşılaşması yok |

**Yolculuk ölçümü** (`23-final-roads`, model kapalı, cevap süresi hariç):

| Gün | Yol (kare) | Varışla gerçek süre | En yavaş kare | Canlı kişi | Yolda |
|---:|---|---:|---:|---:|---|
| 1,0 | 1 kara | 2,6 s | 30 ms | 905 | yok |
| 7,0 | 6 kara | 7,6 s | 264 ms, tekrarda 48–68 | 917 | su, atlı |
| 15,0 | 42 deniz, 1 kara | 8,3 s | 47 ms | 905 | atlı |
| 55,0 | 87 deniz, 24 kara | 11,8 s | 117 ms | 937 | su, atlı, ateş |
| 105,0 | 77 kara | 19,4 s | 107 ms | 912 | atlı, su, ateş, tüccar |
| 122,1 | 93 kara | 22,8 s | 86 ms | 912 | atlı, su, ateş |
| 287,2 (en uzak) | 212 kara | 49,5 s | 136 ms | 931 | atlı, su, tüccar, ateş |

264 ms'lik karenin nedenini bulamadım. İkinci oyun açıkken bir kez görüldü, önceki sürümde aynı yol 50 ms idi. Sınırı yükseltmedim, açık risk olarak duruyor.

## FRP-37 · Kanıt ve bellek

**37A, ekran belleği. PASS.** Resim modeli açılmadan önce Windows'un bu oyuna ayırdığı bütçe, sürücüdeki boş yer, modelin en büyük parçası, o parçanın daha önce aldığı fazlalık ve sahnenin ihtiyacı birlikte soruluyor. Yer yoksa ya da ölçülemiyorsa hiçbir şey açılmıyor, tek istek kuyrukta bekliyor, oyuncu nedenini resmin altında görüyor. Testler: `PictureRoomTests` 6 (düşük, düşen, bilinmeyen bütçe, iptal, aynı iş iki kez, normal), oyuncuda `WithoutRoomOnTheCard…`. Küçük modelin tepe kullanımı 5 308 → 4 104 MB, ilk resim 29 → 9 s (RTX 3070, ikinci oyun açık, `D/249…252`). Önleyemediği: başka bir programın tam o anda belleği alması ve sürücünün süreci kapatması.

**37B, kör noktalar. PASS.**

1. Figür sayımı artık kişileri dünyadan soruyor. Gizlenen, iki kez çizilen ve sokakta yatan üç yanlış resim testi düşürüyor. 634 kişilik kasabada 32 kişi görülüyor, uzakta kalan 20 ve 75 ayrı yazılıyor. Bu sayım, üretilen her kasabada duran üç yabancıyı buldu.
2. Rahip, han ve satıcı duvarın iki yanından E ve yazıyla sınandı.
3. Yeminin bedeli masadayken ticaret kabulü, isim onayı, şartlı yemin ve olumsuzluk hiçbir şeyi değiştirmiyor (`WithThePriceOnTheTable…`, `StorySpeechTests` 72).
4. Yolculuk tablosu yukarıda. Karşı örnekler: sınırda dur ve devam (`AResumedRoad…` 6), şafak (8), kaçırılan gemi, yükleme, eski dosya.
5. Son parça raftan kalkıyor, doğru haber doğru kişide, pencereden içerisi görülüyor, kimse iki kez sayılmıyor.

| Tur | Sonuç | Kanıt |
|---|---|---|
| PROOF-01 menü → zarlar → kasaba → yan oda → gece → sabah | PASS | `MenuTests`, `HouseTests`, `FiguresTests`, `20-final-1920` |
| PROOF-02 çal ve izin al, ya da zorla ve sakla | PASS | `DoorTests`, `ThingsTests.AChest…`, `DeedRulesTests` |
| PROOF-03 iki dükkân, fare ve kedi, ayrıl, dön | PASS | `ThingsTests` 6, `ShopTests` 5 |
| PROOF-04 iki tarih, farklı yerleşimler, yürüyüş, gemi | PASS | `TwoPasts…`, `FromOneVillageIntoTheNext_OnFoot` (köye son 600 m yürünüyor, sınır ayrı kuruluyor), `AtSea…` |
| PROOF-05 yolda tanış, ticaret, ölüm, kamp, yükle | PASS | `MeetingTests` 4, `RoadTests`, `RoadMeetingTests` |
| PROOF-06 anahtarsız yazılı yemin ve ayrı savaş | PASS | `LiveStoryTests` 5, `21-final-1600` |
| PROOF-07 uygun bellek | PASS. SDXL Turbo oyuncunun içinde, oyun sürerken üç resim çizdi: portre 25 s, anahtar 24 s, son sahne 24 s. Kartın tepe kullanımı 6 993 / 8 192 MB, model çalışırken karelerin %95'i 14 ms altında, dış çağrı 0. Yüklemeden sonra yüz diskten 1,8 s'de geldi | `44-painter`, `E/03/sdxl-oyunda.jpg` |
| PROOF-07 yetersiz ve belirsiz bellek | PASS, uzak çağrı 0, tek bekleyen istek | `26-final-room` |

## Gerçek fare ve klavye turu

25 Aralık 2026, sahibin onayıyla, ikinci oyun kapalıyken. Oyun kaynağı derleme 311 ile aynı, 312–315 arasında yalnız test eli değişti. Kanıt `B/70-w/30…43-hand-*`.

**27 rota geçti:** menüden karakter, ev odaları, tapınak eşiği, han kapısı, yabancı kapısı, son mal, sandık ve kedi, iki yerin hayvanları, üç hizmet, hancı, anahtarsız yazılı yemin, savaşla son, ölüm ve seviye, iki büyü tuşu, dört yöne bakış, tuşlar, uzun konuşma, bilgenin sayfası, atlı, araba, yol ateşi, ateşte dövüş, kamp, gemi, bir günlük yol. Kart boşken uzun yürüyüşlerde karelerin %95'i 7,4–9,4 ms altında.

| Geçmeyen | Ne oldu | Karar |
|---|---|---|
| Limandaki tanıdık | 4 koşunun 3'ünde haritadaki uzun liste tekerlekle kaymadı, birinde rota baştan sona geçti | **FAIL**, neden test eli, aşağıda |
| Bir basış bir vuruş | 30 tıklama 30 vuruş, duvar ve hasar doğru. Test ayrıca hedefin yürürken vurulmasını istiyor, gerçek zamanda bu ana denk gelmedi | **FAIL**, oyun davranışı doğru, ölçüt gerçek elle tutmuyor |

**Tıklamadan önce tekerlek.** Test eli imleci `SetCursorPos` ve `SendInput` ile götürüyor. Windows imleci listede gösteriyor (1342, 537), oyun ilk tıklamaya kadar ekranın ortasında sanıyor (800, 450), bu yüzden liste kaymıyor. **Sahip 26 Aralık'ta kendi faresiyle denedi: liste kayıyor.** Hata oyunda değil, test elinde. Sınayan test `LiveInputTests.TheWheel_TurnsTheListUnderTheCursor_WithoutAClickBefore`, `WindowsHands.PointAt` düzeltilince gerçek elle yeniden koşulmalı.

## Son turda bulduğum kendi hatalarım

Testler yeşildi, görüntüler ve cevaplar tek tek bakılınca çıktı. Hepsi düzeltildi, çoğunun artık testi var.

- **Evler ve raf eşyaları içi dışına çiziliyordu** (`31181fa7`'den beri). Duvarın arka yüzü görünüyor, zeminden çim çıkıyor, saçak titriyordu. `HouseShapeTests` artık her ağın dışa baktığını soruyor.
- Düz damlı kasabalarda çan ve fener havada duruyordu.
- Kasabada fareler ambara ulaşamıyordu (LIFE3-01). Kabul satırını kanıta bağlamaya çalışınca görüldü.
- Alçak yan odada uyuyanın yazısı çatının üstünden okunuyordu, keçiler gece parlıyordu.
- "Earlier today you asked me about the ." diye boş kalan cümle.
- Serbest cümle testinin muhafızı artık hiçbir kasabaya ait olmayan biriydi, bu yüzden sayı 16/20'ye düşmüş görünüyordu.
- **Önceki devirde yanlış yazdığım:** CODEX-HANDOFF-02'de dışarıdan tedaviyi 0,9 m'lik paya bağlamıştım. Oyuncu kapı eşiğindeydi ve komut hiçbir koşulu denetlemiyordu.

## Eski kayıtlar

Kayıt biçimi 5. Eski dünya eski planında kalır, eski ortak kasa bir satıcıya bir kez geçer, evlere kimse dokunmamış sayılır, hayvanlar oyuncuyu tanımaz, yoldaki eski olay kaldığı yerden sürer. Sınayan testler: `AnOldSave…`, `AnOlderSave…`, `SameFutureTests`, `SaveSchemaVersionTests`. Sahibin kayıtları açılmadı.

## Bağımlılık, maliyet, dış çağrı

Yeni paket yok, indirme yok, ücretli çağrı yok. Modele giden istek azaldı.

## Bilinen kısayollar ve açık riskler

- Aileler kendi yemeğini sayılmayan bir kilerden yer. Kıtlık yalnız adı olan kişileri etkiler.
- Yeni kasabalarda üst kat yok, arazi düz.
- Yolda yardımın ünü hemen işler, haberi ise eve varınca duyulur.
- Bölgeler arası 900 adlı kişi sınırı değişmedi.
- `GrownLayoutStrategy.cs` 235 etkin satır. Sekiz biçimin ortak adımları tek yerde kalsın diye bölünmedi.
- `FieldOwnershipRegistry`: satırlar yalnız yeni yerlerine taşındı, bir yeni satır var (`World.Fixtures`), çanta tüketimi satırlarının metni kuralın yeni adını taşıyor.
- `HouseShapeTests` beş dünyayı ev ev kurduğu için 80 s sürüyor.
- Bu bilgisayarda görülen çökmeler, tekrar üretilemedi: 24 Aralık 05:12'de Windows erişilebilirlik okuyucusunun Unity'yi çağırdığı anda (c0000005), 18:21'de resim belleği dolunca (TUR-02), editörde kart belleği dolunca üç kez, bir kez de bellek bozulmasıyla (c0000374).

Tekrar komutu. Sahip 26 Aralık'tan beri `Builds/Claude3` ile oynuyor ve kaydı onun klasöründe, bu yüzden testler `Builds/Claude4` ile koşar:

```powershell
& "Builds\Claude4\alcyone-ember-rpg.exe" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 --ember-play "ThingsTests*;MeetingTests*" --ember-play-out "$PWD\Reports\living-frp\B\tekrar" --ember-forge-off --ember-text-off --ember-play-virtual
```

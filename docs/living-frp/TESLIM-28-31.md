# FRP-28 – FRP-31 teslim kaydı

[İnceleme](REVIEW-02.md) · [Kabul tablosu](31-playtest.md)

Ortak bilgiler: Windows 11, RTX 3070, test oyuncusu `ember-crpg-test` (geliştirme derlemesi, kendi kayıt klasörü). "Sanal girdi" tuşların oyunun içinden gönderildiği, fare ve klavyeye dokunulmadığı anlamına gelir. Ham görüntü, video ve günlükler yereldedir, Git'te yoktur.

## FRP-28 · Evine varan, yatağında uyuyan figürler

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| BODY-01, FIELD-01 | Yedi kasabanın hepsinde 2–4 kişi gece evin dışında ya da duvarın içinde yatıyordu | Her evin planı yatak ve minder yerlerini, yanında durulan hücreyle birlikte veriyor. Herkesin kendi yeri var. Figür dünyanın yürüdüğü hücreleri sırayla geçiyor ve ancak varınca yatıyor | `AtNight_EverybodyIsSeenAsleepAtHome` 7 tohum, `EveryBerth_…` 3041 ev. **PASS** | `Reports/living-frp/D/01-figures-red.log`, `12-scene.log`, `B/55-dry/1` | Yatağı olmayan evde yer minderi kullanılıyor |
| BODY-02 | Duran figürler evde 1,7–6,0 cm yukarı aşağı oynuyordu. Üç ayrı bileşen aynı konumu yazıyordu | Konumu karede bir kez yalnız `ActorView` yazıyor. Zemin ve engel hesabı ona yardım ediyor, boştaki yaylanma kaldırıldı | `WhoeverRests_KeepsTheirHeight` 30 ve 60 kare, 12:00 ve 3:00, sınır 5 mm. **PASS** | `B/60-w/28-height/routes.txt` | Yok |
| BODY-03 | Figür son hücreye düz çizgi çekip duvardan geçebiliyordu | Yol kapıdan geçiyor. Kimse dolu yere gezinmiyor. Bakılan kişi, dibinde olsa da konuşulabiliyor | `TheWayToBed_LeadsThroughTheDoor` 2 kasaba, `WhoeverIsWokenOrGetsUp_…`, `AnOldSave_GivesEverybodyABed`. **PASS** | `B/55-dry/1` ve `2` | 24 hücreden uzun bir ara, saat atlanmış sayılıyor ve figür yerine konuyor |
| BODY-04 | – | Savaş, yoldaş ve kasaba yürüyüşü aynı figürü kullanıyor | Tüm sahne testleri 103/101, editör testleri 2067/2064, .NET 1869/1864, hata yok. **PASS** | `D/12-scene.xml`, `14-edit.xml`, `13-net-*.trx` | Yok |

**FIELD-01 kaydı.** Tohum 7, sanal girdi, saniyede 30 kare, metin ve görsel modeli kapalı. Oyuncu bilgenin evinin kapısında duruyor. Film: `Reports/living-frp/B/60-w/28-evening/aksam.mp4` (saniyede 10 resim, 26,6 s). Önceki hali: `Reports/living-frp/C/titreme.mp4`.

| Oyun saati | Filmde | Dünya kaydı | Figür |
|---|---|---|---|
| 14:15 | 0–2 s | (9, −10), sokakta | (7,7, −9,0), evin dışında, oyuncunun yanından geçiyor |
| 14:18 | 3 s | (11, −13), yatağın yanı | (10,5, −11,5), 17 numaralı evin içinde |
| 22:00 | 13 s | (11, −13) | (10,9, −12,3), ayakta |
| 22:09 | 16–24 s | (11, −13), uyuyor | yatağın üstünde (10,7, −13,9), 0,50 m yükseklikte. Beş saniyede 0,0 mm oynuyor |
| 06:03 | 25 s | (9, −11), kahvaltıya gidiyor | (9,8, −11,8), yatağın yanından kalkmış, evin içinde |

**Kayıt taşıma.** Eski kayıt açılınca herkese kendi evinde bir yatak verilir, uyuyanlar ve ayırttıkları yatak birlikte taşınır. Kayıt biçimi değişmedi.

**Denenmeyen.** İki kişinin aynı anda dar kapıda karşılaşması yalnız kasabanın toplu eve dönüşünde görüldü, ayrıca kurulmadı.

Tekrar komutu:

```powershell
& "Builds\WTest\alcyone-ember-rpg.exe" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 --ember-play "FiguresTests.*" --ember-play-out "$PWD\Reports\living-frp\B\tekrar" --ember-play-virtual --ember-play-fps 30
```

## FRP-29 · Konuşma sürekliliği ve bilgenin yemini

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| TALK-01, FIELD-02 | Mahzende ham `old_tunnels` görünüyordu. Liste kasabadan taşınıyordu | Sorular her açılışta kişi, yer, rol ve göreve göre yeniden kuruluyor. Metni olmayan seçenek gösterilmiyor. Geç kalan tıklama hiçbir şey yapmıyor | `TalkTests.TheSamePerson_…`, `TalkPageTests` (kasaba, mahzen, kayıt, dönüş, gerçek sayfa). **PASS** | `Reports/living-frp/D/20-talk-red.xml`, `B/60-w/29-page` | Yoldaşlık zarı testte hazır kuruldu |
| TALK-02 | Dört sorudan sonra liste baştan geliyordu | Sorulan soru yerinde kalıyor, gri ve "asked" işaretli, yine tıklanabilir. Cevabı değişen soru yeniden parlıyor. Yeni bilgi en fazla iki bağlantılı soru açıyor | `WhatWasAsked_Stays…`, `NewEvidence_LightsUp…`, `OneThingLeadsToTheNext…`, `AnOldSave_KnowsWhatWasAsked`. **PASS** | `D/27-scene.xml` | Eski kayıttaki sorulmuş konu, yeniden sorulana kadar yeni kanıtla parlamaz |
| TALK-03 | Yazılı yemin sorusu "I do not know" ya da uydurma cevap alıyordu | Sormak, öğrenmek, söz vermek ve kapıda tutmak ayrı adımlar. Tıklama ve yazı aynı yoldan geçiyor. "I was told to swear" söz sayılmıyor, "don't" ret sayılıyor | `StorySpeechTests` 56 cümle, `AQuestionAboutTheOath…`, `WhoeverRefuses…`, `WhoeverDoesNotKnowIt…`. **PASS** | `D/28-net-*.trx` | Yalnız İngilizce cümleler tanınıyor, oyunun dili İngilizce |
| TALK-04, FIELD-06 | Model "Cinder Vey swore to protect those in need" diye geçmiş uyduruyor, mahzenin adını ve yönünü düşürüyordu | Bilinen gerçek hemen ve kuraldan gösteriliyor. Model yalnız kişinin kendi hayatına dair kısa bir cümle ekleyebiliyor. İsim, sayı, yön, söz ya da ödül uyduran cümle atılıyor, hafızaya da girmiyor. Hikâye olguları modele hiç sorulmuyor | Yalancı sahte model, modelsiz oyun ve gerçek yerel model: altı yemin sorusunun altısı da doğru. Açık altı sorunun beşine model cevap verdi, biri reddedildi. **PASS** | `B/60-w/29-sage/routes.txt` | Açık sorularda model isimsiz küçük ayrıntılar uydurabilir ("old town library"). Kasabasına "the dark fantasy grim town" demesi `e280b969` ile düzeldi: modele artık kasabanın adı söyleniyor |
| TALK-05, FIELD-03 | Yemin testi anahtarı da alıyordu | Anahtarsız iki tam rota: tıklayarak ve yazarak. Eski anahtarlı rota ek olarak duruyor. Söz bir kez veriliyor, kapanan ekran, kayıt yükleme ya da geç tıklama teklifi canlandırmıyor | `LiveStoryTests.ByTheOath` 3 rota, `TheWordIsGivenOnce…` 2, `AnOfferWhoseTimeHasPassed…`. **PASS** | `D/27-scene.xml` | Yazı, sanal girdide alana doğrudan konuyor. Gerçek tuşlarla harf harf de yazıldı, FRP-31'deki elle tura bak |
| FIELD-04 | Kapanış "Nobody had to die for it" diyordu | Kapanış Warden'ın sonunu söylüyor: sözü aldı ve nöbetini bıraktı, ya da öldü | Dört hikâye sonunun sayfası. **PASS** | aynı | Yok |
| FIELD-05 | Kayıt ve yükleme yolun içinde yoktu | Warden düştükten sonra F5, F9, eve dönüş. DM aynı sonu anlatıyor | `LiveStoryTests.ByTheBlade` 2 sınıf, ödül tek kez. **PASS** | aynı | Yok |
| REVIEW-02 küçük işler | E etiketi yüzün üstündeydi. İlk sahnedeki yavaş kare tek sayıydı | Etiket ekranın altında sabit bir yerde. Açılış artık dünya, yer, insanlar ve sayfalar, ilk resim diye ayrı yazılıyor | `ScreensFitTests`. **PASS** | `player.log`, `[Opening]` satırı | Aşağıdaki FIELD-07 |

**FIELD-07, kısmi.** İlk açılıştaki en yavaş kare artık bölünüyor. Üç açılışta 2,3–2,5 s ölçüldü: dünya 0,26 s, yerin kurulması 0,73–0,83 s, insanlar ve sayfalar 0,61–0,77 s, ilk resim 0,63–0,66 s. Metin modeli oyunun yanında yükleniyor ve kareyi beklettiği görülmedi. 12–13,6 s süren ilk açılış bugün yeniden üretilemedi (derlemeden sonraki ilk açılış ve daha önce hiç kullanılmamış D3D11 ile denendi). Bilgisayar yeni açıldığında, dosyalar diskten ilk kez okunurken oluştuğunu düşünüyorum, ölçmedim. O açılışta `[Opening]` satırı hangi parçanın beklettiğini yazacak. Cevap gelirken konuşmayı kapatmak, kişi değiştirmek ve kayıt yüklemek `NpcConversationTests` ile deneniyor, geç cevap yeni kişiye yazılmıyor. Koşular çıkış kodu 0 ile bitti, günlükte istisna ve geride süreç yok.

**Son koşular.** Editör testleri 2163/2160, .NET 1944/1939, sahne testleri 107/100, düşen 5 test sorulan sorunun artık hafızaya yazıldığını beklemiyordu. Beklenti düzeltilince 5/5 geçti (`D/29-buttons.xml`).

**Kayıt taşıma.** Biçim değişmedi. Sorulan soruların işareti kişinin mevcut hafıza listesine yazılıyor. Eski kayıttaki konu adları yeni kimliklere eşleniyor.

**Yeni bağımlılık, maliyet, dış çağrı.** Yok. Modele giden istek azaldı: hikâye, haber ve yön soruları artık modele gitmiyor.

**Geriye uyumluluk.** Modelin serbestçe önerdiği devam soruları (FOLLOWUPS) kaldırıldı, çünkü konuşanın bilip bilmediği denetlenemiyordu. Yerine kurallı bağlantılar geldi.

## FRP-30 · Gerçek ölçekte yolculuk, durma, kamp, gemi ve yürüyüş

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| 30A, ROAD-04 | "Yola çık" demek oyuncuyu o anda hedefe taşıyordu. Bulunulan yer yerleşimden türetiliyordu | Yolculuk artık dünyanın kaydında duran bir niyet: kaynak, hedef, kare kare yol, geçen dakika, ödenen bilet, bekleyen olay. Ekran, test, kamp ve yüklenen kayıt aynı tek ilerleme fonksiyonunu kullanıyor. Hedefe ait hiçbir şey varmadan açılmıyor | `OverlandJourneyTests`: 14. günde varış yok, durup yüklenen yol ile durmayan yolun kaydı harfi harfine aynı (15 ve 105 gün). **PASS** | `Reports/living-frp/D/111-edit.xml`, `116-long.xml` | Yeni kayıt biçimi 4. Eski derlemeler yeni kaydı açmaz, yeni derleme eskileri açar |
| 30B, ROAD-01, ROAD-07 | Gün sayısı kuş uçuşu kare farkıydı, deniz ve dağ hesapta yoktu | Yollar dünyanın tarihindeki bağlantılardan kare kare döşeniyor. Dağ yalnız yolun geçtiği yerden aşılıyor. Limanlar arasında tarifeli gemi var. Harita ve yolculuk aynı planı kullanıyor: süre, deniz günü, gemi beklemesi, bilet, erzak ve yolun çizgisi. Gidilemeyen yerin nedeni yazıyor. Yolda parası azalan parti gemiye binmiyor, rıhtımdaki kasabada kalıyor | `RoadNetworkTests` 16: arama, sekiz rastgele haritada düz referans aramayla aynı. **PASS** | `D/113-net-*.trx`, `B/60-w/50-roads-1/*-map-55.png` | Tohum 7'de 103 yerden 82'sine yol var. Kalan 21'i limansız adada, harita nedenini yazıyor. "Kara yolundan" seçeneğinin çizgisi önceden gösterilmiyor, süresi yazıyor |
| 30C, ROAD-02 | Durdurma yoktu | STOP HERE veya Esc. Parti tam o dakikanın götürdüğü yerde duruyor: gerçek arazi, kuru ve düz yol, iki yönü yazan tabela, yalnız parti. İkinci "dur" hiçbir şey değiştirmiyor | `RoadTests.AHalt…` yolun %5, %50, %95'inde, düğme ve tuşla. Dünyanın 430 yol parçasında 20.095 nokta: hepsi kuru, en dik yeri %29. **PASS** | `B/60-w/50-field/*halt*.png`, `D/111-edit.xml` | Nehirler yalnız kasaba çevresinde çiziliyor |
| 30C, ROAD-03 | Yol ortasında kamp yoktu | H ile kamp. Islak ve dik yerde kurulmuyor, arkanızda düşman varken olmuyor. Kaç saat ve kaç öğün gideceği yazıyor. Ateş, yataklar ve nöbeti hatırlayan yoldaş kayıtta kalıyor. Yürüyüp uzaklaşan yeni yerinden plan yapıyor | `RoadTests.ACamp…`: yoldan 40 m çık, kamp, uyu, kaydet, başka dünya aç, yükle, sürdür. **PASS** | `B/60-w/50-field/*camp*.png` | Yürürken geçen sabah öğünü düşülmüyor, yalnız yolda ve kampta |
| 30B/C, ROAD-06 | Gemi yoktu | Bilet binişte bir kez kesiliyor. Altın yetmezse nedeni ve kara yolu yazıyor. Denizde durunca güvertedesin, düşülmüyor. Denizde vazgeçen, sıradaki limanda iniyor. Karadan denize yürüyeni su geri çeviriyor | `AShip_IsPaidOnce…`, `RoadTests.AtSea…`, `TheSea_TurnsOneBack`. **PASS** | `B/60-w/50-field/*deck.png` | Gemi yalnız limanlar arası, kendi gemin yok |
| 30D, ROAD-08 | Kasabadan çıkınca arkadaki kasaba "bulunduğun yer" kalıyordu. Zeminde gezegen altıgenlerinin sınırında 80 m'ye varan dikişler vardı | Göz 500 m görüyor. Köy 560 m'de kuruluyor, 620 m'de kaldırılıyor. Zemin her sahnede aynı dünya yüzeyi, dikiş yok. Uzakta sahne gövdenin altına çekiliyor, kamera oynamıyor. Yürüyerek varış ile yolla varış aynı görev koşuluna giriyor, ödül ancak evlerin arasında. Mahzene de yürüyerek inilebiliyor | `RoadTests.FromOneVillage…`: kare sınırı, kayıt, ikinci köye giriş, çıkış, tekrar giriş. Karede en büyük adım < 0,6 m, tek meydan, tek kişi. Köy yürürken 49–54 ms'de kuruluyor, sınırdan ikinci köyün içine kadar en yavaş kare 62 ms. `WorldGroundTests`: sınırda en büyük basamak 0,8 cm. **PASS** | `B/60-w/50-field/*village-on-foot.png`, `routes.txt` | Baştan sona 40 km'lik yürüyüş yapılmadı. Sınırın iki yanı ve köye giden son 700 m sanal W, A, S, D tuşlarıyla yüründü, aradaki yol atlandı |
| 30E, ROAD-05 | Yolda hiçbir şey olmuyordu | Dört olay: yaralı ulak, gece yolu kapatan su, yol kenarındaki ateş, limandaki tanıdık. Hangisinin çıkacağını arazi, saat, yol, geçmiş ve önceki kararlar belirliyor. Her biri yolculukta en çok bir kez, dört gün arayla. Yakından bak, bir şey yap ya da geç. Karşılaşılan kişi bu dünyanın gerçek bir kişisi ve sonradan hatırlıyor. Ateşteki haydut ödenebilir, ikna edilebilir, dolaşılabilir ya da savaşılabilir | `RoadEventTests`: 13 cevabın hepsi, kayıt yüklemeli ve yüklemesiz, aynı zar, tek ödeme. `RoadTests.AFireBesideTheRoad…` ödeyerek ve savaşarak. **PASS** | `D/111-edit.xml`, `B/60-w/50-field` | Olay metinleri İngilizce ve kurallı. DM sonucu ayrıca anlatıyor |
| 30E, ROAD-10 | Sahibin 105 günlük yolu 357 s sürüyordu. 905 kişilik dünyada bir gün 7,3–8,0 s | Kimseye, gördüğü bir şey değişmeden aynı soru yeniden sorulmuyor. Rahatsız edilmeyen gece topluca yazılıyor. Sonuç değişmiyor, yalnız boşa sorular kalktı. Otomatik kayıt oyunun yanında yazılıyor: dünyanın kopyası 3 ms, dosyanın yazılıp geri okunması arkada | Aşağıdaki tablo. **PASS** | `B/60-w/50-roads-*`, `D/116-long.xml` | F5 ve elle kayıt büyük dünyada hâlâ yarım saniye bekletiyor, çünkü sonucu hemen söylüyor |
| ROAD-09 | – | Küçük macera mahzenine hâlâ bir gün. Büyük ve küçük dünya, eski kayıt sırayla açılıyor | `JourneyTests.TheLargeWorldAndTheSmallOne…`, `AnOlderSave_StandsInItsTown…`, dört hikâye sonu. **PASS** | `D/112-scene.xml` | Yok |

**ROAD-10 ölçümü.** Windows oyuncusu, 1280×720, tohum 7 (son satır 8), yola çıkış 08:00, 905 yaşayan kişi, sanal girdi, modeller kapalı. Süre haritadaki düğmeden varıştaki ilk serbest adıma kadar, yükleme ve gemi beklemesi içinde, yalnız oyuncunun cevap verme süresi hariç. Üçer tekrar, başka iş çalışmadan.

| Gün | Yol | Üç tekrar, s | En yavaş kare, ms | Olaylar | Cevaplama, s |
|---|---|---|---|---|---|
| 1 | 1 kare yol | 2,6 · 2,6 · 2,6 | 48 | – | 0 |
| 7 | 4 yol, 2 açık arazi | 7,3 · 7,3 · 7,3 | 40 | su, ulak | 2,1 |
| 15 | 42 deniz, 1 yol, 2 gemi | 8,3 · 8,3 · 8,3 | 43 | ulak | 1,1 |
| 55 | 87 deniz, 12 yol, 12 açık arazi, 2 gemi | 9,9 · 9,9 · 9,9 | 69 | su, ulak, ateş | 3,3 |
| 105 | 68 yol, 9 açık arazi | 16,4 · 16,4 · 16,4 | 57 | ulak, su, ateş | 3,3 |
| 122 | 85 yol, 8 açık arazi | 18,9 · 18,9 · 19,0 | 61 | ulak, su, ateş | 3,3 |
| 287, bulunan en uzak | 202 yol, 10 açık arazi | 40,5 · 40,5 · 41,0 | 57 | ulak, su, ateş | 3,3 |

En yavaş kare duvar saatiyle, düğmeye basıştan varışa ve soruların açıldığı anlar dahil ölçüldü. Motorun kendi kare süresi burada kullanılmadı: pencere başka pencerelerin arkasındayken 53 ms'lik kareye 398 ms diyebiliyor. Oyunda geçen süre her satırda yolun kendi dakikaları ile yolda kaybedilenlerin toplamına eşit. Sahibin eski 105 günlük yolu başka bir rotaydı, 357 s ile doğrudan karşılaştırılmamalı. Aynı makinede on günün hesabı 73–80 s'den 3,3–3,7 s'ye indi.

**Doğru adımlama ile karşılaştırma.** Hızlı saat ile herkesin her dakika yeniden sorulduğu düz saat 1, 7, 15, 55, 105 ve 122 günde aynı kaydı veriyor, 9 MB'lık dosya harfi harfine eşit (`TheQuickClock_AndThePlainOne…`): 122 günde 18,9 s'ye karşı 110,6 s. Değişiklikten önceki kodla da iki büyük dünyanın on günü karşılaştırıldı, bütün parmak izleri aynıydı (günlük işler gece yarısına alınmadan önce). Ay sonu düzeltmesi üç dünyanın 62 gününde aynı sonucu veriyor.

**Bu arada bulunan eski kusurlar.** Hiç yüklenmemiş oyunda günlük işler 08:00'de, yüklenmiş oyunda gece yarısı çalışıyordu. Artık ikisi de gece yarısı. İş sırası sayacı kayda yazılmıyordu. Zemin parçaları yerine oturmadan yoklanabiliyordu, figür yükleme sonrası havada başlıyordu. Otomatik kayıt büyük dünyada oyunu her beş dakikada yarım saniye donduruyordu, artık dondurmuyor. Görünmeyen eski "COLONY NEEDS" paneli 905 kişinin 103 bin harflik listesini yarım saniyede bir yeniden diziyor, her karenin yarısını yiyordu. Kapalıyken artık gerçekten kapalı. Ay sonunda boşalan kasabalara gelenlere yatak aramak tek adımda 60–70 ms sürüyordu ve bir turda 231 ms'lik kare gösterdi, şimdi 23–34 ms (`5a109bec`). Haritanın ilk açılışı 2,7 s donduruyordu, şimdi 0,5 s.

**Kayıt taşıma.** Biçim 4: açık arazideki yer, kamp, yolculuk ve iş sırası sayacı eklendi. Sürüm 2 ve 3 kayıtları kendi kasabalarında açılıyor, geçmişe yol ya da ücret uydurulmuyor. Bozuk yol verisi atılıyor, parti bulunduğu yerde kalıyor.

**Davranış değişiklikleri.** Yolda her sabah kişi başı bir öğün yeniyor, erzak bitince yara iyileşmiyor. Kısa yol en az iki saniye sürüyor ki "dur" denebilsin. Kasabaların 1,5 km dışındaki arazi eskisinden biraz farklı.

**Yeni bağımlılık, maliyet, dış çağrı.** Yok.

**Denenmeyen.** 40 km'lik kesintisiz elle yürüyüş. Zayıf ikinci bilgisayar.

Tekrar komutları:

```powershell
& "Builds\WTest\alcyone-ember-rpg.exe" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 --ember-forge-off --ember-text-off --ember-play "RoadTests.*" --ember-play-out "$PWD\Reports\living-frp\B\tekrar-yol" --ember-play-virtual
```

```powershell
& "Builds\WTest\alcyone-ember-rpg.exe" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 --ember-forge-off --ember-text-off --ember-play "JourneyTests.TheRoad_HoweverLong_IsWalkedInAMinute(*" --ember-play-out "$PWD\Reports\living-frp\B\tekrar-sure" --ember-play-virtual
```

## FRP-31 · Kabul kaydı

Bütün satırlar aynı derlemede yeniden koştu: `Builds/WTest`, kod commit'i `5a109bec`, 24.12.2026. Cihaz Windows 11, 12 iş parçacığı, RTX 3070. Girdi sanal. Metin ve görsel modeli kapalı, FIELD-06 ve W1 hariç. Karakter ve dünya, W1 dışında hazır başlatıldı. Pencere başka pencerelerin arkasındaydı.

| ID | Tohum | Beklenen | Ölçülen | Sonuç | Kanıt |
|---|---|---|---|---|---|
| FIELD-01 | 7, 11, 42, 101, 777, 2024, 325615775 | BODY-01–04 | Gece herkes kendi evinde ve yatağında. Akşam yürüyüşünde figür kapıdan giriyor, dünya kaydıyla aynı evde. Yatakta beş saniyede 0,0 mm, 30 ve 60 karede dinlenenlerin yüksekliği 0,0 mm oynuyor | PASS | `B/60-w/50-field/routes.txt` |
| FIELD-02 | 7 | TALK-01, 02 | Kasaba, mahzen, kayıt yükleme ve dönüşte aynı kişinin soruları yerinde, sorulanlar gri. Ham ad yok | PASS | aynı, `D/111-edit.xml` |
| FIELD-03 | küçük macera | TALK-03–05 | Tıklayarak ve yazarak anahtarsız iki rota, anahtarlı bir rota. Tek söz, üç kişi, üç gece borç | PASS | aynı |
| FIELD-04 | aynı | Kapanış yalnız olanı söyler | Yemin: "took your word and laid down its watch". Savaş: "is dead" | PASS | aynı |
| FIELD-05 | aynı | Kayıt, yükleme ve dönüş | İki sınıfla savaş yolu. 35 altın bir kez, yemin borcu yok | PASS | aynı |
| FIELD-06 | 7 | Aynı gerçek, model ne derse desin | Gerçek yerel model, modelsiz oyun, eksik model ve yalancı sahte model aynı hikâye gerçeğini söylüyor | PASS | `B/60-w/50-models/routes.txt`, `D/111-edit.xml` |
| FIELD-07 | 7 | Donma ayrı raporlanır, geç cevap yanlış kişiye yazılmaz | Üç açılış: 2,1 s (FRP-29 derlemesinde 2,3–2,5 s). Dünya 0,26 s, yerin kurulması 0,62–0,63 s, insanlar ve sayfalar 0,59 s, ilk resim 0,56–0,60 s. Geç cevap testleri geçti, çıkışlar temiz. 12–13,6 s'lik ilk açılış yeniden üretilemedi | KISMİ | `B/60-w/50-open1..3` |
| ROAD-01, 07 | rastgele 8 harita, 7, 42 | En hızlı geçerli yol, nedeni yazan ret | Düz referans aramayla aynı. Limansız ada nedeniyle reddediliyor. Parası yetmeyen parti rıhtımdaki kasabada kalıyor, altın gelince aynı yoldan sürüyor | PASS | `D/111-edit.xml` |
| ROAD-02 | küçük macera | Doğru yerde tek durak | Yolun %5, %50 ve %95'i, düğme ve Esc | PASS | `B/60-w/50-field` |
| ROAD-03 | aynı | Kamp kalıcı | Yoldan 40 m, uyku, kayıt, başka dünya, yükleme, devam | PASS | aynı |
| ROAD-04 | 7 | Yolu bölmek sonucu değiştirmez | 15 ve 105 gün, 14. günde kayıt ve yükleme: son kayıt harfi harfine aynı | PASS | `D/116-long.xml` |
| ROAD-05 | 7 | Tek olay, tek ödeme | 13 cevabın hepsi yüklemeli ve yüklemesiz aynı. Ateş ödeyerek ve savaşarak | PASS | `D/111-edit.xml`, `B/60-w/50-field` |
| ROAD-06 | 7 | Ücret tek kez, denizde güverte | 2,5 günlük yol, 6 altın bir kez. Denizde dur, dört yöne yürü, kaydet, yükle, sürdür | PASS | aynı |
| ROAD-08 | 7 | Kesintisiz zemin, tek yerleşim | Kare sınırı, 700 m yürüyerek ikinci köye giriş, çıkış, tekrar giriş, yürüyerek mahzen. En yavaş kare 62 ms, sınırda basamak en çok 0,8 cm | PASS, 40 km'nin tamamı NOT RUN | aynı |
| ROAD-09 | küçük ve büyük dünya | Dünyalar karışmaz | Büyük, küçük ve eski kayıt sırayla. Dört hikâye sonu yeniden geçti | PASS | `D/112-scene.xml` |
| ROAD-10 | 7, en uzak yol 8 | Her yol ≤ 60 s, girdi ≤ 200 ms | En uzun 287 gün 40,5–41,0 s. En yavaş kare 69 ms | PASS | `B/60-w/50-roads-1..3` |
| W1, menüden | menüde seçilen | On cevap, zar, portre, oyun | Ana menüden on bir adımda oyuna. Cevaplar, zar ve SDXL Turbo portresi oyundaki karakterle aynı. Eksik model ve kayıtsız menü ayrı denendi | PASS | `B/60-w/50-models/routes.txt` |

Tekrar komutu:

```powershell
& "Builds\WTest\alcyone-ember-rpg.exe" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 --ember-forge-off --ember-text-off --ember-play "FiguresTests.*;TalkPageTests.*;LiveStoryTests.*;DelveTourTests.*;RoadTests.*;TownWalkTests.*" --ember-play-out "$PWD\Reports\living-frp\B\tekrar-kabul" --ember-play-virtual
```

Gerçek modelli koşulara (`RealModelTests.*;MenuTests.*`, iki `-off` seçeneği olmadan) `--ember-play-fps 30` eklenmeli. Sanal girdide oyun saati gerçek zamandan hızlı akar ve 20 saniyelik model sınırı erken dolar.

**Yeniden kapatılan maddeler.** Aynı derlemede ilgili satırlar geçtiği için TOWN-02 ve LIFE-01 (FIELD-01, `TownWalkTests`), NPC-01 ve NPC-02 (FIELD-02, 03 ve 06) kapatıldı. Akşam yürüyüşü, konuşma sayfası, yazılan yemin ve savaş yolu gerçek fare ve klavyeyle de geçti.

**Takımlar.** EditMode 2218 testte 2210 geçti, hata yok. 7'si atlandı: 5'i ayrıca koşulan uzun karşılaştırma, 2'si paketli ONNX modeli istiyor. 1'i sonuçsuz: denetlediği eski belge depoda yok. Uzun karşılaştırmalarla birlikte yolculuk testleri 74/74. .NET 1960'ta 1955 geçti, hata yok. PlayMode 127'de 125 geçti, hata yok, 2'si yalnız oyuncuda koşan model testi. Oyuncuda 45 + 28 + 4 rota ve üç tur yol ölçümü, hepsi geçti. Dışarıya çağrı yok.

**Yapılmayan, BLOCKED ya da NOT RUN.** Mahzene yürüyerek inme gerçek tuşlarla sonuna kadar tekrarlanmadı. İki köy arasındaki 40 km'nin kesintisiz yürüyüşü yapılmadı. Ücretli modelle deneme, beş dış oyuncu, zayıf ikinci bilgisayar ve yayın hakları bu teslimin dışında.

### Gerçek fare ve klavyeyle tur

24.12.2026, 17:19–17:31, sahibin onayıyla. Aynı derleme (`5a109bec`), 1280×720 pencere önde, tuşlar ve fare Windows üzerinden (`SendInput`), modeller kapalı. Kanıt: `B/60-w/60-hands-1` ve `60-hands-2`.

| Satır | Rota | Süre | Sonuç |
|---|---|---|---|
| FIELD-01 | Akşam yürüyüşünden sabaha | 34 s | PASS, yatakta 0,0 mm |
| FIELD-02 | Konuşma sayfası: kasaba, mahzen, yükleme, dönüş | 17 s | PASS |
| FIELD-03 | Harf harf yazılan yemin | 80 s | PASS |
| FIELD-05 | Savaşçıyla savaş yolu | 120 s | PASS |
| ROAD-02 | Yol ortasında dur, düğme ve Esc | 7 s ve 5 s | PASS |
| ROAD-03 | Kamp, kayıt, başka dünya, yükleme | 34 s | PASS |
| ROAD-05 | Ateş: öde ve savaş | 7 s ve 21 s | PASS |
| ROAD-06 | Denizde güverte | 36 s | PASS |
| ROAD-08 | Köyden köye yürüyüş | 253 s | PASS, en yavaş kare 64 ms |
| ROAD-10 | 105 günlük yol | 16,8 s | PASS, en yavaş kare 54 ms |
| ROAD-08 | Mahzene yürüyerek inme | 56 s | FAIL, sınamanın sınırı |

Son satırda oyuncu doğru yolda yürürken sınama pes etti. Yürüyüşü süreyle değil 6000 kareyle sınırlıyordu, saniyede 144 karede bu 41 saniye eder ve 566 metreye yetmez. Aynı düşme sanal tuşlarla saniyede 144 karede yeniden üretildi. Üç yürüyüş döngüsü artık süreyle ölçülüyor. Mahzen ve deniz rotaları 144 karede de geçiyor (`62-at144-a`, `62-at144-b`). Oyun kodu değişmedi, 13 yol rotası oyuncuda ve Unity içinde yeniden geçti. Bu rota gerçek tuşlarla tekrarlanmadı.

## Sonraki tur için notlar

Sahibin 24.12.2026'daki iki gözlemi ve turda çıkan bir yazım hatası. OWN-07 ve TUR-01 sahibin isteğiyle aynı gün düzeltildi (`afc216c2`). **Codex'e kalan iş OWN-08.** Onun satır numaraları `5a109bec` içindir. TUR-02 testler sırasında görülen bir risk. Sahibin aynı akşam oynarken gördükleri ve sıradaki PRD önerileri [ikinci devir raporunda](CODEX-HANDOFF-02.md).

### OWN-08 · Yol karşılaşmalarında durabilmek

- **Sahibin isteği:** Yol olayları güzel. Dur deyip karşılaşılanlarla savaşabilmek, konuşabilmek ve ticaret yapabilmek istiyor.
- **Bugün:** Dört olay var: yaralı ulak, yolu kapatan su, yol kenarındaki ateş, limandaki tanıdık. Ulak ve tanıdık dünyanın gerçek kişileri ama yalnız sayfada görünüyorlar. Olaydan sonra STOP HERE denince sahnede yoklar.
- **Savaş:** Yalnız ateşteki haydutla. DRAW YOUR WEAPON ya da tutmayan ikna onu açık arazide partinin 14 m önüne koyuyor (`DomainSimulationAdapter.Road.cs`). Bu yol örnek alınabilir.
- **Konuşma:** Açık arazide yalnız parti ve yakındaki düşmanlar sahnede olabiliyor (`IsNearInOpenLand`, `Road.cs:41`). Konuşma sayfasının kendisi yoldaşla açık arazide de konularını getiriyor, bunu ayrıca denedim.
- **Ticaret:** Açık arazide yok, tüccar bir yoldaşla bile. Alışveriş bulunulan yerleşimin deposuna ve dünyadaki tek ortak tezgâha bağlı (`WorldState.MerchantInventory`, `MerchantGold`). Yol satıcısının kendi malı ve altını olmalı. Dünyada kervan kaydı var ama tek sabit rotada, kişisi ve gövdesi yok (`WorldFactory.cs:153`).
- **Öneri:** Kişili her olaya "STOP AND MEET THEM" seçeneği. Parti durur, kişi gerçek sahnede bekler, yolculuk aynı dakikada kayıtta kalır. Konuşma, savaş ve ticaret kasabadaki kuralları kullanır. Yeni bir olay türü olarak kendi malını taşıyan gezgin satıcı.
- **Korunacaklar:** Aynı dünya aynı olayı, kişiyi, stoku ve zarı getirir. Her tür yolculukta en çok bir kez. Ödeme, ganimet ve anı bir kez, yükleme sonucu değiştirmez. Olaylar geçilebilir kalır. 60 saniyelik sınır sahnede geçen süreyi saymaz. Küçük maceranın bir günlük yolu olaysız.
- **Karar bekleyenler:** Yaralı ulağa ya da satıcıya saldırmak suç sayılacak mı, tanığı kim? Satıcı bir kasabanın gerçek tüccarı mı, yalnız yolda yaşayan biri mi? Karşılaşma bitince kişi kendi yoluna mı gider?
- **Kabul önerisi:** (1) Ulak olayında durunca kişi 20 m içinde sahnede, E ile konuşuluyor, CONTINUE yolu aynı dakikadan sürdürüyor. (2) Satıcıdan bir alış ve bir satış iki tarafın malını ve altınını eşit değiştiriyor, kaydet ve yükle tekrarlamıyor. (3) Saldırının sonucu kalıcı: ölen geri gelmiyor, sağ kalan hatırlıyor. (4) Aynı kayıttan iki kez girince kişi, stok ve zar aynı. (5) Üçü de gerçek fare ve klavyeyle bir kez.

### OWN-07 · Gece varılan kasabada ekinler eflatun parlıyordu · düzeltildi

- **Sahibin gözlemi:** Uzun yolculuğun sonunda gece kasabaya girerken ekinler açık mor görünüyor ve parlıyordu.
- **Ölçüm:** İki dünyada gece tarlanın 13–14 m uzağında kaydedip yükledim. İlk karede ekinlerin hepsi (10/10 ve 13/13) motorun hata gölgelendiricisiyle, tam eflatun (255, 0, 255) ve bir metrelik küp olarak çiziliyordu. İkinci karede düzeliyordu. Görüntü: `B/60-w/61-crops/sheet.png`.
- **Neden:** `RuntimeFieldBuilder` ekini motorun hazır küpüyle yapıyor, rengini ve boyunu ancak bir sonraki karede veriyordu. Hazır küpün malzemesi Windows derlemesinde yok. Tek kare sürüyordu ama varışta ilk kareler yarım saniyeye kadar uzadığı için göze çarpıyordu.
- **Düzeltme:** Ekin yapıldığı anda rengini ve boyunu alıyor. Yeni dikilen de artık bir metreden küçülerek değil, filiz boyunda başlıyor.
- **Test:** `RoadTests.NothingIsShown_BeforeItHasItsColour`. Gece yükleme, yolla varış ve yürüyerek yaklaşmada ilk karelerde sahnedeki bütün çizicilere bakıyor. Düzeltmeden önce üçünde de düştü, hem oyuncuda hem editörde, renksiz tek şey ekinlerdi. Şimdi üçü de geçiyor. Aynı noktadan alınan 24 karede eflatun piksel yok (`B/60-w/64-crops/sheet.png`).

### TUR-01 · "1 km here of" · düzeltildi

- **Ölçüm:** Mahzene yaklaşırken üst satırda "open land, 1 km here of Breathudihollow Ossuary" yazıyordu. Yön kilometreye yuvarlanınca fark sıfıra iniyor ve yön yerine "here" geliyordu.
- **Düzeltme:** Bu yakınlıkta "open land, near Breathudihollow Ossuary". Görev kutusu ve kampta yoldaşın hafızası da aynı sözü kullanıyor.
- **Test:** `OpenLand_IsNearAPlace_OrSoFarFromIt`, beş uzaklık. Düzeltmeden önce ikisi düştü.

### TUR-02 · Ekran belleği dolunca oyuncu kapanıyor · açık

- **Ölçüm:** Resim modeli çizerken Windows oyuncusu kapandı: "Device removed (887a0005), local memory usage exceeds budget". Kullanım 5,7 GB, Windows'un o anda verdiği pay 3,2 GB. Kart 8 GB. Aynı anda aynı modeli yükleyen bir editör testi ve başka bir oyun da açıktı, pencere arkadaydı.
- **Kimi etkiler:** Resim çizilirken başka bir oyuna ya da ağır bir programa geçen oyuncu. Öndeyken ve tek başına görülmedi.
- **Öneri:** Çizmeden önce o anki pay okunsun, yetmiyorsa resim ertelensin ve hazır portreyle devam edilsin.

### `afc216c2` üzerinde yeniden koşanlar

- **Unity sahneleri:** 130 testte 128 geçti, hata yok, 2'si yalnız oyuncuda koşuyor (`D/122-scene.xml`).
- **EditMode:** 2223 testten koşan 2215'in hepsi iki koşunun en az birinde geçti, tek koşuda değil. 7'si atlandı, 1'i sonuçsuz, nedenleri yukarıdaki gibi. İlkinde eski yazıyı bekleyen bir test düştü, beklentisi düzeltildi (`D/121-edit.xml`). İkincisinde resim modelini gerçekten yükleyen test zaman aşımına uğradı, çünkü oyuncudaki model koşusuyla aynı anda başlatıldı (`D/123-edit.xml`). İlk koşuda geçmişti.
- **Oyuncu:** 76 rotanın 75'i geçti (`B/60-w/65-town`, `65-hands`, `65-road`). Düşen, savaş yolunun son sorusu. Koşunun ilk rotası olunca menünün başlattığı model hâlâ açıktı ve sınama Dungeon Master'ın cevabını beklemeden okudu. Her rota artık aynı durumda başlıyor, ilk rota olarak yeniden geçti (`B/55-dry/1`).
- **Yol süreleri:** Bir tur, arkada başka bir oyun açıkken. 1 gün 2,7 s, 105 gün 17,4 s, 287 gün 43,1 s. En yavaş kare 58 ms (`B/60-w/65-pace`).
- **Gerçek model:** Bilge geçti. İkinci rotada TUR-02 oldu. Windows'un hata bildiricisi (`WerFault.exe`) o sırada Microsoft'a bağlandı, bu oyunun çağrısı değil. İnsanların konuşup çizilmesi ve menüden başlangıç bu commit'te yeniden koşmadı, `5a109bec` üzerinde geçmişti.
- **Koşmayan:** .NET takımı. Değişen iki dosya o takımda yok.

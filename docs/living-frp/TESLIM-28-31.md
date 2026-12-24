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

**Denenmeyen.** Gerçek fare ve klavyeyle akşam turu. İki kişinin aynı anda dar kapıda karşılaşması yalnız kasabanın toplu eve dönüşünde görüldü, ayrıca kurulmadı.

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
| TALK-04, FIELD-06 | Model "Cinder Vey swore to protect those in need" diye geçmiş uyduruyor, mahzenin adını ve yönünü düşürüyordu | Bilinen gerçek hemen ve kuraldan gösteriliyor. Model yalnız kişinin kendi hayatına dair kısa bir cümle ekleyebiliyor. İsim, sayı, yön, söz ya da ödül uyduran cümle atılıyor, hafızaya da girmiyor. Hikâye olguları modele hiç sorulmuyor | Yalancı sahte model, modelsiz oyun ve gerçek yerel model: altı yemin sorusunun altısı da doğru. Açık altı sorunun beşine model cevap verdi, biri reddedildi. **PASS** | `B/60-w/29-sage/routes.txt` | Açık sorularda model isimsiz küçük ayrıntılar uydurabilir ("old town library") |
| TALK-05, FIELD-03 | Yemin testi anahtarı da alıyordu | Anahtarsız iki tam rota: tıklayarak ve yazarak. Eski anahtarlı rota ek olarak duruyor. Söz bir kez veriliyor, kapanan ekran, kayıt yükleme ya da geç tıklama teklifi canlandırmıyor | `LiveStoryTests.ByTheOath` 3 rota, `TheWordIsGivenOnce…` 2, `AnOfferWhoseTimeHasPassed…`. **PASS** | `D/27-scene.xml` | Yazı, sanal girdide alana doğrudan konuyor. Gerçek tuşla yazma FRP-31 koşusunda |
| FIELD-04 | Kapanış "Nobody had to die for it" diyordu | Kapanış Warden'ın sonunu söylüyor: sözü aldı ve nöbetini bıraktı, ya da öldü | Dört hikâye sonunun sayfası. **PASS** | aynı | Yok |
| FIELD-05 | Kayıt ve yükleme yolun içinde yoktu | Warden düştükten sonra F5, F9, eve dönüş. DM aynı sonu anlatıyor | `LiveStoryTests.ByTheBlade` 2 sınıf, ödül tek kez. **PASS** | aynı | Yok |
| REVIEW-02 küçük işler | E etiketi yüzün üstündeydi. İlk sahnedeki yavaş kare tek sayıydı | Etiket ekranın altında sabit bir yerde. Açılış artık dünya, yer, insanlar ve sayfalar, ilk resim diye ayrı yazılıyor | `ScreensFitTests`. **PASS** | `player.log`, `[Opening]` satırı | Aşağıdaki FIELD-07 |

**FIELD-07, kısmi.** İlk açılıştaki en yavaş kare artık bölünüyor. Üç açılışta 2,3–2,5 s ölçüldü: dünya 0,26 s, yerin kurulması 0,73–0,83 s, insanlar ve sayfalar 0,61–0,77 s, ilk resim 0,63–0,66 s. Metin modeli oyunun yanında yükleniyor ve kareyi beklettiği görülmedi. 12–13,6 s süren ilk açılış bugün yeniden üretilemedi (derlemeden sonraki ilk açılış ve daha önce hiç kullanılmamış D3D11 ile denendi). Bilgisayar yeni açıldığında, dosyalar diskten ilk kez okunurken oluştuğunu düşünüyorum, ölçmedim. O açılışta `[Opening]` satırı hangi parçanın beklettiğini yazacak. Cevap gelirken konuşmayı kapatmak, kişi değiştirmek ve kayıt yüklemek `NpcConversationTests` ile deneniyor, geç cevap yeni kişiye yazılmıyor. Koşular çıkış kodu 0 ile bitti, günlükte istisna ve geride süreç yok.

**Son koşular.** Editör testleri 2163/2160, .NET 1944/1939, sahne testleri 107/100, düşen 5 test sorulan sorunun artık hafızaya yazıldığını beklemiyordu. Beklenti düzeltilince 5/5 geçti (`D/29-buttons.xml`).

**Kayıt taşıma.** Biçim değişmedi. Sorulan soruların işareti kişinin mevcut hafıza listesine yazılıyor. Eski kayıttaki konu adları yeni kimliklere eşleniyor.

**Yeni bağımlılık, maliyet, dış çağrı.** Yok. Modele giden istek azaldı: hikâye, haber ve yön soruları artık modele gitmiyor.

**Geriye uyumluluk.** Modelin serbestçe önerdiği devam soruları (FOLLOWUPS) kaldırıldı, çünkü konuşanın bilip bilmediği denetlenemiyordu. Yerine kurallı bağlantılar geldi.

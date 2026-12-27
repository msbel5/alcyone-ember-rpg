# Sahibin 27 Aralık akşamı bulguları

[Önceki teslim](TESLIM-27-ARALIK.md) · [Codex'e devir](CODEX-HANDOFF-06.md) · [Uygulama kuralları](ENGINEERING-03.md)

27 Aralık 2026. Yerel dal `frp-32-37`, başlangıç `5185364b`. Push yok, birleştirme yok. Dokuz bulgu `Builds/Claude7` ile teslim edildi. Sahip onu oynadı, "harika" dedi ve [onuncusunu](#onuncu-bulgu) söyledi. Son sürüm `Builds/Claude8`, ürün `ember-crpg-claude8`, kendi kayıt klasörü. Sahibin oynadığı `Claude6` ile `Claude7` ve kayıtları olduğu gibi duruyor.

Sahip `Claude6` sürümünü oynadı, dokuz bulgu, yedi ekran görüntüsü ve iki video bıraktı. Videolar kare kare izlendi, oyun kaydı ve günlüğü okundu.

## Dokuz bulgu

| # | Bulgu | Neden | Yapılan değişiklik | Test |
|---|---|---|---|---|
| 1 | X basılı tutulunca alana "xxxx" yazılıyor | Basılı tuş dinlerken Windows harfi tekrar tekrar yolluyor, alan da alıyordu | Basılı tutulan tuş hiçbir şey yazmıyor. Kısa basış harf, uzun basış dinleme, o ana kadar yazdığı harf geri alınıyor. Konuşma ve DM sayfasında da artık tuşla konuşulabiliyor | `VoiceTests.HeldDown_…` |
| 2 | İsim ekranından geri dönülmüyor | İlk adımda düğme gizliydi | "← main menu" | `MenuTests.FromTheMenu_…` |
| 3 | NPC'ler birbirinin içinden geçiyor | İki kişiden yalnız biri yol veriyordu, gereken adım yarım metreyi aşınca o da vermiyordu. Yani en çok iç içe girdiklerinde kimse çekilmiyordu | Karşıdan gelene herkes sağından, aynı yerde duranlar yan yana. İkisi de yarısını çekiliyor | `PersonalSpaceTests`, `PersonalSpaceRoutes` |
| 4 | Skip Reveal hiç açılmıyor, önerilen sınıfta 4 beceri | Yazı yalnız düğme kapalıyken görünüyordu. Sınıfların listesinde 3 veya 4 beceri vardı | Düğme ilk andan açık, tek basışla geçiyor, dünya arkada oluşmaya devam ediyor. Her sınıfın 5 becerisi var. 1 sınıf, 1 yönelim ve 5 beceri olmadan ilerlenmiyor, eksik olan yazıyor | `MenuTests`, `RouteAndWorldgenRuntimeTest` |
| 5 | Aynı ödül sonsuza kadar alınıyor | İş veren, çoktan ölmüş bir haydudu hedef gösterebiliyor ve "zaten ölü" diye hemen ödüyordu | Hedef yaşıyor olmalı. Kimsenin yaşamadığı yere veya bir haftadan uzağa iş yok, yol süresi süreye ekleniyor. Aynı kişi günde bir iş veriyor | `PaidWorkTests` |
| 6 | Kırılan cam ve zorlanan kapı suç sayılmıyor | Görmek 8 metreyle ve arada duvar olmamasıyla sınırlıydı, camın arkasındaki göremiyordu. Uyanan kişi içeride birini bulsa da bir şey çıkarmıyordu | Gürültülü iş, arada engel yoksa duyulduğu kadar uzaktan görülür. Camın arkasındaki kıranı görür. Zorla girilen evde yabancıyı bulan, saatler sonra bile, kimin yaptığını bilir ve devriyeye söyler | `DeedRulesTests` (5 yeni durum) |
| 7 | Hayvanlar yakından kart gibi | Yalnız keçinin gövdesi vardı | Fare, kedi, geyik ve kurdun da var. Kedilerin tüyü keçiler gibi kendine özgü | `BeastBodyTests`, `GoatTests.EveryKind_…` |
| 8 | Örümcek ve hayalet üç boyutlu değil | Resimlerinden gövde çıkmıyordu: biri tepeden çizilmiş, öbürü giyinik değil | İkisi de ölçüyle kuruldu. Örümcek sekiz ayağıyla yürüyor, ölünce sırtüstü bacaklarını topluyor. Hayalet kukuletalı, içi görünen bir kefen. Kurt düşmanlar da gövdeli. Ölünce yerde resim değil gövde yatıyor | aynı testler |
| 9 | Son zindana girince kazanıldı | O zindan daha önce, ikinci parça alınırken gezilmiş, Warden orada ölmüştü. Bakır okununca oyun ölü Warden'ı zafer saydı | Bakır okununca Warden ve yanındakiler yeniden ayakta, bilge ve günlük bunu söylüyor. Eski kayıt açılırken de düzeliyor | `EmberStoryTests.ALargeWorld_…` |

**Sahibin kaydı.** Kopyası açıldı: 116. gün, son zindan, hikâye üçüncü bölümde. Warden 32 canla yerinde. Öldürülünce hikâye bitti. Yani sahip kaldığı yerden gerçek bir son dövüş yapabilir.

## Onuncu bulgu

Sahip, `Claude7` sürümünü oynadıktan sonra: "bir konuşmada x'e basılı tutunca karşıdaki npc de konuşmaya başlıyor."

**Neden.** Mikrofon açılınca oyun konuşanı susturuyordu, ama bunu yeni bir soru sorulmuş gibi yapıyordu. Söylenenler unutuluyor, sayfadaki cümle de her karede yeniden verildiği için NPC onu baştan okuyordu. Kusur mikrofon düğmesinde baştan beri vardı. Tuş konuşma sayfasında da çalışınca (1. bulgu) göze battı.

**Şimdi.** Mikrofon açıkken kimse konuşmuyor. Sözü kesilen baştan başlamıyor. O sırada gelen yeni bir cevap kaybolmuyor, tuş bırakılınca söyleniyor. Kural tek yerde, `SpeechDirector.GiveWay`, yani oyunun kendi sesleri, Windows'un sesleri ve DM için aynı. Testler oyunun kendi sesleriyle koştu, Windows sesleriyle ayrıca denenmedi.

**Testi yazarken çıkan ikinci kusur.** Son konuşan kişi ortadan kalkmışsa (kayıt yüklenince, bir eve girince) sonraki konuşmanın ilk sözü hiç duyulmuyordu. O da düzeltildi.

Testler: `VoiceTests.WhileThePlayerSpeaks_NobodyElseDoes` ve `SoundTests.AVoice_EndsWithTheTalk_…`. İkisi de eski kodda düştü (`D/731-red.xml`), yeni kodda geçti (`D/732-green.xml`).

## Videolarda ayrıca görülenler

| Görülen | Yapılan |
|---|---|
| Emberin adını okuyan bilge "what embers" sorusuna "bilmiyorum" dedi | Bakırı okuyan artık ne dediğini açıklıyor, seçenek de duruyor. `EmberStoryTests` |
| Üç boyutlu kişilerin yüzü lamba altında ve güneşte fazla parlıyor | Resmin aydınlatması 1,4 kattan 1,2 kata indi |
| Oyuncunun kendi gölgesinde ince boyun, küçük baş, kopuk kollar | Baş, boyun ve kollar yeniden ölçüldü |
| Yatakta iki kez E, iki gece ve iki ücret | Dokunulmadı. İkinci gece yeniden onay istiyor, yine de Codex bakabilir |

## Gövdeler sayılarla

| Tür | Yüz | Yürürken duran ayak ne kadar kayıyor | Ölünce |
|---|---|---|---|
| Fare | 7.100 | 0,8 m'de 7 cm | - |
| Kedi | 7.052 | 2 m'de 18 cm | - |
| Geyik | 9.312 | 2 m'de 7 cm | - |
| Kurt | 9.316 | 2 m'de 9 cm | yan yatıyor, gözleri sönüyor |
| Örümcek | 14.556 | 2 m'de 14 cm, sekiz bacak | sırtüstü, bacakları toplu |
| Hayalet | 8.616 | yürümüyor, süzülüyor | boş kefen gibi çöküyor |
| Keçi (önceden) | 7.308 | 5 m'de 25 cm | - |

Bir türün gövdesi ve tüyü ilk görüşte arka planda hazırlanıyor (keçide 1,3 s), sonra o türün hepsi onu kullanıyor. Model veya internet gerekmiyor, yani bütün bilgisayarlarda aynı.

**Kişilerin aralığı.** Gövde ortasından ortasına ölçüldü, oyuncuda: karşı karşıya en az 0,80 m, aynı noktada duran iki kişi 0,82 m, yan yana bir kapıdan geçerken 0,82 m, aynı noktada üç kişi 0,74 m. Kasabada herkesin dışarıda olduğu saatlerde 400 kişi-saniye izlendi: sabah altıda 1,1 saniye, öğlen ve akşam sıfır.

## Onuncu bulgudan sonraki koşular

Bütün takımlar düzeltilmiş kodda yeniden koştu.

| Katman | Sonuç | Kanıt |
|---|---|---|
| Kural testleri (Unity EditMode) | 2.897 test: 2.885 geçti, 0 düştü, 10 atlandı, 2 sonuçsuz. Geçen seferden farkı üç test: model dosyası istiyorlar, koşulan kopyada model yok. İkisi modellerin yanında ayrıca geçti. Ekran kartında resim çizen üçüncüsü bu kez koşulmadı, sahip o sırada başka bir oyun oynuyordu | `D/733-edit.xml`, `739-models.xml` |
| Sahne testleri (Unity PlayMode) | 228 test: 193 geçti, 34 yalnız oyuncuda ya da modellerin yanında anlamlı, 1 düştü. Düşen, model listesi: o kopyada model klasörü yok, modellerin olduğu yerde geçti. Geçen sefer yük altında düşen üç yol testi, başka hiçbir şey koşmazken geçti | `D/736-play.xml`, `737-models.xml` |
| .NET takımı | 2.140 testin 2.135'i koştu, hepsi geçti (bu kez yol testleri de ayrı bir parça olarak içinde) | `D/735-net-*.trx` |
| Oyuncu rotaları | 65/65, 59/59, 35/35. Mikrofon rotası oyuncuda da geçti | `B/70-w/120-final-1920`, `121-final-1600`, `122-final-1280` |

Gerçek mikrofonla denemeyi yine sahip yapacak. Testte konuşmayı oyunun kendi sesi üretiyor, mikrofonun yerine bir kayıt geçiyor.

## Dokuz bulgudan sonraki koşular

| Katman | Sonuç | Kanıt |
|---|---|---|
| Kural testleri (Unity EditMode) | 2.897 test: 2.888 geçti, 0 düştü, 8 atlandı, 1 sonuçsuz | `D/710-edit.xml` |
| Sahne testleri (Unity PlayMode) | 226 test: 189 geçti, 33 yalnız oyuncuda anlamlı, 4 düştü. Üçü uzun yolların süre ölçümü: yanında başka takım koşuyordu, oyuncuda ayrıca ölçüldü (aşağıda). Biri model listesi: o kopyada model klasörü yok, modellerin olduğu yerde geçti | `D/711-play.xml`, `712-models.xml`, `713-gallery.xml` |
| .NET takımı | 2.105 testin 2.100'ü koştu, hepsi geçti | `D/714-net-*.trx` |
| Oyuncu, 1920×1080 | 65 rotanın 65'i geçti | `B/70-w/110-final-1920` |
| Oyuncu, 1600×900 | 59 rotanın 59'u geçti. Büyük şehirde kare süresi öncekiyle aynı: ortanca 8,9 ms (önce 9,3), 100 karenin 95'i 27,5 ms içinde (önce 29,8) | `B/70-w/111-final-1600` |
| Oyuncu, 1280×720 | 34 rotanın 34'ü geçti | `B/70-w/112-final-1280` |
| Oyuncu, uzun yollar | 4/4 geçti: 105 gün 18,8 s, 122 gün 21,3 s, 287 gün 48,3 s (geçen tur 52,4) | `B/70-w/116-roads` |
| Büyük dünya, tarih hemen atlanınca | Atlama tuşundan ilk adıma 3,7 s, en uzun tek kare 1,7 s, 107 yer, 3 parça | `B/70-w/113-new` |
| Sahibin son kaydının kopyası | Açıldı, Warden ayakta, dövüşüldü, hikâye bitti | `B/70-w/113-new` |
| Ters deneme | Kişilerin aralığı kuralı kapatılınca rota düşüyor: karşı karşıya 0,02 m, sabah altıda altı çift iç içe | `D/716-without.xml` |
| Dış çağrı | Oyuncu koşularında sıfır | aynı klasörler |

O turun son iki commit'i yalnız ölü örümceğin duruşunu ve bir testin temizliğini değiştiriyordu. Ondan sonra bütün takımlar yeniden koşulmadı, örümceğin rotası ve galeri testi koşuldu.

## Commit'ler

| Commit | İş |
|---|---|
| `f925ebcc` | Son Warden ve ücretli iş |
| `656c767e` | Kırılan cam, zorlanan kapı |
| `502581a4` | Kişiler birbirinin çevresinden dolaşıyor |
| `b33e6e4c` | Basılı tuş, ana menü, beş beceri, Skip Reveal |
| `1ad3f649` | Hayvanlar, örümcek ve hayalet üç boyutlu |
| `6733d1b9` | Bakırı okuyan emberi açıklıyor |
| `03e2d543` | Yüzlerdeki parlama, oyuncunun gölgesi, düşerek ölen canavar |
| `0c439965`, `59fbdd69` | Ölü örümceğin duruşu, kendi dosyasını bekleyen test |
| `7f3fbfa2`, `cd33411b` | Mikrofon açıkken kimse konuşmuyor |

## Bilerek yapılmayanlar ve riskler

- Kapı 1,6 m, iki kişi yan yana 0,7 m aralıkla geçiyor. Dar bir köşede üç kişi hâlâ omuz omuza gelebilir.
- Hayalet ve örümceğin sesi ve saldırı hareketi yok, resimdeki gibi ileri atılıyorlar.
- Türkçe konuşma anlaşılmıyor. Sahip İngilizcenin yettiğini söyledi, dokunulmadı.
- `art_ghost` artık dünyada kullanılmıyor, dosya duruyor.
- Aynı kişi günde bir iş veriyor. Kasabada sekiz iş veren varsa günde sekiz iş hâlâ mümkün.

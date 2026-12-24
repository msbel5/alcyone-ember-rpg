# FRP-35 · Tarihinden büyüyen yerleşimler

[İnceleme](REVIEW-03.md) · [Uygulama](ENGINEERING-03.md) · [FRP-34](34-goods-and-animals.md) · OWN-17, OWN-19, TUR-03

## Karar

Nüfusu birkaç temsili kişiye indirecek şekilde küçültme. Hane ve bina sayısı artsın. Dünya gerçek ölçekte kalır. Büyük nüfus bütün insanların aynı anda ekranda veya her on dakikada ayrıntılı hesaplanacağı anlamına gelmez. Her adresin neden orada olduğunu, kimin kaldığını ve kentin geçmişinin bugünkü yaşama nasıl yansıdığını açıklayabilmeliyiz. Önceden oynanan kasabaların sokakları, evleri, eşya ve yatakları korunur.

## 35A · Sürüm ve kimlik önce

- TownPlan.At bugün harita karesi ve yer türünden yeniden hesaplanıyor. Üretilen dünyanın kayıtlı plan sürümü, dünya tohumu, yerleşim kimliği ve karar girdilerini sakla. Adres zinciri yerleşim → mahalle → parsel → yapı → kat → oda → nesne. Görünüm sırası ve hangi bölgeden yaklaşıldığı zinciri değiştiremez.
- Önceki sürüm bilgisi bulunmayan kayıtlar eski plan üreticisiyle açılır. Mevcut oyuncu konumu, hane, ev, yatak, sandık, geçiş, görev hedefi ve yerleşim kimliği eşlenir. FRP-32'nin güvenli açıklık onarımı evi başka yere taşımaz. Önceki kasabayı arka planda yeniden planlama. Aynı kayıtta yeni tarih simülasyonu çalıştırma.
- TUR-03 için yeni haritada birden fazla yer aynı kareye gelirse gerçek ölçekte birbiriyle kesişmeyen yerel alan ve giriş koordinatı belirle. Yol sonları, harita seçimi ve etiketler kendi yerleşimine bağlanır. Alan yetmezse yerleşimi oluşturma sırasında en yakın uygun boş alana deterministik biçimde yerleştir, tüm ilişkili yol ve tarih referanslarını birlikte çöz. Eski kayıtta karedeki ilk yerleşimi körlemesine seçme. Kayıtlı kimliğin planını kullan.
- Kaydetme sırasında üretim yarıda kalırsa önceki geçerli sürüm korunur. Açılmış ve değiştirilmiş binaların plan kararlarıyla değişiklikleri kalıcı. Boşaltılıp yeniden kurulmaları stok, NPC veya ganimeti yenilemez.

## 35B · Dünya tarihi bugüne bağlansın

WorldHistorySimulation → PlanetToWorldMapper → OverlandWorldgen.Settlements → DomainSimulationAdapter.Worldgen.Player.HydrateHistory → WorldFactory zincirini izle. Tarihi metin ayrıştırarak tekrar kurma. Olay üretilirken gerçek bölge, yerleşim, taraflar, zaman, sonuç ve kaynak kimliğini koru.

| Olay | Oyun başındaki gözlemlenebilir sonuç |
|---|---|
| Savaş, barış, çöküş | Son geçerli yönetim ve ilişkiler. Sonraki barış eski savaşı geçersiz kılar. Yıkılmış bir güç güncel vergi veya muhafız yönetmez. Sürgün kökeni ayrı |
| Göç ve kıtlık | Kaynakta çıkan ve hedefte kalan haneler, boşalan ev veya göçmen mahallesi, meslekler ve erzak farkı. Aynı nüfus iki yerde sayılamaz |
| Yağma ve yeniden inşa | Son olay ve geçen süreye göre yıkıntı, onarım, yeni yapı veya tanıklık. 800 yıl önce yıkılıp yeniden kurulan kent hâlâ taze yanıyor görünmez |
| Ticaret | Yaşayan üretici, tüketici, açık yol ve mevcut mal ile bağlantılı gerçek kervan. Savaşta kapanan hat yeniden değerlendirilebilir |
| Terk edilme | Uygun, terk edilmiş ve tahliye edilmiş yerler mahzen adayı. İçeride kalan haneler kendiliğinden silinmez. Gerekirse ayrı harabe oluştur |
| Tarih dışı son ekleme | Boşluğu doldurmak için eklenen yerin oluşum nedeni ve tarihi işaretlenir. Sahte bir bin yıllık geçmiş üretme |

Geçmiş yıl ile oyun zamanı için açık bir referans yılı kullan. Negatif tarihleri oyun saatine zorla kaydırıp geleceğe yazma. Oyun saati sadece pozitifse ayrı tarih alanı ve sıralama anahtarı kullan. Dünya veya bölge olayına oyuncunun ev kasabasını varsayılan verme. Sadece ilgili kayıtlar yerel belleğe girer. NPC bilgisi yaş, yer, kaynak, aile aktarımı ve duyumla sınırlı. DM dünya kayıtlarını topluca açıklayamaz.

## 35C · Ölçek ve haneler

1. Kaynağın bölge nüfusu mu yerleşim nüfusu mu olduğunu belirle. Bölge toplamını birden fazla köye aynen yazma. Bölge haneye paylaştırılırken kırsal nüfus, hareket halindekiler ve kayıplar açıkça ayrılır. Sayılar için kaynak ve toplam doğrulanır. Aykırı nüfusu yalnız etiketi değiştirerek gizleme.
2. Yerleşik nüfusu hanelere, haneleri adreslere bağla. Her yerleşiğin tek ana adresi veya gerekçeli başka durumu bulunur. Hane büyüklüğü ve oda kapasitesi konut sayısını belirler. Han yolcusunu ikinci kez daimi sakin sayma. Mesleği, vardiyası, malı ve erişilebilir görevlisi olmayan yerde tam hizmet verme.
3. Kalabalık mahalleler uzakta hane, üretim, ihtiyaç ve olay toplamlarıyla hesaplanabilir. Yaklaşınca aynı kişilerin sabit kimlik, görünüş, iş, ev ve ilişkilerini ayrıntılandır. Daha önce tanışılan, görevdeki, aranan, yoldaş olan, yaralanmış veya ölmüş kişi bir daha rastgele seçilmez. Her NPC etkinleştiğinde ortak modelle kişisel bağlam kullanabilir.
4. Yakın bölgeye geçerken son işlenen zamanı sakla. İki hesap aynı süreyi veya teslimatı iki kez işlemez. Sınırlı mahalle ve görsel havuzu kullan. Tüm şehirde her kare Update çalıştırma. Zamanı hızlandırma ve 60 saniyelik seyahat ölçülerini yeniden doğrula.
5. Küçük maceranın 12–20 sakini, gerekli roller, erişilebilir mahzen, tanık ve iki çözüm korunur. Küçük kasaba üretiminde gereken hane ve işyerlerini bilerek oluştur. Dünyanın diğer köylerine zorunlu üç bina ekleme.

## 35D · Yerleşim planı

Mevcut SettlementLayoutStrategyFactory sınırında sürümlü plan üret. Girdiler su, eğim, kıyı, iklim, kervan ve liman yolları, savunma, tarih, haneler ve mesleklerdir. Önce girişler ve yaya ağı, sonra merkez ve mahalleler, parseller, binalar ve iç mekânlar. Son adımda sokaktan her kullanılan odaya erişimi doğrula. Sonsuz yeniden deneme yerine başarısız parseli gerekçesiyle bildir ve güvenli geçerli düzen seç.

En az sekiz işlevsel yapı ailesi olsun. Örnekler konut, han, demirci, ibadethane, tahıl deposu, çiftlik, pazar dükkânı ve liman ambarı. Her birinin gerçek kullanıcısı, yerel malı ve ziyarete açık kısmı olmalı. Kat gösteriliyorsa merdiven ve kullanılabilir hacim gerekir. Çatı ve duvar malzemesi iklime, sokak yönü yola, kuyu suya, işlik üretime tepki verir. Aynı meydan düzeninin renk varyantı ayrı kasaba sayılmaz.

## Kabul

| ID | Deneme ve ölçüt |
|---|---|
| CITY-01 | Tohum 7, 11 ve 2453608692 için tablo. Her yerleşimde nüfus kaynağı, hane, yatak, konut, boş ve tarihsel yapı, görevli, kullanılabilir hizmet, gerçek yol. Tek evli dev nüfus veya sebepsiz nüfussuz mahalle yok |
| CITY-02 | Tohum 11'deki çakışan köy ve tapınak dahil aynı kareye iki hedef. Her iki yönde git, yürü, kaydet ve yükle. Kimlik, ev ve varış noktası çakışmıyor. Eski kayıt testi ayrı |
| CITY-03 | Aynı seed iki kez, ters yönden ve farklı yükleme sırasıyla. Plan kimliği, hane adresi, mal, rol ve ilişkiler aynı. Bir iklim veya yol girdisini değiştirince buna bağlı fiziksel fark gözlemlenir |
| CITY-04 | İki kontrollü tarih. Birinde yağma ve göç, diğerinde barış ve ticaret. Aynı konumda ev dağılımı, erzak, söylenti ve fiilî rota farklı. En az bir çöküş, sürgün ve sonraki barış izlenir. Geleceğe yazılan tarih ve hayalet iktidar sıfır |
| CITY-05 | Eski kayıt, yeni kayıt, aynı kaydın ikinci açılışı ve uzaklaşıp dönüş. Kayıp adres, yinelenen NPC, dirilen ölü, taşınan eşya, açılmayan kat ve erişilemeyen hizmet sıfır |
| CITY-06 | Aynı türden 10 yerin isimsiz gündüz ve farklı açıdaki ikinci görüntüleri eşleştirilir. Sahip her birini ayırt edebilir. İsim, renk filtresi ve kamera açısı ipucu sayılmaz. İnsan değerlendirmesi gelmediyse açık kalır |
| CITY-07 | En kalabalık kentte giriş, pazar, iki mahalle geçişi, çıkış ve tekrar giriş. Aktif gövde, konut, bellek, kare süresi ve arka plan maliyeti raporlanır. Uzaklaşınca havuz büyümeyi bırakır. ROAD-10 ve iki kısa son geçer |

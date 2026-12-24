# FRP-30 · Gerçek ölçekli yolculuk, yol üstünde durma ve gemiler

[İnceleme](REVIEW-02.md) · [FRP-01](01-runtime.md) · [FRP-04](04-worldgen.md) · [FRP-15](15-travel.md) · [FRP-20](20-save.md) · [FRP-26](26-quality.md)

## Onaylanan yön

Dünya gerçek ölçeğinde kalır. Oyuncu köyden köye kendi ayaklarıyla gidebilir veya M haritasında yol seçip zamanı hızlandırabilir. Uzun yolculuğun etkin otomatik kısmı en fazla **60 gerçek saniye** sürer. Yolda olaylar olur. Dur denildiğinde o an bulunulan harita karesinde yürünebilir ve kamp kurulabilir. Karada yollar, denizde limanlar arası gemiler kullanılır. Ücretli çağrı, yeni motor veya dünya ölçeği değişikliği gerekmez.

Tasarım varsayımları · Sınır aktif yolculuk süresini kapsar. Onaydan yürünebilir varışa kadar tüm hesap, yükleme, gemi bekleyişi ve otomatik duraklar dahildir. Sadece kontrolün gerçekten oyuncuya verildiği seçim, elle yürüyüş, kamp veya mücadele süresi hariçtir. Toplam duvar saati ve hariç tutulan süreler de raporlanır. Dur–devam veya yükleme bütçeyi sıfırlamaz. Denizde açık suya yürüyerek bırakmak yerine gemi güvertesi açılır.

## Başlangıç sorunu

- Sahibin 105 günlük seyahati 357 s. Aynı örnekte 60 s için yaklaşık 5,95 kat iyileştirme gerekir. Bu oran yeni rota algoritmasının başarı kanıtı değildir. Yol uzayınca yeni süreyi ayrıca ölç.
- Travel.cs, Chebyshev hücre farkını gün kabul edip oyuncuyu ve yoldaşları hemen hedefe taşıyor. OpenTown başlangıçta çağrılıyor. WorldMapView süreyi bir daha hesaplıyor. UI ve senkron yollardan biri 14 günü işleyip daha uzak varışı tamamlayabiliyor.
- Overland.cs ve Save.cs bulunduğun yeri yerleşimden türetiyor. Bu yüzden yalnızca ekrana Stop eklemek güvenli değil. WorldSpaceProjection gerçek ölçek kullanıyor. TerrainStreamer araziyi getiriyor, komşu yerleşimin kurulması ayrıca gerekiyor.

## 30A · Seyahat verisi ve geriye uyumluluk

WorldState ve mevcut kayıt zincirini genişlet. Yeni bir paralel dünya kurma. İsimler örnektir. Halihazırdaki türler aynı bilgiyi taşıyorsa yeniden kullan.

| Veri | Kural |
|---|---|
| Bulunulan yer | Yerleşim, kara veya gemi. Geçerli dünya karesi, yerel konum, yön ve varsa yerleşim/hat kimliği. Hedef başka alanda |
| Rota | Kaynak, hedef, rota sürümü, planlanan kenarlar, ulaşım türleri, toplam oyun dakikası, seçilen limanlar ve ücret |
| İlerleme | Tamamlanan kenarlar, mevcut kenar, ilerlenen oyun dakikası, bekleyen süre, yerel mesafe ve son işlenmiş olay |
| Grup | Kalıcı oyuncu ve yoldaş kimlikleri, yolculuk işi, erzak ve ödeme bilgisi. Kopya aktör üretme |
| Durum | Planlandı, ilerliyor, durakladı, olay bekliyor, tamamlandı veya bırakıldı. Ödül, bilet ve olay uygulama kayıtları |

- Eski kayıtta konum bilgisi yoksa yalnız göç sırasında eski yerleşim çözümünü kullan. Bilinen başlangıcı koru, geçmişe dönük rota veya ücret uydurma. Hasarlı rota durumunda son doğrulanmış konumda dur ve yeni plan sun.
- Dünya seed'i, yerleşim kimlikleri ve harita geometrisi korunur. WorldSaveData → WorldSaveMapper → CopyFrom → geri yükleme → fiziksel sahne zinciri birlikte test edilir. Quick, manuel ve otomatik kayıt aynı anlamı taşır.
- Yola çıkınca sadece niyet kaydedilir. Hedefe ait tüccar, bina, diyalog ve tamamlama ödülü varış gerçekleşmeden açılamaz. Yerleşim dışındayken HUD en yakın kasabayı “şu anki yer” olarak sunamaz.
- Tek ilerleme yolu kullan. UI, test, bekleme ve kayıt yükleme aynı ilerleme fonksiyonuna bağlanır. İş bütçesi bittiğinde ilerleme yarım döner. Kalan zaman sıfır ve grup gerçek hedefte değilse ArriveAtDestination çalışmaz.

## 30B · Yol ağı ve süre

1. WorldHistorySimulation içindeki yol/ağırlık bilgisinin gerçekten harita hücrelerine nasıl eşlendiğini izle. Tarih metnini ayrıştırma. Var olan yolları geçerli komşu hücrelerden oluşan geometriye dönüştür. Çıktı yoksa geçilebilir kara üzerinde deterministik bağlantılar üret. Eski dünyalarda seed ve algoritma sürümünü sakla. Kaydedilmiş rota yeni sürümde başka yola sessizce dönmesin.
2. Tek güzergâh servisi hem M haritasına hem simülasyona aynı planı verir. En hızlı geçerli yolu toplam oyun dakikasıyla seç. Dijkstra veya geçerli alt sınırla A* kullanılabilir. Eşit maliyette önce daha az aktarma, sonra sabit hücre sırası. Deniz veya geçilemez dağ köşesinden çapraz sıçrama yok.
3. Bir kara karesinin kenarı 40 km kalır. Çapraz uzunluğu karekök 2 ile çarp. İlk denge varsayımı düz yolda 40 km bir oyun günü. Mevcut arazi maliyetini normalize ederek bozuk arazi ve yokuşu yavaşlat. Aşılamaz dağ yalnız tanımlı geçitle aşılır. Doğrudan komşu kısa macera mahzeni erişilebilir ve bir günlük rota olarak kalır.
4. Limanlar kara ile deniz arasında gerçek aktarma noktasıdır. Deniz yolu karadan geçmez. Gemi süresi, ilk kalkış bekleme süresi ve ücret önizlemede gösterilir. Geçerli sefer ve para yoksa alternatif kara yolu veya açık gerekçe. İlk uygulamada ulaşılabilir liman çiftleri arasında tanımlı tarifeli hat yeterli. Gemisiz adaya otomatik yolculuk yok.
5. Ücret sadece onaylanmış binişte tek kez kesilir. Yol değiştiğinde veya ücret arttığında oyuncuya tekrar sor. İptalden sonra yeni bilet otomatik alınmaz. Denizde durduğunda güverte, mevcut hat ve kalan süre görünür. Sefer bırakma bir sonraki güvenli liman için seçim sunar.
6. Haritada yolun kendisi, kara/deniz ayrımı, yön, kalan süre, erzak, bilet, ulaşılamayan bölüm ve mevcut işaret görünür. Hedef adıyla tekil seçim yapma. Aynı adlı köyler kimlikle ayrılır.

## 30C · Durmak, yürümek ve kamp

- Her kısa simülasyon diliminden sonra UI ve giriş işlenir. Stop ve Esc yeni ilerlemeyi keser. Hedefe ışınlanma, geçen sürenin geri alınması veya olayın iki kez çalışması yok. İlk geri bildirim ≤200 ms. Güvenli durağa geçiş sırasında ilerleme sayacı donmuş olmalı.
- Dünya koordinatı gerçek geçilen mesafeden hesaplanır. Bir hücre kenarının ortasında dahi aynı hücre ve yerel nokta yeniden kurulmalıdır. Yuvarlama ile sonraki kareye atlama yok. Dinlenme, karşılaşma ve kuşatma gibi oyun süresi tüketen duruşlar konumu kendiliğinden ilerletmez.
- Kara duruşunda geçerli yüzey, biyom, geçilen yol, hedef yönü, görüş alanındaki NPC ve parti ile yerleşimsiz sahne kur. Su, dik uçurum veya kayaya doğma yok. Yerel düzeltme oyuncuyu geçilmez bölgenin öbür tarafına atamaz.
- Kamp için güvenli zemin, tehdit, erzak ve süreyi doğrula. Gece nöbeti ve arkadaşa ait gözlemler saklanır. Hava, açlık ve zaman FRP-07 ile işler. M üzerinden aynı planı sürdür, rotayı bırak veya başka hedef seç.
- Duraklayan oyuncu yürümüşse yeni başlangıç onun gerçek koordinatıdır. Eski konuma ışınlayarak devam etme. Eski plan geçersizse süre ve masrafı yeniden göster. Komşu kareye geçiş, kayıt ve yeniden başlatma sonrası koordinat aynı kalır.

## 30D · Köyden köye yürüyüş

TerrainStreamer ile yerleşim kurulumunu birbirine bağla. Görüş ve yaklaşma sınırında bir sonraki yerleşim verisini önceden hazırla. WorldSceneDirector yerleşim kimliğine göre bina, yol, NPC ve çarpışmaları tek kez kurup bırakabilmeli. Geri dönüşte iki kopya meydan, kayıp NPC veya tekrar doğan ganimet oluşmaz.

Gerçek ölçeği koru. Elle yürüme süresini otomatik yolculukla aynı yapma. Yürüme hızını harita karesine göre gizlice artırma. 40 km yürüyüş uzun sürebilir. Hızlandırma isteğe bağlı. Uzak koordinatlarda kayan yerel başlangıç kullanılırsa kalıcı dünya konumu değişmez. Koordinat dönüşümlerini tek yerde uygula. Fiziksel varış ve otomatik varış aynı görev koşuluna girer.

## 30E · Yaşayan yol ve performans

- Yolda en az üç özgün olay tipi sun. Örneğin yaralı bir ulak, gece yolunu kapatan sel ve limandaki tanıdık. Uygunluk biyom, saat, rota, kişisel geçmiş ve önceki kararlara bağlı. Her olayda gözlemle, etkileş veya mümkünse devam et seçenekleri ve kayıtlı sonuç gerekir. Yolculuğu uzatmak için zorunlu karşılaşma tekrarı yok.
- Olay sırası ve zarlar deterministik. Karşılaşmada zaman işlemeyi doğru oyun dakikasında kes. Hareket, konuşma ve kaydetme aynı aktör kimlikleriyle sürer. DM gerçekleşen sonucu anlatır. Model üretimi ilerleme döngüsünde bloklayıcı koşul olmaz.
- Önce 105 günlük rotada CPU profilini al. Saat başına kaç aktör, rota sorgusu ve ihtiyaç hesabı çalışıyor ölç. Değişmeyen uzak bölgelerde bir sonraki planlı olaya kadar toplu ilerlet. Aktif bölge, kritik olaylar, kaynak yarışları ve karşılaşmalar tam çözünürlükte kalır. Aynı dünya saati iki kere ilerlemez.
- Optimizasyonu 1, 7, 15, 55, 105 ve 122 gün için mevcut doğru adımlama ile karşılaştır. Altın, erzak, önemli aktörler, ölüm, ilişki, quest, yol olayları, sonraki zar ve toplam geçen oyun zamanı korunur. Yaklaşık yöntem önemli sonucu değiştiriyorsa o iş için kullanma. Gün atlayarak veya hedefe erken vararak performans kabulü sağlanamaz.

## Teslim

Önce 30A kayıt ve durum, sonra 30B harita ve maliyet, ardından 30C kontrol, 30D kesintisiz yürüyüş ve 30E optimizasyon. Her dilimde [yolculuk matrisini](31-playtest.md) güncelle. Önizleme, durma ve varışın farklı hesaplar kullandığı bir ara sürümü yayınlama. Küçük maceranın iki sonu ve eski büyük dünya kaydı her teslimde yeniden sınanır.

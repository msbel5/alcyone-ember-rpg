# FRP-41 · Su, ağaçlar, gece ve kasaba hayatı

[İnceleme](REVIEW-04.md) · [Yerleşimler](35-settlements.md) · [Nöbet](40-watch-and-dm.md) · OWN-23–25

## 41A · Harita ve arazi

PlanetImageSampler, OverlandMapPlanetStore, WorldGeoSampler, OnTilesOfTheirOwn, RoadNetwork ve yerleşim önizlemesi aynı yükseklik, kıyı ve su verisinden beslensin. Yerleşim işaretinin merkezi, giriş noktası, bina taban alanı, yol ucu ve gerçek su yüksekliği ayrı ölçülür. Görselde mavi piksel saymak teşhis aracıdır. Ana kabul dünyadaki gerçek yüzeydir.

- Yeni üretimde göl, sürekli akarsu, deniz, geçilemez eğim ve taşkın alanından güvenli alan seç. Kıyı yerleşimi gerçekten kıyıda kalır. Başarısız adayda en yakın uygun bölgeyi kararlı sırada ara. Kimliği ve tarihi koru. Köprüsüz su geçişi yok. Köprü, kayık, gemi veya çevre yolu yürüyüş ve harita hesabında aynı ulaşım biçimini kullanır.
- Eski kasabayı habersiz taşıma. Mevcut yerleşik alanla göl çakışıyorsa kalıcı, sürümlü ve hem harita hem zeminde kullanılan yerel kıyı düzeltmesi yap. Yalnız haritanın rengini değiştirmek veya kasaba altında suyu görünmez kılmak çözüm sayılmaz. Gerekiyorsa geçerli konuma uzanan yaya geçidi sağla.
- Fiziksel konumdan araziye dönüşüm tek birim ve tek koordinat sistemiyle yapılır. Birleşik dünya kenarı, iki yerleşimli eski kare ve yükleme sonrası kıyı aynı. Değişiklikten sonra FRP-38 erişim matrisinin tamamını yeniden çalıştır.

## 41B · Ağaç ve mücadele

RuntimeVegetation içindeki gövdeyi yok sayan yolu incele. Yalnız gövde ve gerekli iri kökler hareketi engeller. Görsel ile aynı kök, ölçek ve yarıçap kullanılır. Oyuncu, yoldaş, diğer NPC ve hayvan yol bulma kuralları gövdeyi hesaba katar. Dalların arasında görünmez duvar yok. Tohumla yeniden kurulum, fizik havuzu ve yükleme aynı ağacı iki kez eklemez. Gövde dar kapıyı, kıyı iskelesini veya mecburi yolu kapatamaz. Eski oyuncu ağaç içindeyse aynı taraftaki en yakın güvenli noktaya çöz.

Bekçinin ağır zırhını koru. İsabetsiz vuruş, zırhın tamamen emdiği isabet ve gerçek hasar ayrı okunur. Örneğin “Hit · Armour absorbed the blow” ardından geçerli, bilinen bir seçenek öner. Uygun silah, geri çekilme veya teslim olma ancak gerçekten mümkünse gösterilir. Gizli sayıları açıklama, asgari hasar veya ücretsiz yeni zar ekleme. Suç, kovalamaca ve ceza zinciri gerilemesin.

## 41C · Önce ışık, sonra katlar

1. RuntimeHouseFittings.AddHearth kaynağını uygun tavana askı, sağlam masa, duvar kancası veya ocakla ilişkilendir. Temas noktası görünür. Yüksekliği evin soyut orta noktası belirlemez. Yatağa veya geçişe engel olmasın. Işık, nesne ve gölge kaynakları çakışmasın.
2. RuntimeHouseLights ve gece malzemelerinde sokak, gezgin feneri, sabit ışık ve pencerelerin iç/dış yönleri tutarlı olsun. Gece içeriden dışarı karanlık, ışıklı ev dışarıdan aydınlık. İnsan teni, kıyafet, hayvan ve 3B malzeme ortamdaki ışığa tepki verir. Karanlık için alfa azaltma. Tam karanlıkta kendi kendine parlayan insan yok. Gerçek ışık taşıyıcısıyla, devriye çizgisiyle ve görüş/tanık kuralıyla uyuşur.
3. Ardından yeni han ve tapınağa kullanılabilir üst kat. Merdiven, sahanlık, tavan, ışık ve hizmet noktası plan verisinde bulunur. NPC yatak ve iş adresinde kat kimliği kullanır. Alt kattan üst katın sandığını açma veya tedavi alma yok. Mevcut tek katlı kayıt aynı planıyla açılır.

## 41D · Gündelik hayat ve yol

Hane tüketimini gerçek sınırlı kiler veya depo aktarımına bağla. Üretim, ithalat, kayıp, aile tüketimi ve kalan hesaplanabilir olmalı. Birden fazla sistem aynı öğünü iki defa düşürmez. Göç eden ailenin eski evi boşalır, yeni yerinde barınması ve ihtiyacı hesaplanır. Hasarlı yapı malzeme ve işçilik olmadan kendiliğinden iyileşmez. Kervan sürücüsü ölürse rota durur veya gerçek bir halefle sürer. Kargo, kasa ve olay ikinci kez üretilmez. Deniz karşılaşması yalnız geçerli güverte veya limanda gerçekleşir.

## Kabul

| ID | Beklenti |
|---|---|
| LAND-01 | 703503887 dahil FRP-38 dünyalarında her zorunlu durak için kuru erişim veya kayıtlı iskele. Yeni kasabada suyla çakışan izinsiz temel sıfır. Önizleme, harita, sokak ve kayıt aynı anda sınanır |
| LAND-02 | Üç farklı gövde kalınlığında dört taraftan yürü ve koş. Parti ile hayvan dolanır. Havuz boşalt, geri gel. Yol ve kapı açık, aynı yerde aynı engel. Önce ve sonra CPU, fizik süresi, p95 ve bellek |
| LAND-03 | Birinci seviye diplomatla zırhlı muhafız ve korumasız hedef. Aynı kontrol girdisinde tek saldırı, isabet ve hasar anlatısı kayıtla aynı. Teslim ol ve bedeli bir kez öde |
| NIGHT-01 | Gündüz, alacakaranlık ve gece aynı evde dış/iç görüntü. Lamba bağlı. Fener söndürülünce ortam, kişi ve pencere değişir. NPC'ler saydamlaşmaz. Gece görevli bekçi bulunur |
| NIGHT-02 | Han ve tapınakta iki katta yürü, NPC'yi takip et, üst katta kaydet ve yükle. Doğru kat ve eşya erişimi. Yedi figür ve CITY-06 için gerçek insan incelemesi açıkça raporlanır |
| LIFE4-01 | 30 ve 90 günlük iki dünya. Hareket eden aile, tükenen kiler, onarılan ev ve sürücüsü kaybolan kervanın başlangıç/son hesabı ile birinden sahne kanıtı. Kayıtlı oyuna dönüşte ikinci tüketim veya teslimat yok |

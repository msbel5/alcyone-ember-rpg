# FRP-38 · Bitirilebilir büyük dünya ve güvenilir görev yönü

[İnceleme](REVIEW-04.md) · [Yolculuk](30-overland-journey.md) · [Kayıt](20-save.md) · [Kabul](45-release-proof.md) · OWN-20/21 · P0

## Oyuncu sonucu

Açılışta oyuncu ana görevin amacını, ilk işini ve hedefin adını öğrenir. Gidip parça alabilir, geri dönebilir, yaşayan bir okuyucudan yardım alabilir ve son zindana ulaşabilir. Kat edilen mesafe için 5 veya 20 günlük tavan yok. Yalnız erişilebilirlik zorunlu. 60 gerçek saniye otomatik yolculuk sınırı korunur.

## Önce hatayı üret

- 703503887, HighFantasy, Pilgrimage, başlangıç 5, saat 08.00. Aynı gezegen parametreleriyle Draimaevawick 55 gün, Bryaraeneavale 61 gün, Broromyacross erişilemez. Yerleşim 25, dakika 17888, hedef 1 örneğinde kuş uçuşu 3, rota 4 gün. Kişisel kaydı açmadan üret.
- [Ölçüm tablosundaki](worlds-04.csv) 100 ayrı dünya ile sahibin tohumunu test verisi yap. Tablo eski sonucun kanıtıdır. Yeni algoritma eski yanlış sonucu beklememeli. Erişim olmayan ilk dünya ve hiç zindanına gidilemeyen bir dünya için kalıcı kırmızı test bırak.
- OverlandWorldgen.Settlements.EnsureMinimumDungeons ile sonradan zindana dönen yerler, OnTilesOfTheirOwn, liman seçimi, RoadNetwork.Reach ve Plan, SelectStartingSettlement ve ConfigureMainQuest sırasını çiz. Liste sonu erişim garantisi vermez. Zindanları liman listesine koşulsuz katmak, denizin ortasına yol çizmek, görev parçasını doğrudan vermek veya parça sayısını düşürmek kabul edilmez.

## 38A · Yeni dünya

1. Nihai arazi, kıyı, yollar, limanlar ve gerçek başlangıç kararı bilindiğinde erişim grafiğini çıkar. Yol maliyeti ve sefer saatlerinde tek yetkili mevcut RoadNetwork. Oyuncunun seçebildiği her başlangıç için erişilebilirliği üretim sırasında sağlayacak kararlı bir çözüm kur. Harita önizlemesi ve gerçek dünya aynı sonucu kullanmalı.
2. Mevcut üç ayrı parça ve son karşılaşmayı koru. Geçerli terk edilmiş alanlardan ulaşılabilen zindan adaylarını önceliklendir. Seçenek yoksa dünyaya uygun gerçek bir patika, geçit, liman bağlantısı veya güvenli erişilebilir harabe üret. Hangi durumlarda neyin onarıldığı testte görülebilmeli. Yerleşim sakini, hanesi, malı veya hikâyesi olan bir yeri sessizce yok etme.
3. Her durak için başlangıçtan, olası önceki duraktan ve geri yönde Plan.Found, süre, erişilebilir iskele ve son yürünebilir varış doğrulanır. Her adımda başka bir kasabanın ID'siyle yanlış başarı verme. Tüm deniz yolcuları için bilet ve gerçek yerel gelir olanağı mevcut olmalı. Parasızlık ile kalıcı coğrafi engeli ayrı anlat. Otomatik altın verme.
4. Parçalar tamamlanınca hayatta olan ve okumaya yetkili bilge veya uygun âlim seçilir. InscriptionReader, görev kabul kuralı, açılış ve günlük aynı kişiyi kullanır. Ölüm, göç, taraf değişikliği veya kapalı yol sonrası mevcut ilerlemeyi kaybetmeden yeni geçerli okuyucu bulunur. Hiç kimse kalmazsa dünya içi yedek çözüm açıkça kayda girer. Son zindan ve mühür aynı kimliği taşır.
5. Aynı tohum, ayarlar ve sürüm, farklı yüklenme sıralarında aynı sonucu üretir. Arama sınırlı sayıda deneme yapar. Çözümsüz yeni haritayı oynanabilir diye onaylama. Eski geçerli kaydı ezmeden gerekçeyi ve başlama seçeneğini göster.

## 38B · Oynanmış dünya

Kayıt biçimi 5 ve önceki uyumlu dosyalarda planı tekrar üretmeden durumunu denetle. Erişilebilir kayıt değişmez. Kapalı hedefe gerçek ve kalıcı erişim sağlayan en küçük düzeltmeyi uygula. Eski zindanın adı, kimliği, sandığı, temizlenmiş odaları, alınmış parçalar, son düşman, saat ve yol üstündeki grup korunur. Varışta geçerli olmayan eski sefer yeniden teklif edilir. Kayıt açılır açılmaz ödeme, ışınlanma veya otomatik görev sonucu yok.

Geçiş sürümlüdür. İlk uygulama yarıda kalırsa eski son sağlam kaydı koru. Aynı kaydı üç defa açınca yeni bir iskele, ikinci bir görev veya bir başka ödül üretilmez. Başlangıç, iki parçalı, bilge aşaması, final öncesi ve görev tamamlanmış örneklerini ayrı ayrı yükle. Dünya ortasında kamp ve ödenmiş gemi bileti de sınanır.

## 38C · Görevi oyuncuya anlat

- DomainSimulationAdapter.QuestGuidance, WorldMapView, InGameUiController, ana günlük, açılış ve DM bilinen hedef görünümünü paylaşır. Birinci satırda “Main”, ikincide isteğe bağlı yan görev. İşaretli görev değişse bile ana göreve ulaşım görünür. Yeni oyuncunun bilinmeyen sırrını veya tam çözümü erkenden açıklama.
- Örnek biçim “Main · Recover inscription 2/3 · [delve] · [route days] · M”. Harita açıldığında seçili hedef ve varsa aktarmalar görünür. Aynı yerleşimde gerçek kişi/kapı mesafesi ve yön, dışarıda yerleşimin adı, yol süresi, gemi ve maliyet. Yolun ilk hareket yönü ile düz pusula yönünü karıştırma.
- Süre rota önizlemesinin aynı başlangıç noktası, saat, kara tercihi, takvim ve yuvarlamasından gelir. Erişilemiyorsa süre yerine neden ve erişilebilir alternatif yaz. Sahnede olmayan hedefi yerelmiş gibi gösterme. Bilinen yerel demircilerden uygun olanı seç, yoksa yol süresi en kısa uygun kişiye yönel. Bağlayıcı görev önceden belirli bir kişiye aitse kimliği sessizce değişmez.
- Her karede tüm dünyaya rota arama. Hesabı istek üzerine üret ve başlangıç konumu, saat/sefer, hedef, rota tercihi veya dünya değiştiğinde geçersiz kıl. Güncelleme sırasında eski süreyi yeni hedefe yazma.

## Kabul

| ID | Kanıt |
|---|---|
| PATH-01 | Sabit 101 dünya ve ayrı en az 20 yeni tohum. Her birinde gereken parçalar, okuyucu ve finale gerçek gidiş/dönüş mümkün. Sıfır ilerleme kilidi, sıfır sessiz hedef silme |
| PATH-02 | 703503887 ve tamamı kapalı eski bir dünyada eski kayıt göçü. İkisinde de parça, ödül, NPC, konum ve eski plan korunur. En az bir büyük oyun gerçek komutlarla son karşılaşmaya ve dönüşe gider |
| PATH-03 | Görev ve harita her kontrollü durumda aynı dakikayı ve günü verir. Başlangıçta yerel demirci, başka şehirde gerçek yer adı, kapalı hatta anlaşılır gerekçe. 3/4 gün örneğini yeniden sınayıp yeni gerçek süreyi yaz |
| PATH-04 | Oyuncu J ve M üzerinden amaç, yer ve sonraki adımı bulur. Sahip yardımsız doğrulamadıkça insan satırı açık. Küçük iki son ve ROAD-10 geçer |
| PATH-05 | Aynı üretimi iki kez çalıştır. Saat, rota ve maliyet kararlıdır. Gemi olmayan sıradan erişilemez adayı reddeden mevcut test korunur. Yeni bağlantı rastgele her yere ulaşım açmaz |

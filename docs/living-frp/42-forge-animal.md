# FRP-42 · Forge kaplamalı gerçek 3B keçi deneyi

[İnceleme](REVIEW-04.md) · [Maliyet ve kaynaklar](FORGE-04.md) · [Hayvanlar](34-goods-and-animals.md)

## Karar ve deney sınırı

Amaç aynı keçinin kamera çevresinde kesintisiz üç boyutlu görünmesi ve kimliğine ait bir post taşımasıdır. Girdi olarak Ember'in mevcut hayvan ölçülerini, doku üretiminde Forge'u kullan. Tüm oyunu dönüştürme. Bir tür, bir çalışan örnek, mevcut kasa ve kayıt. Varsayılan seçenek ilk aşamada eski görünüm. Kapsam dışı işler arasında yeni model eğitimi, internetten ağırlık indirme ve oyuncu bilgisayarında geometri modeli çalıştırma var.

## 42A · Bugünkü görüntüyü önce düzelt

BeastSculptor.Look döngüsü yüzeye yeterince yaklaştığında duruyor. Kalan mesafeyi alfa olarak kullanınca gövde içi de arka planı gösteriyor. Mevcut sürümde beş tür, sekiz yön, iki duruşta 514.871 görünür pikselin hiçbiri tam opak değildi.

- Yüzey kesişimi ve pikselin kenarla kaplanma oranını ayır. Gerçek iç geometrinin alfa değeri 255 olsun. Düzgün kenar için yalnız sınırdaki alt örnekleri veya gerçek kapsama hesabını kullan. Tüm dikdörtgeni opak yapma. Kılcal kuyruk ve kulak kaybolmamalı.
- BeastTurn, filtreleme, mip, RuntimeMaterialPalette ve gece renk çarpanı ile son kamerada da kontrol et. Kararma rengi değiştirir. Alfa ve kimliği değiştirmez.
- ALPHA-01 · 80 kaynak görünümünde siluet içi güvenli örnekler tam opak, dışı boş. Siyah/beyaz dama karşısında üç uzaklık ve iki ışıkta gövde içinden zemin görünmez. Eski kayıtlardaki hayvan sayısı ve kimlikleri aynı.

## 42B · Gerçek geometri

1. BeastSculptor içindeki uç noktalar, değişen yarıçaplar ve birleşim ölçülerini aynı kaynaktan oku. Önce keçi. Unity birimi metre. Editör veya yerel hazırlık adımında kapalı, yönü doğru bir üçgen ağı çıkar. Birleştirilmiş uzuv yüzeyi veya mesafe alanından yüzey çıkarımı seçeneklerinden en az bakım gerektireni ölç. Çalışma sırasında kare başına yeniden üçgenleme yok.
2. Meshten gerçek vertex, indeks, normal, teğet, sınırlar ve UV üret. Alt nokta toynak hizasında, kök ile ölçek fizik gövdesine bağlı. NaN, sonsuz nokta, sıfır alan, bozuk indeks, içeriden görünen yüz ve belirgin dikişi reddet. GeneratedMeshValidator üstverisi ile yetinme. Üretilen veriyi de tara.
3. İlk bütçe önerisi yakın görünümde en fazla 8.000 üçgen, uzakta 2.000 veya mevcut düzeltilmiş figür. Tek gövde malzemesi hedefle. Bunlar prototip kıstaslarıdır. Görüntü ile maliyeti birlikte raporla. Hareket için iskelet, eklem ağırlıkları, omuz ve kalça hareketi, çapraz bacak sırası ve ayak basma fazı gerekir. Hayvan durunca kayma veya havada asılı toynak yok. Geometri kamera yönünden bağımsızdır.
4. RuntimeAnimals içinde yalnız görsel çocuğu değiştir. Çarpmayı, alma/okşama mesafesini, korku, sahip, beslenme, hareket, yükleme ve görünür aktör kümesini aynı kurallar yönetir. Görseldeki LOD geçişi yeni hayvan yaratmaz. Kurt için ayrı üretim yolunu sonraki aşamaya bırak.

## 42C · Doku üretimi ve giydirme

- Önce deterministik yerel düz post ve işaret haritası. Ardından GenerationManager ve mevcut yerel üretim bütçesiyle post rengi, benek, lif yönü gibi malzeme verisi üret. Şeffaf fonlu tam bir hayvan portresini modelin üzerine sarma. İlk geçişte tekrarlanabilir 512² albedo, bölge maskeleri, boynuz ve toynak için kontrollü malzeme yeterli.
- UV her yüzün dokudan hangi alanı örnekleyeceğini tanımlar. Aynı doku adasına yanlış bacak, boynuz veya ikinci yüz basma. Deri, göz ve toynaklar ayrı maskelerle korunur. Gölge ve ışığı dokuya sabitleme. GeneratedTextureTileabilityAnalyzer ve fiziksel UV bağlantıları üzerinden dikiş, renk ve yanlış yön kontrolü yap.
- Yeni iş tek figür kırpma kurallarına girmemeli. Örneğin skin_goat anahtarı kullan. Gerçek başarı ve yer tutucuyu ayrı ölç. Üretim anahtarı tür, görünüm tohumu, post özelliği, geometri/UV sürümü, model sürümü ve üretim ayarlarını içerir. Bir kez kabul edilen dosyayı bu anahtarla sakla. Bir dünyada aynı keçi tekrar karşılaşmada aynı desenle kalır.
- Üretimi menüde veya içerik hazırlığında sırala. Model kapalı, bütçe bilinmiyor, iş iptal, disk dolu, yarım önbellek ve uyumsuz doku durumlarında güvenli yerel postu göster. Başarısızlığı saklama, her kare yeniden isteme. Malzemeleri paylaş. Rengi hayvan başına ayarlamak tüm sürünün rengini değiştirmesin.

## 42D · Devam kararı

| ID | Ölçülebilir çıkış |
|---|---|
| GOAT-01 | Bir sabit kamera ve 360° çevre turunda sırt, yüz ve bacaklar sürekli. Tel kafes ve gerçek indeks sayısı kaydedilir. Düz kart veya görüntüyü çekiştirme 3B sayılmaz |
| GOAT-02 | Yürüyüş, hızlanma, durma, eğimli zemin ve geri dönüş klibi. Yön çevrilince benek taraf değiştirmez. Gölge ve toynak teması tutarlı |
| GOAT-03 | Üç farklı post isteği, iki aynı kimlik ve soğuk açılış. Gerçek Forge üretimi bir kez gösterilir. İkinci yükleme önbellekten. Model olmadan da oynanabilir |
| GOAT-04 | 1, 10, 30 hayvan için aynı kamera yolunda önce/sonra CPU, GPU, p95, tepe bellek ve ilk yükleme. Deney hedefi 1280×720'de 30 FPS bütçesi. Üç tekrarda 10 hayvanla p95 farkı +3 ms'yi aşarsa önce maliyeti düşür. İkinci makine kanıtı ayrı |
| GOAT-05 | Aynı kaydı figür → 3B → figür olarak aç. Hayvan, kedi etkileşimi, stok ve olaylar korunur. Dosya hatası oyunu kapatmaz |

İlk değerlendirme 20 mühendis-saatinde, üst sınır 40 saatte. Sonuç görsel ve performansla değerlendirildikten sonra diğer türler için ayrı karar ver. Başarısız deneye rağmen ALPHA-01 kazanımı korunur.

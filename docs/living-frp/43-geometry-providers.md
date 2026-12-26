# FRP-43 · İsteğe bağlı 3B üreticiler ve model paketleri

[Karar ve maliyet](FORGE-04.md) · [Keçi deneyi](42-forge-animal.md) · [Yerel modeller](21-ai-runtime.md) · [Yayın](27-release.md)

## Soru

Bir üretici Ember'e doğrudan oynanabilir üçgenler verebilir mi? Birincil deney statik, özgün bir ahşap kasa ve bir el feneri. İkinci deney yalnız ilk deneme sağlıklıysa bir keçi. Hedef satışa elverişli, çevrimdışı çalışabilen, isteğe bağlı bir üretim yolunu değerlendirmek. Bu PRD başlangıçta araştırma ve sözleşmedir. Yeni model indirme, eğitme, satın alma veya dağıtma izni vermez.

## A. Aynı ölçekte karşılaştırılacak yöntemler

| Yöntem | Girdi ve çıktı | Kontrol |
|---|---|---|
| Mevcut biçimden ağ | Ölçülü uzuv veya nesne tanımı → deterministik indeksli üçgenler → UV ve Forge dokusu | Referans süre, oyun ölçeği, kayıt ve lisans |
| Tek resimden ağ | Ember'e ait sade nesne resmi → örneğin TripoSR → yüzey çıkarımı ve doku | Görünmeyen arka yüz, incelik, taban ve dikiş |
| Yüksek ayrıntılı ağ | Aynı özgün resim → örneğin TRELLIS.2 → malzemeli çıktı | Yüksek bellek ihtiyacı. RTX 3070 çalışma yoluna bağlama |
| Doğrudan yüz üretimi | Şekil örnekleri veya nokta bulutu → birbiriyle ilişkili köşe ve yüz dizisi | Açık ağırlık, kaynak kodu, ticari kullanım ve dağıtım ayrı kontrol edilir. Hakları belirsiz örneği ürüne alma |
| Küçük öğrenen model | Hakları doğrulanmış parametreler veya çeşitli özgün örnekler → sınırlı geometri değişkenleri veya yüzler | Dışarıda bırakılan şekillerde ölç. Hazır yöntemden bariz fayda göstermeden eğitim bütçesi açma |

Tek fotoğraf her yönden gerçek ölçüm sağlamaz. Arka yüz tahmin edilir. Gerçek bir nesneyi çok açıdan yakalama istenirse kullanıcıya ait, izinli ve kişisel veri içermeyen çoklu görselleri ayrı deney olarak planla. İnsan karakterinin kimliği, giysisi, yüz hareketi, ekipmanı ve iskeleti tek bir mesh çıktısıyla tamamlanmış sayılmaz.

## B. En küçük teknik sözleşme

1. Var olan Forge kuyruğunu ve GeneratedMeshJob/Validator yapısını incele. Doku üreten ImageBytes sonucunu ağ baytlarıyla karıştırma. Gerçekten iki uygulama oluşursa dar bir sağlayıcı sınırı ekle. Oyuncu işlemi ile üretim süreci arasında model sürümü, girdi özeti, tür, birim, tohum, bütçe ve iş kimliği yer alır.
2. Ara biçim olarak yerel, bağımsız GLB veya açıkça tanımlı indeksli mesh verisi kullan. Ağ, malzeme, görsel ve kaynak bilgisi ayrıdır. Etkin oyun klasöründen kod çalıştırma. Dış dosya ve ağ bağlantısı gerektiren çıktı kabul edilmez. İçe aktarma sırasında dosya boyutu, açılmış bellek, boyutlar, indeks, sonlu değer, UV, üçgen bütçesi, pivot ve ölçek denetlenir. Hatalı çıktı önceki kabul edilen dosyanın üstüne yazılmaz.
3. Düşük maliyetli LOD, sade çarpışma gövdesi, tutma noktaları ve aydınlatma ayrı doğrulanır. Hareketli varlık için iskelet, ağırlıklar, yürüme ve saldırı testleri ayrıca gerekir. Bir üreticinin kendiliğinden bunları sağladığını varsayma.
4. Tek GPU'da geometri, büyük görüntü ve ağır ses modelleri aynı anda başlatılmaz. Bellek ve cihaz bütçesi üretim öncesi ve her iş geçişinde kontrol edilir. İlk yaklaşım hazırlık aracıdır. Oyunda doğrulanmış dosya ve ucuz geri dönüş kullanılır. Yeni içerik yoksa oyuncunun ilerleyişi durmaz.

## C. Dağıtım seçenekleri

- **Temel oyun** · Gerekli model dosyası olmadan açılır. Yalnız kendi veya ticari hakları doğrulanmış varlıklar. Çıktının kendisi için kaynak ve kullanım kaydı gerekir.
- **Hazır isteğe bağlı paket** · Sürüm, yayıncı, disk boyutu, beklenen bellek, yerel işletim maliyeti, lisans metinleri, bildirimler ve dosya bütünlüğü önce doğrulanır. Ağırlıkların yeniden dağıtım izni ayrıca belgelenir. İzin yoksa oyunla dağıtma.
- **Oyuncunun kendi dosyası** · Oyuncu kaynağından yasal olarak edindiği uyumlu paketi seçebilir. Yalnız desteklenen sürümü tanı. Özel betik, otomatik kurucu veya bilinmeyen eklenti çalıştırma. Oyuncunun onayı ticari izin veya çıktı hakkı yerine geçmez.
- **Oyuncu onaylı indirme** · Varsayılan kapalı. Her sağlayıcı için ne indirileceği ve hangi hizmete bağlanılacağı önce belirtilir. İptal, yetersiz alan, kesik indirme, izin değişikliği, sürüm değişimi ve kaldırma yönetilir. Kullanım koşulu kabulü gerektiren pakette sağlayıcının yetkili akışı izlenir.
- **Uzaktan üretim** · Ayrı geliştirme kararıdır. Mevcut metin veya görsel sağlayıcısının 3B desteği varsayılmaz. Yerel üretim başarısız olduğunda otomatik uzaktan deneme yok. Ücret, dış veri, anahtar ve bütçe FRP-22'ye tabidir.

## Kanıt ve karar

- MESH-01 · Aynı nesne, aynı tohum ve aynı çıktı bütçesinde üç yöntem için süre, tepe GPU/RAM, diskte boyut, üçgen, görüntü kusuru, el düzeltmesi, maliyet ve kullanım hakları. Kurulamayan yöntem BLOCKED veya NOT RUN.
- MESH-02 · En az 10 özgün nesne, iki görüş sınıfı ve önce görülmemiş üç şekil. Karşılaştırmada gerçek kullanılabilir dosya oranı ölçülür. Yalnız önizleme görüntüsü kabul edilmez.
- MESH-03 · Model yokken, paket kaldırılınca ve hatalı çıktı yüklenince önceki kayıt açılır. Beklenmeyen ağ çağrısı, model yüklenmesi veya oyuncu kaydı kaybı sıfır.
- MESH-04 · Oyunda dağıtılan her pakette kaynak, sürüm, kod, ağırlık, alt bileşen, girdi, çıktı ve ticari dağıtım kanıtı var. Eksik satır varsa paket kapalı kalır.
- MESH-05 · İlk 8 saatlik araştırma sonunda temel yöntemden daha iyi olması beklenen tek aday ve gerekçesi sunulur. Yeni eğitim ve oyun çapında geçiş için gerçek ön ölçüm ve ayrıca kaynak kararı gerekir.

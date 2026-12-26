# FRP-45 · Dördüncü tur kabul ve birleşim kararı

[İnceleme](REVIEW-04.md) · [Önceki kabul](37-proof-and-runtime.md) · [Uygulama kuralları](ENGINEERING-03.md)

## Sıra

Birleşim şu anda bekliyor. Önce FRP-38, 39 ve 40. Her birinde önce hatayı koruyan otomatik test ve ardından düzeltme. FRP-41 su ve harita değişikliği FRP-38'i yeniden açar. Sonraki kapsamı ayrı yerel commit'lerde taşı. 3B ve ses deneylerinin bulunmaması oyunun mevcut sürümünü yüklenemez yapamaz. Deneylerin açık kalması, yayın veya birleşim izni anlamına gelmez.

## Sabit denemeler

1. PATH-01 veri kaynağı [worlds-04.csv](worlds-04.csv). İlk satır sahibin dünyası, sonraki 100 satır bağımsız örnekler. Başlangıçta HighFantasy/Pilgrimage, 703503887, yerleşim 5. Diğerlerinde sıra i=1…100, seed = unchecked((uint)i * 2654435761u). Stil i mod stil sayısı, tür (i / stil sayısı) mod tür sayısı. Sahibin dünyası ve i=1…23 için harita altında mavi piksel ölçüldü. Eksik hücre sıfır demek değildir. 100 örneğe ek en az 20 farklı tohum ve değişik başlangıçlarla genellenebilirliği dene.
2. Güncel WorldgenParameters.For, PlanetGenerator, PlanetToWorldMapper, OverlandWorldgen.Generate ve GrownTowns. Gezegen girdileri 5, clamp(RegionCount + 8, 16, 32), 0.62, 0, 0.04. Varsayılan başlangıç ilk Town, yoksa ilk yer. Aynı örneklerin eski ve yeni sayımlarını ayır. Her testte oyunun gerçekte seçtiği başlangıcı da doğrula. Reach ve Plan saat 08.00. Sayım tam 101, zaman aşımında payda küçülmez.
3. Aynı mumu iki kez al/bırak, yeri değiştirip al, çanta dolu, soğuk yükleme ve göç. Gerçek Windows turunda ikinci yığın bağımsız seçilebilir. Veride iki kayıt olması tek başına yeterli değil.
4. Yazılı yeminle başlayan ve savaşla biten iki ayrı kayıt oluştur. “Pay for 3 night watch”, “I wait three days”, “lighting the lantern”, “where is the lantern?” dahil FRP-40 girişlerini yerel model ve modelsiz koş. Her turdan önce/sonra eşya, altın, dakika, görev ve tanığın bildikleri kaydedilir. Modelin konuşmuş olması başarı sayılmaz.
5. Görsel kontrol için 1280×720 ile 1920×1080'de gündüz, yağmur, gece, ışık açık/kapalı, pencere iç/dış, kıyı ve orman. Hareketi en az iki zaman noktasında karşılaştır. Dövüşte tek vuruş testinde sabit kare sayısı yerine oyun zamanı, animasyonun etkin aralığı, menzil ve gerçek isabeti kaydet. Testin hedefini dondurup başarı üretme.
6. Sahipte harita kaydırma çalışıyor. WindowsHands.PointAt üzerinde işaretçi hareketi, hedef odak ve ilk tıklama öncesi tekerlek bir test sürücüsü sorunu olarak ele alınır. Gerçek masaüstü kullanımı için o anki izin beklenir. Otomatik sanal girdiyle gerçekleştirilen koşuya fiziksel giriş etiketi verme.

## Gözlem ve performans

- PROOF4-01 · Aynı kaynakla saf C#, hedefli EditMode ve PlayMode, temiz Windows oyuncusu. Tarih, hash, tohum, mod, cihaz ve PASS/FAIL/BLOCKED/NOT RUN sayıları. Önceki turun sonuçlarını yeni başarıya katma.
- PROOF4-02 · İlk kareden gerçek kontrole kadar süre, sahne yükleme, yürüyüş, savaş ve üretim ayrı. İlk metin, model yüklemesi, dikey senkron, en yavaş kare, p95, RAM ve GPU bütçesi. Başka Unity modeliyle aynı anda ağır görsel testi yok. Mevcut ROAD-10 ve 37A korunur.
- PROOF4-03 · On kasabanın meydana bakan ve başka açıdan çekilen iki görüntüsü karıştırılır. Sahip ilk denemeyi yardım almadan yapar. Doğru sayısı, karışan çiftler ve gördüğü ayırt edici özellikler kayda girer. CITY-06 hedefi 10/10. Sadece teknik benzerlik puanı veya otomatik gözlem insan kabulü değildir.
- PROOF4-04 · Yedi figürde insan anatomisi, dünyaya uygunluk, silah, havada nesne ve hak kaydı ayrı incelenir. Kapı sesi ve diyalog doğallığı insan dinlemesi bekler. Amaca uygun olmayan üretimi otomatik onaylama.
- PROOF4-05 · 3B sağlayıcı eksik, internet kapalı, GPU yetersiz, mikrofon kapalı ve ses düzeyi sıfır. Temel oyun, eski kayıt, kısa macera, yolculuk ve metinli sosyal eylem çalışmaya devam eder. İzinsiz ağ, indirme, harcama veya kayıt sıfır.

## Çıkış

Birleşim için asgari kanıt PATH-01–05, ITEM-01–05 ve WATCH-01–05, aynı kaynakta iki kısa son, yeni ve eski büyük dünya ile kaydet/yükle, çözülmemiş ilerleme ve eşya kaybı engeli olmamasıdır. Bunlar tamamlanınca inceleme için teslim et. Otomatik merge, push, dal silme ve yayın yok. Ücretli sürüm için NET-02, QA-03, SHIP-02 ve gerçek insan onayları ayrı. İleride araştırılacak teknolojiyi tamamlandı diye kaydetme.

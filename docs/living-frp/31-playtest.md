# FRP-31 · Oyuncu gözünden regresyon ve yolculuk kabulü

[İnceleme](REVIEW-02.md) · [Önceki test rehberi](PLAYTEST.md) · FRP-26 devamı

Bu belge FRP-28/29/30 ile birlikte uygulanır. Hedef testin yeşil olmasıyla oyuncunun bizzat gördüğü durumun çelişmesini önlemek. Her modülün başarısızlığı önce küçük bir testle yakalanır. Sonra düzeltme yapılır. İlgili satır kanıtıyla kapatılır.

## 1. Önce testte saklı varsayımları kaldır

- LiveStoryTests.FromTheFirstMorningToTheSage hem savaş hem yemin yolunda Tarnished Key topluyor. Anahtar alma adımını savaş koluna taşı. Yemin testinde kapı öncesi ve sonrası çantada anahtar olmadığını, kapı öncesi DoorOpen ve KeptPact değerlerinin false olduğunu doğrula. Eski anahtarlı koşuyu ek varyant olarak koru.
- ByTheOath yalnız hazır “I will take the night watch…” düğmesini kullanıyor. İkinci yol gerçek yazı alanından “tell me about oath”, “teach me the oath”, iptal, tekrar sor ve onayla olmalı. Erken durumda, muhatap yanlışken ve oyuncu reddederken karşı test ekle.
- Test doğrudan EmberWorldGenIntent yüklüyorsa sonuç notuna “karakter hazır başlatıldı” yaz. Tam W1 için ayrıca menüden on cevap, zar, portre ve oynamaya kadar ilerle. SceneDriver rota bulamadıysa gerçek oyuncu da geçemiyor sonucunu çıkarmadan fiziksel yolu kontrol et.
- Simülasyon ve fiziksel gözlemi ayrı kaydet. Mevcut bina kimliği, oyuncunun gördüğü Transform, çarpışma tarafı, yüksekliğin kare bazlı dağılımı, konuşma hedefi ve ekrandaki etiketler için ayrı kontroller kur. Dönüşüm veya aktör statüsü yazarak hatayı atlama.

## 2. Gözlem matrisi

| ID | Düzenek | Beklenti |
|---|---|---|
| FIELD-01 | Ev önünde oyuncu engeli, gece, içeride yatak, sabah çıkış | BODY-01–04, en az bir gerçek gece görüntüsü ve aynı zaman aralığı için aktör kaydı |
| FIELD-02 | Kasabada tanış, tüm konuları sor, partiye al, mahzene git, dön, kaydet ve yükle | TALK-01–02. Yer değişince ham etiket ve toplu sıfırlama yok |
| FIELD-03 | Bilgeye önce sor, sonra reddet, tekrar sor ve onayla. Bir kere anahtarsız, bir kere anahtarlı | TALK-03–05. Tek söz, kapıda tek sonuç, üç kişi, üç gecelik borç, ödül çifti yok |
| FIELD-04 | Biri yaratıklarla dövüşmüş, diğeri hiç öldürmemiş iki yemin sonucu | Kapanış yalnız kanıtlanan sonuçları söylüyor. “Nobody had to die” genel iddiası yerine Warden'ın akıbeti açık |
| FIELD-05 | Warden savaşı, silah değişimi, kayıt, yükleme, eve dönüş | Savaş kaydı ile DM ve sonuç aynı. 35 altın tek kez, yemin borcu yok |
| FIELD-06 | Gerçek model, kapalı model, eksik model ve kasten çelişen sahte model | Aynı görev gerçeği ve rota bilgisi. Yanıtın akıcı olması tek başına başarı değil |
| FIELD-07 | İlk soğuk açılış ve ikinci açılış. NPC yanıtı gelirken menü veya sahne değiştir | Donma ve geç cevap ayrı raporlanır. Eski yanıt yeni aktöre yazılmaz. Kapanışta istisna veya askıda süreç yok |

## 3. FRP-30 için otomatik ve oynanabilir senaryolar

| ID | Girdi ve işlem | Beklenen ölçüm |
|---|---|---|
| ROAD-01 | Küçük maliyet haritasında düz fakat pahalı geçit, dolambaçlı yol, su, dağ ve yasak çapraz | En hızlı geçerli çözüm referans Dijkstra ile aynı. Engel aşımı yok. Aynı seed'de rota ve maliyet sabit |
| ROAD-02 | İlk saat, ilk hücreden sonra, yol ortası, varıştan hemen önce Stop ve tekrar Stop | Her seferinde doğru yerel kare ve koordinat. Tek durak, saat sabit, hedefteki iş ve ödüller henüz yok |
| ROAD-03 | Dur, yürüyerek yoldan ayrıl, kamp kur, uyu, kaydet. Oyunu kapat, tekrar aç, sürdür | Kampın yeri, süre, erzak, yoldaş ve bir sonraki zar korunur. Eski hücreye geri çekilme yok |
| ROAD-04 | 15 gün ve 105 gün. 14 gün sonra ara kayıt. Senkron, UI ve kesintili yolu karşılaştır | 14. günde varış yok. Tam oyun dakika sayısı, olaylar, tüketim, grup ve dönüş ödülü eşit |
| ROAD-05 | Yolculuğun ortasında bir olay oluştur, önce ve sonra kayıt al. Savaş ve barış yolunu ayrı sınayın | Tek olay, tek ödeme, tek zaman ilerlemesi, doğru tanık ve sonuç. Kalan yol güncel durumdan hesaplanır |
| ROAD-06 | Kara, liman, gemi, gerekirse aktarma, liman, kara. Bileti reddet, yetersiz altın, denizde dur ve yükle | Karada deniz yürüyüşü yok. Ücret tek kez. Açık denizde gemi güvertesi, durak bilgisi ve devam seçeneği |
| ROAD-07 | Limansız ada, kapanmış geçit ve yol değişimi | Geçersiz hedefin nedeni görünür. Yeni fiyat onaysız uygulanmaz. Yer, saat ve para korunur |
| ROAD-08 | Hücre sınırının iki tarafı, köye yaklaşma, geri çıkma ve yürüme ile ikinci köye giriş | 40 km ölçek korunur. Ev, kişi ve hedef doğru kurulur. Kamera sıçraması, ikiz yerleşim, hayalet NPC ve erken ödül yok |
| ROAD-09 | Küçük modun komşu mahzeni, eski büyük dünya kaydı ve yeni dünyayı sırayla yükle | Harita, nüfus, işaretçi, yerleşim ve yol durumları karışmaz. İki kısa hikâye sonu yeniden geçer |
| ROAD-10 | 55, 105 ve 122 gün eşdeğeri rotalar, en uzak erişilebilir hedef, yaklaşık 800 aktif sakin | En az üç tekrar. Her otomatik süre ≤60 s. Giriş geri bildirimi ≤200 ms. Haritada beklenen gün ve varışta gerçekten geçen oyun zamanı aynı |

### Ölçüm kuralları

Önce bir küçük haritada ve bir gerçek büyük seed'de mevcut durumu ölç. Sabit kayıt yoksa kişisel kaydı kopyalamadan eşdeğer yerel test dünyası oluştur. 105 günlük eski süreyi farklı yol ve donanım için doğrudan karşılaştırma olarak kullanma. Tekrarda seed, harekete başlama saati, geçilen kare sayısı, yol/deniz oranı, aktif nüfus ve profil aynı tutulur.

En az bir koşuda gerçek zamanlı Windows oyuncusu kullan. 1, 7, 15, 55, 105 ve 122 gün için referans adımlar ile hızlandırılmış sonuçları karşılaştır. Referans ile birebir karşılaştırma oyuncu duruşunda aynı komutlar ve aynı oyun dakikaları için yapılır. Yürüme ve kamp doğal olarak fazladan zaman tüketiyorsa bu farkı açıkça göster. Başlangıç/sonu silmek, yükleme ekranını kronometreden kesmek ve geri sayımı sıfırlamak yok.

ROAD-08 için test fixture'ı sınır yakınına kurabilir, ama test başladıktan sonra son yürüyüş ile fiziksel giriş normal WASD olmalı. Tam köyler arası 40 km yürüyüşü baştan sona yapılmadıysa mesafeyi simüle eden test ile gerçek kesintisiz turu ayrı raporla.

## 4. Teslim kaydı

Her satır için kısa kayıt bırak. Örnek alanlar · ID, commit, build, seed, cihaz, normal veya sanal girdi, metin sağlayıcısı ve görsel sağlayıcı, beklenen, ölçülen, PASS/FAIL/BLOCKED/NOT RUN, tekrar komutu, yerel kanıt yolu. Bilgisayar adı ve kişisel kayıtlar dışarı gitmez.

Ham video ve görüntüleri yerel tut. İlgili hareketi en az iki zaman koduyla açıkla. Görüntü yakalama hızını ve kaçırılan kareleri belirt. Sabit FPS ile yazılmış hızlandırılmış videoyu duvar saati ölçüsü olarak kullanma. Kaydın etiketlenmiş PNG'si tek başına hareket kanıtı değildir.

TOWN-02, LIFE-01, NPC-01 ve NPC-02 ancak yeni aynı sürümde ilgili FIELD satırı geçince yeniden kapatılabilir. İnternete bağlı denemeler, dış oyuncu, ikinci makine ve yayın hakları ayrı teslimlerdir.

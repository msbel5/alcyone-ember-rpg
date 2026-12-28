# Claude için uygulama talimatı · Altıncı devir sonrası

> Bu görev arşivlendi. Güncel iş için [yedinci devir](CODEX-HANDOFF-07.md) ve [sayaç](DEVAM-07.md) ile devam et.

## Altıncı devrin görevi

> D:/projects/alcyone-ember-rpg içinde frp-32-37 dalının bu belgeyi içeren son commit'inden devam et. 74825910 atasını doğrula. main'e geçme. Önce docs/living-frp/REVIEW-06.md, ENGINEERING-03.md, CONTRACTS.md, 46-safe-save-ownership.md ve 53-proof-and-performance.md oku. Plan yazmakla kalma, oyun kodunu ve testlerini uygula. İlk commit yalnız FRP-46 olsun. Geçici sentetik yuvalarda kişisel yedeğin silinmesini ve v5 yedeğinin eski meta yüzünden v6 ile ezilmesini önce başarısız testle göster, sonra düzelt. Boş yuvayı ve sıcak/soğuk yükleme farkını unutma.
>
> Ardından FRP-47A kayıp av hedefi ve gerçek iş veren, sonra FRP-52 UI6-05 kaybolan konuşmacı testini araştır. X ile susturma ve yükleme sonrası ilk ses düzeltmesini koru. İlk güvenlik ve doğruluk sonuçlarını ayrı kaydet. Ardından 47B, 48, 49, 50, 51 ve 52'nin kalanını bağımsız yerel commit'lerle tamamla. 53'ü her aşamada uygula. Önceki turun başarısını yeni kanıt gibi kullanma. Bağımsız işlere devam et. TESLIM-46-53.md ve CODEX-HANDOFF-07.md hazırla. Sonunda birleştirme kararını Codex ve kullanıcıya bırak. Merge, push, dal silme, PR 218, yayın, satın alma, ücretli çağrı, dışarıya veri gönderme veya izinsiz model indirme yok.

[İnceleme](REVIEW-06.md) · [Kayıt](46-safe-save-ownership.md) · [İş](47-living-work.md) · [Final](48-warden-finale.md) · [İlk tepki](49-first-reaction.md) · [3B kişiler](50-people-in-motion.md) · [Düşmanlar](51-monster-attacks.md) · [Girdi](52-input-and-chronicle.md) · [Kabul](53-proof-and-performance.md)

## Ürün kararları

- Warden için iki bitiş zorunlu. Zorlu ve okunabilir savaş ile önceki seçimlerden açılan, bedeli gerçek ve açık onay gerektiren FRP çözümü. Kısa maceranın iki sonu da korunur.
- Destekli bilgisayarlarda tüm kişiler varsayılan 3B. Üç meslek denemesi yalnız ara adımdır. Hafif seçenek ve açık oyuncu tercihi korunur. Görünüm ve üretim yeteneğini ayrı ölç. Kalıcı kimlik, erişilebilirlik, kayıt ve konuşma aynı kalır.
- DM anlatır ve istisnai öneride bulunur. Kurallar ve zarlar karar verir. Bilgi sorusu onay olamaz. Aynı durumda yeni cümle yeni zar hakkı vermez. Her NPC yalnız öğrendiğini bilir. Yerel AI, kişisel dünya, büyük dünya, önceki kayıtlar ve isteğe bağlı çevrimiçi yol korunur.
- İngilizce oyuncu metinleri, Türkçe teknik teslim. Küçük sorumluluklar, mevcut sınıflar ve assembly sınırları. Genel amaçlı büyük yardımcı sınıf, gereksiz soyutlama ve ikinci durum deposu ekleme. Karmaşık kararın nedenini kısa açıkla. Olay başına gizlilik koruyan ölçülü günlük kullan. Her kareyi veya konuşmayı kaydetme.

## Her görevde izlenecek yöntem

1. Ürün sahibinin seçtiği PRD'yi ve doğrudan önkoşullarının ilgili bölümlerini oku. index.json içindeki entry alanları sınıf ve sembol adlarıdır. Konumlarını rg ile çöz. Depoyu tümüyle bağlama doldurma.
2. `git status --short --branch`, `git rev-parse HEAD`, `git diff --stat` ile başlangıcı kaydet. Farkı veya yeni dosyaları silme, stash/reset/checkout ile çalışma ağacını sıfırlama. Bu dalın tüm değişikliklerini kendi değişikliğin olarak raporlama.
3. İlgili UI girdisi → adaptör → kural → dünya → kayıt → oyuncu görünümü zincirini bul. Kopan noktayı tek tekrar üretimle kanıtla. Kabul maddelerinin her birine mevcut, kısmi, eksik veya engelli durumunu ata.
4. Önce tutarsızlığı gösteren test veya tekrarlanabilir sahne oluştur. Uyumlu en küçük değişikliği yap. Yeni servis gerekiyorsa mevcut assembly sınırını koru. Aynı işi ikinci durum deposuna taşıma.
5. Paylaşılan dosyalar için tek yazıcı kullan. WorldState, WorldSaveMapper, EmberWorldHost ve InGameUiController üzerinde eşzamanlı yazarları çakıştırma. Yeni kayıt alanları için ilk ve son tüketiciyi aynı teslimde bağla.
6. İlgili EditMode ve gerekiyorsa PlayMode kanıtını al. Gözlenebilir özellikte yeni Windows build ve normal giriş olmadan “oyuncuda çalışıyor” deme. Test avansı, geçmiş build ve poz verilmiş görüntüyü ayır.
7. Kapsam bittiğinde doğrulama özetini ve en kısa tekrar yolunu bırak. Sonraki görev bu kanıtı kullanabilsin. Test başarısızlığını PRD beklentisini azaltarak kapatma.

## Kayıt ve kanıt güvenliği

- [İlk devir](CODEX-HANDOFF.md) bölüm 7'deki farklı ürün adı ve çıktı yöntemini kullan. Builds/Claude3, Claude4, Claude5, Claude6, Claude7, Claude8 ve bu ürünlerin tüm kayıt ve ayar dizinlerine dokunma, kopyalama. Builds/WTest, ReleaseCandidate ve Codex test ürünleri de korunur. Önce kullanılmadığını doğrula, örneğin Builds/Claude9 ve ember-crpg-claude9 veya başka benzersiz bir ikili kullan. Kalıcı veri denemeleri yalnız sentetik.
- Kendi pencerende sanal giriş kullan. Gerçek masaüstü kontrolü ve gerçek mikrofon için o oturumda sahibin açık iznini bekle. Başka oyun çalışıyorsa ağır GPU testi açma. Bekleyen insan onaylarını açıkça belirt.
- Yalnız ilgili kaynak, test ve temiz özetleri tek tek ekle. Ham görselleri, videoları, kullanıcı günlüklerini, anahtarları ve model ağırlıklarını Git'e ekleme. Toplu ekleme kullanma. PR 218'i bu işin içinde birleştirme. Yerel test çıktıları Reports/living-frp altında yok sayılmış olabilir. Gerekli temiz raporu docs/living-frp içine yaz.
- FRP-00'daki derleme arızası tarihsel. Önceki sürümde başarıyla koşan test, yeni sürüm için kanıt sayılmaz. Büyük dünyayı, küçük macerayı, eski kayıtları, yapay zekânın bilgi sınırlarını ve zarların yetkisini koru.

## Teslim formatı

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| Örnek CHAR-01 | Gerçek gözlem | Değişen davranış | Katman ve geçen/toplam | XML veya görüntü | Sınanmayan durum |

Dosya değişiklikleri, veri göçü, yeni bağımlılık, maliyet doğuran yol ve geriye uyumluluk ayrıca belirtilir. Gerçek kullanıcı testi için katılımcı uydurma. Sonraki incelemeyi kullanıcı ve Codex yapacak.

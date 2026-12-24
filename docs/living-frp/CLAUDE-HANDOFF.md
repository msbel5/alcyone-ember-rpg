# Claude için uygulama talimatı · Üçüncü tur

## Doğrudan kullanılacak görev

> D:/projects/alcyone-ember-rpg içinde yerel main ve 105c7b00 düzeltmelerini doğrula. Yeni çalışma dalında docs/living-frp/REVIEW-03.md, ENGINEERING-03.md, CONTRACTS.md, 32-houses-and-figures.md ve 37-proof-and-runtime.md dosyalarını oku. FRP-32A ile başla. Yan oda geçidindeki pencereyi ve eşikteki çakışmayı önce başarısız bir testle göster. Sonra düzelt. FRP-32B kapılarında FRP-33 ile ortak durum kullan. Sonraki sıra FRP-33 → 34 → 35 → 36. FRP-37'yi her aşamada çalıştır, görsel model testinden önce TUR-02'yi ele al. Oyun kodunu ve testlerini uygula. Her bağımsız işi ayrı yerel commit ile teslim et. Her modülde kanıt ve açık riski yaz, bağımsız işlere devam et. Sonunda TESLIM-32-37.md ve bir sonraki inceleme için kısa CODEX-HANDOFF-03.md bırak. Push, yayın, ücretli çağrı ve dışarıya veri aktarımı yapma.

[İnceleme](REVIEW-03.md) · [Mühendislik](ENGINEERING-03.md) · [Evler](32-houses-and-figures.md) · [Etkileşim](33-interactions.md) · [Eşya ve hayvanlar](34-goods-and-animals.md) · [Yerleşimler](35-settlements.md) · [Yol](36-road-meetings.md) · [Kabul](37-proof-and-runtime.md)

## Kesinleşen seçimler

- Eşyalar 3B, hayvanlar kişilere uygun yönlü figürler. Yeni yerleşimde nüfusa göre konut sayısı büyür. Eski dünyalar mevcut planlarında kalır. Hırsızlık ve zorla girme mevcut tanık, suç ve ilişki sistemiyle işler.
- DM anlatır, son çare olarak öneride bulunur. Kurallar ve zarlar karar verir. Kişisel hikâye, bağımsız NPC'ler, yerel veya izinli uzak AI hedefi, büyük dünya ve iki kısa son korunur.
- Sorulanı açık onay sanma ve yolun sonuna olay koyma düzeltmelerini geri alma. İlave dille ilgili sorunları FRP-33, sefer saatini ve erzak hesabını FRP-36 kapsar.

## Her görevde izlenecek yöntem

1. Ürün sahibinin seçtiği PRD'yi ve doğrudan önkoşullarının ilgili bölümlerini oku. index.json içindeki entry alanları sınıf ve sembol adlarıdır. Konumlarını rg ile çöz. Depoyu tümüyle bağlama doldurma.
2. `git status --short --branch`, `git rev-parse HEAD`, `git diff --stat` ile başlangıcı kaydet. Farkı veya yeni dosyaları silme, stash/reset/checkout ile çalışma ağacını sıfırlama. Bu dalın tüm değişikliklerini kendi değişikliğin olarak raporlama.
3. İlgili UI girdisi → adaptör → kural → dünya → kayıt → oyuncu görünümü zincirini bul. Kopan noktayı tek tekrar üretimle kanıtla. Kabul maddelerinin her birine mevcut, kısmi, eksik veya engelli durumunu ata.
4. Önce tutarsızlığı gösteren test veya tekrarlanabilir sahne oluştur. Uyumlu en küçük değişikliği yap. Yeni servis gerekiyorsa mevcut assembly sınırını koru. Aynı işi ikinci durum deposuna taşıma.
5. Paylaşılan dosyalar için tek yazıcı kullan. WorldState, WorldSaveMapper, EmberWorldHost ve InGameUiController üzerinde eşzamanlı yazarları çakıştırma. Yeni kayıt alanları için ilk ve son tüketiciyi aynı teslimde bağla.
6. İlgili EditMode ve gerekiyorsa PlayMode kanıtını al. Gözlenebilir özellikte yeni Windows build ve normal giriş olmadan “oyuncuda çalışıyor” deme. Test avansı, geçmiş build ve poz verilmiş görüntüyü ayır.
7. Kapsam bittiğinde doğrulama özetini ve en kısa tekrar yolunu bırak. Sonraki görev bu kanıtı kullanabilsin. Test başarısızlığını PRD beklentisini azaltarak kapatma.

## Kayıt ve kanıt güvenliği

- [İlk devir raporu](CODEX-HANDOFF.md) bölüm 7'deki ayrı ürün adı ve çıktı yöntemini kullan. Builds/WTest, ember-crpg-test kayıtları, ReleaseCandidate, diğer kişisel kayıtlar, geçmiş testler ve yerel model dosyaları korunacak. Masaüstünü devralmadan önce o oturum için sahibin onayını al.
- Yalnız ilgili kaynak, test ve temiz özetleri tek tek ekle. Ham görselleri, videoları, kullanıcı günlüklerini, anahtarları ve model ağırlıklarını Git'e ekleme. Toplu ekleme kullanma. PR 218'i bu işin içinde birleştirme. Yerel test çıktıları Reports/living-frp altında yok sayılmış olabilir. Gerekli temiz raporu docs/living-frp içine yaz.
- FRP-00'daki derleme arızası tarihsel. Önceki sürümde başarıyla koşan test, yeni sürüm için kanıt sayılmaz. Büyük dünyayı, küçük macerayı, eski kayıtları, yapay zekânın bilgi sınırlarını ve zarların yetkisini koru.

## Teslim formatı

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| Örnek CHAR-01 | Gerçek gözlem | Değişen davranış | Katman ve geçen/toplam | XML veya görüntü | Sınanmayan durum |

Dosya değişiklikleri, veri göçü, yeni bağımlılık, maliyet doğuran yol ve geriye uyumluluk ayrıca belirtilir. Gerçek kullanıcı testi için katılımcı uydurma. Sonraki incelemeyi kullanıcı ve Codex yapacak.

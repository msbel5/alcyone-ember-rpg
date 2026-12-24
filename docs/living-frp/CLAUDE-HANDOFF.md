# Claude için uygulama talimatı

Bu dosya uygulamayı devralacak geliştiriciye yöneliktir. Ürün sahibinin seçtiği teslim dilimini uygula. Aşağıdaki ilk görev, sahibi uygulamaya başlamanı istediğinde kullanılacak başlangıç metnidir.

## Doğrudan kullanılacak ilk görev

> D:/projects/alcyone-ember-rpg içindeki yerel çalışma ağacını aç. Docs/living-frp/README.md, CONTRACTS.md, 00-integration.md ve PLAYTEST.md dosyalarını oku. Mevcut izlenmeyen dosyalar da çalışmanın parçası. Yeni repo açma. Mevcut oyunu ve büyük dünya modunu koru. Önce FRP-00 derleme sorunlarını yeniden üret ve gider. Sonra A dilimindeki karakter oluşturma → doğru kasabada doğma → WASD ve fare → karakter kâğıdı → kayıt ve yeniden yükleme akışını tamamla. Aynı iş zaten çalışıyorsa yeniden yazma, testle göster. Yeni Windows oyuncusunu normal girişle doğrula. A dilimi bitince kanıtları ve kalan sorunları PRD numaralarıyla sun. Çalışmayan sistemi geçmiş testle kapatma. Push, harici hizmete veri gönderme, ücretli çağrı ve yayın yapma.

## Her görevde izlenecek yöntem

1. Ürün sahibinin seçtiği PRD'yi ve doğrudan önkoşullarının ilgili bölümlerini oku. index.json içindeki entry alanları sınıf ve sembol adlarıdır. Konumlarını rg ile çöz. Depoyu tümüyle bağlama doldurma.
2. `git status --short --branch`, `git rev-parse HEAD`, `git diff --stat` ile başlangıcı kaydet. Farkı veya yeni dosyaları silme, stash/reset/checkout ile çalışma ağacını sıfırlama. Bu dalın tüm değişikliklerini kendi değişikliğin olarak raporlama.
3. İlgili UI girdisi → adaptör → kural → dünya → kayıt → oyuncu görünümü zincirini bul. Kopan noktayı tek tekrar üretimle kanıtla. Kabul maddelerinin her birine mevcut, kısmi, eksik veya engelli durumunu ata.
4. Önce tutarsızlığı gösteren test veya tekrarlanabilir sahne oluştur. Uyumlu en küçük değişikliği yap. Yeni servis gerekiyorsa mevcut assembly sınırını koru. Aynı işi ikinci durum deposuna taşıma.
5. Paylaşılan dosyalar için tek yazıcı kullan. WorldState, WorldSaveMapper, EmberWorldHost ve InGameUiController üzerinde eşzamanlı yazarları çakıştırma. Yeni kayıt alanları için ilk ve son tüketiciyi aynı teslimde bağla.
6. İlgili EditMode ve gerekiyorsa PlayMode kanıtını al. Gözlenebilir özellikte yeni Windows build ve normal giriş olmadan “oyuncuda çalışıyor” deme. Test avansı, geçmiş build ve poz verilmiş görüntüyü ayır.
7. Kapsam bittiğinde doğrulama özetini ve en kısa tekrar yolunu bırak. Sonraki görev bu kanıtı kullanabilsin. Test başarısızlığını PRD beklentisini azaltarak kapatma.

## Başlangıçta gözden geçirilecek açık noktalar

- Derleme engeli FRP-00'da. Kişisel hikâyedeki ActorId, eksik dönüş ve Unity'nin oluşturduğu .meta dosyaları.
- Farklı zamanlarda yapılmış değişiklikler arasında uyumsuz imza, bağlantısız sahne kancası ve yanlış assembly bağımlılığı olabilir. Yeni testlerin saf C# test projesinde Unity bağımlılığı taşıyıp taşımadığını incele.
- UI dışında yazılı bir kuralı oyuncuya erişilebilir kabul etme. Özellikle gerçek bilge, sandık, yoldaş, görev günlüğü, seviye, ticaret, üretim ve kampanya dönüşünü izle.
- Sabit hikâye metni, hash ile renk değişimi, API sınıfı, iki ajan arasında kayıt kopyalama veya hazır portre tek başına istenen organik üretimi kanıtlamaz.
- Kodun güvenli devamı için PERSONA, dünya modu, kayıt sürümü, kişisel olaylar ve sağlayıcı seçiminin hangi aşamada kalıcılaştığını kontrol et. Operasyonel kod notları bu PRD'leri geçersiz kılmaz.
- Bu paket dokümantasyondur. Dosyaları başka bilgisayara taşırken çalışma ağacındaki izlenmeyen kaynakları ve meta dosyalarını da kontrollü aktar. Model ağırlıkları, anahtarlar, kişisel kayıtlar ve Unity Library klasörü PRD paketine dahil edilmez.

## Teslim formatı

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| Örnek CHAR-01 | Gerçek gözlem | Değişen davranış | Katman ve geçen/toplam | XML veya görüntü | Sınanmayan durum |

Dosya değişiklikleri, veri göçü, yeni bağımlılık, maliyet doğuran yol ve geriye uyumluluk ayrıca belirtilir. Gerçek kullanıcı testi için katılımcı uydurma. Sonraki incelemeyi kullanıcı ve Codex yapacak.

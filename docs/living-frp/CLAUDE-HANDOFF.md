# Claude için uygulama talimatı

## Doğrudan kullanılacak görev

> D:/projects/alcyone-ember-rpg içinde docs/living-frp/REVIEW-02.md, CONTRACTS.md, 28-actor-grounding.md ve 31-playtest.md dosyalarını oku. Yerel main üzerinde 4ca29ae0 ve sonraki inceleme belgelerini doğrula. İlk olarak FRP-28'i uygula. Duvarın doğru tarafına ulaşmayı, yatakta uyumayı ve yükseklik kararlılığını aynı NPC için görüntü ve dünya verisiyle birlikte kanıtla. Ardından FRP-29'u uygula. Yazılı sorudan onaya giden yemini anahtar almadan tamamla. Sonra FRP-30'u 30A–30E sırasıyla uygula. Her adım için FRP-31'deki ilgili kabul maddelerini çalıştır, sonucu ve açık kalanları kaydet. Her modülü ayrı yerel commit ile teslim et. Bir kabul maddesi engelliyse nedeni ve eldeki kanıtı yaz, bağımsız işlere devam et. Onaysız harcama, dışarıya veri aktarımı, push veya yayın yapma.

[İnceleme](REVIEW-02.md) · [Figürler](28-actor-grounding.md) · [Konuşma](29-dialogue-and-oath.md) · [Yolculuk](30-overland-journey.md) · [Kabul matrisi](31-playtest.md)

## Her görevde izlenecek yöntem

1. Ürün sahibinin seçtiği PRD'yi ve doğrudan önkoşullarının ilgili bölümlerini oku. index.json içindeki entry alanları sınıf ve sembol adlarıdır. Konumlarını rg ile çöz. Depoyu tümüyle bağlama doldurma.
2. `git status --short --branch`, `git rev-parse HEAD`, `git diff --stat` ile başlangıcı kaydet. Farkı veya yeni dosyaları silme, stash/reset/checkout ile çalışma ağacını sıfırlama. Bu dalın tüm değişikliklerini kendi değişikliğin olarak raporlama.
3. İlgili UI girdisi → adaptör → kural → dünya → kayıt → oyuncu görünümü zincirini bul. Kopan noktayı tek tekrar üretimle kanıtla. Kabul maddelerinin her birine mevcut, kısmi, eksik veya engelli durumunu ata.
4. Önce tutarsızlığı gösteren test veya tekrarlanabilir sahne oluştur. Uyumlu en küçük değişikliği yap. Yeni servis gerekiyorsa mevcut assembly sınırını koru. Aynı işi ikinci durum deposuna taşıma.
5. Paylaşılan dosyalar için tek yazıcı kullan. WorldState, WorldSaveMapper, EmberWorldHost ve InGameUiController üzerinde eşzamanlı yazarları çakıştırma. Yeni kayıt alanları için ilk ve son tüketiciyi aynı teslimde bağla.
6. İlgili EditMode ve gerekiyorsa PlayMode kanıtını al. Gözlenebilir özellikte yeni Windows build ve normal giriş olmadan “oyuncuda çalışıyor” deme. Test avansı, geçmiş build ve poz verilmiş görüntüyü ayır.
7. Kapsam bittiğinde doğrulama özetini ve en kısa tekrar yolunu bırak. Sonraki görev bu kanıtı kullanabilsin. Test başarısızlığını PRD beklentisini azaltarak kapatma.

## Kayıt ve kanıt güvenliği

- [İlk devir raporu](CODEX-HANDOFF.md) bölüm 7'deki ayrı ürün adı ve çıktı yöntemini kullan. ReleaseCandidate, sahibin kayıtları, geçmiş testler ve yerel model dosyaları korunacak. Masaüstünü devralmadan önce o oturum için sahibin onayını al.
- Yalnız ilgili kaynak, test ve temiz özetleri tek tek ekle. Ham görselleri, videoları, kullanıcı günlüklerini, anahtarları ve model ağırlıklarını Git'e ekleme. Toplu ekleme kullanma. PR 218'i bu işin içinde birleştirme.
- FRP-00'daki derleme arızası tarihsel. Önceki sürümde başarıyla koşan test, yeni sürüm için kanıt sayılmaz. Büyük dünyayı, küçük macerayı, eski kayıtları, yapay zekânın bilgi sınırlarını ve zarların yetkisini koru.

## Teslim formatı

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| Örnek CHAR-01 | Gerçek gözlem | Değişen davranış | Katman ve geçen/toplam | XML veya görüntü | Sınanmayan durum |

Dosya değişiklikleri, veri göçü, yeni bağımlılık, maliyet doğuran yol ve geriye uyumluluk ayrıca belirtilir. Gerçek kullanıcı testi için katılımcı uydurma. Sonraki incelemeyi kullanıcı ve Codex yapacak.

# Claude için uygulama talimatı · Dördüncü tur

## Doğrudan kullanılacak görev

> D:/projects/alcyone-ember-rpg içinde yerel frp-32-37 dalının bu belgeyi içeren ucundan devam et. 255737c9 kodunun ata olduğunu doğrula. Yerel main cead5c29 geride. Başka bir dalda veya beklenmedik çalışma varsa onu ezme. Önce docs/living-frp/REVIEW-04.md, ENGINEERING-03.md, CONTRACTS.md, 38-reachable-quest.md ve 45-release-proof.md dosyalarını oku. FRP-38 ile başla. 703503887 dünyasında son zindanın kapalı olduğunu ve worlds-04.csv içindeki diğer 100 dünyanın sonuçlarını yeniden üret. Önce başarısız testi yaz, sonra kodu düzelt. Eski kayıtların ilerlemesini koru. Harita, günlük, ana görev ve gerçek yolculuğu aynı sonuçta buluştur. Erişimi yalnız mesafeyle sınama.
>
> Sonra FRP-39'daki iki mum kimliği çakışmasını, ardından FRP-40'taki fener, nöbet ve DM hatalarını düzelt. Her görev için bağımsız yerel commit, gerçek kanıt ve açık risk bırak. FRP-45'i her aşamada uygula. İlk üç modülün kanıtını ayrı özetle. Sonra FRP-41, 42A ve sınırlı 42B–D deneyi. FRP-43'te yalnız tasarım ve yerel test örnekleri. FRP-44'te önce kapı sesi, mevcut TTS ve yazılı Say üzerinden duyulma. Mikrofonu sahte girişle sına. Daha sonraki deneyler ana görev düzeltmesini geciktirmesin. Bağımsız işlere devam et. Sonunda TESLIM-38-45.md ve kısa CODEX-HANDOFF-04.md bırak. Birleştirme, push, dal silme, yayın, satın alma, ücretli çağrı veya dışarıya veri aktarımı yapma.

[İnceleme](REVIEW-04.md) · [Mühendislik](ENGINEERING-03.md) · [Maliyet](FORGE-04.md) · [Görev](38-reachable-quest.md) · [Eşya](39-item-identity.md) · [Nöbet](40-watch-and-dm.md) · [Dünya](41-land-and-night.md) · [Keçi](42-forge-animal.md) · [3B üretici](43-geometry-providers.md) · [Ses](44-voice-and-hearing.md) · [Kabul](45-release-proof.md)

## Kesinleşen seçimler

- İlk ve son zindana gün tavanı yok. Tüm zorunlu hedefler ve dönüş yolları erişilebilir. Otomatik yolculuk üst sınırı 60 gerçek saniye. İki başlangıcı, kişisel dünyayı ve eski kayıtları koru.
- Devriye, hızlı nöbet veya kasabanın hatırladığı pahalı ödeme. Bekçinin zırhı korunur. Oyuncu sonucun nedenini ve gerçekten yapabileceği alternatifleri görür. DM anlatır, son çare olarak önerir. Oyunun kuralları ve zarları karar verir.
- Fenerle uyumlu insan ve sokak ışıkları, ardından han ve tapınak katları. Yedi figür, on kasaba ve kapı sesinde insan değerlendirmesini otomatik testle kapatma.
- Önce mevcut hayvanları düzelt. Forge kaplamalı tek üçgen gövdeyi seçenek olarak dene. Lisans satın alma. Yeni ağırlık indirme, eğitim, dağıtım veya gerçek mikrofona erişim ayrı karar gerektirir. Mevcut donanım ve yerel içerik ile bağımsız adımları tamamla.

## Her görevde izlenecek yöntem

1. Ürün sahibinin seçtiği PRD'yi ve doğrudan önkoşullarının ilgili bölümlerini oku. index.json içindeki entry alanları sınıf ve sembol adlarıdır. Konumlarını rg ile çöz. Depoyu tümüyle bağlama doldurma.
2. `git status --short --branch`, `git rev-parse HEAD`, `git diff --stat` ile başlangıcı kaydet. Farkı veya yeni dosyaları silme, stash/reset/checkout ile çalışma ağacını sıfırlama. Bu dalın tüm değişikliklerini kendi değişikliğin olarak raporlama.
3. İlgili UI girdisi → adaptör → kural → dünya → kayıt → oyuncu görünümü zincirini bul. Kopan noktayı tek tekrar üretimle kanıtla. Kabul maddelerinin her birine mevcut, kısmi, eksik veya engelli durumunu ata.
4. Önce tutarsızlığı gösteren test veya tekrarlanabilir sahne oluştur. Uyumlu en küçük değişikliği yap. Yeni servis gerekiyorsa mevcut assembly sınırını koru. Aynı işi ikinci durum deposuna taşıma.
5. Paylaşılan dosyalar için tek yazıcı kullan. WorldState, WorldSaveMapper, EmberWorldHost ve InGameUiController üzerinde eşzamanlı yazarları çakıştırma. Yeni kayıt alanları için ilk ve son tüketiciyi aynı teslimde bağla.
6. İlgili EditMode ve gerekiyorsa PlayMode kanıtını al. Gözlenebilir özellikte yeni Windows build ve normal giriş olmadan “oyuncuda çalışıyor” deme. Test avansı, geçmiş build ve poz verilmiş görüntüyü ayır.
7. Kapsam bittiğinde doğrulama özetini ve en kısa tekrar yolunu bırak. Sonraki görev bu kanıtı kullanabilsin. Test başarısızlığını PRD beklentisini azaltarak kapatma.

## Kayıt ve kanıt güvenliği

- [İlk devir raporu](CODEX-HANDOFF.md) bölüm 7'deki ayrı ürün adı ve çıktı yöntemini kullan. Builds/Claude3, ember-crpg-claude3 kayıtları, Builds/Claude4, Builds/CodexR4, Builds/WTest, ember-crpg-test kayıtları, ReleaseCandidate, diğer kişisel kayıtlar, geçmiş testler ve yerel model dosyaları korunacak. Önce boş olduğunu doğrulayarak Builds/Claude5 ve ember-crpg-claude5 veya başka benzersiz bir ikili seç. Masaüstünü devralmadan önce o oturum için sahibin onayını al.
- Yalnız ilgili kaynak, test ve temiz özetleri tek tek ekle. Ham görselleri, videoları, kullanıcı günlüklerini, anahtarları ve model ağırlıklarını Git'e ekleme. Toplu ekleme kullanma. PR 218'i bu işin içinde birleştirme. Yerel test çıktıları Reports/living-frp altında yok sayılmış olabilir. Gerekli temiz raporu docs/living-frp içine yaz.
- FRP-00'daki derleme arızası tarihsel. Önceki sürümde başarıyla koşan test, yeni sürüm için kanıt sayılmaz. Büyük dünyayı, küçük macerayı, eski kayıtları, yapay zekânın bilgi sınırlarını ve zarların yetkisini koru.

## Teslim formatı

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| Örnek CHAR-01 | Gerçek gözlem | Değişen davranış | Katman ve geçen/toplam | XML veya görüntü | Sınanmayan durum |

Dosya değişiklikleri, veri göçü, yeni bağımlılık, maliyet doğuran yol ve geriye uyumluluk ayrıca belirtilir. Gerçek kullanıcı testi için katılımcı uydurma. Sonraki incelemeyi kullanıcı ve Codex yapacak.

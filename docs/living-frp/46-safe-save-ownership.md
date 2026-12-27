# FRP-46 · Kayıt, yedek ve doğru dünyaya dönüş

[P0 inceleme](REVIEW-06.md) · [Kayıt sözleşmesi](20-save.md) · [Kabul](53-proof-and-performance.md)

## Önce iki hatayı kırmızı göster

Başlangıç 74825910. FileSaveRepositoryTests ve SaveSlotRepositoryTests içinde her testin kendine ait boş geçici kökü olsun. Oyun klasörüne, sahibin AppData dizinine veya bir önceki testin dosyalarına erişme. Yalnız testin oluşturduğu sentetik dosyaları kullan.

1. Auto yuvasına yaz. Yanına auto.json.bak, auto.json.keep, auto.json.v5.personal, auto.json.corrupt.notes, auto.json2.bak ve başka bir yuvanın dosyalarını farklı içerikle koy. Delete(Auto) sonrası bunların tamamı bayt bayt kalmalı. İlk üçü kayboluyor. Kayıt yokken yalnız .bak koyup tekrar dene. Bugün false döndüğü halde onu da siliyor.
2. Save(Auto, v5 içerik, schemaVersion 5) yap, meta dosyasının kopyasını tut. Aynı yuvaya v6 yaz. İlk .v5'in gerçekten v5 olduğunu doğrula. Eski meta dosyasını geçici kökte geri yazarak yarım kalan meta güncellemesini canlandır. Farklı bir v6 daha kaydet. Bugün .v5 içinde ilk v6 var. Asıl v5'in baytları ve kurtarılabilirliği korunmalı. Gerçek yazma hatası ile de tekrarla.
3. Aynı profil ve tohumda farklı plan sürümlerine sahip iki kısa oyun hazırla. A → B → A yüklemelerini temiz süreçten A ve B açılışlarıyla karşılaştır. DomainSimulationAdapter.Save yalnız profil ve sayıları karşılaştırıyor. Bu madde kod incelemesinden gelen risk, doğrulanmış veri kaybı değil.

## Davranış

- PauseMenu'den silme yalnız açıkça seçilen yuvaya ve onay metninin kapsadığı oyun dosyalarına etki eder. FileSaveRepository.Delete ve TryDeleteSiblings için dosya adının tam eşleşmesi esastır. Noktalı önek, joker veya dizin taraması tek başına sahiplik kanıtı olamaz. Bilinmeyen ek, alt klasör, bağlantı veya başka yuva asla silinmez. Yuva yoksa sessiz toplu temizlik yapılmaz.
- Mevcut destekli adları kod ve eski testlerle belirle. Eski otomatik .vN, .corrupt, .corrupt.N için yalnız üreticinin tam ad biçimini tanı. Son eki, geçersiz sayıyı ve özel eki reddet. Tanımlı kurtarma kopyalarını kaldıracaksa onay bunu önceden açıkça söylesin. Silme başarısızsa ekran mevcut dosyalarla tutarlı kalsın. Oyuncudan ikinci bir silme istemeden önce sonucu göster.
- OlderVersionPath sürüm kararında asıl yükün doğrulanabilen şemasını kullanır. Meta dosyası yardımcı dizindir. Onu bağımsız gerçek kabul etme. Eksik, bozuk veya eski meta durumunda önceki sağlıklı arşivi koru. Aynı şemalı iki yazım sürüm yedeği üretmemeli. İlk geçiş yedeği varsa yeniden kullanmadan önce doğrula, üstüne yazma. Çelişkide benzersiz kurtarma adı veya kullanıcıya açıklanmış güvenli ret kullan. Şeması doğrulanamayan eski yükü kaybetme.
- WriteAtomically doğrulama ve aynı dosya sistemi üzerinde atomik değiştirmeyi korur. Başarısızlık noktalarını geçici yazım, doğrulama, yayın ve meta yazımı olarak ayır. Başarısız meta yazımından sonra geçerli yeni yük açılır, dizin onarılabilir. Yedek başarısızsa eski sağlam yükü tehlikeye atma. Günlükte işlem, yuva türü, sürüm, sonuç ve neden yeterli. Yol, oyuncu adı ve içerik yazma.
- Sıcak yüklemede aynı dünya olduğunun kanıtı yoksa yüklenen planı, TownFacts, zindan yerlerini ve geçişlerini kayıt kurallarından yeniden kur. Nesne sayıları eşit diye bellek haritasını yeniden kullanma. Görev eşyası, kapı, eski ev/yatak, yol konumu ve varış ağı korunur. Göç idempotent olmalı.

## Kabul

| Kimlik | Gözlenebilir sonuç |
|---|---|
| SAFE-01 | Quick, Auto, Manual ve desteklenen eski yuvada silme matrisi. Başka dosyada silme veya içerik farkı sıfır. Boş ve iki kez silinen yuvada da aynı |
| SAFE-02 | v5 → v6 → v6, eski/bozuk/eksik meta ve araya giren kesinti. İlk v5 baytları korunur. En son doğrulanmış yük temiz süreçte açılır |
| SAFE-03 | Dolu disk veya yazma reddi, doğrulama hatası ve yarım geçişte önceki sağlam kayıt ve yedekler yerinde. Başarı mesajı verilmez |
| SAFE-04 | Aynı tohumda farklı plan ve aynı sayıda farklı zindan. Sıcak ve soğuk yüklemede konum, rota, plan, görev ve tekrar kaydetme aynı. İki kısa son ve Act 2/3 korunur |
| SAFE-05 | Windows test ürününde kaydet, menüden yükle, başka yuvayı sil, yeniden aç. İlgisiz sentetik dosyaların içerik özetleri aynı. Sahibin kayıtları kullanılmaz |

Önce bu değişikliği ayrı yerel commit'le teslim et. Başka özelliklerle karıştırma. Mutlu yol testlerinin geçmesi iki hata tekrarının yerini tutmaz.

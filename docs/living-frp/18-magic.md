# FRP-18 · Büyü, mana, etkiler ve savunma

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-03, FRP-17  
Kodda başlangıç noktaları · WorldSpellCatalog, SpellCastingService, SpellTargetValidator, SpellCastRollService, SpellExecutionService, EffectRegistry, MagicTickDriver, ShieldBuffService, SpellbookView

## Oyuncu ihtiyacı

Büyü kitabından seçilen yetenek kısayolda aynı ad, hedef türü ve maliyetle görünür. Oyuncu büyünün neden işlemediğini ve ne zaman tekrar denenebileceğini bilir.

## Kurallar

- Mevcut katalog kimliklerini ve etki işleyicilerini kullan. Öğrenilmiş büyü, canlı hedef, ekipman, görüş, mesafe, alan, mana ve bekleme koşullarını doğrula. Geçersiz hedef yerine otomatik başka hedef seçme. Kendine ve müttefike yönelik etkileri ayrı çöz.
- Geçersiz giriş zar ve kaynak tüketmez. Geçerli fakat başarısız atışın bedelini mevcut büyü politikasından al ve göster. Harcama ve soğuma tek yerde başlar. Açılış animasyonu tamamlanmadan iptal ile etki sonrasındaki iptal farklıdır.
- Süreli etkiyi kaynak, hedef, başlangıç ve kalan süreyle sakla. Kalkan hasarı önce emer, taşan hasar normal işlenir. Yığılma davranışı mevcut etki tanımını izler. Zaman atlaması boyunca etkileri doğru kez ilerlet.
- Alan etkisinde aynı aktörün birden fazla collider'ı tek hedef sayılır. Görüş engeli ve dost hasarı kurallarını yakın dövüşle tutarlı uygula. Ölüm olayı ortak sonuca gider.
- Etki ışığı ve sesi oyun mekaniğini geciktirmez. Büyü kitabı, kısayol ve HUD kalan süreyi aynı kaynaktan alır. DM kullanılamadığında bütün büyüler çalışır.

## Kabul

- MAGIC-01 · Hasar, iyileştirme ve kalkan örneği. Yetersiz mana, geçersiz hedef, ıskalama ve başarıda önce/sonra değerleri kaydedilir.
- MAGIC-02 · Aynı karede iki giriş ve bekleme sırasında basılı tutma. Kurala göre tek ödeme ve tek etki.
- MAGIC-03 · Kalkan sürerken kayıt yükle, hasar al, H ile dinlen. Emilen ve kalan hasar doğru. Süresi geçmiş etki yeniden başlamaz.

# FRP-16 · Mahzen, çevre etkileşimi, anahtar ve Warden

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-05, FRP-06, FRP-14, FRP-15  
Kodda başlangıç noktaları · MultiRoomDungeonGenerator, RuntimeDungeonBuilder, RuntimeChestView, RuntimeKeyView, RuntimeLockedDoorView, DomainSimulationAdapter.Haunters

## Mekân

Oyuncu giriş, ilk güvenli oda, tehlikeli geçit, anahtarın bulunduğu yan oda ve mühürlü son odayı işaretlerden ayırt edebilir. Farklı seed'lerde düzen değişebilir. İlerleme garantisi değişmez.

## Kurallar

- Oda grafiğinde girişten yazıta ve anahtara kapalı son kapıdan geçmeden erişim olmalı. Anahtar kendi açacağı kapının arkasında kalamaz. Son odaya ulaşan tüm alternatif geçitlerde aynı mühür kuralı uygulanır. Arazinin yüksekliği, döşeme ve tavan açıklığını kesemez.
- Küçük modda yazıt ilk odadadır. Warden doğma noktası sandık konumundan bağımsız olarak son odadadır. Büyük modun çoklu mahzen düzenini koru. Sandık ve anahtar alma farklı etkileşimlerdir.
- Sandığa yaklaşınca E ipucu, ardından gerçek içerik ve Take All. Yazıt bir görev keşfidir, dolu çantada da alınır. Kılıç sığmıyorsa yerinde kalır. Sandığın durumunu envanterde halen aynı şablon var mı diye tahmin etme.
- Anahtar alımı onaylanınca kaide boşalır. Alım başarısızsa görünüm korunur. Act 3 öncesi anahtar tüketme. Açık kapıya tekrar gelince ikinci anahtar alma. Yemin seçilmişse koşulları doğru kapıda doğrula. Sonuç ve tüm bağlantılı kapılar aynı kaynağa bakar.
- Görülebilir tuzak uyarısı, kaçınma alanı, isabet ve yeniden kurulma kuralı gerekir. Girişte kaçınılamaz hasar yok. Yaratık koridor duvarını geçmez. Warden yanlış aşamada doğmaz veya uzaktan görünmeyen saldırı yapmaz.
- Bosstan düşen, daha önce kullanılan ve açılmış durumlar site kimliğiyle kalır. Gidiş dönüş ölü yaratıkları ve ödülleri çoğaltmaz.

## Kabul

- DELVE-01 · En az 100 seed ile grafik erişim testi ve üç fiziksel tur. Kapalı geçitten hileli kısayol, dışarı düşme veya ulaşılamayan kaide yok.
- DELVE-02 · Dolu çanta, yazıt sonrası satış, tekrar ziyaret, kilit öncesi ve sonrası yükleme. Yazıt, kılıç, anahtar, boss ve ödül sayısı tutarlı.
- DELVE-03 · Anahtar yolunda gerçek savaş, yeminde kapıya fiziksel yaklaşma. İki ayrı bitişte kasabaya dönüş mümkün.

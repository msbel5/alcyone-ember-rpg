# Ember · Yerel Forge ve TripoSR yüz karşılaştırması

**5/5 tamamlandı.** [Önceki incelemenin](GPU-KARSILASTIRMA-10.md) ardından beş rolü iki kez boş çizim ve gövde önbelleğiyle ürettim. Yerel RTX 3070, D3D11, CUDA, SDXL Turbo ve TripoSR kullanıldı. Fare ve klavye girdilerini Windows oyuncusunun sanal test sürücüsü gönderdi.

## Sonuç

- İlk çizimlerde yüksek kontrast nedeniyle muhafızın bir gözü kayboluyor, bilginin göz çukurları koyu lekelere dönüşüyordu. Yeni yerel gövde çizimlerinde yüzü önden yumuşak ışıkla tarif ettim ve SDXL Turbo yönlendirme katsayısını 3’ten 1,6’ya indirdim. Portre ve kütüphane ayarları korunuyor.
- Aynı başlangıç tohumlarıyla her turda altı üretimden beşi kabul edildi. İki turda da tek figür kontrolü muhafızın ikinci denemesini seçti. Her turda beş çizimin de ilk kez üretildiği günlükte doğrulandı. İkinci tur çizim ve gövdelerle 203 saniye sürdü. İlk tur 259 saniyeydi. Disk ve model ısınması değiştiği için bu farkı hız kazanımı olarak yorumlamıyorum.
- Yakındaki 3B yüzler daha net bir doku seviyesi kullanıyor. Etki 2,6–5 metre arasında azalıyor. Aynı dört çizimin göz çevresindeki 37×19 piksellik alanı sprite ile eşleştirip kenar keskinliğini karşılaştırdım. Modelin sprite’a göre ortalama mutlak Laplasyen oranı tüccarda 0,57 → 0,79, muhafızda 0,70 → 0,72, bilginde 0,67 → 0,82 ve zanaatkârda 0,73 → 0,92 oldu. Bu oran benzerlik puanı değildir. Yeni demircinin kaynağı değiştiği için bu ölçüme katılmadı.
- Önceki çizimlerin diskten okunması korunuyor. Hazır bir çizim okunurken eski kütüphane eskizinden ikinci bir gövde yapılması engellendi. Beş gövde tekrar açılışta 5–6 kare içinde görünür oldu. Test rotası toplam 3 saniye sürdü.
- Muhafızın asasında modelin atladığı parça çizimden tamamlandı. Sap kalınlığı, ayakla birleşme noktası ve tüccarın belindeki el yakından bakıldığında hâlâ çizimden farklı görünüyor. Test bu beş rolü kapsıyor.

## Tekrar çalıştırma

Ayrı bir ürün adıyla Windows test derlemesi kullan. Boş önbellek için yeni ürün adı seç. Var olan kayıt ve çizimleri silme. Birinci rotayı menüde, ikinciyi görünür oyun penceresinde aynı ürünle sırayla çalıştır. Her çalıştırmada ayrı çıktı klasörü kullan.

1. `-batchmode -force-d3d11 --ember-play-local-paintings --ember-play "PeopleTests.LocalForge_PaintAndSculptFive" --ember-play-virtual --ember-play-fps 30 --ember-text-off --ember-play-out <klasör>`
2. `-force-d3d11 -screen-width 1280 -screen-height 800 -screen-fullscreen 0 --ember-play-local-paintings --ember-play "PeopleTests.LocalForge_InTownVisualCheck" --ember-play-virtual --ember-play-fps 30 --ember-text-off --ember-play-out <klasör>`

İkinci rotadaki beş sabit NPC aynı kasaba noktasında tek tek gösterildi. Ayrıca gerçek kasaba üreticisinden gelen bir NPC de gözlendi. Görsel test tüm macerayı kapsamıyor.

## Yerel kanıt

- `Builds/CodexForge11` ve `Logs/r11review/Ember-GPU.html`. Son ürün adı `ember-crpg-faces11`.
- `Logs/r11cold` ve `r11base` ilk tur, `r11paint2` ve `r11tuned` ikinci tur. `r11final` son gövde ve ışık kontrolü, `r11warm` önbellek ve mesafe, `r11library` kütüphane kontrolü. GPU örnekleri aynı adlı `-gpu.csv` dosyalarında.
- Son seçili Unity testlerinde `r11edit2.xml` 87/87, `r11play1.xml` 7/7. Ayrı SDXL üretim testi `r11edit1.xml` içinde. Görseller, derlemeler ve günlükler Git dışında.

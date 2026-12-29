# Ember · Yerel GPU karşılaştırması

**Birleşim bekliyor.** İncelenen dal `codex/forge-first`, sürüm `85dff5df`. Yerel `main` hâlâ `b38c8759`. Yalnız bu test dalı ek bir görsel kontrol rotası içerir. Oyun kodu değişmedi.

## Görsel kabul

Aynı karakteri aynı sahnede sprite ve 3B olarak karşılaştırdık. Dört kontrollü figür ve normal oyunun ürettiği bir zanaatkâr kullanıldı. Test, görünüm değiştiğinde sprite kaynağının aynı kaldığını ve 3B hazırken sprite’ın kapandığını denetler. Kareler ayrıca gözle incelendi. Eşleştirme ve bellek kontrollerinin geçmesi görünüşü onaylamaz.

- Beş kişide de asimetrik ayrıntılar taraf değiştirdi. Tüccar ve muhafızın PNG dosyaları ile 3B gövde aynı yönü gösteriyor. Kameraya dönen düz sprite ters. İlk inceleme noktası `CameraFacingBillboard.LateUpdate`. Bu sınıf işaret ve başka görünümlerle paylaşılıyor. Düzeltme sırasında insan sprite’ının yatay yönünü, fener elini, saldırı ve ölüm pozlarını birlikte sınayın.
- Demircinin elindeki uzun nesne modelde kısalıyor. Tüccarın elindeki nesne ile eli arasında boşluk görünüyor. Kitapta, ellerde ve yüzde ayrıntılar kayboluyor. Bunları yön hatasından bağımsız değerlendirin.
- Zanaatkâra kasabada sanal oyuncu girdileriyle yaklaşıldı. İlk eşleştirmede sırtı dönüktü. Tekrarda oyuncuya dönmesi beklendi. Kayış ve alet taraf değiştiriyor. Başın üstü kadraj dışında kaldığı için bu örnek yüz kıyaslamasına dahil edilmedi.
- Kod incelemesinde ek riskler var. Temiz süreçte hafif kip diskteki son çizimi henüz okumayabilir. Konuşma eskizi sokaktaki yeni çizimden önce açılırsa eski görselle kalabilir. Bu iki durumu ayrıca oynayarak doğrulayın.

## Yerel kanıtlar

- `Builds/CodexGpu9`, ayrı ürün `ember-crpg-gputest9`. Unity 6000.3.13f1, Windows, RTX 3070 8 GB. Metin modeli kapalı. GPU resim modeli açık. Model indirilmedi. Çevrimiçi üretim yapılmadı.
- `Logs/r9cold.log`, `Logs/r9cold-gpu.csv` ve `Logs/r9cold/routes.txt`. CUDA sağlayıcısı oyun sürecinde yüklendi. Önbelleksiz iki rota geçti. TripoSR görsel çıkarımı GPU, alan örneklemesi CPU. Tüccar için 17,317 saniye ve 10.704 üçgen. Yeni demirci çizimi SDXL Turbo ile 82,2 saniye, gövde 13,718 saniye ve 10.796 üçgen. Bunlar tek koşudur.
- `Logs/r9town` gizli pencere siyah kareler ürettiği için geçersiz. Daha sonra boş kareyi reddeden test eklendi. `Logs/r9window` ve `Logs/r9front` görünür oyuncu penceresiyle geçti. `Logs/r9front/Ember-GPU.html` asıl yerel karşılaştırma. Ham görseller ve model dosyaları commit dışında.
- Tekrar için temiz bir ürün adıyla test oyuncusu derleyin. Her seferinde ayrı bir çıktı ve günlük yolu kullanın. `--ember-play-virtual --ember-play-fps 30 --ember-text-off` ile önce `--ember-play "PeopleTests.Auto_SpriteUntilItsOwnLocalBodyArrives*"`, sonra görünür pencerede `-force-d3d11 -screen-width 1280 -screen-height 800 -screen-fullscreen 0 --ember-play "PeopleTests.LocalForge_InTownVisualCheck"` çalıştırın. Her iki komutta `--ember-play-out` ile çıktı klasörü verin. Görsel denetimde pencereyi küçültmeyin.

# Ember · Yerel Forge ve TripoSR

**5/5 · Windows test sürümü hazır.** Dal `codex/forge-first`, oyun kodu `3a8bb739`. [Önceki devir](CODEX-HANDOFF-07.md). Bu karar FRP-50 ve önceki devirdeki parametrik insan gövdesi önerisini geçersiz kılar.

1. [x] Jenerik insan gövdesini ve uzak mesafe kopyasını kaldır.
2. [x] Otomatik görünümde yerel Forge ve TripoSR kullan. Üretim sürerken, hata varsa veya hafif görünümde tam boy resim görünür.
3. [x] Ayrı ürün `ember-crpg-codex-forge8`, Windows `Builds/CodexForge8/alcyone-ember-rpg.exe`. `Logs/r8build4.log` başarılı.
4. [x] Gerçek yerel üretim, önbellek, modelsiz oyun ve EditMode denetimleri.
5. [x] Kaynaklar, ölçümler ve açık kontroller aşağıda. Önceki derlemeler ve oyuncu kayıtları korundu. Ana dal ve uzak depo değişmedi.

## Nasıl çalışır

Otomatik ayar yakındaki insanlar için tam boy sprite’ı kaynak alır. Kütüphanedeki `sd15-lcm` ve `stable-diffusion-v1-5` kayıtları hazır çizimlerdir. Diğer resimler geçici olarak görünür. Yerel Forge, görünüm başına bir tam boy resim üretir. U²-Net arka planı keser ve tek figür kontrolü kabul ederse TripoSR çalışır. 3B gövde tamamlandığında sprite kapanır. Uzaklaşınca aynı hazır gövde kalır. Kişi hafif ayardaysa sistem bunu korur. İletişim portresi ayrı bir görseldir. Bu turda hayvan ve çevre üretimi değişmedi.

U²-Net için önce paket içindeki `Models/matte/u2net.onnx`, sonra varsa kullanıcının `.u2net/u2net.onnx` dosyası kullanılır. Bu cihazda ikinci yol çalıştı. Dosya dağıtıma eklenmedi. Kurulu model yoksa kaynağı belirsiz yeni resimden gövde yapılmaz. Kayıtlı tam boy çizimler ve mevcut gövdeler kullanılabilir. Yeni NPC çizim isteği yalnız yerel resim kuyruğuna girer. Girilen API anahtarına, çevrimiçi resim servisine veya indirmeye ihtiyaç duymaz.

## Kanıt

- `Logs/r8edit4.xml` seçilmiş EditMode 80/80 geçti. Arka plan ayrılmazsa ham resmi reddeden test dahil.
- `Logs/r8cold4/routes.txt` ve `Logs/r8cold4.log` gerçek yerel modellerle 2/2. Tüccar hazır gövdeyi okudu. Demircide SD 1.5 işlemcide dört denemede geçerli bir kesim verdi. TripoSR 30,9 saniyede 12.464 üçgen üretti. Toplam 292 saniye boyunca 8.736 karede görünür sprite denetlendi. Tüccarın ilk üretimi r8cold2 içinde 26,8 saniye, 10.688 üçgen.
- `Logs/r8warm4/routes.txt` yeni süreçte aynı iki test 2/2. İki gövde de dört karede yüklendi. Hafif görünüme dönüş ve tekrar 3B de geçti. Menüde tek kişi ölçüldü. Kasaba performansına genellenemez.
- `Logs/r8off4/routes.txt` modeller kapalı 5/5. Gövde yokken resim, kalabalık kasaba, gece yerleşimi, 11 adımlı karakter yaratma ve yazılı yemin rotaları.
- İlk testte kamera menüyle silindi. İkinci testte test düzeneği model hizmetini kapattı. r8cold3’te kesici bulunmadığı halde ham resmi kabul eden hata günlükten saptandı. Bu sonuç geçerli sayılmadı. Eski önbellek bu nedenle yeni kesimlerle paylaşılmaz.

Windows sınaması `-batchmode --ember-play-virtual --ember-text-off --ember-pictures-cpu --ember-play-fps 30 --ember-play "PeopleTests.Auto_SpriteUntilItsOwnLocalBodyArrives*"` ve her koşuda ayrı `--ember-play-out` ile yapıldı. Modeller kapalı koşuda `-nographics --ember-forge-off` kullanıldı.

**Açık** · GPU üzerinde model üretimi, görsel benzerlik ve hareketin insan onayı, bütün figürlerin ve kalabalıkların karşılaştırması. İlk üretim işlemcide dakikalar sürebilir. Ekran görüntüsü alınmadı. Bu sürüm satış paketi değildir.

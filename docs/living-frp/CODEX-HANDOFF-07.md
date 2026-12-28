# Ember · yedinci devir

Önce [sayacı](DEVAM-07.md), sonra [kanıtları](TESLIM-46-53.md) ve `git status -sb -uno` çıktısını oku. Durumu yeniden başlatma. Sonraki işi belirlerken **aynı sürümdeki** kanıtı esas al.

**Durum** · `1de2492a` Windows oyuncusu, `Logs/r7batch6/routes.txt` 2/2 ve `Logs/r7final/routes.txt` 14/14 geçti. Yerel ana dal için uygun. FRP-46’yı baştan uygulama. Sırada 3B kaynak sayımı, performans ve temas deneyi, tam saldırı matrisi ve insan onayı var. Satışa açma.

## Kaynak sürümleri

- 5d072b6d öncesi kod ve testler önceki turun işi. İlk 49 değişiklikleri çalışma ağacında bulundu. Onları koruyup dfe54322 ve be4400ff içinde tamamladık.
- c82a57d7, b632b36e ve aaeeacb9 yeni gövde, kalabalık, dövüş ve girdi. İlk 1280×720 koşusunda Enter ve son mühür sorunu kaydedildi.
- f166b9c6 yeniden üretilen Enter sorununu düzeltiyor. Önceki sahneye ait saldırı durumunu temizliyor. `Logs/r7play2.xml` 13/13 ve `Logs/r7pure2.trx` 370/370 geçti. Tekrarın amacına göre [teslimdeki](TESLIM-46-53.md) son kaynak komutunu kullan. Bir sonraki adımda başarısız eski bir koşuyu yeni hataymış gibi ele alma.

- 1ce87834 şehir güvenliğini büyüyen yerleşimlere genişletti ve özel yatak ret nedenini korudu. r7edit3 316/316, r7play3 13/13, r7pure3 371/371. İki başlangıç için `LargeStoryTests.ReadersInLargeTowns` kullan. 821211d0 ve 1de2492a yalnız rota sürücüsünü değiştiriyor. Önceki denemelerin nedenleri teslim kaydında.

- `Logs/r7batch6/routes.txt` sabit 2360783818 ve 1800134721 tohumlarını geçti. r7batch3, r7batch4 ve r7batch5 hataları yeniden üretim için saklandı.

## Açık kabuller

1. Kayıt güvenliğini koru. Kaydı açılan dünyanın anlatısı yalnız o dünyanın açılışından ve tarihinden gelmeli. Günlüğün filtrelerini, sayfa sınırını ve eski kayıt davranışını değiştirmeden dünya değişiminde ayır. Zar veya DM gerçekleri yerine açılış metnini kullanma.
2. Otomatik 3B ile açıkça seçilen 3B farklı yollar. İlk yol parametrik gövdeyi kullanır. İkincisi kuruluysa yerel modelden yükseltmeyi dener. Uzakta hafif bir ağ kalır. Kişi görünümünü değiştirirken iskelet, ışık ve eşya temasında sıçrama, kamerada kaybolma ve kartla çift çizim kontrolü yap. Hatalı figürü seçimi azaltmak için paydadan çıkarma. Sanat onayını sahibine bırak.
3. FOE-01–04 için sabit girdili kaçış, kapı, hedef ölümü, görüş, ikinci aşama ve savunma matrisini kaydet. Sadece saldırı ritminin testi hasar denetimini kapsamaz. Hazırlık süresinde yüklenen oyunda eski bir ağ veya sıçrama hedefe uygulanmamalı.
4. UI6-01–05 için ilk iki sayfanın ötesinde klavyeyle iki tam başlangıç, filtreli tarih, seçimli metin, basılı X ve gerçek donanım onayını ayrı tut. Ses örneği gerçek mikrofon kanıtı sayılmaz. Teklif iptali oda kiralamamalı.
5. PERF6-01–05 için aynı kaynak ve cihazda önce ışık, sonra yük profili. Durdurma sınırını diğer testler çalışmıyorken üç kez ölç. 400 kişi testi, gerçek 40 kişi görsel testinin yerine geçmez. Tam filtreler ve kanıtlar [teslim kaydında](TESLIM-46-53.md).

## Sınırlar

Gerçek oyuncu kayıtlarını, Claude derlemelerini, Reports ve Logs altındaki özel ham kanıtları koru. Testleri ayrı ürün adı ve yeni klasörle çalıştır. Masaüstü girişi ve gerçek mikrofon için güncel izin al. Kullanıcı istemeden push, yayın, PR 218, yeni model indirme veya ücretli API kullanımı yok. Kaynak kontrolüne yalnız açıkça seçilen dosyaları ekle. Ana dal kararı testi geçmemiş bir kabulü kapatmaz.

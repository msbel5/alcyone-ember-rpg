# FRP-19 · Çanta, ekipman, tüketilebilir eşyalar ve ganimet

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-03, FRP-06  
Kodda başlangıç noktaları · WorldItemCatalog, EquipmentService, PackConsumable, DomainSimulationAdapter.Pack, Combat.Melee, InventoryView, LootView

## Davranış

I ekranı oyuncunun gerçek çantasını gösterir. İlk durumda Ash Training Blade takılıysa düğme Unequip olmalıdır. Aynı satır seçilince ad, miktar, özellik, kullanılabilir eylem ve taşıma bilgisi güncellenir.

## İşlemler

- Her örnekte benzersiz eşya kimliği kullanılır. Aynı görünen ada sahip iki kılıç birleştirilmez. Yığınlanabilir nesnede miktar ve boş kapasite tek kaynaktan hesaplanır. UI komutu satır numarasıyla veya serbest metinle eşya yaratamaz.
- Equip öncesi eşya hâlâ oyuncuda mı, ilgili yuvaya uyuyor mu doğrula. Yeni eşya uygun değilse önceki silahı bırakma. Başarılı değişimde önceki eşya çantada kalır. Gerçek saldırı hesaplamasında bonus bir kez kullanılır.
- Use yalnız desteklenen türler için. Tam can veya kapalı gereksinim halinde tüketme. Tek işlemde bir adet azalt, uygulanan değeri göster. Son adet bitince seçimi geçerli satıra taşı.
- Sandık site ve sandık kimliğiyle izlenir. E ile görüntüleme eşya almaz. Take All için kapasiteyi öğe bazında denetle, kalanları göster. Yazıtın görev bilgisi bağımsızdır. Satılan kılıç sandıkta yeniden belirmez.
- Savaş düşüşleri, alış, üretim ve ganimet aynı kimlik tahsisini kullanır. Donanılmış eşyayı satış veya tüketimle kaldırmak için önce ekipman bağı çözülür. Sadece gerçekten bağlı butonlar gösterilir.

## Kabul

- BAG-01 · Başlangıç silahını çıkar, kuşan, yükle. Tek eşya ve doğru yuva. Bare hand ve silahlı aynı kontrollü zarla beklenen hasar farkı var. Logda “TODO action” yok.
- BAG-02 · İki aynı isimli nesneden ikincisini kuşan. Birincisini sat. Yüklemede ikinci halen takılı.
- BAG-03 · Sandığı dolu çantayla aç, yer aç, yeniden al, sat, dön. Ganimet, görev ve altın kopyalanmaz. Art arda iki tıklama eski isteği tekrar etmez.

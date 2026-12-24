# FRP-02 · Açılış, menü, mod seçimi ve sahne yaşam döngüsü

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-00, FRP-01  
Kodda başlangıç noktaları · EmberMainMenuUI.Flow, UiToolkitPanel.Frames, EmberWorldGenIntent, CharacterCreationUI, EmberWorldHost, EmberWorldContinuity

## İlk 90 saniye

Oyuncu hangi deneyimi seçtiğini, hangi AI kaynaklarının hazır olduğunu ve nasıl geri döneceğini anlar. İngilizce ana menüde iki açık seçim sunulur. **The Missing** bir kasaba ve yakınındaki mahzende geçen kişisel macera. **Open World** mevcut geniş dünya. Resume, Load Game, Options ve Exit korunur.

## Akış

1. Başlatma görüntüsü, yerel dosya kontrolü ve ayarlar. Ağ veya bütün görselleri üretme açılışın önkoşulu olamaz. Çevrim içi modele bağlanma sadece ayarlarda bilinçli işlemle yapılır.
2. İlk seçim mod değerini bu yeni oyun oturumuna bağlar. Double click tek sahne açar. İptal, geri dönüş veya yükleme hatasında kilidi çöz. Aynı oturumda mod değiştirince önceki dünya, önizleme ve portre temizlenir.
3. Karakter yaratma tamamlanınca Pending yalnız bir defa tüketilir. Sonradan sınıf veya portre kopyalayan her metot mod, cevap, görsel ve seed alanlarını korur.
4. Resume en son geçerli kaydı kullanır. Veri yoksa açıklama ve yeni oyun seçenekleri gösterilir. Load Game kayıt listesini açar. Bozuk kayıt sessizce yeni oyun başlatmaz.
5. Oyun sahnesi hazırken önceki UI ağaçları kaldırılır. Tek EventSystem, tek ses dinleyici ve tek oyuncu kamerası kalır. Yükleme başarısızsa tekrar dene ve menüye dön seçenekleri çalışır.
6. İlk girişte karaktere özgü açılış gösterilir. Enter ve fare aynı işleve sahiptir. Sahne değişimi ve kayıt yükleme açılış anlatımını tekrarlamaz.

## Kabul

- BOOT-01 · Kayıtsız, kayıtlı, bozuk kayıtlı ve modelsiz dört temiz başlangıç. Menü okunur, hiçbir seçenek kalıcı kilit yaratmaz.
- BOOT-02 · Küçük oyunu yarıda bırakıp büyük dünya aç. Harita ve NPC sayısı küçük moddan taşınmasın. Ters yönde de dene.
- BOOT-03 · Normal yürüyüşte UI imleci gizlenir. Seçim ekranı, hata ve ayarlarda görünür. Geçiş tuşu ilk saldırıyı tetiklemez.

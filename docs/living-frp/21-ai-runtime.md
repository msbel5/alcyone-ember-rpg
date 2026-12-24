# FRP-21 · Yerel model, yönlendirme ve üretim kuyruğu

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-02  
Kodda başlangıç noktaları · ForgeBootstrap, ForgeLocator, NativeLlmClient, ILlmRouter, LlmRoutingService, GenerationManager, ModelBootstrap, DefaultNpcPortraitJsonProvider

## Mimari

Metin ve görseller bağımsız kanallardır. Yerel metinde mevcut Qwen GGUF, yerel görüntüde izinli Forge paketi kullanılır. Bir NPC için bir model kopyası açılmaz. Her istekte yalnız ilgili karakterin bağlamı taşınır. Model değişikliği dünyanın otoritesini değiştirmez.

## İşletim

- Yerel metin ve görüntü kurulumunu ayrı kontrol et. Dosya varlığı, doğrulama, başlatma, örnek üretim ve önbellekten okuma farklı durumlardır. Durum satırı gerçek kaynağı gösterir.
- Açılışta sessiz indirme veya buluta geçiş yok. Yüklü olmayan paket için boyut, disk gereksinimi ve kullanıcı seçimi göster. İptalde yarım dosya geçerli kabul edilmez. Aktif olmayan kanalın modelini belleğe alma.
- Paylaşılan kuyrukta öncelik aktif oyuncu diyaloğu/DM, görünür portre, yakın konuşma, uzak atmosfer. Aynı iş anahtarını birleştir. Kuyruk doluyken uzak süsleme işlerini bırak. Model başlatma, üretim ve disk kodu ana thread'i bekletmez.
- GPU bellek baskısında önce arka plan görsellerini ertele. Karakter adımından çıkış, sağlayıcı değişimi ve uygulama kapanışında işleri iptal et. Kapanan modelde üretim sürerken kaynağı serbest bırakma.
- Yanıt yoksa doğrulanmış kısa yerel olgu göster. Oyuncuya yeniden deneme ve sağlayıcı durumunu sun. Degrade sonuç canlı AI başarı hanesine yazılmaz.
- Eski --ember-forge-off aynı kökü değiştirip metni de kapatabiliyor. Metin ve görseli ayrı devre dışı bırakma testleri ekle. Yayın kabulü varsayılan çalıştırmayı kullanır.

## Kabul

- LOCAL-01 · İnternet olmadan metin + görsel. Yeni seed üzerinde yeni NPC cevabı ve gerçekten üretilmiş portre, ardından önbellek dönüşü. Kaynak, ilk token, tamamlanma ve bellek kaydı var.
- LOCAL-02 · Yalnız metin, yalnız görsel ve eksik paket koşulları birbirinden bağımsız. Yerel seçimde dış servis çağrısı sıfır.
- LOCAL-03 · NPC ile hızlı geçişler, portre üretilirken yürüyüş, yükleme ve kapanış. Kuyruk sınırlı, çökme yok. Eski cudnn64_9.dll sorunu EditMode ve Windows oyuncusunda ayrı sınanır.

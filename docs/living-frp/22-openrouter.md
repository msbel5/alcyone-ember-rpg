# FRP-22 · İsteğe bağlı OpenRouter metin ve görsel hizmeti

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-02, FRP-21  
Kodda başlangıç noktaları · OpenRouterSession, AiProvidersSection, ForgeBootstrap, LlmRoutingService, IAssetForge, OpenRouterSessionTests

## Düşük donanımlı oyuncu

Yerel model dosyaları kurulu olmadan oyuncu kendi OpenRouter hesabıyla hem konuşma hem görsel üretimini kullanabilir. Varsayılan yerel. Oyun geliştiricisine ait anahtar dağıtılmaz. İlk sürümde maskeli, yalnız oturum süresince kullanılan oyuncu anahtarı yeterli. OAuth daha sonra eklenebilir.

## Ayar akışı

1. Options → AI providers her kanal için Local veya OpenRouter sunar. Bağlanmadan önce sağlayıcı, model, tahmini kullanım, gönderilecek veri kategorileri ve masraf sahibini göster. Açık kabul öncesi ücretli çağrı yapma.
2. Anahtarın geçerliliğini ve sağlayıcı harcama sınırını doğrula. Metin ve görsel için ayrı oturum istek limitleri göster. Bakiye veya limit güvenle doğrulanamazsa kapalı kal. Sağlayıcı tahakkuku ile yerel istek sayacı arasındaki farkı belirt.
3. Taslak başlangıç modelleri openai/gpt-4.1-mini ve black-forest-labs/flux.2-klein-4b. Kullanım öncesi güncel model erişimini ve yanıt sözleşmesini doğrula. Bir model kaldırıldığında izinsiz fiyatı farklı bir modele geçme.
4. İstek yalnız seçilen kanal üzerinden gider. Metinde oyuncu cümlesi ve gerekli kurgu bağlamı, görselde seçilmiş tasvir ve izinli referans. Tam kayıt, sistem yolu, diğer NPC sırları ve ham kişilik cevapları gönderilmez.
5. Kalan sayacı iş göndermeden önce eşzamanlı güvenle ayır. Süre aşımı sonrası otomatik ikinci ücretli deneme yok. Görsel boyutu ve türünü doğrula. Geç yanıt aktarılmaz. 401, 402, 429, servis hatası ve iptal ayrı anlaşılır mesajlar üretir.
6. Bağlantıyı kesince talepleri iptal et ve bellekteki anahtar referansını bırak. Ayar dosyası, PlayerPrefs, kayıt, komut satırı, URL, log, istisna ve test görselinde anahtar bulunmaz.

## Kabul

- NET-01 · Sahte HTTP işleyicisiyle dört kanal kombinasyonu, geçersiz anahtar, limit bitti, ağ kesildi, hatalı görüntü ve iptal. Son bir istek hakkına iki eşzamanlı talepte en fazla biri gönderilir.
- NET-02 · Modellerin bulunmadığı temiz Windows kurulumunda açık yetki ve sınırlı bütçeyle bir gerçek diyalog ve yeni görsel. Kesinti halinde yerel oyun olguları bozulmaz.
- NET-03 · Yerel seçimde ve çevrim içi bağlantı kesildikten sonra sıfır ücretli çağrı. Deneme anahtarı sağlanmadıysa canlı test “engelli” kalır.

Sağlayıcı başvuruları · [Metin](https://openrouter.ai/docs/api/api-reference/chat/send-chat-completion-request) · [Görsel](https://openrouter.ai/docs/guides/overview/multimodal/image-generation) · [Hesap bağlantısı](https://openrouter.ai/docs/guides/overview/auth/oauth)

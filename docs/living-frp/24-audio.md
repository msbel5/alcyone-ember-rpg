# FRP-24 · Ses dünyası, müzik, NPC konuşması ve erişilebilirlik

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-09, FRP-11, FRP-17, FRP-21  
Kodda başlangıç noktaları · SpeechDirector, SpeechPlaybackHost, AmbientVoiceDirector, NpcVoiceSignatureService, WindowsSpeechService, RuntimeAudioDirector

## Duyusal tasarım

Oyuncu gözünü ekrandan ayırmadan hanın yakınlığını, yaklaşan tehlikeyi ve konuşanın yönünü anlayabilmeli. Okuma ve işitme tercihleri oynanabilen içeriği değiştirmemeli.

## Davranış

- Müzik, ortam, efekt ve konuşma için ayrı seviyeler. Ayar önyargısız biçimde kayıttan bağımsız tutulur. Menü, açık alan, iç mekân, mahzen, savaş ve dönüş geçişleri sahne yeniden yüklenirken üst üste binmez.
- Bir NPC'nin ses imzası aktör ve dünya kimliğiyle sabittir. Dil, ses rengi, hız ve perde aynı kişinin sonraki konuşmasında korunur. NPC konuşması konumsal, DM anlatımı ortalanmış. Oyuncunun yazdığı özel metni otomatik seslendirme.
- Akışlı metinde yalnız tamamlanmış cümleleri bir kez sıraya koy. Kısmi cevap ve final bir cümleyi iki kez okutmaz. Geçersiz veya iç veri içeren cümleler sese ulaşmaz. Konuşmacı değişimi ve yükleme eski kuyruğu temizler.
- Öncelik oyuncunun konuşması, sonra önemli DM anlatımı, sonra ortam konuşmaları. Dövüş uyarısını boğma. Ekran dışı haberler kişiye özel sırları duyurmaz.
- Yerel ses bileşeni veya paketi yoksa altyazı çalışır. Mevcut sistem sesi destekleniyorsa kullanıcı seçebilir. Ses yokluğu yeni oyunu engellemez. Ek bir bulut ses servisi varsayma.

## Kabul

- AUDIO-01 · Aynı NPC'ye ikinci ziyaret ve kayıt yükleme. Ses imzası tutarlı, iki farklı NPC ayırt edilebilir.
- AUDIO-02 · Yanıt ortasında ESC, başka NPC, yakın savaş ve sahne geçişi. Eski ses, çakışan müzik ve iki kez okunan cümle yok.
- AUDIO-03 · Tüm sesler kapalıyken tuzak, hasar, konuşma ve final metin veya görsel işaretlerle anlaşılır.

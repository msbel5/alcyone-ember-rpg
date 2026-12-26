# FRP-44 · Forge sesleri, konuşan kişiler ve dünyada duyulan oyuncu

[İnceleme](REVIEW-04.md) · [Maliyet](FORGE-04.md) · [DM ve eylem](40-watch-and-dm.md) · [Yerel sağlayıcı](21-ai-runtime.md)

## Hedef deneyim

Gece hanın önündeyim. Mikrofon tuşuna basıp “Is the watch still taking volunteers?” diyorum. Bekçi önümde, içeride bir hancı var. Bekçi sorumu işitip cevaplıyor. Hancı kapı kapalıysa yalnızca dışarıda ses duyabilir. Kapı açılıp adını yüksek sesle söylediğimde o da bakabilir. DM'e masa dışında sorduğum soru kasabada duyulmaz. Yazıyla oynamaya devam edebilirim.

## 44A · Ortam sesleri ve konuşma

- İlk nesne ahşap kapı. Forge ses yolu kısa mandal, menteşe ve kapanış katmanları üretir. İlk yöntem yerel mekanik ses sentezi. Darbe, sürtünme ve gürültü zarfı kapının hızına ve malzemesine bağlı. Önceki telli çalgı benzeri tonu geri getirme. Müzik ve hazır oyun sesleri bu üretime dahil değil. Satın alma veya kaynak indirme yok.
- Aynı olaydan tek ses. Çalma, açma, zorlayıp başarısız olma ve kırma birbirinden ayrılır. Oyuncu duymasa bile yakın NPC'nin işitebildiği gürültü kuralı çalışabilir. Dinleyici sayısı kadar aynı klibi çalma. Ses kapalıysa altyazı ve olay ipucu kalır. Kapı yakınındaki ilgisiz NPC geçişlerinin gürültü sınırını koru.
- SpeechDirector, PiperSpeechSynth, SpeechPlaybackHost, WindowsSpeechService, VoiceCast, NpcVoiceSignatureService ve NpcLocalVoice mevcut akışını ölç. Paralel bir ses sistemi kurma. Kimlik başına güvenli ve kararlı ses profili, dil, konuşma hızı ve vurgu sakla. Kişi veya ünlü sesini izinsiz taklit etme.
- Önce doğrulanmış konuşma yazısı görünür. TTS yalnız son kabul edilen metni seslendirebilir. Modelin reddedilen devamı, kapalı bilgiler veya kayıt dökümü seslendirilmez. NPC konuşması baş konumundan, masa DM'i ayrı kanaldan gelir. Konuşma kesildiğinde kuyruk ve geç ses temizlenir. Aynı kişiye iki üst üste replik çalma. Ana görevde TTS beklemek gerekmez.
- Gelecekte yerel etki modeli desteklenirse çevrimdışı kısa klip üretimi ve önbellek tercih edilir. Onaylanan dosyanın üretim kaynağı ve dağıtım hakkı tutulur. Bir ses modeli oyuna eklenmeden de temel oynanış çalışır.

## 44B · Mikrofon → metin

1. İlk açılışta mikrofon kapalı. İsteğe bağlı etkinleştirme, işletim sistemi izni, cihaz seçimi ve bas-konuş. Görünen kayıt işareti, iptal ve ayrı ses ayarları. Tuş atanabilir. Odak kaybı, ana menü, cihaz ayrılması veya izin iptalinde kaydı hemen durdur. Varsayılan sürekli dinleme yok.
2. Tek kişilik yerel konuşma. Ham kayıt kısa süreli bellekte tutulur, çözümlenince bırakılır. Kayıt dosyası, tanılama, analitik, git ve günlüklerde ham ses veya tam döküm yok. Model seçimi çevrimdışı kalır. Uzaktan tanıma veya konuşma hizmeti yalnız ayrı bir açık onay ve kapsam kararıyla. Çevrim içi metin seçimi ses paylaşımı izni vermez.
3. İlk hedef İngilizce. Yerel model için kısa konuşmayı CPU'da ölç. Birinci örnek whisper.cpp uyumlu izinli tiny.en veya base.en paketi. Türkçe ve diğer diller için çok dilli model ile dil desteği ayrı ölçülür. İngilizceye özel modelin Türkçe çalıştığını varsayma.
4. Ortam gürültüsü, yutulan kelime, iki yakın hedef, belirsiz miktar ve yanlış anlaşılan olumsuzlukta düzeltilebilir önizleme. Kullanıcı iptal edebilir. NPC cevabı veya oyun sesinin mikrofona geri dönmesi yeni komut başlatamaz. Sesli yanıt ve mikrofon arasında yankı önlemi gerekir.
5. DM'e özel sor, dünyada söyle, eylem öner girişleri ayrı ve görünür. Aynı cümle “I pay for three nights” bir alıntı, soru veya yüksek sesle söylenen teklif olabilir. Para ödeme, saldırı, suç, yemin, eşya verme ve uzun zaman atlama için doğrulanmış hedef, bedel, metin ve ayrı onay gerekir. Ses tanıma tek başına dünyayı değiştirmez. Oyuncunun onayladığı konuşma için oyun içinde bir kez konuşma olayı oluşur.

## 44C · Dünyada kim duyar?

- Konuşmanın çıktığı anda kaynak pozisyonu, oda, kat, açık pencere/kapı, duvar, mesafe, çevresel gürültü ve dinleyicinin durumu kullanılır. Ses düzeyi oyun içi fısıltı, normal veya seslenme kipidir. Mikrofon kazancını menzil veya sosyal güç hesabına doğrudan bağlama.
- Dinleyici sonuçları ayrı tutulur. Hiç duymadı, konuşma sesi duydu, birkaç kelime seçti, metni anladı ve konuşanı tanıdı. Sesi işitmek kişiyi görmüş olmak değildir. Kapının arkasındaki kişi, anlamadığı cümleyi veya kimliği başkasına aktaramaz. Görüş ve ses kanıtı mevcut tanık kurallarıyla birleşir.
- Tek konuşma tek olay kimliği taşır. İlk hedef yanıt önceliği alır. En ilgili bir yan dinleyici tepki verebilir. Kalanlar kural tabanlı bakış, uzaklaşma veya uygun kişisel anı alır. Her NPC başına ayrı model çağrısı yok. Tepki tekrar oyuncu girişi üretemez. Konuşmanın üzerinden zaman geçtiğinde eski cevap başka odadan veya ölü karakterden gelmez.
- Dünya belleğinde izinli kısa olay olgusu kalır. Özel DM cümlesi, mikrofon kaydı ve hassas metin kamusal söylentiye dönüşmez. Ses seviyesi sıfır veya mikrofon kapalıyken yazıyla “Say” aynı işitme kuralını çalıştırır.

## Kabul

| ID | Deneme |
|---|---|
| VOICE-01 | Kapı klibi olayla eşzamanlı, tekrar girişte çift ses yok. İnsan dinlemesi ve kaynak doğrulaması tamamlanmadan ses onayı açık |
| VOICE-02 | İki NPC ve DM, sahne değişimi, ses kapatma, eski kayıt ve kesme. Aynı NPC aynı ses, yalnız kabul edilmiş son metin, kayıp veya sözü kesilmiş kişi konuşmuyor |
| VOICE-03 | İzin yok, tuş bırakma, iptal, odak kaybı, cihaz kaybı ve çevrimdışı başlatma. Hiçbirinde kendiliğinden kayıt veya ağ çıkışı yok. Metin yolu çalışıyor |
| VOICE-04 | Yetkili, özgün 30 İngilizce örnek. Hedef, miktar, olumsuzluk ve isimler ayrı ölçülür. İlk prototip hedefi sessiz ortamda 27/30 doğru niyet ve kısa komutta p95 ≤2 s yerel çözüm. Yanlış riskli uygulama sıfır. Aksan ve gürültü sonuçları ayrıca raporlanır |
| HEAR-01 | Aynı cümle fısıltı ve yüksek sesle, kapı açık/kapalı, alt/üst kat ve sokakta üç kişiye. Anlaşılan bilgi katmanları farklı, özel DM sorusu sıfır dünya tepkisi |
| HEAR-02 | 20 yakın NPC ve bir konuşma. En fazla iki öncelikli metin üretimi, sıfır tekrarlı ceza, sıra dolunca güvenli yanıt. Görüntü üretimi beklerken savaş ve konuşma menüsü çalışır |

İlk turda ses olayını ve yazılı “Say” yolunu mikrofon olmadan test et. Gerçek mikrofon denemesi oyuncunun o oturumda bilerek başlattığı ayrı bir aşamadır.

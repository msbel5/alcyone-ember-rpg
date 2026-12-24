# FRP-09 · NPC kimliği, kişisel hafıza ve konuşma

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-03, FRP-04, FRP-06, FRP-07  
Kodda başlangıç noktaları · DomainSimulationAdapter.Dialog.*, NpcMemoryStore, InteractionEvent, NpcMemoryLlmEnvelope, NpcVoiceSignatureService, DialogView

## Her karakterin bildiği dünya

Bir NPC kendi hayatı üzerinden konuşur. Ad, rol, taraf, amaç, günlük kaygı, konuşma tarzı, güven, eski ilişki ve görsel kimlik aynı aktöre bağlıdır. Oyuncunun özel cevapları sadece ilgili ilişkiye dönüşmüşse bilinir.

## Konuşma akışı

- E ile görülen ActorId doğrulanır. Aynı adı taşıyan iki aktör farklıdır. Worldgen NpcId ve runtime ActorId dönüşümü tek noktada yapılır. Adla hafıza arama yalnız eski kayıt onarımında ve tekil eşleşmede.
- Bir konuşma açılışı, bir selam ve bir istek. İlk selam karakterin meşguliyetini veya kaygısını taşır. İkinci karşılaşmada son anlamlı ortak olaya doğal gönderme yapılır. Her seferinde ad ve meslek tekrarlanmaz.
- Bağlam sırası kimlik ve konuşma amacı → güncel gözlem → oyuncuyla ilgili doğrulanmış eski olay → kaynağı belli duyum → son birkaç replik. En fazla sekiz ilgili anı; sırf son yazıldığı için eski model cevabı gerçeğin önüne geçmez.
- Serbest metin, hazır konular, ticaret, yoldaşlık ve hikâye seçimleri aynı hedefte birleşir. Soruyu sormak ve eylemi yapmak ayrılır. Başarı veya ret öncelikle mekanik sonuçtan gelir.
- Ham olay etiketi, dahili kimlik, talimat, JSON ve gün işaretçisi gösterilmez. Akış sırasında da aynı kural geçerli. Model çıktısı geçersizse karaktere ve duruma uygun kısa yerel cümle kullan. Üretilen replik ancak gösterildikten sonra söylenmiş kabul edilir.
- Her oturum ve istek ayrı seriyle izlenir. Gecikmiş A yanıtı B'nin yüzüne, yeni konuya veya kapanmış pencereye yazılamaz. İptal yükleme göstergesini temizler. Başarılı eylem cevabını eski selam ezemez.

## Kabul

- NPC-01 · Nera ile bir haber paylaş, ayrıl, geri dön ve yükle. Söylenen olaya dayalı ikinci selam duyulur. “day 1: npc_said” ve ham hafıza yok.
- NPC-02 · Aynı isimli iki kişiyle konuş. B'nin öğrenmediği bilgi A'nın bağlamından sızmaz. Bilmediği soruya belirsizliği açıkça söyler.
- NPC-03 · Yanıt sürerken üç konu değiştir, konuşmayı kapat. Eski yanıt, sonsuz bekleme ve ikinci ücretli çağrı tekrarı yok.

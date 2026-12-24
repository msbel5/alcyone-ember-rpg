# FRP-29 · Konuşma sürekliliği ve bilgenin yemini

[İnceleme](REVIEW-02.md) · [FRP-09](09-npc.md) · [FRP-11](11-dm.md) · [FRP-14](14-story.md) · OWN-03/04/05 · NPC-01 ve NPC-02 yeniden açık

## Oyuncu deneyimi

Bilge “yemini sor” dediğinde kendi cümlemle sorabilirim. Bedelini öğrenmek, söz vermek ve mührün önünde sözü tutmak üç ayrı karardır. NPC aynı hikâyeyi anlatırken sesini ve doğrulanmış bilgiyi korur. Yoldaşla başka yere gittiğimde daha önce konuştuklarımızı hatırlar.

## Önceki kırılma

- [Konuşma kaydı](../../Reports/living-frp/C/olcumler-konusma.txt) · Konular tüketildikten sonra baştan geliyor. Kasabadan mahzene taşınan old_tunnels artık tanımlı olmadığı halde görüntüleniyor. missing_three için aynı durum bir risk, ayrıca tekrar üret.
- [Model kaydı](../../Reports/living-frp/C/olcumler-yemin.txt) · Model oyuncunun söylemediği sözleri geçmiş gerçek gibi anlatıyor. Hatalı cümle tekrar hafızaya girerse sonraki replikler aynı yanlışı büyütüyor.
- Dialog.Source içindeki GetTopics, SelectTopic ve Hear ile Dialog.Topics, PersonalStory.AppendStoryTopics/TryHandleStoryTopic ve InGameUiController etiket çözümünü birlikte izle. Mevcut hazır yemin cümlesi ve yazılı istek farklı yollara gidiyor.

## A. Konu ve hafıza

1. Her seçenek için kalıcı konu kimliği, okunur etiket, uygunluk koşulu, yeni bilgi sürümü, son sorulan sürüm ve tür kullan. Türler bilgi, tekrar sorulabilir haber ve tek seferlik eylem. String etiketi kural kimliği olarak kaydetme. Eski kayıtların tanınan konu adlarını mevcut kimliklere eşle.
2. Her konuşma açılışı, görev değişimi, yer değişimi ve yeni bilgi sonrasında aktif konuları o anki aktör, yer, rol, görev ve bilinen gerçeklerden türet. Kalıcı anı ile anlık menü listesini ayır. İlk kez görülen sorular normal, sorulmuş olanlar soluk ve bir işaretle belirtilmiş ama tıklanabilir. Yeni kanıt geldiğinde ilgili soru yeniden vurgulanır.
3. Yeni bilgi gerçekten bir bağlantı açtıysa en fazla iki ilgili soru ekle. Örnek “Kervanı kim gördü?” → “Bakır levhayı kim okuyabilir?” → “Nöbet ne kadar sürer?”. Aynı bağı tekrar ekleme. Modelsiz oyunda da kurallı bağlantılar çalışır. AI yalnız geçerli, konuşanın bildiği önerileri ifade eder.
4. Tüm soruları tüketmek geçmişi sıfırlamaz. Geçersiz konuyu listeden çıkar. Ham ID'yi yedek etiket olarak gösterme. Eski click geldiğinde eylem uygulamadan listeyi yenile. Çok sayıda soru için kaydırma ve klavyeyle seçim korunur.

## B. Bilge ve görev konuşması

Hazır seçim ve serbest metin aynı doğrulanmış niyete yöneltilir. Önce muhatap, ulaşılabilirlik, görev aşaması ve olumsuzlama kontrolü, sonra hikâye niyeti, sonra genel sohbet. Salt “oath” kelimesi veya model çıktısı mekanik tetikleyici olamaz.

| Girdi | Doğru karşılık | Dünya etkisi |
|---|---|---|
| Tell me about oath. / What will I owe? | Bilge bildiği koşulu, kan dökmeden çözümü, dönen kişi başına bir gece nöbeti ve mühür adımını açıklar | Hiçbiri |
| Teach me the oath. / How do I swear it? | Uygunsa bedel ve açık onay seçeneği. Erken ise bilinen eksik ipucu | Henüz teklif kabul edilmez |
| Listeden yemin isteği | Aynı onay ekranı | Henüz teklif kabul edilmez |
| I don't want to swear. / Back / Esc | Reddet veya kapat | Savaş yolu korunur |
| Confirm oath | Güncel önkoşulları tekrar denetle, reddedilirse gerekçeyi göster | TryOfferPact bir kez başarılıysa ilgili durumu uygula |
| Kabulden sonra yeniden sor | Kalan eylemi açıkla | Zar, ödül veya yeni söz yok |
| Yanlış kişi ya da erken aşama | Yalnız öğrenilmiş ipucu veya “bilmiyorum” | Gizli çözüm sızmaz |

Onay ile kapıdaki TryKeepPact ayrı kalır. Eski kayıt yükleme, geç gelen cevap veya kapanmış ekran bir onayı canlandıramaz. Uygunluğu kaybolmuş bir teklifte Warden'ı kaldırma. Taahhüt edilen gece sayısı görev günlüğü ve gerçek borç hesabıyla birebir eşleşir.

## C. Üretken yanıt güvencesi

Kritik bilgiyi mevcut oyun kuralından çıkar. Bilge durumu, yer ve yön, sayılar, borç, kişi ve oyuncunun neyi kabul ettiği modele bırakılmaz. Bu kısmı hemen göster. Model ayrı kısa karakter repliği ekleyebilir. Üretilen cümle temel bilgiyi kaybettirirse, oyuncunun ağzından konuşursa, doğrulanmamış söz veya ilerleme bildirirse at. Görülmemiş veya reddedilmiş yanıtı hafızaya yazma. Hatalı eski sohbet özeti kayıtlı görev olgusunu geçersiz kılamaz.

## Kabul

- TALK-01 · Aynı kişiyle kasaba → parti → mahzen → kayıt → yükleme → dönüş. Her aşamada tüm görünen seçenekler okunur, çalışır ve bağlama uygundur. Ham kimlik sıfır.
- TALK-02 · Tüm soruları iki kez dolaş. İlk cevaplardan sonra geçmiş işaretleri kalır. Yeni kanıt yalnız ilgili konuyu vurgular. Yeniden sormak eylemi tekrarlamaz.
- TALK-03 · Tablodaki cümleleri ve farklı büyük/küçük harf, noktalama ve “I was told to swear” varyantlarını dene. Bilgi sorusu veya iptalden sonra Act, OfferedPact, KeptPact, Warden, RNG ve ödüller değişmez.
- TALK-04 · Modelsiz, yanıltıcı sahte yanıtlı ve gerçek yerel modelle aynı kayıt. Bilge altı soruda geçmişte verilmemiş yemini uydurmaz. Mahzen adı/yönü ve bedel kaybolmaz. Gerçek uzak testi sadece yetkilendirilmişse raporla.
- TALK-05 · Hazır seçim ve klavyeden iki ayrı baştan sona rota. Yemin rotasında anahtar alınmasın. Çift Enter, NPC değişimi, iptal, yükleme ve tekrar konuşma dahil en fazla tek taahhüt. Savaş sonu gerilemesin.

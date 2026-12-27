# FRP-52 · Klavye, dünya tarihi ve kesintisiz konuşma

[Devir](CODEX-HANDOFF-06.md) · [Dünya](04-worldgen.md) · [İşitme](44-voice-and-hearing.md) · [Kabul](53-proof-and-performance.md)

## 52A · Menü ve klavye

CharacterCreationController'da her sayfanın düğmesi ve klavye eylemi tek doğrulama yolundan geçer. Esc bir önceki sayfaya, ilk sayfadan ana menüye döner. Açık alt pencere varsa önce onu kapatır. Enter geçerli seçimi uygular veya ilerler. Metin düzenleme, IME adayı, kaydırma, başka odaklı düğme ve tuş tekrarı ikinci eylem doğurmaz. Tab ve Shift+Tab sırası görsel sırayla aynı. Ok tuşları seçimi değiştirir, odak görünür ve kaydırma odaktaki öğeyi gösterir.

On cevap, ad, sınıf, yönelim, beş beceri, zarlar ve dünya tohumu geri dönünce korunur. Önceki cevabın değiştirilmesi türetilen sonucu geçersiz kılıyorsa gerekçeyi göster ve kullanıcı seçimini sessizce silme. Dünya hazır olmadan Begin yalnız bir geçiş başlatır. Skip Reveal anlatımı atlar. Geri dönme, yeniden oluşturma veya başka oyuna geçme sırasında geç gelen eski iş yeni oyunun tarihini yazamaz. Kısa ve büyük oyunda yalnız klavyeyle ilerleme zorunlu.

## 52B · Sonradan okunabilen geçmiş

- Günlük içinde İngilizce “World History” bölümü. Oyuncunun atladığı anlatıyı baştan okuyabileceği belirgin bir giriş. Tarih, yer, taraf ve uygun bağlantı, mevcut bilinen kişisel bağ ile birlikte görünür. İlk açılışta başlangıç kasabasına dönük kısa özet. Dönem ve yer filtreleri, klavyeyle sayfalama, geri dönünce aynı satır.
- WorldGenesisMapper ve WorldgenEventProjector ile gösterilen sürümün kaynağını izle. Kabul edilmiş metnin veya sürümlü olay kimlikleri ile aynı metni üreten verinin yalnız bir kopyası olsun. Yeni bir tarih üretme, yeniden model çağırma veya soru cevaplarını doğrudan gösterme. Aynı seed, farklı seçim veya üretim sürümü kaynaklı kayıtları karıştırma.
- Kamusal tarih, tanığın bildiği olaylar, gizli amaç ve henüz keşfedilmemiş macera ayrıdır. Önceki çağlar oyun gününden ileri tarihe düşmemeli. Kaynağı olmayan eski oyunda doğrulanabilir kısımları ve açık eksik bilgi durumunu göster. Listeyi tek karede binlerce nesneye dönüştürme.
- Harita bağlantısı oyuncunun bildiği yerde odak açar. Otomatik yolculuk veya eylem yok. Aynı dünya iki kez açıldığında başlıklar ve sıralama kararlı. Evvelce gösterilen bilinmeyen gerçekleri filtre gevşeterek sızdırma.

## 52C · X, mikrofon ve yazı

Bugünkü X düzeltmesini koru. MicButton.KeepItsLetterOut gelen karakteri sayıyor, HoldKey imleçten geriye siliyor. Alan doluysa eklenmemiş bir X veya seçimin üzerine yazılmış harf taslağı bozabilir. VoiceInput süre bitiminde tuş hâlâ basılı olabilir. Bunlar doğrulanacak sınır durumları.

- Say, NPC ve DM sayfalarında basış öncesi metin, seçim ve imleci koru. Kısa X normal harf, uzun X yalnız geçici dinleme. Ctrl+X normal kesme, yeniden atanmış tuş ve yazım yöntemi desteği korunur. Metin zaten doluysa gerçek karakter silinmez. Seçili metin, Türkçe karakter ve iki kod birimli karakter bozulmaz. İptal taslağı aynen getirir.
- Süreyi aşınca gerçek kayıt mutlaka durur. Tuş bırakılana dek yinelenen X yazılmasın, kayıt tekrar açılmasın. Kesilen sözü tekrar etme. Yeni geçerli replik yalnız tuş bırakıldıktan sonra aynı konuşma hâlâ açıksa bir kez oynar. Odak kaybı, kapatma, yükleme veya NPC değişimi eski oturumu iptal eder. Piper, Windows sesi ve DM aynı SpeechDirector.GiveWay yolundan geçer.
- Mikrofon başlangıçta kapalı, İngilizce girdi yeterli. Algılanan metin oyuncunun açık onayından önce söylenmez. Ses kapalıysa yazıyla aynı yol kullanılabilir. Ses örneğini, dökümü veya aygıt adını günlüğe alma. Gerçek mikrofonu kullanıcı kendisi bilerek başlatır. Hazır örnekle test ayrı raporlanır.

## 52D · Dinlenme

İkinci gece için yeni ve bilinçli onay geçerli. Basılı E, Enter tekrarı, geçişte çift tıklama veya eski onay penceresi ikinci gece satın alamaz. Teklif oda, gün, kaç gece, toplam ücret, kalan bakiye ve uyanma saatini gösterir. Her onay bir kez tüketilir. Yeni güne geçince kontrol geri gelir, tekrar işlem için tuş bırakılmış olmalı. Bekleme, han, ev yatağı ve nöbet birbirinin ücretini veya borcunu otomatik değiştirmez.

## Kabul

- UI6-01 · İki modda klavyeyle bütün sayfalar, bir geri dönüş, eksik seçim, hızlı çift Enter, Skip Reveal ve yükleme sırasında geri dönüş. Bir karakter ve bir dünya. Fare aynı sonucu verir.
- UI6-02 · Aynı seçimlerle atlanan ve okunan tarih, soğuk yükleme ve farklı bir dünya. Sıra, doğru yerler, filtreler, bilinen gerçekler ve sır sınırı birebir. 1280×720 ve 1920×1080'de kesilme yok.
- UI6-03 · Boş, dolu, seçili, ortada imleç, Ctrl+X, X kısa/uzun, süre sonu ve odak kaybı. Üç sayfa, düğme ve klavye, konuşma esnasında yeni cevap. Metin kaybı, erken yankı, çift gönderim sıfır.
- UI6-04 · E'yi basılı tut, bırak, tekrar aynı odada kalmayı ayrıca onayla, sonra iptal et. İlkinde bir gece ve bir ücret, yeni onaydan sonra toplam iki. Eski kaydı açınca bir daha kesinti yok.
- UI6-05 · SoundTests.AVoice_EndsWithTheTalk_WithTheDanger_AndWithTheScene için konuşan kişinin görünümü kapandığında 1,5 saniye boyunca konuşma ve kuyruk boş. Birinci ve ikinci selam, geç hazırlanan ses, konuşmacı yok olunca, tehlike, sahne değişimi ve yükleme sonrası yeniden konuşma. Sıcak/soğuk ses önbelleği ve yük altında en az üçer tekrar. Hata anında oturum, anonim konuşmacı, kuyruk sayısı, çalan kaynak, sahne ve iptal nedenini ayır. Kuyruk boşalmadan kişi yeniden göründü mü, gerçekten ses oynadı mı, yoksa yalnız bekleyen bir satır mı vardı ölç. Testi susturacak uzun bekleme veya yalancı sessizlik ekleme.

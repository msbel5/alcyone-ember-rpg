# FRP-40 · Fener, nöbet ve DM'in doğru anlatımı

[İnceleme](REVIEW-04.md) · [Eşya kimliği](39-item-identity.md) · [DM](11-dm.md) · [Konuşma](29-dialogue-and-oath.md) · OWN-22

## Homecoming sonu

Yemin temiz bir başlangıç için gerçek bir bedel doğurur. Her kurtarılan kişi bir gece. Savaş sonucunda sahte bir borç doğmaz. Kardeş feneri uzattığında eşya gerçekten var olur. Oyuncu bir sonraki adımı bulmak için günün belirli saatinde doğaçlama bir cümle tahmin etmek zorunda kalmaz.

- Homecoming.TryReturn sonuç işlemi içinde kalıcı ödül kimliği ile tek fener aktar. Çanta doluysa aileye veya girişte erişilebilir emanet noktasına bırak, konumu açıkça söyle. Teslim edilmediyse “çantanda” ve “verdi” denmez. Eşya kimliği FRP-39'dan gelir.
- Fenerin sahibi, taşıyanı, yeri, elde oluşu, yanma durumu, yakıt kullanılıyorsa miktarı ve teslim kaydı saklanır. Al, kuşan, yak, söndür, bırak ve geri al. Çanta, eldeki model, aydınlatma ve NPC'nin görebildiği durum birbirine uyar. Yükleme sırasında ikinci fener veya ikinci borç yok.
- Eski yeminli v5 kayıtlarında gerçekten verilmemiş fener için bir defalık teslim hakkı oluştur. Bitmiş borcu diriltme. Daha önce alınmış ve elden çıkarılmış feneri tekrar basma. Oyuncu feneri kaybetmişse ödünç alma veya gerçek fiyatla edinme yolu açık kalır.
- Günlükte kalan gece, nöbet yeri, etkin bekçinin adı, başlama aralığı, sonraki uygun zaman ve seçeneklerin sonuçları görünür. Gündüz ve gece borç hakkında konuşulabilir. İlk uygulamada mevcut 18.00–02.00 kuralını göster. Homecoming.IsWatchHour tek kaynaktır. 18.00 dahil, 02.00 hariç. Gece yarısından sonraki vardiya bir önceki akşamın kimliğini kullanır.

## Üç seçenek

| Seçim | Kurallar ve bedel |
|---|---|
| Fenerle devriye | Etkin bekçiden devral, ışıkla ulaşılabilir en az iki kontrol noktasını dolaş, karşılaştığın duruma tepki ver, nöbeti teslim et. Çatışma zorunlu değil. Harita amacı ve geri dönüşü gösterir. Tamamlanan vardiya bir gece düşürür |
| Hızlı nöbet | Aynı vardiya kuralları ve zaman etkileri. Sabah ve olası kesintiler önceden gösterilir. Kritik karşılaşmada durur. Vardiya biterse tek gece düşer. Otomatik olarak sonraki iki geceyi tüketmez |
| Bedel öde | Kalanın bir kısmını veya tamamını öde. Yüksek ama gerçek yerel ekonomiye bağlı tarife. Öneri olarak bir gecelik bedeli yerel günlük nöbet ücretinin üç katından başlatıp oyun testinde ayarla. Tutar, karşılayan kişi ve sosyal sonuç son onaydan önce görünür. Fiziksel görevi yapan ile bedel ödeyen kişinin anısı ayrıdır |

Para bekçiye yasal tahsilat olarak geçer. Rüşvet veya ceza defterine düşmez. Aynı işlem kimliği için borç, kasa ve anı yalnız bir kez değişir. Yetersiz altın, artık borç olmaması, yanlış yer, değişmiş fiyat, iptal ve eşzamanlı işlem açıklanır. Onay yoksa değişim yok. Kısmen ödenmiş gecenin yerine devriye yapılabilir. Başlamış aynı vardiya için çift mahsup yok.

Bir bekçi vardiyayı devralırken diğeri uyuyabilir. Mevcut uyku programını bütün köyde kapatma. Nöbetçi yolda, ölmüş, düşman veya hastaysa karakoldaki geçerli vekile yönlendir. Gündüz sorulan “I am here for my night watch” bir sonraki devri ve bekleme seçeneğini açıklar. Oyuncu görev sırasında kaydeder, uzaklaşır, uyur veya yaralanırsa aynı vardiya sonucu geri gelir. Tamamlanmayan görev kendiliğinden silinmez.

## DM ve doğal dil

StorySpeech, PersonalStory, DeedWords, PlayerActionRules ve Fate içinden önce yetkili ve gözlenebilir durumu çıkar. Serbest metin, seçenek, E ve ileride konuşma aynı komutu önerir. Sonucun kaynağı oyun kuralı. Model niyeti veya üslubu önerebilir. Eşya konumu, ödeme, zaman atlaması, görev tamamlama ve ışık yakma yalnız gerçek sonuçla anlatılır.

- Bağlamda borç varsa “pay for 3 night watch” ve “how do I pay my debt?” öğrenme yemini sayılmaz. Teklif ile tahsilat ayrıdır. “I will not pay” ret. “Did I pay?” bilgi sorgusu. Borcu olmayan karakter için bedel veya yemin üretilmez.
- “Give me the lantern” mevcut erişim yolunu gösterir. “I take the lantern” erişilebiliyorsa alır. “I light the lantern”, “light the lantern” ve “lighting the lantern” aynı hedefe yönlenir. Niyet belirsizse onay istenir. Yoksa yakıldığı söylenemez. “Where is the lantern?” yalnız oyuncunun bildiği gerçek veya son bilinen yeri söyler.
- “Wait three days”, “I wait three days”, “wait until dusk” ile T aynı zaman sistemini kullanır. Süre ve risk önizlemesi, açık onay, iptal, olayda durma ve sürdürme vardır. Üç gün 4320 oyun dakikasıdır. Başlangıç ile bitiş arasındaki doğal zaman ve kesinti ayrı ölçülür. Sıradan bekleme nöbet ödemesi değildir.
- “How do I keep my night watch?” sorusuna mevcut borç, nöbetçi, konum ve aralık gelir. Ölü veya görevden ayrılmış Warden'a gönderme. DmKnowledge.Supports sadece sayılar ve özel adlardan karar veremez. Kritik cevaplarda durumdan türetilen güvenilir metni göster. Serbest üslup ekinin yanlış eylem bildirmesini önleyemiyorsan bu kısımda model eki kullanma. Hatalı yanıtı seslendirme ve hafızaya yazma.

## Kabul

- WATCH-01 · Yeni yeminli son, eski üç/iki/sıfır borçlu kayıt, çanta dolu ve savaşlı son. Her birinde gerçek teslim, konum, ödül ve borç birebir. Üç tekrar yükleme.
- WATCH-02 · 11.50, 17.16, 18.00, 20.00, 22.00, 23.59, 00.01, 02.00 ve sonrasında bekçiye aynı soruları sor. Gündüz gerekçe, gece erişilebilir görevli, boş geçen gün için sıfır mahsup.
- WATCH-03 · İlk gece devriye, ikinci hızlı nöbet, sonuncu ödeme. İkinci oyunda tümünü öde. Para, tanık, anı, nöbetçinin tepkisi ve final günlük kaydı farklı. İptal, çift Enter, yetersiz bakiye ve kesinti güvenli.
- WATCH-04 · Tablodaki ve metindeki tüm komutları modelsiz, bilerek yanlış yanıt veren test sağlayıcısıyla ve yerel modelle dene. Eşya yok/var, alev açık/kapalı ve borç var/yok. Her yanıt ile gerçek durum birlikte kaydedilir. Sıfır hayali işlem.
- WATCH-05 · Ana menüden kısa maceraya gir, bilgeye yemin talebini yaz, Warden ile anlaşarak dön, gerçek feneri elde göster, üç geceyi kapat, soğuk yükle. Savaşlı son ve FRP-29 ret örnekleri gerilemez.

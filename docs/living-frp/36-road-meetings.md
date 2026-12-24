# FRP-36 · Yol üstünde dur, tanış, ticaret yap veya savaş

[İnceleme](REVIEW-03.md) · [Uygulama](ENGINEERING-03.md) · [FRP-30](30-overland-journey.md) · [FRP-34](34-goods-and-animals.md) · OWN-08

## Sahne

Bir ulak kanıyor. Oyuncu hızlı seçimle yardım edebilir, yanından geçebilir veya “Stop and meet them” diyebilir. Son seçenekle aynı dakikada yol kenarında durur. Ulağı görebilir, konuşabilir, yarasını sarabilir veya saldırabilir. Sonradan tanık haberi ulaştırırsa bir sonraki yerleşimde bunun sonucu görülür. Aynı kişi o sırada kendi evinde bulunamaz.

## 36A · Güvenilir yol saati

- Yol kurallarını değiştirmeden önce FRP-30 ve 31'in son sınır testlerini çalıştır. Yolun kalan süresi 29/30/31/59/60/61 dakika iken dur ve devam et. Çalışan bir etap ya pozitif süre tüketir ya da geçerli bir durum geçişi yapar. Eski kayıtta cevabı verilmiş sınır olayının çözümü ikinci kez ücret veya süre eklemez.
- Durduğu anda saati, konumu, grup üyelerini ve kararları değiştirmeden devam etmenin bekleyen olayı ertelemediğini, silmediğini veya başka kişiye çevirmediğini sınayarak göster. RoadEvents.Prepare her devamda tekrar çalıştığı için aynı koşulları koru. Gerçekten saat veya rota değişmişse yalnız geçerliliğini kaybeden gelecek olayları yeniden değerlendir. Devam eden karşılaşmayı tekrar seçme.
- Limanda bilet, tarife ve gemiye biniş ayrı durumlardır. JourneyRules.Board ve RoadNetwork.WaitFor güncel saat ve gerçek yolcu grubunu kullansın. Ödedikten sonra karada bekleyip gemiyi kaçıran oyuncu yeni kalkışı ve gerekçeyi görür. Aynı geçerli bilet için ikinci kez ücret yok. Grup değiştiyse fiyat farkını, iade veya ek ücreti onaylat. Ret halinde son geçerli izin, konum ve para korunur. Denizde yolcu taşımayan kara sahnesi açılmaz.
- ProvisionsFor ve JourneyRules.Dawn aynı aralıktaki şafakları saysın. Başlangıç hariç, varış dahil. 05.00'te 6 saatlik yolda bir, 07.00'de aynı sürede sıfır öğün/kişi. Tam 06.00, ilk gün, 24 saat, yol gecikmesi, kamp, açlık, grup üyesi ayrılması ve kayıt yükleme sınanır. Önizlemeyi gün sayısını aşağı yuvarlayarak hesaplama.

## 36B · Karşılaşmalar

| Mevcut veya yeni olay | Sahne ve olası eylemler |
|---|---|
| Yaralı ulak | Gerçek kişi, yaralanma, ilk yardım, erzak paylaşımı, haber, bırakma. Ölürse sonradan haber taşıyamaz |
| Yol başındaki ateş | Aynı haydutla konuş, pazarlık et, uzaklaş veya savaş. Haraç ödenmişse aynı talep tekrarlanmaz |
| Baskın su | Fiziksel risk, geçit, bekle, köprü veya geçmeyi dene. Kimse yoksa konuşma düğmesi de yok |
| Limandaki tanıdık | Gerçek tanışıklığa göre ortak geçmiş ve konuşma. Beklerken zaman tarife üzerinde ilerler |
| Gezgin satıcı | Tekil yolcu ve kendi kervan yükü. Al, sat, sor, reddet veya saldır. Şehrin ortak stoğuna ışınlanma yok |

- RoadEvents.Read, DomainSimulationAdapter.Road ve IsNearInOpenLand aynı olay oturumunu kullanır. Karşılaşma kimliği yolculuk, etap, olay ve kişiyle bağlantılı. Görüntü ile simülasyonun kişisi aynı. Durunca geçerli zeminde 20 metre içinde görünen, erişilebilir bir kişi olur. Yolda bir kopya NPC üretme. Yükleme aynı ilişki, mal, sağlık, konum ve kararlarla açılır.
- Hızlı seçenek ile fiziksel sahnedeki karşılığı aynı kuralı çağırır. Aynı yarayı iki kez ödüllendirme. İlk yardımcı seçenek kullanılmışsa sonraki konuşma sonucu bilir. Savaş veya konuşma modalı açıkken ilerleme, ikinci karşılaşma veya otomatik varış yok.
- Önerilen varsayımlar · Tarafsız ulak ve satıcıya saldırı suçtur. Kurban ve gerçekten görenler olayı kaydeder. Ölü kurban haber taşımaz. Tanıksız bir saldırı bütün ülkeye anında yayılmaz. Öz savunma eski kurallara uyar. Satıcı bir kervana bağlı gerçek gezgindir. Karşılaşma bitince sağ kalanlar uygun hedeflerine döner.
- Olay sayfası → yolda durak → etkileşim veya savaş → çözüm → devam, kamp veya rotadan ayrılma. Devamda kişi yoldan ayrılabilmeli. Etkin saldırgan veya bitmemiş zorunlu karar neden devam edilemediğini açıklar. Yürüyerek uzaklaşılmışsa yeni konumdan fiyat ve süre önizlemesi gerekir. Aynı duruma tekrar girilince yeniden zar yok.

## Kabul

- MEET-01 · Ulak ve liman tanıdığı için dur, yürü, E ile konuş, yardım et, kaydet ve soğuk aç. Sahnedeki kimlik ve olay bir kez. Saat yalnız gerçek eylem maliyeti kadar ilerler.
- MEET-02 · Gezgin satıcıdan bir alış ve bir satış, başarısız alış, yükleme ve ikinci şehirde aynı kişi. Transferler FRP-34 hesabıyla tutarlı. Canlı veya ölü ikinci gövde yok.
- MEET-03 · Tanıklı saldırı, tanıksız saldırı ve öz savunma. Hayatta kalan kişinin hafızası, şikâyeti, söylentinin varış süresi ve tek seferlik ganimet sınanır. Savaş bitmeden devam edilemez.
- MEET-04 · Şafak ve gemi örneklerinin her birinde harita tahmini, gerçek tüketim, tam ödeme ve varış saati karşılaştırılır. Onaydan önce bedel kesilmez. Cold load ve tekrarlanan tık sonuçları aynı.
- MEET-05 · Kişili olaylarda hızla geç, durup dön, durup yükle, kamp ve devam et. Değişmeyen koşullarda aynı sonuç. Otomatik süre toplamı ≤60 saniye. Seçim, yürüyüş ve savaş süresi ayrıca raporlanır. Eylemsiz yükleme ve model bekleyişleri süreye dahildir. Küçük maceranın komşu mahzenine bir günlük olaysız gidiş ve iki son korunur.

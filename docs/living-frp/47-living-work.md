# FRP-47 · Kasabanın ihtiyacından doğan ücretli işler

[İnceleme](REVIEW-06.md) · [Eşya](39-item-identity.md) · [Ana görev](38-reachable-quest.md) · [Doğrulama](53-proof-and-performance.md)

## Oyuncu deneyimi

Bir fırıncı, fareler ambarı boşalttığı için ekmek yetiştiremiyor. Oyuncu yakın bir köyden tahıl taşıyabilir veya elindeki malı teklif edebilir. Kabul etmeden önce kaç birim gerektiğini, kimin ödeyeceğini, yolu, masrafı, süreyi ve ödülü görür. Teslim edildiğinde ambar dolar. Ertesi sabah aynı açık yoksa aynı iş de yoktur. Dünya cevabı NPC konuşmasından önce hesaplar.

## 47A · Bugünkü ödül açıklarını önce kapat

- HandleContractWork bugün konuşulan kişiye gün sınırı koyuyor. AcceptGeneratedQuest ve WorldQuestGenerator.Generate başka bir iş veren seçebiliyor. Teklifte gerçek veren, teslim alan, ödeyen ve yararlanan kimliklerini belirle. Konuşmada bu kişinin yetkisini her kabul ve teslimde yeniden denetle. Vekil varsa adı ve yetkisi baştan belli olsun. İş sormak işi kabul etmek veya sıradaki eşyayı otomatik harcamak anlamına gelmez.
- TryTurnInGeneratedQuest avda hedef bulunamayınca ödeme yoluna düşüyor. RaiseTheWarden erken ölen Warden'ın yanındaki canlıları da kayıttan kaldırabiliyor. Bu iki koşulu ayrı test et ve sonra birlikte kur. Önce doğrudan kural testi, sonra gerçek teklif üreticisi. Tohum, iş veren, gün, hedef kimliği ve gerçek yol koşulu doğrulanmadan oyuncuda üretildi deme.
- Kabulden sonra ilgili hedefin bu yaşamına ait doğrulanmış sonuç gerekir. Aktörün yüklenmemesi, başka bölgeye taşınması, yeniden kurulması, ölmeden kaldırılması veya aynı sayıyla başka yaşamda belirmesi kanıt oluşturmaz. Başkası hedefi çözdüyse teklifin önceden açıklanmış ortaklık kuralını uygula. Aksi halde iptal ve gerekçe, ceza yok. Geçerli ölümden sonra ceset kaldırılmışsa hak düşmesin. Eski geçersiz iş günlükte kalıcı kilit bırakmasın.
- Standart reddetme, süresi dolma, iptal ve teslim birbirini dışlar. Aynı işten iki kez para, XP, itibar, ganimet veya ihtiyaç azalması doğmaz. Tüm şartları doğrulamadan çantadan, kasadan ve yoldaki yükten düşme. Her iş tek kalıcı kimlik taşır.

## 47B · Üç küçük gerçek kaynak

| Kaynak | Teklif koşulu ve hedef | Bittiğinde dünya |
|---|---|---|
| Ambar | Yerleşimin gerçek tüketimi ve mevcut stokla hesaplanan açık. Kaynakta taşınabilir, yasal mal ve karşılanabilir maliyet | Kabul edilen miktar envanterden depoya. Açık yeniden ölçülür. Envanter birimi ile ambar birimi dönüşümü bir yerde |
| Hasta | Gerçek canlı ve tedavi ihtiyacı. Şifacı, malzeme veya izinli beceriyle yardım. NPC'nin bildiği kadarı gösterilir | Tedavi mevcut kuralla çözülür. Zar başarısızsa ücretsiz yeniden atılmaz. Hasta kendi iyileşirse durum değişir |
| Kayıp hayvan | Kayıtlı hayvan, bilinen sahibi ve dönmediği doğrulanmış mera. Son görüldüğü yer tanığın erişebildiği bilgidir | Doğru hayvan canlı dönünce sahip doğrular. Ölüm, kaybolan iz veya başka hayvan ayrı sonuçtur. Görünüm kapansa da kimlik korunur |

Önce ambarı uçtan uca teslim et. Kalan ikisi kendi gerçek kaynaklarından üretilebildiğinde bağlansın. Eksik veri varsa hayali hastalık veya hedef uydurma. Aynı ihtiyaç için tek açık yükümlülük. Aktif işin durumunu menüyü açmayan oyuncu için de güncelle. Yerel sözleşmeler, hata gerekçeleri ve günlük İngilizce. Model yalnız tanımlanan teklifi kişiselleştirir.

## Fiyat, süre ve risk

- Kısa teslimde aynı yerleşim 0 yol günü. Dışarıda RoadNetwork.Plan ile gerçek kalkış, ulaşılabilir gidiş ve gerekiyorsa dönüş hesaplanır. Bir haftalık mevcut iş kapsamını açıkça koru. Son gün hareket, gemi bekleme ve teslim payını içersin. Ana görev için bu iş sınırını kullanma.
- İlk denge denemesi için ödül = malın doğrulanmış bedeli + zorunlu ücretler + taban emek + yol günü payı + önceden görünen tehlike primi. Tamsayılarla ve güvenli aralıkta hesapla. Önerilen ilk katsayılar 12 altın taban, ücretli yol gününe 4, risk düzeyi 0–3 için 0/6/14/24. Deney sonucuna göre ayarla. Gerekçeyi ekranda açabil. Günü bilerek uzatmak ödülü artırmaz.
- İş veren kasasında yeterli kaynak yoksa miktarı açıkça küçült veya teklif etme. Onayda karşılığı ayır. Tekrar yükleme, ölüm, başarısızlık, iptal, aradan gün geçmesi ve ikinci müşteri rezervi çoğaltmaz. Aynı ihtiyacı birden çok kişiye sorarak ödül üretilemez. Günlük sınır verenin kimliğine bağlı. Ücretsiz metin, düğme ve modellenmiş cevap aynı kuraldan geçer.

## Kabul

- JOB-01 · Geçerli ölüm, kabulden önce ölüm, kayıt dışı, kaldırılmış ve yeniden kurulmuş hedef. Son zindanı önce temizleyip bakırı okutma. Geçersiz ödül, XP ve itibar sıfır.
- JOB-02 · İki iş veren ve yanlış teslim alıcı. Günlük, konuşma, harita ve ödeme aynı kişileri gösterir. Önizleme, bekleme, iptal ve çift basış parasızdır.
- JOB-03 · Üç ihtiyaç birer gerçek dünya değişimiyle başlar ve biter. Aynı gün tekrar ve ertesi gün dünyada artık bulunmayan ihtiyaç için ikinci ödeme sıfır.
- JOB-04 · Eşit koşullarda 0/1/7 gün ve 0/3 risk, ücretli gemi, yetersiz kasa, 8 günlük teklif ve kesik yol. Uzak ve riskli işin net emeği daha değerli. Tüm ücret ve mal hareketleri dengede.
- JOB-05 · Kabul, yolda kesinti, teslimden önce ve sonra sıcak/soğuk kayıt dönüşü. Eski sözleşmenin koşulları geriye dönük ucuzlamaz. Test oyuncusunda tekliften ertesi günkü anıya kesintisiz bir rota.

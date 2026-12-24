# FRP-37 · Görüntü, oyun kuralları ve bellek güvenliği

[İnceleme](REVIEW-03.md) · [Uygulama](ENGINEERING-03.md) · [Önceki kabul matrisi](31-playtest.md) · TUR-02

Bu belgede tek başına uygulanacak ilk işler yanlış olumlu testlerin düzeltilmesi ve görsel üretimin bellek sınırıdır. Kalan maddeler FRP-32–36 ilerledikçe çalışır. Kullanıcıya gösterilen sonuç, kayıt ve simülasyon aynı anda kontrol edilir. Kodun yazılmış olması kabul değildir.

## 37A · Ekran belleği yetmezse oyun sürer

- Önce gerçek aygıt kaybının önceki teşhisini [teslim notundan](TESLIM-28-31.md) oku. 5,7 GB kullanım ve 3,2 GB anlık bütçe o koşuya ait ölçüm. Sabit eşik veya tüm cihazlarda tekrar edilmiş iddiası yapma.
- ForgeBootstrap, LocalPictureForge, GenerationManager ve mevcut model yaşam döngüsünü izle. Yerel görsel modeli açmadan ve yeni bir üretimi başlatmadan önce kullanılabilir bütçeyi, bellekte tutulan modeli, geçici çalışma payını ve sahnenin ihtiyacını birlikte denetle. Toplam kart belleği tek ölçüt olamaz. Aynı model iki kez yüklenmesin. Metin tarafı ayakta kalabilsin.
- Yetersiz veya güvenilir ölçülemeyen koşullarda pahalı işi ertele. Daha önce kaydedilmiş veya hakları uygun yerel geçici görünümü koru. Oyuncu isterse nedeni ve yeniden deneme yolunu görür. Aynı iş yığılmaz, her kare tekrar denenmez. Geç yanıt başka karakteri veya kaydı değiştiremez. Kullanıcı onayı olmadan buluta geçme.
- Sahne, kayıt veya kimlik değişince ilgili işi güvenle bırak. Model serbest bırakılırken son geçerli dosya korunur. İptal edilmiş çıktı önbelleğe tamamlanmış gibi yazılmaz. Hareket, konuşma, savaş, kayıt ve menü geçişi modelden bağımsız çalışır. Sürücünün süreci sonlandırabileceğini hesaba kat. Çökmeyi yakalamaya güvenme. Uygulamanın önleyebildiği riskleri ve gerçek donanım deneyini ayrı raporla.
- Önce sahte düşük bütçe, bütçe düşüşü, bilinmeyen bütçe, iptal, aynı işin iki isteği, yeniden deneme ve normal bellek testleri. Ardından tek oyun sürecinde kontrollü yerel model denemesi. Bilerek başka büyük model başlatıp kartı taşırma. Eşzamanlı Unity model testi çalıştırma.

## 37B · Önce kör noktaları test et

1. FiguresTests beklenen aktörleri ActorView.Shown listesinden çıkarmasın. Önce simülasyondan o anki yerleşim, yaşam, vardiya, yolculuk, görünür bölge ve yoldaş kurallarına göre kimlik kümesini al. Etkin görünüm, kimlik ve fiziksel konumları ayrı say. Birini gizlediğin, aynı kişiyi iki kez çizdiğin ve yanlış tarafta uyuttuğun üç küçük negatif test gerçekten düşsün. Ekranın dışında kalan meşru uzak bölgeyi ayrıca raporla.
2. TownWalkTests.TheHost_AnswersInTheRoom_NotFromTheDoor yalnız adı gizlemeyi sınayabilir. Buna ek olarak rahip, han ve ticaret için duvarın doğru tarafını ve eylemin gerçek sonucunu ölç. Dışarıda E ve serbest metni dene. İki yolda da para ve sağlık değişmemeli.
3. Aynı kayıtta teklif açıkken ticaret kabulü, ilgisiz isim onayı, şartlı yemin, olumsuzluk ve gerçek onayı dene. İlk dördünde söz, Warden, görev bedeli ve ödüller değişmez. Bilgeye bakır tencere ve kaybedilen yüzük soruları görev ilerletmez. Gerçek bakır levha sorusu doğru ilerler. Uygun koşulda yazılı ve tıklanan yemin aynı bedeli verir.
4. Yol testlerinde yalnız ortalama FPS veya ortalama süre verme. Her turda 1, 7, 15, 55, 105, 122 gün ve en uzak erişilebilir hedef için planlanan ve gerçek süre, en yavaş kare, komuta cevap, nüfus ve yol olaylarını ayır. Sınırda dur-devam, şafak, tekne gecikmesi, kaydet/yükle ve eski dosya her birinde en az bir karşı örnek olmalı.
5. Görünmeyen stok, sahip, tanık ve tarih sayaçlarının doğru olması yetmez. Görülen kişi doğru haberi mi veriyor, son ekmek raftan düşüyor mu, oyuncu açık pencerenin arkasını görüyor mu, insanlar yeni yerleşimde iki kere mi sayılıyor? Bu soruların sonucunu sahne ve kayda bağla.

## 37C · Aynı sürümde birleşik tur

| ID | Yol | Geçme ölçütü |
|---|---|---|
| PROOF-01 | Ana menü → sorular → zarlar → kasaba → han → yan oda → gece → sabah | HOUSE ve FIG ölçümleri, kimlik ve konum birebir, ayakta ve yatakta kararlı yükseklik |
| PROOF-02 | Kapıyı çal → içeri gir → konuş → izinli al. Aynı kayıtta alternatif olarak zorla gir → çal → sakla | İzin, suç, zarar, tanık, eşya ve tekrar sorgu geçmişi iki ayrı sonuç verir |
| PROOF-03 | İki dükkân → fare ve kedi → bölgeden ayrıl → yeniden başlat | Stok, kasa, sahip, hayvan davranışı ve görsel yerleşim korunmuş |
| PROOF-04 | Aynı seed ve iki ayrı geçmiş → farklı yerleşimler → iki komşu arasında yürü → gemi | Tarih ve plan farkları kaynak olaya bağlı. Tekrarlanan seed kararlı. Gerçek yürüyüş ile sınır yanına kurulan denemeler ayrı belirtilir |
| PROOF-05 | Yolda tanış → satıcıyla işlem → ölüm veya ayrılma → kamp → yeniden yükle → devam | MEET-01–05, aynı olay ikinci ödeme, ödül veya kimlik üretmez |
| PROOF-06 | Mahzene anahtarsız yazılı yemin ve ayrı savaş rotası → kasabaya dönüş | Her iki son gerçekleştiği gibi anlatılır. Borç, Warden, açık kapı, kayıt ve önceki konuşmalar doğru |
| PROOF-07 | Görsel model uygun, yetersiz ve belirsiz bellekle | İlkinde gerçek görsel kanıtı, diğerlerinde çalışmaya devam eden oyun ve tekil bekleyen istek. Beklenmeyen uzak çağrı sıfır |

## Kapanış

Önce kaynak commit ve dünya tohumunu kaydet. Ayrı ürün ve ayrı test klasörü kullan. Kayıtlar, WTest ve ReleaseCandidate korunur. Gerçek fare ve klavye için o oturumda sahibin açık onayı gerekir. Onay yoksa pencereyi sanal girişle sür ve fiziksel giriş satırını açık bırak.

Her sonuç için build, çözünürlük, model, önceki hata, tekrar adımı, beklenen, gerçekleşen, süre ve temiz kanıt yolu yaz. Kabul durumları PASS, FAIL, BLOCKED veya NOT RUN. Birleştirilmiş birden fazla sürümü tek başarılı koşu gibi gösterme. Kritik düzeltme sonrası en az ilgili regresyon grubunu ve sahne rotasını aynı kaynakla yeniden çalıştır.

Görüntü varsa hareketin zaman aralığı, sonuca karşılık gelen durum ve kayıt birlikte gösterilir. Ses için işitme, sanat için insan incelemesi ve kasaba ayrımı için bağımsız gözlem gereklidir. Test sürücüsünün rotayı bilmesi ilk oyuncunun yolu bulabildiği anlamına gelmez. NET-02, QA-03 ve SHIP-02 ayrı kapılardır. Açık kanıtı olan iş satışa hazır ilan edilemez.

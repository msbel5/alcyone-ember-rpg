# Ember · Üçüncü inceleme ve Claude'a teslim

24 Aralık 2026 · İncelenen yerel dal frp-28-31 · Son devir a39b762b · Oyun kaynakları 105c7b00

**Karar** · FRP-28–31'in kasaba, konuşma ve yolculuk çalışmaları korunacak. İki kritik sorun bu incelemede testlerle düzeltildi. Yeni hedef, oyuncunun bir evin kapısını çalmasından ertesi gün aynı evde karşılaşacağı sonuçlara kadar bütün eylemleri tek bir dünya durumuna bağlamak.

[Claude'un başlangıç görevi](CLAUDE-HANDOFF.md) · [Mühendislik kuralları](ENGINEERING-03.md) · [Önceki kanıt](TESLIM-28-31.md) · [Sahibin gözlemleri](CODEX-HANDOFF-02.md)

## Birleşim öncesi düzeltilenler

| Kayıt | Tekrar üretim | Sonuç ve test |
|---|---|---|
| R3-01 · fd98d37d | Bedel açıkken “I accept the trade.”, “I confirm the names are wrong.” ve “I swear the guard stole my coin.” cümleleri Swear oluyordu. Gerçek konuşma adaptöründe ticaret cümlesi yemin durumunu değiştiriyordu | StorySpeech tam yanıtı denetliyor. Hazır yanıt ile yazılan tam metin aynı kaynaktan geliyor. StorySpeechTests ve TalkTests.AcceptingATrade_DoesNotPromiseTheWatch |
| R3-02 · 105c7b00 | Üç düz kara karesi, tohum 1, iki adet 1440 dakikalık etap. İlkinde son 29 veya 30 dakikada olay hazırlandığında sel 1441 veya 1440'a konabiliyordu. Köprü seçimi ve gecikme sonrasında yol ilerliyor durumunda, sonraki adım 0 | RoadEvents iki tarafta 30 dakika bırakıyor. Eski kayıttan gelen, olayını çözmüş sınır durumu zaman eklemeden geçiliyor. RoadEventTests içinde 29/30/31/59/60/61 dakika ve eski sınır durumunu kuran test |

İlk dar EditMode koşusunda 69 testin 11'i yeni hata koşullarını gösterdi. Düzeltmeden sonra genişletilmiş Unity seçimi **169/169** geçti. Hızlandırılmış ve dakika dakika ilerleme 1, 7, 15, 55, 105 ve 122 gün için karşılaştırıldı. Eski sınır testi eski kayıttaki durumu kurar. Sahibin kayıt dosyası açılmadı.

## Oyuncu ve ölçüm

Ayrı çıktı Builds/CodexR3, ürün ember-crpg-codex-r3. WTest ve ReleaseCandidate korunuyor. Pencere denemeleri 1280×720, 30 FPS, RTX 3070. Otomasyon oyun içi sanal klavye ve fare olayları kullandı. Fiziksel girdi, kullanıcı araştırması ve tam köyler arası yürüyüş kanıtı yok. Yürüme rotası sınır ve köy yakınına ayrı ayrı kuruluyor. Hikâye rotası önceden hazırlanmış karakterle başlıyor. Menü testi karakteri ayrıca oluşturuyor.

| Katman | Sonuç | Yerel kanıt |
|---|---|---|
| Claude teslimi üzerinde ilk C# takımı | 1955 geçti, 4 atlandı | Logs/CodexR3-net/all.trx |
| İlk Windows oyuncusu, görüntüsüz | 9/9. Yazılı yemin, bilgeye dönüş, gece, kamp, gemi, köy geçişi, ödeme/savaş ve 105 gün | Logs/CodexR3-routes/routes.txt |
| İlk Windows oyuncusu, görüntülü | 4/4. Menüde 11 adım, han, yazılı yemin ve savaş. İki son 89 s ve 130 s test süresinde | Logs/CodexR3-render/routes.txt |
| Unity regresyonları | Yukarıdaki kırmızı ve yeşil test grupları | Logs/r3-red.xml ve Logs/r3-green.xml |
| Yeni Windows oyuncusu, görüntüsüz | **11/11**. İki son, kamp, gemi, altı duruş ve 105 günlük seyahat | Logs/CodexR3-fixed/routes.txt |
| Yeni Windows oyuncusu, görüntülü | **2/2**. Gerçek yerel modelle bilge testi ve ardından oyun metniyle 89 saniyelik yazılı yemin rotası. Altı serbest sorunun beşine model cevap verdi. Bir yanıtta oyun, bilinmeyen bir olguyu engelledi | Logs/CodexR3-voice/routes.txt |
| Son C# takımı | **1962 geçti, 4 atlandı, 0 hata.** İlk tekrarda iki kaynak denetimi satır kaymasından etkilendi. Dört çağrının içeriğinin değişmediği doğrulanarak FieldOwnershipRegistry satırları yenilendi | Logs/CodexR3-final/all.trx |

105 günlük örnekte 905 canlı kişi, dokuz açık arazi ve 68 yol karesi vardı. İlk koşu varış dahil 17,5 s, yeni derleme **17,3 s**. Yeni derlemede otomatik hareket 16,7 s ve ölçülen en yavaş kare 63 ms. Cevaplara ayrılan 3,2 s hariç. Gemi bu örnekte yok, ayrı 2,5 günlük denemede sınandı. Bu bir büyük dünya örneği. En uzak hedefin bütün makinelerde 60 saniyeyi karşıladığını göstermez.

## Kalan bulgular

- Sahibin 55,97 saniyelik videosunu yerelde zaman sıralı karelerle inceledim. 25,83–26,20 s'de eşik yüzeyi değişiyor. 33,33 s'de kameranın dışarıda olduğu görünümde tedavi seçeneği kalıyor. 40–41 s'de yan oda geçidinin önünde asılı yüzey görünüyor. Gerçek tedavi komutunun duvar dışından para aldığını doğrulamadım. Kapı sesine dinleme onayı vermedim. 469 yan oda, nüfus ve görsel havuzu sayıları önceki devir ölçümleridir.
- Serbest eylem için farklı bir 20 cümlelik listede PlayerActionRules.Parse **5/20** tanıdı. Liste ve hedefler [FRP-33](33-interactions.md) içinde. Bu test doğrudan niyet sınıflandırmasıdır. Oyun içinde baştan sona başarı oranı değildir.
- Başka iki cümlede kural tek sözcüğe bakıyor. “Do you sell copper pans?” Copper, “I am missing a ring.” Caravan üretiyor. Görevdeki gerçek yan etki aşamaya ve muhataba bağlı. FRP-33'e olumlu ve olumsuz test olarak taşındı.
- Yerel model kasaba sorusuna bir yanıtta “It's a quiet enough life, until it isn't.” cümlesini iki kez söyledi. Bilge yemin bedelini koruyor ama kısa bir soruyu uzun reçeteyle cevaplıyor. Oyun doğruluğu için mevcut kuralı koru. Doğallığı ACT3-06 ile ayrıca sınayarak geliştir.
- FiguresTests beklenen kişi kümesini görünümler üzerinden çıkarıyor. Kaybolan bir NPC sayımdan da kaybolabilir. FRP-37 beklenen kimlikleri simülasyondan bağımsız saydırır.
- Yeni görüntülü yemin rotasında yürüyüş p95 33,6 ms. Sahne yüklenirken beş uzun kare 449–670 ms sürdü. Bu değerler görüntüsüz seyahat ölçümünden ayrıdır. FRP-37 kapsamında sahne geçişlerini ayrıca ölç.
- Kod incelemesinde gemi ücreti ödendikten sonraki tarife değişimi ve tam gün bölmesiyle hesaplanan erzak önizlemesi riskli. Bunlar tekrar üretilmiş oyuncu sonuçları değildir. FRP-36'da önce karşı örnekleri çalıştır.
- Tarih olaylarını başlangıç kasabasına ve başlangıç yılından itibaren ileri tarihe yazan HydrateHistory, yerleşimi kareye göre çözen TownPlan.At ve ortak satıcı kasası gelecek turun veri düzeltmeleridir.

## Sıradaki uygulama

| Sıra | Teslim | Başarı örneği |
|---|---|---|
| 1 | [FRP-32](32-houses-and-figures.md) | Oyuncu E ile kapıyı açıp yan odaya gerçekten girebiliyor |
| 2 | [FRP-33](33-interactions.md) | Aynı eylem yazıyla veya E ile aynı sonucu, tanığı ve anıyı oluşturuyor |
| 3 | [FRP-34](34-goods-and-animals.md) | Dükkânın son ekmeği raftan kalkıyor, depodaki fare görülebiliyor |
| 4 | [FRP-35](35-settlements.md) | Artan nüfus gerçek hane, mahalle ve konuta dönüşüyor. Eski kasabalar yerinde kalıyor |
| 5 | [FRP-36](36-road-meetings.md) | Yolcuya yaklaş, konuş, alışveriş yap, mücadele et, aynı yerden sürdür |
| Her adım | [FRP-37](37-proof-and-runtime.md) | Kurallar, kaydedilmiş dünya ve görünen sahne uyuşuyor. Görsel model kaynak yetersizliğinde erteleniyor |

Bu turda yeni oyun özellikleri, bulut, yerel görsel üretimi, ses onayı ve bağımsız oyuncu doğrulaması yapılmadı. Ticari sürüm kararı açık. Yeni PRD'ler uygulama talebidir. Ham günlükler, videolar, kişi bilgileri ve test çıktıları Git'e eklenmez.

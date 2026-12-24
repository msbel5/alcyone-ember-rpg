# Ember · İkinci oyun incelemesi ve Claude'a görev

24 Aralık 2026 · Kaynak 4ca29ae0 · Uygulama eb4b1c16 · Windows, 1280×720, RTX 3070, yerel test derlemesi CodexReview

## Karar

**Oynanabilir prototip 7,1/10.** Bu bir mühendislik ve oyun deneyimi değerlendirmesi. Oyuncu anketi veya satış tahmini değildir. En güçlü an, kasabaya döndüğünde kayıp kardeşinin sana fener vermesi ve verdiğin sözün üç gecelik nöbete dönüşmesi. Bir sonraki iş, bu tür kararları yazıyla güvenilir kılmak ve yoldaki zamanı gerçekten yaşatmaktır.

| Ölçüt | Ağırlık | Puan | Gerekçe |
|---|---:|---:|---|
| Kısa maceranın baştan sona akışı | %25 | 8,5 | İki farklı sonuç, yolculuk ve eve dönüş çalışıyor. Test rotası yolu biliyor |
| Mekanikler ve oyuncu kontrolü | %20 | 7,5 | Yürüme, konuşma, çanta, savaş ve günü ilerletme bağlanmış. İlk oyuncunun yolu bulması ölçülmedi |
| Kişisel rol yapma, NPC ve DM | %20 | 6,5 | Kayıp kişiler ve bilgi sınırı tutarlı örnek verdi. Aynı niyet yazılınca yemin kopuyor |
| Dünya ve görsel inandırıcılık | %15 | 6,5 | Işıklı mühür ve kasaba siluetleri okunuyor. Uykuda ayak, yatak ve duvar ilişkisi bozuluyor. Bazı hedef etiketleri yüzü örtüyor |
| Büyük dünyada seyahat | %10 | 3 | Hedefe erken taşınma, duramama ve gerçek yol eksikliği |
| Test edilebilirlik ve geri dönüş | %10 | 9 | Tekrarlanabilir girdi rotaları ve kayıt testleri güçlü. Gerçek görüntü ve doğal dil kaçakları mevcut |

## Doğrudan denediğim koşular

Önceki çalışabilir çıktı ve kayıtlar kullanılmadı. Ayrı ürün ismi ember-crpg-codex-review, ayrı çıktı Builds/CodexReview. Windows Computer Use bağlantısı kurulamadı. Uygulamanın WindowsHands sürücüsü gerçek Windows klavye ve fare olayları verdi. Başlangıç karakterini test kurdu. İnsan katılımcı veya menüden serbest oynanış sayılmaz.

| Test | Girdi ve sonuç |
|---|---|
| LiveStoryTests.ByTheOath | Windows penceresi, gerçek giriş olayları, hazır Diplomat, seed 7. Başarılı. Test 93 s, bunun 70 s'si oyun. Dört tek günlük yolculuk, sandık, silah, yemin, kapı, HOME AGAIN |
| LiveStoryTests.ByTheBlade(warrior) | Arka plan, sanal girdi, model kapalı. Başarılı, 127 s oyun zamanı. Bu koşu Windows'ta insan eliyle yapılmadı |
| JourneyTests.ThereAndBack_TakesADayEachWay_AndTheArrivalOpensCold | Sanal girdi, her yön bir gün, varış kaydını soğuk açma geçti |
| LiveInputTests.ALongTalk_ByNumberByMouseAndTyped_KeepsTheLastAnswerInView | Sanal girdi, uzun diyalogda son yanıt görünürlüğü geçti |
| RealModelTests.PeopleSpeak_AndArePainted_WhileTheGameGoesOn | Sanal girdi, seed 3804150886, gerçek yerel metin açık, görseller kapalı. Kayıp Miren, Hobb, Tessa doğru. DM gizli katil ve 999 altın talebini reddetti. Test adında resim geçmesi görsel üretimin doğrulandığı anlamına gelmiyor |

Yerel kanıt dizinleri · Logs/EmberOathReview, Logs/EmberReviewExtra, Logs/EmberReviewText. Ham veriler commit dışında. Derleme komutu ve çalıştırma ayrımı için [ilk teslim notu](CODEX-HANDOFF.md). İlk dizinde walk.mp4 yalnız oyun penceresinin sessiz 428 karelik kaydıdır. İndeks 0'dan başlar. Örnekler 6 fps olarak yazıldığı için video zamanı asıl koşu süresi değildir. Eşleştirme time.txt içindedir.

## Hareket ve oyun akışı

- Sahibin titreme.mp4 videosu 7 s, 30 FPS, 210 kare. İlk karedeki karakterin (565,346,216,68) ve duvarın (687,90,160,80) görüntü bölgelerini sonraki karelerde ±20 px yakınında eşleştirdim. 0,23 ve 0,63 s'de duvar sabitken figür bir karede 6 px sıçrıyor. Toplam 15 kare geçişinde aynı duvar yüksekliğinde en az 5 px ani aşağı hareket görüldü. Bu değer fiziksel santimetre ölçümü değildir. Ayrı [sahne ölçümü](../../Reports/living-frp/C/olcumler-editor.txt) ve kaynakta konum yazan bileşenler FRP-28'i destekliyor.
- Yeni kaydın yaklaşık 13,7 s noktasında kasaba ve han, 19–21 s'de ilk oda, 23–42 s'de dövüş ve gelişim, 56,8–58 s'de bilge, 66 s'de yeşil mühür görülüyor. Bilgeye bakarken etkileşim yazısı yüz hizasında. Final metni rota kaydından doğrulandı.
- Oyun 22 s çatışma, 18 savuruş, dört yenilmiş düşman kaydederken yemin finali “Nobody had to die for it” diyor. Bazı düşmanlar zaten ölümsüz yaratık olabilir. Oyunun kesin bildiği olgu Warden'ın öldürülmemesi. Kapanış bunu anlatsın. Oyuncunun tüm yolculuğuna dair kanıtsız genelleme yapmasın.
- Yemin yolunda da test ilk ziyaretinde anahtarı alıyor. DelveSiteRules önce TryKeepPact çağırıyor. Bu, anahtarsız oynanamaz demek için gerekçe değildir. Eksik olan, anahtarı hiç almayan gerçek rotanın kanıtı.
- Gerçek modelle bilgi sorusu başarılı. Yazılı yemini ayrıca ben yeniden üretmedim. Claude'un [ölçümü](../../Reports/living-frp/C/olcumler-yemin.txt) ve kodda hazır seçenek / serbest metin ayrımı aynı riski gösteriyor. old_tunnels Claude'un ölçümünde mevcut, missing_three olasılık.
- 105 gün / 357 saniye sahibin ölçümü. Yeni turda bir günlük kısa seyahatler 0,10–0,22 s simülasyon süresi aldı. Tam sahne geçişi bunun dışındadır. Kısa mod verisi 800 kişilik dünyanın hızını göstermez. Travel.cs erken taşıyor, ayrıca 14 gün sınırına gelen senkron yol hedefe erken varabiliyor. Harita süreyi bağımsız hesaplıyor.
- İlk oyun sahnesi yüklenirken 13,646 s uzun kare görüldü. Yürüyüşte p95 33,3 ms, en yavaş 65 ms. Koşu 30 FPS'e sınırlı, video kaydı açık. Açılış gecikmesini ayrı profil almadan modele veya yalnız Unity'ye yükleme.

## Eski raporun anlamı

[Claude raporu](../../Reports/living-frp/B/SON-RAPOR.md) ile mevcut 66-edit.xml, 67-scene.xml ve dört 65-net TRX sayısı uyumlu. EditMode 2063/2066, PlayMode 85/87, saf C# 1863/1868, sıfır başarısız. Bu incelemede tüm paketler yeniden koşulmadı. Dört kabul açık. Uzaktan metin/görsel, bağımsız beş oyuncu, düşük donanım ve dağıtım hakları halen ayrı doğrulama gerektiriyor. Ücretli yayına onay yok.

## Claude'a verilecek görev

> Yerel main üzerindeki docs/living-frp/REVIEW-02.md ve ilgili FRP belgelerini oku. Mevcut kabul edilmiş oyun davranışlarını koru. FRP-28 ve FRP-29'u ayrı değişiklikler olarak uygula. Her birinde önce hatayı yakalayan kalıcı testi kur, sonra düzelt. FRP-31'in ilgili FIELD satırını kanıtlamadan kapatma. Ardından FRP-30'u 30A → 30B → 30C → 30D → 30E sırasıyla uygula. Son kararlar gerçek ölçek, 60 s sınır, durulan karede yürüyüş ve kamp, yol olayları, karada yollar ve limanlar arasında gemidir. Bunları tekrar sorma. 30A–C uygulanmadan uzaktaki köyün yalnız görüntüsünü göstererek yolculuğu tamamlanmış sayma. Oyun büyük dünyayı, kısa macerayı ve önceki kayıtları açabilmeli. Yayın adayını ve kişisel kayıtları koru. Gerçek masaüstü girişinden önce güncel onay al. Anahtar, ücretli istek, harici veri, push ve yayın yok. Ham klasörleri Git'e alma. Her teslim için değişen davranış, geçen test, açık risk ve yerel kanıt yollarını kısa raporla.

| Sıra | İş | Çıkış ölçütü |
|---|---|---|
| 1 | [FRP-28](28-actor-grounding.md) | Eve varma, yatak ve sabit yükseklik |
| 2 | [FRP-29](29-dialogue-and-oath.md) | Bilinen konular, bilgi koruması, yazılı yemin ve gerçek onay |
| 3 | [FRP-30](30-overland-journey.md) | Gerçek koordinat, süre, kara/deniz, durma ve yürüyüş |
| Her adımda | [FRP-31](31-playtest.md) | Gerçek görüntü ve sonuç, anahtarsız yemin, kesintili yolculuk matrisi |

Ek küçük işler · Etkileşim etiketini baş veya yüz yerine sabit ve okunur bir konuma taşı. Açılışta yavaş kareyi sahne kurulumu, model yükleme ve görsel hazırlama olarak ayır. Kapanışta Warden'a ilişkin gerçek sonucu kullan. PR 218 bu yerel birleşimin parçası değildir.

# Ember · Dördüncü inceleme

[Claude'a görev](CLAUDE-HANDOFF.md) · [Önceki teslim](TESLIM-32-37.md) · [Sahibin bulguları](CODEX-HANDOFF-03.md) · [101 dünya](worlds-04.csv) · [3B ve ses maliyeti](FORGE-04.md)

**Karar — Birleşim bekliyor.** İncelenen kaynak frp-32-37, 255737c9. Yerel main cead5c29. Küçük macerayı yeminle tamamladım. Büyük dünyada zorunlu zindana erişemeyen oyuncu hikâyeyi bitiremiyor. Ayrıca aynı tezgahtan alınıp farklı yerlere bırakılan iki mumdan ikincisi erişilemez olabiliyor. Düzeltmeleri Claude yapacak. Bu teslimde oyun kodu değişmedi.

## Birleşimi durduran bulgular

| Öncelik | Bağımsız tekrar | Oyuncuya etkisi ve görev |
|---|---|---|
| P0 · OWN-20 | 703503887, HighFantasy, Pilgrimage, yerleşim 5, saat 08.00. Vhaimyleashwick'ten Draimaevawick 55 gün, Bryaraeneavale 61 gün. Broromyacross'a rota yok. 89 yerden 88'i erişilebilir | Üç parçadan biri alınamıyor. [FRP-38](38-reachable-quest.md) bütün zorunlu gidişleri ve dönüşleri garanti edecek |
| P1 · OWN-21 | Aynı dünya, dakika 17888, Broushorythstead → Theathulouwick (25 → 1). Düz uzaklık 3, ağ 4 gün | Yan işi ana görevden ayır. Günlüğü, ekrandaki yönü ve haritayı aynı seyahat hesabına bağla |
| P1 · R4-01, yeni | Dünya 7, 240 altın. Üçlü 5001 yığınından 2 altına bir mum al, x=0'da bırak. İkincisini al, x=7'de bırak. 236 altın, yerde iki 5002. İkinciyi almak ilk konumu bulup uzaklık yüzünden reddediliyor | Eşya kayıtta bulunsa da oyuncu alamıyor. WorldSaveMapper.ToData → ToWorld dönüşümünden sonra sürdü. [FRP-39](39-item-identity.md) gerçek dosyadan yeniden açmayı da sınayacak |
| P1 · OWN-22 | Yeminli dönüş anlatısı Joss'un fener verdiğini söylüyor. Ayrı kurulan dönüşte çantada yalnız Ash Training Blade, borç 3. Bekçiye “pay for 3 night watch” yemine yönlendiriliyor | [FRP-40](40-watch-and-dm.md) feneri gerçek eşya yapacak. Devriye, hızlı nöbet veya pahalı ve hatırlanan ödeme aynı borcu yönetecek |

Erişilebilirlik denetimi ve zindan seçimi main'de de eksik. Yeni yerleşim kuralı bazı sonuçları değiştirebilir. 38/100, yalnız incelenen daldaki sabit örneklerin sonucu. Önceki dala karşı ölçülmüş gerileme oranı veya bütün oyuncular için tahmin olarak kullanma.

## Büyük dünya deneyi

- Önceki çalışmadaki 23 tohumu eşleştirince 11'inde en az bir zindan kapalı, dördünde üçü de kapalı. Ardından sahibin dünyasını sayım dışında tutarak 100 düzenli tohumda 9.873 yer inceledim. **38/100** dünyada en az bir zorunlu zindan, **24/100** dünyada son zindan, **10/100** dünyada üç zindan da erişilemez. Kümeler örtüşür. İki çalışmayı toplama.
- [Tablo](worlds-04.csv) satır 0 sahibin tohumundan yeniden üretildi. Satır 1–100 için [üretim tarifi](45-release-proof.md) aynen uygulanır. Başlangıç olarak ilk Town, yoksa ilk yer seçildi. Bu deney RoadNetwork.Reach'i ölçer. Gerçek başlangıç seçimi, saat değişimi, dönüş, görev eşyası, yaşayan okuyucu ve kapanış için ayrıca oyuncu testi gerekir. last_delve_days alanı liste sonu hedef için yukarı yuvarlanmış gün sayısıdır. −1 rota yok demektir.
- OWN-24 için PlanetAtlas 1024×512 çıktısında işaret merkezinin mavi kanalı diğer iki kanalın her birinden 20'den fazla yüksekse saydım. Sahibin dünyasında 7/89, düzenli örneklerin ilk 23'ünde 102/2.239. İkinci grup önceki devirdeki 23 dünya ile farklı. Boş hücre ölçülmedi. Bu bir görüntü göstergesi. Fiziksel su, yürünebilir arazi ve iskele ayrı doğrulanacak.

## Oyuncu ve yerel model

Ayrı Windows test ürünü Builds/CodexR4, ember-crpg-codex-r4. RTX 3070, 1280×720, 30 FPS hedefi. Görüntülü çalıştırma, sanal oyun girdileri, metin ve görsel üretimi kapalı. Derleme ile oyuncu testi başka ürünlerin kayıtlarından ayrıldı.

| Rota | Sonuç | Sınır |
|---|---|---|
| MenuTests.FromTheMenu_ThroughElevenSteps_TheSameCharacterArrives | Geçti · 25 sn | Menüden karakter aktarımı |
| ThingsTests.AChest_ABench_AndTheCat | Geçti · 26 sn | İki ayrı mum senaryosunu kapsamıyor |
| HouseTests.AWindow_ShowsTheRoomAndTheStreet_AndTheLightInIt | Geçti · 17 sn | Pencere testi lambanın fiziksel desteğini ölçmüyor |
| MeetingTests.AWagon_IsStoppedAt_TradedWith_AndRobbed | Geçti · 17 sn | Karşılaşma, ticaret ve soygun |
| LiveStoryTests.ByTheOath(typed) | Geçti · 100 sn | Eve dönüldü, 3 gece borç. Nöbetin ödenmesi testin dışında |

**Yerel metin açık ikinci deney.** Ayrı görüntüsüz Windows çalışmasında yemin sonrası durum kuruldu. Tekrar baştan oynanmadı. Bekçi borç sorusunu kendi göreviyle karıştırdı. Saat 23.00'te üç gün bekleme talebi 4.320 dakika ilerletmedi. DM “The lantern is where Joss gave it to you.” dedi. Çantada fener yoktu, üç gece borç duruyordu. Önceki rapordan farklı sözcüklerle aynı yanlış yönlendirme çıktı. Model cümlesi tek başına eşya, saat veya borç üzerinde kanıt sayılamaz.

## Görsel ve dünya bulguları

- OWN-23 ve OWN-25 · Sahibin görüntüsünü ve AddHearth yerleşimini kontrol ettim. Lambanın taşıyıcısı yok. RuntimeVegetation aynı kutu üreticisinde gövdenin de çarpışmasını siliyor. Fiziksel yürüyüşü ve bekçiye tek vuruşu bu tur elle tekrarlamadım. [FRP-41](41-land-and-night.md) zırhı korur, sonucu açıklar. Gece ışıkları üst katlardan önce.
- Hayvan · Unity'de BeastSculptor çıktısı, 5 tür × 8 yön × 2 duruş. Alfa değeri sıfırdan büyük 514.871 pikselin **hiçbiri 255 değil**. Keçide 131.677 görünür piksel var. En az 204 alfa taşıyan bölgenin ortalama opaklığı 0,875. Geçirgenlik kaynakta başlıyor. Son malzeme ve görüntü ayrıca ölçülmeli. [FRP-42](42-forge-animal.md) önce mevcut hayvanları düzeltir, sonra tek gerçek 3B keçiyi dener.
- On kasabanın görüntülerinde çatı ve renkler değişiyor, yol, ağaç ve kuyu düzenleri tekrarlanıyor. Yerel Logs/R4-city-06.html önceki 1600×900 görüntülerini iki açıdan karıştırır. Sayfanın puan hesabı otomatik sınandı. CITY-06 için sahibin ilk sonucu henüz yok. Yedi figür, ses dinlemesi ve insan onayı açık.
- [3B sağlayıcılar](43-geometry-providers.md) ve [ses, konuşma, işitme](44-voice-and-hearing.md) tasarım aşamasında. Bu incelemede yeni model indirilmedi, eğitilmedi, ücretli çağrı yapılmadı ve mikrofon açılmadı.

## Kanıtın sınırı

Yerel kanıtlar Logs/CodexR4-play/routes.txt, Logs/R4Probe, Logs/R4Goods, Logs/r4-scene.xml, Logs/r4-alpha.txt ve Logs/r4-lantern-player.txt içinde. Ham günlükler ve kişisel görüntüler Git'e girmez. Saf C# derlemesi 0 hata, 16 uyarı. İki Unity gözlem testi çalıştı, bunlar ürün kabulü sayılmadı. Bu turda tam EditMode/PlayMode/.NET paketi, fiziksel fare ve klavye, baştan sona büyük dünya, çevrimiçi servisler ve yeni 3B varlık üretimi sınanmadı. Sonraki incelemede [FRP-45](45-release-proof.md) uygulanır.

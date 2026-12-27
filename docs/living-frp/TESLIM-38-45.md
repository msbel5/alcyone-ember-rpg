# FRP-38 – FRP-45 teslim kaydı

[İnceleme](REVIEW-04.md) · [Uygulama kuralları](ENGINEERING-03.md) · [Kabul turu](45-release-proof.md) · [Codex'e devir](CODEX-HANDOFF-04.md)

26 Aralık 2026. Yerel dal `frp-32-37`, başlangıç `0547e13d`, son oyun kaynağı `2621a9e8`. Push yok, birleştirme yok.

**Ortak bilgiler.** Windows 11, RTX 3070 8 GB, Unity 6000.3.13f1. Yeni sürüm `Builds/Claude5`, ürün `ember-crpg-claude5`, kendi kayıt klasörü. `Claude3`, `Claude4`, `CodexR4`, `WTest`, `ReleaseCandidate` ve bütün eski kayıtlar olduğu gibi duruyor. "Sanal girdi" tuşların oyunun içinden gönderildiği anlamına gelir. Bu turda gerçek fare ve klavye kullanılmadı, gerçek mikrofon açılmadı. Kanıt yolları `Reports/living-frp/` altındadır ve Git'te yoktur.

Durumlar: **PASS** geçti, **FAIL** düştü, **BLOCKED** dış koşul bekliyor, **NOT RUN** denenmedi.

## Bir bakışta

| PRD | Sonuç | Açık kalan |
|---|---|---|
| FRP-38 bitirilebilir dünya | PATH-01, 02, 03, 05 PASS. PATH-04'ün oyun kısmı PASS | Görevi yardımsız bulmanız (insan) |
| FRP-39 eşya kimliği | ITEM-01–05 PASS | Yok |
| FRP-40 nöbet ve DM | WATCH-01–05 PASS | Yok |
| FRP-41 dünya, gece, katlar, aileler | LAND-01–03, NIGHT-01, LIFE4-01 PASS. NIGHT-02'nin oyun kısmı PASS | Üst katlar yalnız yeni dünyalarda. Yedi figür için insan incelemesi |
| FRP-42 hayvanlar ve 3B keçi | ALPHA-01, GOAT-01–05 PASS | Yok. Sahip 27 Aralık'ta keçileri beğendi, anahtar artık baştan açık |
| FRP-43 üreticiler | MESH-01 ve 02 modelsiz yol için PASS. Diğer yollar BLOCKED veya NOT RUN | [Ölçüm ve öneri](43-findings.md) |
| FRP-44 ses ve işitme | VOICE-02, 03, 04, HEAR-01, 02 PASS. VOICE-01'in oyun kısmı PASS | Kapı sesini sizin dinlemeniz, gerçek mikrofon |
| FRP-45 kabul | PROOF4-01, 02, 05 PASS | PROOF4-03 kasaba testi 27 Aralık'ta 10'da 10. PROOF4-04 sizi bekliyor |

## Son koşular, hepsi aynı oyun kaynağından

| Katman | Sonuç | Kanıt |
|---|---|---|
| Kural testleri (Unity EditMode) | 2.822 test: **2.810 geçti, düşen 0**. 12 koşmadı: beşi yalnız istenince koşan uzun yol, kalanı model dosyası, arabası veya artık olmayan bir belge istiyor. Modelle olanlar ayrıca 32/34 | `D/570-edit.xml`, `581-models.xml` |
| Sahne testleri (Unity PlayMode) | 207 test: **189 geçti**, 16 yalnız oyuncuda anlamlı. 2 uzun yol süre sınırını aştı, çünkü yanında oyuncu koşuyordu. Tek başına **7/7 geçti** | `D/574-play.xml`, `580-roads.xml` |
| Oyuncu, 1920×1080 | **57/57 geçti** | `B/70-w/60-final-1920` |
| Oyuncu, 1600×900 | **59/59 geçti** | `B/70-w/61-final-1600` |
| Oyuncu, 1280×720 | **26/26 geçti** | `B/70-w/62-final-1280` |
| Oyuncu, uzun yollar tek başına | **7/7 geçti**: 1 gün 2,5 s, 7 gün 7,5 s, 15 gün 8,6 s, 55 gün 11,6 s, 105 gün 18,9 s, 122 gün 22,0 s, 287 gün 48,9 s. En yavaş kare 181 ms | `B/70-w/70-roads` |
| Oyuncu, yerel metin modeli açık | **3/3 geçti** | `B/70-w/65-models` |
| Oyuncu, resim modeli açık | **3/3 geçti**: post diskten, kart doluyken veya okunamazken oyun sürüyor | `B/70-w/71-pelt` |
| .NET takımı | 2.097 testin 2.092'i koştu, **hepsi geçti** | `D/583-net-*.trx` |
| Dış çağrı | Bütün oyuncu koşularında **sıfır**. Çöken koşuda dışarı bağlanan oyun değil, Windows'un hata raporlayıcısıydı (WerFault) | aynı klasörler |

Kural testleri `a06723b6` ile koştu. Ondan sonra yalnız çizim yolunun ayarı ve bir test değişti, öteki koşular o ayarla yapıldı.

## İlk üç modülün özeti

- **38.** Önce 100 örnek dünyanın 38'i bitirilemiyordu. Şimdi 121 dünya ve 181 başlangıçta bütün parçalara, okuyucuya ve sona gidilip dönülüyor. Eski oyunda kapalı kalan zindana bir kayık bağlanıyor. **Sahibin 13. gündeki kaydının kopyası** açıldı, üç kez kaydedilip yüklendi (aynı veri, bir kayık), sonra oyunun kendi komutlarıyla sona kadar oynandı: 164. günde evde, 83 altınla.
- **39.** Bütün dünyada tek sayaç var, kayda giriyor. İki mum iki ayrı şey, E ile ve yazıyla ayrı ayrı alınıyor.
- **40.** Fener gerçek bir eşya. Gece yürünerek, beklenerek ya da ödenerek kapanıyor. DM borç, fener, altın ve zamanı yalnız kuraldan söylüyor.

## Commit'ler

| Commit | İş |
|---|---|
| `abbdb11a` | FRP-38 |
| `ea183a5b` | FRP-39 |
| `80362cd2` | FRP-40 |
| `610c6566` | FRP-41A, B ve C'nin ışığı: kuru kasabalar, gövdeler, asılı lamba, karanlık gece |
| `44e53e85` | FRP-41D: aile kileri, taşınan aile, tamir malzemesi, yeni sürücü |
| `d8a1baa6` | FRP-41C'nin katları: han ve tapınakta merdiven, yatak odası |
| `0f4a2617` | Uzun yol yeniden bir dakikanın altında |
| `2851b4d8`, `4a807e6a` | FRP-42: opak hayvanlar, 3B keçi, görünmez kalabilen hayvanlar |
| `097a84ba` | FRP-44: kapı sesi, işitme, mikrofon |
| `9cbc74aa` | CITY-06: her meydanda başka bir simge |
| `82c52d32` | FRP-43: ölçüm, kapı ve not |
| `a2a37cb4`, `dc7c13b3` | Son rotalar oyuncunun eliyle, boyanan postun tüyleri |
| `4c41103e` | Merdivende hızlananlar basamakta kalıyor, test eli köşeden çıkmayı öğrendi |
| `f969e462` | Yağmur ve kalabalığın gürültüsü toplanmıyor |
| `573d5603`, `a06723b6` | Sahibin bulgusu: gece figür çevresindeki çizgi, bekçinin lambası, oyuncunun kolu |
| `9c1b160b` | Sahibin bulgusu: ekinler |
| `2621a9e8` | Oyuncu DirectX 11 ile çiziyor (aşağıda, çökme) |

## Sahibin 26 Aralık akşamı bulguları

> gece bir sprite'ın çevresinde beyaz kontur oluyor ve mavi guard'ın eli ve lambası aşağıda gibi. bi de biz crop'larla etkileşim kuramıyoruz.

(Yazım düzeltildi, sözler onun.)

| Bulgu | Neden | Yapılan değişiklik | Test ve sonuç | Kanıt |
|---|---|---|---|---|
| Gece beyaz çizgi | Kesilmiş resimlerin kenarında kâğıdın açık rengi kalmış. Mavi bekçide 100 kenar noktasının 63'ü öne çıkıyordu | Resim yüklenirken kenar, hemen içindeki rengi alıyor (figür başına 1–6 ms). Hiçbir resim dosyası ve hak kaydı değişmedi | `CutOutRimTests`, 50 resim: bekçi 63 → 4, demirci 81 → 1. Bekçinin kolunun altında kalan beyaz parça da kesildi. **PASS** | `D/571-rim.xml` |
| Bekçinin lambası aşağıda | Lamba resimdeki ele değil, diz hizasındaki sabit bir yere asılıydı | İki bekçi resminin yumruğu ölçüldü, lamba oraya asılıyor. Oyuncunun kolu da ekranın ortasında bitmiyor, kenardan geliyor. Yerdeki yanık sarı leke azaldı | `NightTests` iki bekçi resminde de lambanın halkasını yumrukta, sizin dirseğinizi ekran dışında ölçüyor. **PASS** | `B/70-w/63-field`, `62-final-1280` |
| Ekinlerle etkileşim yok | Ekinin yalnız görüntüsü vardı, kuralı yalnız çiftçiler kullanıyordu | E, yazı ve "öteki yollar" sayfası (V) tek kurala gidiyor. Olgun ekin: kasaba için biç, tahıl ambara gider, onda biri sizin. Ya da kendinize alın, önce hırsızlık olduğu söylenir, gören hatırlar. Yeşil ekin kaç güne olacağını söyler. Çiftçi de aynı işlemle biçiyor | `CropRulesTests` 14 (tahıl hesabı tutuyor, geç kalan çiftçi takılmıyor), `FieldTests` oyuncuda. **PASS** | `D/564-hear.xml`, `B/70-w/60-final-1920` |

Son oyuncu turlarının bulduğu dört şey de düzeldi:

- **Bir çökme.** Bir koşuda oyun 260 saniye sonra kapandı (0xC0000005). Yığın izini Unity'nin kendi sembolleriyle okudum: hata oyunun kodunda değil, motorun DirectX 12 çizim iş parçacığında (`D3D12ScratchAllocator::DestroyScratch`). Unity bunu 6000.3.11'den beri biliyor ([UUM-140564](https://issuetracker.unity.com/issues/10698/crash-in-release-builds-in-scratchallocatorreleaseexcessscratch)), düzeltildiği sürüm yazmıyor. Oyuncu artık DirectX 11 ile çiziyor, o kod hiç çalışmıyor. Aynı yolda hız 3,6 → 3,4 ms, bellek 1.063 → 806 MB, görüntü noktası noktasına aynı. Kanıt `B/70-w/66-dx11-*`, `66-dx12-*`. Çökmeyi isteyerek üretemedim, yani düzeldiğinin kanıtı o kodun artık çağrılmaması.
- Gece onda yatmaya çıkan üç kişi merdivenin **içinde** görünüyordu. Geride kalan hızlanıyor, yüksekliği ise yürüme hızında artıyordu. Şimdi aynı hızda (`TownWalkTests.ThroughOneDay…` 6/6).
- Muhafız düellosu bir koşuda kaybedildi. Eski kaynakla adım adım karşılaştırdım: dövüş koridorda değil yarım metre içeride, odada başlamıştı ve test eli köşeden çıkmayı bilmiyordu. Oyunun kuralı değişmedi, el değişti. Ondan sonraki on düellonun onu da kazanıldı, en çok 8 can kaybıyla.
- Yağmurda ve kalabalıkta üç adım ötedeki bekçi cümleyi anlamıyordu. Artık yalnız yüksek olan gürültü sayılıyor.

## FRP-38 · Bitirilebilir büyük dünya

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| PATH-01 | 100 örneğin 38'inde en az bir zindana yol yoktu. İnsanların yaşadığı yerler zindana çevriliyordu | Yeni dünya, ilk kasabanın kıyısında kendine ait üç harabe alıyor: 2–5, 5–9 ve 9–15 gün | `FinishableWorldTests` 101 sabit ve 20 yeni dünya, 181 başlangıç. **PASS** | `D/405-worlds.xml`, `D/570-edit.xml` | Yok |
| PATH-02 | Sahibin dünyasında Broromyacross'a yol yoktu | Kapalı zindana bir iskele ve kayık, gidiş dönüş tek ücret. Eski parça, sandık, kişi ve plan aynı | `AGameFromBefore…` iki dünya, `ALargeWorld_IsPlayed…`, `EveryStageOfAGameFromBefore…`. Sahibin kaydının kopyası sona kadar oynandı. **PASS** | `D/576-owner.xml`, oyuncuda menüden açılışı `B/70-w/68-owner` | Sahibin gördüğü yol 51 gün uzakta başlıyor, eski dünya böyle |
| PATH-03 | Ekran kuş uçuşu gün sayıyordu | İzleyici, günlük, harita ve yol tek hesaptan. Ana görev üstte, yan iş altında | `AssertOneCountOfDays` her adımda. **PASS** | aynı | Yok |
| PATH-04 | Amaç yalnız günlükteydi | Açılış, HUD ve J aynı amacı ve kişiyi söylüyor | İki küçük son ve ROAD-10 oyuncuda. **PASS** | `B/70-w/60…62-final-*` | Yardımsız bulmanız NOT RUN |
| PATH-05 | – | Aynı tohum aynı harabeleri veriyor. Parası olmayan çalışarak biniyor | `AnEmptyPurse…`, `Choose` iki kez. **PASS** | `D/405-worlds.xml` | Yok |

## FRP-39 · Eşya kimliği

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| ITEM-01 | İkinci mum 5002 numarasını yeniden alıyordu, yerdeki alınamıyordu | Bütün dünyada tek sayaç, kayıtta duruyor | `ItemIdentityTests`: iki numara, iki gövde, ters sırada alma, 236 altın. **PASS** | `D/410-items.xml` | Yok |
| ITEM-02 | Üç zindan ödülü aynı numaradaydı | Ticaret, masa, sandık, ganimet, araba ve ödül aynı sayaçtan | aynı ve `ALargeWorld…`: üç kılıç, üç numara. **PASS** | aynı | Yok |
| ITEM-03 | – | Eski çakışma sabit sırayla bir kez ayrılıyor. Eski dosya `auto.json.v5` olarak yanda kalıyor | `ItemIdentityTests`, `SaveSlotRepositoryTests`. **PASS** | `D/412-kept.xml` | Yok |
| ITEM-04 | – | – | `ThingsTests.TwoCandles…` oyuncuda: biri E ile (iki kez basarak), diğeri yazıyla, uzaktan ret. **PASS** | `B/70-w/60…62-final-*` | Yok |
| ITEM-05 | – | Fener ve yol eşyası da aynı denetimden | Üç kayıt döngüsü, yinelenen numara 0. **PASS** | `D/410-items.xml` | Yok |

## FRP-40 · Fener, nöbet ve DM

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| WATCH-01 | "Fener verdi" yazıyor, çantaya bir şey girmiyordu | Fener numarası olan bir eşya. Çanta doluysa kardeşte bekliyor. Eski yemine bir kez veriliyor | `NightWatchTests`: yeni son, eski 3/2/0 borç, dolu çanta, savaşlı son. **PASS** | `D/420-watch.xml` | Yok |
| WATCH-02 | Nöbet yalnız 18–02 arasında ve bekçi uyumadan önce konuşulabiliyordu | Her kasabada sırayla bir bekçi ikiye kadar ayakta. Gündüz bekçi saati ve kimi arayacağınızı söylüyor | Dokuz saatte aynı sorular. **PASS** | aynı | Yok |
| WATCH-03 | "Pay for 3 night watch" anlaşılmıyordu | Fenerle devriye, sabaha kadar bekleme veya üç günlük ücret karşılığı ödeme. Üçü ayrı hatırlanıyor | `NightTests.ThreeNights…` oyuncuda. **PASS** | `B/70-w/07-night` | Yok |
| WATCH-04 | Model olmamış işi anlatıyordu | Borç, fener, altın ve zaman yalnız kuraldan | Modelsiz, yalan söyleyen sahte modelle ve yerel modelle: hayali işlem 0. **PASS** | `B/70-w/65-models` | Yalnız İngilizce |
| WATCH-05 | – | – | `LiveStoryTests.ByTheOath(typed)`: yemin yazıyla, fener elde, üç gece yazıyla ödeniyor, ana menüden devam. Menüden girişi `MenuTests` sınıyor. **PASS** | `B/70-w/60…62-final-*` | Yok |

## FRP-41 · Dünya, gece, katlar ve aileler

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| LAND-01 | 41 dünyada 4.020 yerin 179'u tatlı suyun içindeydi | Yeni kasaba göle ve ırmağa kurulmuyor. Eski oyunda göl kasabadan hem haritada hem zeminde çekiliyor. Haritada ırmak ince bir çizgi | `DryLandTests`, sonra PATH-01 yeniden. **PASS** | `D/442-edit.xml`, `D/570-edit.xml` | Yok |
| LAND-02 | Ağaçların içinden geçiliyordu | Göz ve ayak aynı gövdeyi biliyor, insan ve hayvan dolanıyor | `WoodTests` oyuncuda dört yandan, yürüme ve koşu, geri dönüşte tek gövde. Eski ve yeni sürüm aynı köy yolunda üçer kez yürüdü: ortanca kare 6,2 → 4,1 ms, %95'i 9,0 → 9,4 ms, bellek 1.053 → 996 MB. **PASS** | `B/70-w/07-night`, `50-old-*`, `50-new-*` | Fizik süresi ayrı ölçülmedi |
| LAND-03 | Zırhın yuttuğu vuruş ıska sanılıyordu | "Zırh aldı" ayrı yazılıyor, gerçekten açık bir çıkışla | `FightTests`. **PASS** | `D/442-edit.xml` | Yok |
| NIGHT-01 | Lamba havada asılıydı, pencere içeriden de parlıyordu, gece kişiler kendiliğinden aydınlıktı | Lamba zincirle tavanda. İçeriden pencere karanlık. Kişi ve hayvan durduğu yer kadar aydınlık, hep opak | `NightTests` oyuncuda, resimlere baktım. **PASS** | `B/70-w/07-night/sheet-night.jpg` | Yok |
| NIGHT-02 | Kat yoktu | Yeni dünyada han ve tapınakta merdiven, sahanlık, tavan ve üç yatak. Hancı yukarıda uyuyor. Tavandan erişim, görüş, hizmet yok | `UpperFloorTests` 9, `StairTests` oyuncuda: çık, kaydet, in, hancı merdivende 54–56 karede en çok 10 cm sıçramayla. **PASS** | aynı, `sheet-stair.jpg` | Eski dünyalarda kat yok, evleri değişmesin diye |
| LIFE4-01 | Aileler yemeden yaşıyordu | Kasaba ailelerinin ortak kileri günde bir sayılıyor. Beş gün boş kalırsa bir aile gidiyor. Kırık kapı odun, kilit demir istiyor. Sürücüsü ölen hat 20 gün sonra yenisini buluyor | İki dünya, 90 gün, arada yükleme: hesap tutuyor. `FamilyTests` sahnede. **PASS** | `D/464-living.xml`, `D/467-driver.xml` | Aileler tek tek değil kasaba olarak sayılıyor |

Deniz karşılaşması zaten yalnız limanda beklerken oluyor, gemide olmuyor. Değişiklik gerekmedi.

## CITY-06 · Kasabaları ayırt etmek

Siz iki çifti karıştırdınız. Sebep bendeydi: kuyu, ağaç, masa ve bayrak her kasabada aynı biçimde ve aynı yerdeydi. Şimdi 13 tür, ikişer kesim simge, dört kuyu, dört bayrak ve yeni dünyalarda 12 ayrı yerleşim var. Yakın kasabalar aynı simgeyi almıyor. 86–100 kasabalı dünyalarda 83–97 farklı meydan çıkıyor (`TownMarkTests`, dört tohum). **İnsan sonucu PASS: sahip 27 Aralık'ta 10 resmin 10'unu doğru yazdı.** Yeni sayfa `E/06/kasaba-testi.html`, numaraları sabit. İkinci resim artık sokağa değil, meydanın başka yanına bakıyor.

## FRP-42 · Hayvanlar ve 3B keçi

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| ALPHA-01 | 514.871 noktanın hiçbiri opak değildi | Işının değdiği yer opak, yalnız kenar yumuşak | 80 resimde delik 0. Oyuncuda beş hayvan, üç uzaklık, iki ışık, siyah ve beyaz önünde: içinden görünen nokta 0. **PASS** | `D/465-beasts.xml`, `B/70-w/08-beasts` | Yok |
| (yeni) | Yarım kalan iki resim yeni türlerin çizilmesini durdurabiliyordu, yani geyik ve kurt görünmez kalabilirdi | Biten resim, isteyen gitmiş olsa da alınıyor | `WhatWasBegunForSomebodyWhoIsGone…`. **PASS** | aynı | Yok |
| GOAT-01, 02 | Keçi düz bir resimdi | Aynı ölçülerden 7.308 üçgenlik kapalı gövde, kemikler, eğime uyan sırt | Sekiz yön, yürüme, koşma, durma, yokuş. Yerdeki ayak 5,1 m yolda 28 cm kaydı. **PASS** | `B/70-w/07-night` | Yok |
| GOAT-03 | – | Post bir kez yerel modelle boyanıyor, sonra diskten | Dört keçi, üç ayrı post: işlemcideki Stable Diffusion 94, 67 ve 67 s'de birer kez çizdi. Sonraki açılışta 0,4 s'de diskten, yeni resim 0. İlk denemede tüyler çizgi gibiydi, yumuşatıldı. **PASS** | `B/70-w/52-pelt-3`, `54-pelt/sheet-pelt.jpg` | Büyük model karta sığmadı (4,9 GB boş, 5,8 gerekiyor), kuyruk bekledi |
| GOAT-04 | – | – | 1, 10 ve 30 keçi, üçer tekrar, 1280×720. 10 keçide %95 kare: figür 5,4 ms, gövde 5,3 ms (sınır +3). 30 keçide 6,0 → 6,9 ms, ortanca 3,5 → 4,5. Bellek en çok 2 MB fazla. İlk gövde arka planda 1,1 s. **PASS** | `B/70-w/51-herd` | İkinci makine NOT RUN |
| GOAT-05 | – | Anahtar açılıp kapanınca aynı hayvan | `TheAnimalsOfTheWorld_AreTheSame…`. **PASS** | `B/70-w/08-beasts` | Yok |

Anahtar: Options, Audio & Display, "Goats in the round (being tried out)". Kapalı geliyor.

## FRP-43 · Şekil üreticileri

[43-findings.md](43-findings.md). Modelsiz yolla 44 nesnenin 44'ü geçti. Model indirilmedi.

## FRP-44 · Ses, konuşma ve işitme

| Kabul | Önceki hata | Değişiklik | Test ve sonuç | Kanıt | Açık risk |
|---|---|---|---|---|---|
| VOICE-01 | Kapı sessizdi, ondan önce tel gibi ötüyordu | Mandal, menteşe ve tahtadan altı ayrı ses: çal, aç, kapa, kurcala, dayan, kırıl. Olay başına bir kez, kapının yerinden | `DoorSoundTests`: menteşe 0,06–0,10 oranında yineleniyor (tel 1,00). `DoorTests`: bir açış bir ses. Oyun kısmı **PASS** | `D/512-voice.xml` | **Dinleme sizde**, sesin onayı açık |
| VOICE-02 | Yazılmakta olan cümle okunuyordu, reddedilebilirdi | Yalnız kesinleşen satır, baş yüksekliğinden. Kişi gidince ses kesiliyor | `SoundTests`. **PASS** | aynı | Yok |
| VOICE-03 | Mikrofon yoktu | Kapalı geliyor. Açılınca yalnız X veya düğme basılıyken dinliyor. Ses bellekte, çözülünce siliniyor | `VoiceTests` 8, sahte mikrofonla: kapalı, vazgeçme, pencere, kopan, olmayan, sessiz ve kısa. **PASS** | `D/513-sound.xml` | Gerçek mikrofon NOT RUN |
| VOICE-04 | – | whisper.cpp ve base.en, işlemcide | 30 cümle sessizde **29/30**, önce görülmemiş 30'da **29/30**. Gürültüde 27 ve 26. Sayı 120/120, olumsuzluk 120/120. Riskli yanlış uygulama 0. p95 1,7 s (yanında başka testler koşarken). **PASS** | `D/531-play.xml` | Sesler Piper'dan. İnsan sesi ve aksan NOT RUN |
| HEAR-01 | Oyuncu yalnız tek kişiye konuşabiliyordu | Y ile fısılda, söyle, seslen. Kim ne kadar duyar: uzaklık, duvar, kat, açık kapı, yağmur, uyku | `HearingTests`: sokak, han içi ve üst katta aynı cümle farklı duyuluyor. DM'e sorulan soruya dünya tepkisi 0. **PASS** | `D/495-hear.xml` | Yok |
| HEAR-02 | – | Bir söz bir olay. Bir kişi cevap verir, en çok biri daha söz alır | Büyük dünyada bir kasabanın 20 kişisi bir arada: 20'si duydu, biri konuştu, ceza değişmedi. **PASS** | `D/564-hear.xml` | Yok |

Söylenen söz hiçbir yere yazılmıyor. Kişiler yalnız konusunu hatırlıyor ("a lantern"). Model ve program Git'te değil, lisansları ve özetleri [paket listesinde](../release/PAKETLER-VE-HAKLAR.md).

## FRP-45 · Kabul

| Kabul | Sonuç |
|---|---|
| PROOF4-01 | PASS. Üç katman yukarıda |
| PROOF4-02 | PASS. Menü 5 s'de geliyor, Resume'dan ilk adıma 4,5 s (917 kişilik dünya). Sahne yüklenirken en yavaş kare 0,3–2,1 s. Dövüşte ortanca 7,0 ms, %95 7,2 ms (144 Hz dikey senkron). Yerel modelde ilk söz 0,8 s, tamamı 1,6 s. Bellek en çok 1,5 GB. Bir post işlemcide 67–94 s |
| PROOF4-03 | PASS, sahip 27 Aralık'ta 10'da 10 |
| PROOF4-04 | NOT RUN. Yedi figür ve kapı sesi için insan onayı verilmedi |
| PROOF4-05 | PASS. Oyuncu koşuları model olmadan yapıldı: 3B sağlayıcı yok, mikrofon kapalı, dış çağrı 0. Ses sıfırken metin her şeyi söylüyor |

## Kayıt, bağımlılık ve geriye uyum

- Kayıt biçimi 6. Yeni alanlar: sayaç, yanan fener, nöbet, kayıklar, kiler, kat, söylenen söz sayısı. Eski kayıtlar açılıyor, eski dosya yanında kalıyor. **Eski sürüm 6 numaralı kaydı açmaz.**
- Eski dünya eski planında: evler, kasabalar ve meydandaki yerler aynı. Yalnız simgelerin, kuyunun ve bayrağın görünüşü yeni.
- Yeni bağımlılık: whisper.cpp 1.9.2 ve base.en modeli, 151 MB, MIT. İsteğe bağlı `ear` paketi. Yoksa mikrofon düğmesi görünmüyor.
- Ücretli yol yok. Dış çağrı yok.

## Düzeltmeden bırakılanlar

- **Üst katlar eski dünyada yok.** Evleri değişmesin diye. Yeni bir dünyada görürsünüz.
- **Ekin.** Yalnız buğday var, oyuncu ekemiyor. Biçmek zaman almıyor.
- **`npc_blacksmith` resmi.** Kol ile gövde arasında kâğıt parçaları duruyor. Yeniden çizilmesi gerekir, yedi figürle birlikte.
- **Konuşma.** Yalnız İngilizce. Denenen üç özel adın ikisi anlaşıldı, kişiyi mesleğiyle çağırmak daha güvenli.
- **Aile kileri** kasaba başına tek, tek tek ev değil.
- **Merdivende bırakılan eşya** sahanlığa kayıyor.
- **Ölçülmeyenler.** Ağaçların fizik süresi ayrı, ikinci bir bilgisayar, gerçek fare ve klavyeyle tur, gerçek mikrofon.


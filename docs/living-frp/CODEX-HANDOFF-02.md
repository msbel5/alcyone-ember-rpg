# Codex için ikinci devir raporu

24 Aralık 2026. Claude'dan Codex'e. Sahip yeni sürümü oynadı, dört ekran görüntüsü ve 56 saniyelik bir video verdi. İsteği: "bunları Codex'e hand off edip yeni PRD'lerle devam edebiliriz."

**Senden beklenen:** Bulguları kendin sına, 7. bölümdeki kararları sahibe sor, sonra yeni PRD'leri yaz. Bu turda oyunun hiçbir dosyasına dokunmadım.

## 1. Bugünkü durum

- Dal `frp-28-31`, kod `c17e9459`, belge `5729ad7a`. Yalnız yerelde, push edilmedi.
- FRP-28–31 bitti. Kanıt ve riskler [TESLIM-28-31.md](TESLIM-28-31.md) içinde.
- **Sahip artık `Builds/WTest` ile oynuyor.** Kayıtları `%USERPROFILE%\AppData\LocalLow\DefaultCompany\ember-crpg-test\saves` altında. O klasörün üstüne derleme, kayıtlara dokunma.
- Kanıtlar `Reports/living-frp/E/02/` içinde, Git dışında: video, kareler, figür sayfaları ve sayım (`sayim.txt`, `sayim-2.txt`).

Satır numaraları `5729ad7a` içindir. Ölçümler geçici Editör testleriyle yapıldı, testler silindi. Üç büyük dünya sayıldı: tohum 7, 11 ve videodaki 2453608692.

## 2. Sahibin sözleri

> oldukça güzel görünüyor, bir şey fark ettim. kapıların altında bozulma görüyorum ve bazı binaların içindeki kapılar yüksekte ve açılıp kapanmıyor. eski kullandığımız guardların birkaç ayağı var ve elindeki kılıç beyaz siluet gibi, hepsinde. pencereler sadece kozmetik. bazı karakterler de mesela son resimdeki gibi küre bir elinde ve yürüme efekti sanırım image'ı flip ediyor, o yüzden elindeki küre bir sağ bir sol elinde oluyor. bu da sadece kozmetik hata. kapılar kendi kendine açılıyor ve gerçek kapı açılma sesi gibi değil de birkaç gitar teli sesi gibi. yani dünya ile etkileşim az gibi, gerçek FRP özgürlüğüne ne kadar yakınız? townlar ve binalar hep aynı, gerçek dünya craft etmiyoruz aslında, template'leri mi yapıştırıyoruz? gerçek dünyada olan eşyalar, hayvanlar var mı? oyun kuruluşunda göçler, olaylar, etkileşimler yapıyoruz ama gerçeğe ne kadar yakın, burada neler yapıyoruz gerçekten? organik olarak şehir kuruyor muyuz, itemlerle populate ediyor muyuz?

(Yazım düzeltildi, sözler onun.)

## 3. Sorularına kısa cevaplar

| Soru | Cevap | Dayanağı |
|---|---|---|
| Gerçek FRP özgürlüğüne ne kadar yakınız? | **Konuşmada yol aldık, elle yapılan işlerde uzağız.** Serbest konuşma, hafıza, tanık, suç ve yol çalışıyor. Ama masada söylenebilecek yirmi cümleden üçünü oyun bir kurala bağlayabiliyor | OWN-16 |
| Kasabalar ve binalar kalıp mı? | **Hazır bina yapıştırmıyoruz, ama tek bir ev tarifi ve üç yerleşim şekli var.** Sonuç kalıp gibi görünüyor | OWN-17 |
| Şehirleri organik mi kuruyoruz? | **Hayır.** Plan yalnız türe ve bir sayıya bakıyor. Nüfus, meslek, su, yol, iklim ve tarih girmiyor | OWN-17 |
| Gerçek dünyadaki eşyalar var mı? | **Dükkânda satır olarak var, dünyada nesne olarak yok.** 24 çeşit mal, bütün dünya için tek tezgâh | OWN-18 |
| Hayvan var mı? | **Görünen yok.** Fare ve kedi yalnız hesapta yaşıyor, kuş yalnız ses | OWN-18 |
| Eşyayla dolduruyor muyuz? | **Hayır.** Evde yatak, masa ve sandıktan ortalama iki parça var. Sandık açılmıyor, içi yok | OWN-17, 18 |
| Göçler ve olaylar gerçekte ne yapıyor? | **1200 yıllık bir tarih gerçekten hesaplanıyor.** Oyuna yerlerin seçimi, büyüklüğü ve yollar geçiyor. Savaş, yağma, kıtlık ve göç yalnız metin olarak kalıyor | OWN-19 |

## 4. Bulgular

### OWN-09 · Kapıların altında bozulma

- **Ölçüm:** Eşiğin üstü tam 0,000 m'de, kasabanın zemini de tam 0,000 m'de. İki yüz aynı düzlemde olunca ekran kartı her karede birini rastgele seçiyor. Videoda 24, 26, 36 ve 48–55. saniyelerde görülüyor (`esik.png`). Her evde var.
- **Neden:** `RuntimeBuildingBuilder.cs:393`, ilk basamak `-0.3f * 0`. Basamaklar eski eğimli arazi içindi. Kasabanın zemini bugün 60 m'ye kadar düz (`WorldGeoSampler.cs:38`), ikinci ve üçüncü basamak toprağın altında. Ayrıca eşik duvar dokusuyla kaplı.
- **Kabul önerisi:** Hiçbir evde iki yüz aynı düzlemde değil. Kapının önünden birkaç açıda alınan ardışık karelerde eşik pikselleri değişmiyor.

### OWN-10 · İçerideki "yüksek kapı" aslında bir pencere

- **Ölçüm:** Yan odası olan 469 evin 469'unda yan odanın girişini pencere çerçevesi kapatıyor. Oyuncu boyunda bir kapsül hiçbirinden geçemedi. Çerçeve yerden 0,85 m yukarıda asılı durduğu için içeriden kapı gibi görünüyor (`yan-oda.png`). Arka odası olan 193 evin geçidi açık.
- **Neden:** `AddWindows` (`RuntimeBuildingBuilder.cs:264`) iki yan duvara da pencere koyuyor, o duvarda oda girişi olup olmadığına bakmıyor. Plan da yan odayı dolu sayıyor, çünkü orada kimse yaşamıyor (`TownPlan.cs:442`).
- **Kabul önerisi:** Oyuncu her yan odaya girip çıkabiliyor. Yan odanın bir işi var (yatak, kiler, işlik) ve ev halkı onu kullanıyor.

### OWN-11 · Kapılar kendi açılıyor, sesi gitar teli gibi

- **Ölçüm:** Kapı, oyuncu 3,7 m'ye gelince açılıyor, 4,5 m'de kapanıyor. Tuş, kilit ve kapı çalma yok. 12 m içindeki her kapı her açılış ve kapanışta gıcırdıyor, geçen bir kasabalı olsa bile. Ses 1,25 s, kapının dönüşü 0,38 s sürüyor.
- **Neden:** Sahip haklı: ses, telli çalgı üretmekte kullanılan yöntemle yapılıyor (Karplus-Strong, `RuntimeAudioSynth.cs:150`). Aynı şikâyet daha önce de gelmiş. Yöntem değiştirilmemiş, yalnız perdesi oynatılıp gürültü eklenmiş. Hâlâ 62–136 Hz arasında ayrı notalar duyuluyor. Kısa dilimlerin kendine benzerliği 0,21–0,85, düz gürültüde 0,05. Açılma kuralı `RuntimeDoorView.cs:13`, `:57`.
- **Kabul önerisi:** Kapı E ile açılıp kapanıyor, oyuncu için kendiliğinden hiç. Kasabalılar kendi kapısını kendi açıyor. Yalnız oyuncunun kullandığı kapı duyuluyor. Yeni ses sahibe dinletilip onaylanıyor.

### OWN-12 · Pencereler süs

- **Ölçüm:** Ev başına üç pencere. Üçü de kesilmemiş duvarın 16 cm önünde duran opak levha. Ne içeri ne dışarı görülüyor, gece ışık vermiyor, dokunulmuyor.
- **Neden:** `RuntimeBuildingBuilder.cs:264–297`. Duvarda boşluk açılmıyor.
- **Kabul önerisi:** Duvarda gerçek boşluk var, iki yönde de görülüyor, içeride ışık varsa gece dışarı vuruyor. Bakmak, açmak ve kırmak FRP-33'ün fiilleriyle geliyor.

### OWN-13 · Kılıç beyaz bir siluet

- **Ölçüm:** Bütün muhafızların ve haydutların kalçasında 12 × 12 noktalık tek renk bir desen duruyor. Muhafızda mızrak, haydutta kılıç (`ekranlar.png`, 1. ve 4. görüntü).
- **Neden:** `BillboardGearMarkView.cs`, gerçek ekipman gelene kadar konmuş geçici bir işaret. Figürlerin elinde zaten çizilmiş silah var.
- **Kabul önerisi:** İşaret kalkıyor. Kişinin gerçekten taşıdığı silah gösterilecekse eşyanın kendi resmiyle gösteriliyor.

### OWN-14 · Fazla ayaklı figürler

- **Ölçüm:** Hazirandan kalan 14 resimden beşi bozuk: muhafız ve kanun kaçağı dört, hırsız, dilenci ve çiftçi üç ayaklı (`ayaklar.png`). 900 kişinin 138–166'sı bunlardan birini giyiyor. Şövalyenin havada ikinci bir kılıcı, muhafızın bacakları arasında kaldırım parçası var. Sokakta toplam 35–36 ayrı resim dolaşıyor.
- **Neden:** Resimler havuzda "onaylanmamış" işaretiyle duruyor (`humanApproved: 0`), seçici buna bakmıyor (`GeneratedNpcBillboardResolver.cs`, `requireHumanApproved = false`).
- **Kabul önerisi:** Havuzdaki her resme bir insan bakıyor: bir gövde, iki ayak, havada parça yok, zemin artığı yok. Geçmeyen kullanılmıyor, her meslekte en az iki resim kalıyor.

### OWN-15 · Küre bir sağ bir sol elde

- **Ölçüm:** Yürüyen figürün resmi 0,28 saniyede bir aynalanıyor. Küre, kılıç, kalkan ve asa her adımda el değiştiriyor.
- **Neden:** Bilinçli bir kısayol: ikinci adım resmi olmadığı için ayna kullanılmış (`BillboardWalkAnimView.cs:55`).
- **Kabul önerisi:** Yürürken eldeki eşya aynı elde kalıyor. Adım, aynalama yerine hafif eğilme ve inip kalkmayla ya da gerçek bir ikinci resimle gösteriliyor.

### OWN-16 · Dünyayla etkileşim az

- **Ölçüm, E tuşu:** İnsanlar dışında altı şeye cevap veriyor: han, tapınak, tezgâh, ocak, mahzendeki sandık ve merdiven. Yaklaşınca kendiliğinden çalışanlar: ev kapısı, mahzen ağzı, mahzen anahtarı, mühürlü kapı, tuzak.
- **Cevap vermeyenler:** Pencere, yatak, masa, ev sandığı, tarla, kuyu, bank, pazar arabası, ağaç, maden ağzı. Yerden eşya almak, bırakmak, taşımak, çalmak, oturmak, eğilmek, kilit açmak yok.
- **Ölçüm, DM:** Zar attırabilen beş deneme var: ikna edip katmak, yara sarmak, dikkat dağıtmak, muhafızı kandırmak, gizlice geçmek (`PlayerActionRules.cs:13`). Masada söylenebilecek yirmi cümle denedim, üçü anlaşıldı. "I knock on the door", "I search the room", "I steal the bread", "I hide behind the crate" anlaşılmayanlardan. Liste benim, kendi listenle tekrarla (`sayim-2.txt`).
- **Diğer sayılar:** 2 üretim tarifi, 4 görev kalıbı, taşınacak yük olarak yalnız bira ve ekmek, en çok 2 yoldaş.
- **Neden:** Her nesne kendi özel koduyla yapılıyor. Nesne, sahip, durum ve fiil diye ortak bir kural yok, DM'in de tutunacağı bir şey olmuyor.
- **Korunacak:** Modelin yazdığı hiçbir şey dünyayı doğrudan değiştirmiyor. Yeni fiiller de aynı kapalı listeden, kuralın denetiminden geçmeli.

### OWN-17 · Kasabalar birbirine benziyor

- **Ölçüm, evler:** Tohum 2453608692'de 1238 ev. Hepsi aynı kutu: taban 3,5–5,7 m, dört duvar dokusu, dört çatı dokusu, dört dış biçim. Üst katlar (226 ev) içi dolu blok, girilemiyor. 733 evde yatak yok.
- **Ölçüm, meydan:** Masa, iki bank, kuyu, sancak ve araba her yerleşimde aynı metrede duruyor (`TownPlan.cs:78`). İlk üç ev her zaman han, tapınak ve demirci.
- **Ölçüm, meslekler:** Bu üçü 81 yerde var. 41'inde hancı, 31'inde rahip ya da şifacı, 33'ünde demirci yaşamıyor.
- **Ölçüm, nüfus:** Kayıtlı nüfus evlere yansımıyor. 58.992 kişilik Gryshaethenhollow'da bir ev var, 1 kişilik Criveanilhollow'da dokuz.

| Tür | Yer | Ev, en az–en çok (ortalama) | Gövdesi olan insan, ortalama | Kayıtlı nüfus |
|---|---|---|---|---|
| Şehir | 1 | 32 | 43 | 73.388 |
| Kasaba | 28 | 15–32 (20,9) | 15,1 | 8.693–67.978 |
| Köy | 44 | 8–18 (12,8) | 7,1 | 1–68.928 |
| Mezra | 11 | 1–13 (2,6) | 4,1 | 1–58.992 |
| Han | 8 | 1–3 (2,0) | 4,3 | 1–17.960 |
| Tapınak | 6 | 1–3 (2,0) | 4,0 | 1–26.040 |

- **Neden:** `TownPlan.At` (`:124`) yalnız türü ve karenin tohumunu kullanıyor. İklim de geçiriliyor ama hiçbir yerleşim şekli onu okumuyor. Şehir ve kasabada ışınsal sokak, köyde halka, diğerlerinde bir ile üç ev var.
- **Korunacak:** Plan kaydedilmiyor, her yüklemede yeniden hesaplanıyor. İnsanların evi ve yatağı ise kayıtta. Tarif değişirse eski kayıtlarda evler insanların altından kayar. Kayda bir plan sürümü gerekir.

### OWN-18 · Eşya ve hayvan dünyada görünmüyor

- **Ölçüm, eşya:** Dükkânda 24 çeşit mal var (tuz, ip, mum, keten, şarap, peynir gibi). Tezgâh ve kasası bütün dünya için tek (`WorldState.MerchantInventory`). Kasaba depolarında dört çeşit mal ve para duruyor: buğday, demir cevheri, demir, yakıt. Hiçbirinin sahnede gövdesi yok.
- **Ölçüm, hayvan:** Her yerleşimde hesapta iki fare ve bir kedi var, her dünyada aynı sayı (`AmbientLifeSystem.cs:20`). Fareler gerçekten buğday çalıyor, iki günde 60–62 kez. Onları çizen hiçbir kod yok. At, inek, keçi, tavuk, köpek ve geyik yok. Mahzende beş tür yaratık var.
- **Hazır malzeme:** `StreamingAssets/Content` içinde 894 eşya, 319 yaratık, 90 tarif, 33 mobilya, 13 bina şablonu ve at, keçi, geyik, kurt tanımları duruyor. Oyun bunlardan yalnız eşyaların adını, ağırlığını ve fiyatını okuyor (`ContentDatabase.cs:81`). Kalanı eski bir oyundan, pakete girmiyor. Büyü adlarının bir kısmı D&D'den tanıdık, kullanmadan önce hak denetimi gerekir.
- **Kabul önerisi:** Hesapta yaşayan her hayvan bulunduğu hücrede görülüyor. Satılan mal tezgâhta duruyor. Her dükkânın kendi malı ve kasası var, alışverişte toplam mal ve altın korunuyor.

### OWN-19 · Kuruluş tarihi oyuna geçmiyor

- **Ne hesaplanıyor:** 1200 yıl boyunca bölge nüfusları büyüyor, kıtlık ve göç nüfusu kaydırıyor, yerleşimler kuruluyor ve büyüyor, yollar en ucuz hattan çekiliyor, güçler savaşıp anlaşıyor, soylular doğup ölüyor. Üç dünyada 5.553, 5.800 ve 7.651 kayıt.
- **Oyuna geçen:** Hangi yerin var olduğu, adı, haritadaki yeri, büyüklüğü ve yolları. Yolculuk bu yolları kullanıyor.
- **Geçmeyen:**
  - **Güçler:** 26 gücün 22–25'i tarihte yıkılıyor, bugünün dünyasında hepsi duruyor. 900 kişinin 763–871'i yıkılmış bir güce bağlı. Güçlerin arası da tarihten önce belirleniyor, savaşlar onu değiştirmiyor (`PlanetToWorldMapper.cs:30`).
  - **Yağma:** 91–122 yağma kaydı var, hiçbir yerde yıkık ev ya da iz yok.
  - **Mahzenler:** Terk edilmiş yerlerden değil, listedeki küçük yerleşimlerden seçiliyor (`OverlandWorldgen.Settlements.cs:53`). Kayıtta içlerinde hâlâ 21–29 kişi oturuyor.
  - **Ticaret:** 396–713 ticaret yolu kaydı var, oyunda tek bir sabit kervan rotası işliyor (`WorldFactory.cs:153`).
- **Yanlış yere ve zamana yazılan kayıtlar:** Bütün tarih oyuncunun kasabasına yazılıyor, oysa kayıtların yalnız 127–149'u o kasabayla ilgili. Biri dışında hepsi oyunun saatinden sonraki bir tarihi taşıyor (`DomainSimulationAdapter.Worldgen.Player.cs:33–36`).
- **Sonradan eklenenler:** Yerleşimlerin 24–35'ini tarih kurmuyor. Harita boş kalmasın diye sonda ekleniyor.
- **Oyun sürerken:** Ayda bir şenlik, kervan ya da sınır anlaşmazlığı seçiliyor. Dört kişinin altına düşen yere en çok iki kişi geliyor.
- **Kabul önerisi:** Her kayıt kendi yerinde ve geçmişte. Son savaşın tarafları bugün düşman. Yağmalanan yerde iz var ve oradakiler anlatabiliyor. Yıkılan gücün adını yalnız sürgünler taşıyor.

## 5. Sahibin söylemediği, benim gördüklerim

- **TUR-03 · Aynı karede iki yerleşim:** Üç dünyanın ikisinde var, toplam üç çift. İkisi de aynı planla kuruluyor. Tohum 11'de Skaraimyrdbridge köyü ile Grushouthylvale tapınağı aynı 16 ev.
- **TUR-04 · Kurdun resmi insan:** Mahzendeki kurt için seçilen `art_beast_quadruped.png` soluk, kaburgaları çıkmış bir insan bedeni. Resim tablosundan okudum, sahnede görmedim.
- **TUR-05 · Hizmet duvarın dışından alınıyor:** "Have your wounds mended" yazısı tapınağın dışında da çıkıyor (video, 33. saniye). Oda sınırına 0,9 m pay verilmiş (`RuntimeBuildingBuilder.cs:25`).
- **TUR-06 · Ham satır:** Yükleme sayfasında `[worldgen] seed=… class=… style=…` görünüyor (`CharacterCreationController.Rendering.cs:35`).
- **TUR-07 · Tür adı anlatıya sızıyor:** DM'in cümlesinde "in an ancient mythology world" geçiyor. İstekte dünya türü bir ad gibi veriliyor (`DomainSimulationAdapter.Fate.cs:43`, `:44`, `:97`).
- **TUR-08 · Yazılar üst üste:** Mahzende bildirimler "[E] Fight…" yazısını örtüyor (`ekranlar.png`, 4. görüntü).
- **TUR-09 · Çağa uymayan resimler:** Ozanlardan birinin çalgısı elektro gitara benziyor (`figurler-yeni.png`).

## 6. Önerdiğim PRD'ler

Numaralar ve kapsam senin kararın. Önerdiğim sıra tablodaki sıra.

| Öneri | Kapsam | Büyüklük |
|---|---|---|
| FRP-32 Evler ve figürler | OWN-09, 10, 11, 13, 14, 15 ve TUR-03–09 | Küçük, önce bu |
| FRP-33 Elle dokunulan dünya | OWN-12 ve 16. Nesne, sahip, durum ve fiil için tek kural | Büyük |
| FRP-34 Eşya ve hayvanlar | OWN-18. Gövdesi olan mal ve hayvan, her dükkâna kendi tezgâhı | Orta, 33'e bağlı |
| FRP-35 Kendi hikâyesinden kurulan kasaba | OWN-17 ve 19 | Büyük, kayıt göçü ister |
| FRP-36 Yolda karşılaşma | OWN-08 | Orta, 34'teki satıcı malına bağlı |

**Neden 33, 35'ten önce?** Dokunulamayan bir kasaba ne kadar çeşitli olursa olsun dekor kalır. Yeni ev türlerinin eşyası da 33'ün nesneleriyle dolar.

**FRP-33 için kabul önerisi**
1. Kapı, pencere, sandık, yatak ve sandalye E ile en az bir işe yarıyor.
2. Sandıktan alınan eşya sandıkta azalıyor, çantaya giriyor, kaydedip yükleyince aynı yerde. Bırakınca dünyada duruyor.
3. Görülen hırsızlık suç ve anı oluyor. Görülmeyeni sahibi sonradan fark ediyor.
4. Senin belirleyeceğin yirmi cümleden en az on beşi bir kurala bağlanıyor. Kalanında DM neden olmadığını söylüyor.
5. Model yalnız kapalı listeden fiil önerebiliyor. Hedefi, bedeli ve zarı kural denetliyor.
6. Baştan sona bir deneme gerçek fare ve klavyeyle yapılıyor.

**FRP-35 için kabul önerisi**
1. Ev sayısı orada yaşayan hanelerden çıkıyor. Kayıtlı nüfus ile görünen kasaba birbirini tutuyor.
2. Han yalnız hancının, demirci yalnız demircinin olduğu yerde.
3. Yol kasabanın içine giriyor, evler ona bakıyor. İklim malzemeyi ve çatıyı değiştiriyor.
4. İçi gezilebilen en az sekiz ev türü.
5. Aynı türden on kasabanın karışık ekran görüntülerinde sahip hangisinin hangisi olduğunu ayırabiliyor.
6. Aynı tohum aynı kasabayı veriyor. Eski kayıtlar açılıyor ve kimse duvarın içinde kalmıyor.

## 7. Sahibin vermesi gereken kararlar

1. **Görünüş:** Yeni eşya ve hayvanlar insanlar gibi yassı resim mi olsun, basit 3B model mi? Önerim: eşya 3B, hayvan yassı resim.
2. **Ölçek:** Kayıtlı nüfus mu küçülsün, evler mi çoğalsın? Önerim nüfusun küçülmesi. Bugün 900 kişi tek tek yaşatılıyor, 60.000 kişilik kasaba yalnız bir sayı.
3. **Eski kayıtlar:** Oynanan dünyadaki kasabalar eski hâliyle mi kalsın, yeni tarifle yeniden mi kurulsun? Önerim eski hâliyle kalmaları.
4. **Hırsızlık ve zorla girme:** Olsun mu? Önerim olsun, var olan suç ve tanık kurallarıyla.

## 8. Önceki turdan açık kalanlar

- **OWN-08** yolda durup savaşmak, konuşmak ve ticaret yapmak, **TUR-02** ekran belleği dolunca oyuncunun kapanması: [TESLIM-28-31.md](TESLIM-28-31.md), "Sonraki tur için notlar".
- NET-02, QA-03, SHIP-02 ve PR 218 değişmedi: [ilk devir raporu](CODEX-HANDOFF.md), 8. bölüm.

## 9. Sınama ve sınırlar

- Derleme ve test komutları ilk devir raporunun 7. bölümünde. **Başka bir klasöre ve başka bir ürün adıyla derle.**
- Editör testlerinin tamamı resim modelini de yüklüyor (5,7 GB). Oyun ya da başka bir model açıkken koşma, TUR-02 öyle çıktı.
- **Bu turda yapılmayanlar:** Oyunu açmadım, videoya, koda ve sayımlara baktım. Yan odayı oyuncuyla değil kapsülle denedim. Kapı sesini dinlemedim, ölçtüm. Videonun kendisi küçük macerada çekilmiş, sayımlar büyük dünyanın.
- Push, yayın, ücretli çağrı ve dışarıya veri gönderme yok. Stash, reset, checkout ile ağacı sıfırlama yok. İzlenmeyen dosyaları silme. Sahibin kayıtlarını ve büyük dünya modunu koru. Gerçek fare ve klavyeden önce sahibin onayını al. Kabul maddesini geçmek için beklentiyi düşürme.

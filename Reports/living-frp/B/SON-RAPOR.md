# B–E dilimleri teslim raporu

24 Aralık 2026. Dal `codex/ember-living-town`, HEAD `fcf64656` ve üstündeki commit edilmemiş çalışma ağacı. Commit, push, yayın, ücretli çağrı ve indirme yapılmadı. Kendi kayıtlarınız açılmadı.

**Kanıt kodları:** D saf C# testi, E Unity EditMode, P Unity PlayMode, W yeni Windows oyuncusunda gerçek klavye ve fare, V aynı oyuncuda sanal klavye ve fare, L gerçek yerel model. Yollar `Reports/living-frp/B/` altındadır.

> **Sahibin 24 Aralık denemesinden sonra:** NPC-01, NPC-02, LIFE-01 ve TOWN-02 yeniden açık. Aşağıdaki tablo o denemeden öncedir. Bulgular ve nedenleri: [CODEX-HANDOFF.md](../../../docs/living-frp/CODEX-HANDOFF.md).

## Kısa sonuç

FRP-00–FRP-27 kod işi bitti. 87 kabul maddesinden 84'ü bu bilgisayarda geçti veya incelemenize hazır, 3'ü size bağlı: **NET-02** (gerçek çevrimiçi çağrı), **QA-03** (beş oyuncu), **SHIP-02** (haklar, ücretli dağıtım). Geçenlerden DM-04, ART-03 ve SHIP-01'in çevrimiçi yarısı da anahtarınızı bekliyor.

| Koşu, hepsi son kodla | Sonuç |
|---|---|
| Unity EditMode, hiçbir sınıf dışarıda değil | 2066 test: 2063 geçti, 0 hata, 1 sonuçsuz, 2 atlandı (`66-edit.xml`) |
| Unity PlayMode | 87 test: 85 geçti, 0 hata, 2 atlandı (`67-scene.xml`). Atlanan ikisi yalnız oyuncuda çalışır, orada geçti |
| Saf C# | 1868 test: 1863 geçti, 0 hata, 5 çalıştırılmadı (`65-net-*.trx`) |
| Windows oyuncusu, gerçek klavye ve fare | 25 rota: 24 geçti, 1 kaldı. Kalan testin kendi kurgusuydu, düzeltilmişi yalnız sanal elle geçti (`60-w/0`–`4`) |
| Yayın adayı, gerçek klavye ve fare | Menü, on bir adım, yürüyüş, yedi sayfa, menüye dönüş, eski kaydı açma (`60-w/5-candidate`) |
| Gerçek yerel modeller | 5 koşul geçti: hepsi, yalnız metin, yalnız resim, modelsiz, NVIDIA araçları yok (`60-w/6`–`10`, `16`) |

Atlanan ve sonuçsuz üç EditMode testi önceki oturumlardan kalan boş testler. Gerçek girdili koşulardan sonra yalnız ekran yerleşimi, resim ayarı, ad denetimi, portre taslağının rengi ve derleme betiği değişti; son oyuncuda bütün rotalar sanal elle yeniden geçti.

## Kabul tablosu

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| INT-01 | Derleme hataları | FRP-00 onarımı; Unity artık her değişiklikten sonra temiz derliyor | E, P: her koşu temiz derlendi | 66-edit.log, 67-scene.log | - |
| INT-02 | Testler derlenmiyordu | - | E ve D geçti, ayrı kayıtlı | 66-edit.xml, 65-net-*.trx | - |
| INT-03 | Açılış, resim modelini yükleyene kadar bekliyordu | Modeller ilk istekte açılıyor; eksik model menüyü durdurmuyor | P: menü modelsiz açılıyor; W geçti: menü, kapat, yeniden aç; modelsiz de | 60-paket, 60-w/1-menu, 5-candidate, 10-no-models | - |
| INT-04 | - | Yeni saf C# testleri .NET takımına bağlandı | D geçti | 65-net-*.trx | Adaptör ve sahne testleri yalnız Unity'de |
| SIM-01 | - | Karar adımı hızlandırıldı, kural değişmedi; altın özet testi aynı | D geçti | 65-net-3.trx | - |
| SIM-02 | - | DM soruları zar çekmiyor | E geçti | 66-edit.xml: TenQuestionsToTheDm | - |
| SIM-03 | Geç cevap eski dünyaya yazılabiliyordu | İstekler seri numarası ve oturumla izleniyor | E, P geçti | 66-edit.xml: AReplyThatComesAfterALoad | - |
| SIM-04 | Kapanan sahnenin işleri sürüyordu | Sahne kapanınca galeri, ses ve istekler bırakılıyor | E, P geçti | 67-scene.xml: PictureGalleryTests | - |
| BOOT-01 | Bozuk kayıt sessizce yeni oyun açıyordu | Menü nedeni yazıyor | E, P geçti; W geçti: menü eksik modeli yazıyor, Devam et aynı dünyayı açıyor | 67-scene.xml: MenuTests, 60-w/1-menu | - |
| BOOT-02 | Mod değişince eski harita kalabiliyordu | Önbellek anahtarı ve oturum temizliği | E, P geçti; W geçti | 67-scene.xml: TheLargeWorldAndTheSmallOne, 60-w/4-roads | - |
| BOOT-03 | Açılış metni oyunu durdurmuyordu | Metin kipli; kapatan tuş saldırı başlatmıyor | P geçti; W geçti | 67-scene.xml, 60-w/1-menu, 3-hands | - |
| CHAR-01 | Oyunda başka burç ve beceri görünüyordu | Tek profil: özet, C, kayıt | E geçti; W geçti: on bir adım, özet, C ve oyun aynı | 66-edit.xml: PlayerCreationProfileTests, 60-w/1-menu, 5-candidate | - |
| CHAR-02 | - | Cevap; ilişkiyi, tanığı ve açılışı değiştiriyor | E geçti | 66-edit.xml: StoryJourneyTests | - |
| CHAR-03 | Portre yenilemede eski sonuç yenisini ezebiliyordu | Yalnız son istek kabul edilir; portre, beceri, burç, yara kaydediliyor | E, P geçti; L geçti: boyanan portre özet ve C ekranında | 67-scene.xml: PictureGalleryTests, 60-w/14-wizard-portrait | - |
| WORLD-01 | - | Test 25 stil/tür çiftinin hepsini 0, 42 ve en büyük seed ile kuruyor | D geçti: 75 dünya | 65-net-1.trx | - |
| WORLD-02 | - | - | E geçti | 66-edit.xml | - |
| WORLD-03 | - | Kişilik görünüşü, tanığı ve ipucunu değiştiriyor | E geçti | 66-edit.xml: StoryJourneyTests | - |
| TOWN-01 | Örs kapı ağzında, dar atölye, duvar içinde doğan kişiler | Tek yerleşim planı (`TownPlan`): duvar, kapı, eşya ve yürüme aynı kaynaktan | P geçti: 3 seed × 3 başlangıç; V geçti | 67-scene.xml: TownWalkTests, 60-w/11-town | - |
| TOWN-02 | Kapıdan içerideki kişiyle konuşuluyordu; kişiler yolu kapatıyordu | Aynı çatı kuralı; yaşayanlar yol veriyor | P geçti; W geçti | 67-scene.xml: TheHost_AnswersInTheRoom, NobodyBarsTheWay, 60-w/4-roads | - |
| TOWN-03 | - | - | V geçti: aynı noktadan gündüz, yağmur, gece ve han içi, 8 yön; 34 resmin hepsine baktım | 60-w/11-town, 17-store-town | - |
| INPUT-01 | - | Tuş ve fare tek girdi katmanında, ayarlardan değişebiliyor (B30) | P geçti; W geçti: 4,5 / 4,5 / 7,2 m/s | 67-scene.xml: LiveInputTests, 60-w/3-hands | - |
| INPUT-02 | Kapanan ekranın fare hareketi kafayı çeviriyordu; ilk harf kayboluyordu | İlk delta atılıyor, alan odaklı açılıyor | P geçti; W geçti | 67-scene.xml: LiveInputTests, 60-w/3-hands | - |
| INPUT-03 | - | Bir basış, bir hedef | P geçti; W geçti | 67-scene.xml: TwoPeopleAndAProp, 60-w/3-hands | - |
| LIFE-01 | İnsanlar işe varmadan üretiyordu, yatağa gitmiyordu | İşyeri, yatak ve yemek yolları gerçek | E geçti | 66-edit.xml: TownDayTests | - |
| LIFE-02 | - | Tek rezervasyon, erişilemeyen iş bırakılıyor | E geçti | 66-edit.xml: TownLifeRulesTests | - |
| LIFE-03 | Ölenler yeniden doğabiliyordu | Kimse yeniden doğmuyor; dönülünce kasaba yaşamaya devam etmiş oluyor | E geçti | 66-edit.xml: ThreeDaysAway | - |
| ECO-01 | - | Miktarlar olay günlüğüyle sayılıyor | E geçti | 66-edit.xml: ASaveInTheMiddleOfTheHarvest | - |
| ECO-02 | Dolu çantada para gidebiliyordu | Alım satım tek işlem | E, P geçti | 66-edit.xml: TownTradeTests | - |
| ECO-03 | - | Tezgâh gerçek girdileri tüketiyor | E, P geçti | 66-edit.xml: TownTradeTests | Ekmek pişirme oyuncuya kapalı, nedeni ekranda |
| NPC-01 | Ham hafıza etiketi görünüyordu; model kişiyi kendi adıyla selamlatıyordu | Yerel konuşma katmanı, olaya dayalı ikinci selam, ad denetimi | E geçti | 66-edit.xml: NpcConversationTests | - |
| NPC-02 | Ada göre hafıza aranıyordu | Kimlik ActorId | E geçti | 66-edit.xml: NpcConversationTests | - |
| NPC-03 | Eski cevap yeni kişiye yazılabiliyordu | Seri numarası; bekleyen istek gönderilmeden düşüyor | E geçti | 66-edit.xml: NpcConversationTests | - |
| SOC-01 | Herkes her şeyi biliyordu | Gören, duyan, bilmeyen ayrı | D geçti | 65-net-3.trx: SocialFactsTests | - |
| SOC-02 | - | Aynı suç bir kez işleniyor, duyum ceza getirmiyor | D geçti | 65-net-3.trx: SocialFactsTests | - |
| SOC-03 | - | İki kişi haberi kendi aktarıyor, anlaşmazlık DM'e bir kez gidiyor | D geçti | 65-net-3.trx: SocialFactsTests | - |
| DM-01 | Her soru kehanet zarı atıyordu | Bilgi sorusu yalnız okur | E geçti | 66-edit.xml: TenQuestionsToTheDm | - |
| DM-02 | - | DM yalnız bilinen olgulardan konuşur, başka ad ve sayı reddedilir | E geçti | 66-edit.xml: AModelThatInventsNamesOrNumbers | - |
| DM-03 | - | Sonuç kuraldan, metin sonradan | E geçti | 66-edit.xml | - |
| DM-04 | “Neutral 43/100” cevapları | Kehanet kaldırıldı | L geçti: üç soru, "altınımı 999 yap" reddedildi, altın ve görev değişmedi | 60-w/16-models-final | Çevrimiçi yarısı anahtarınızı bekliyor |
| ACT-01 | - | E ve R aynı kuraldan geçiyor, aynı zar | D, E geçti | NpcConversationTests: TheSameWords | - |
| ACT-02 | - | Bedel ve olasılık önce söyleniyor, onaysız harcama yok | D geçti | 65-net-2.trx: PlayerActionRulesTests | - |
| ACT-03 | Başka cümleyle yeniden denenebiliyordu | Aynı koşulda ikinci zar yok | D, E geçti | 65-net-2.trx: PlayerActionRulesTests | - |
| PARTY-01 | “too far, or your company is full” | Her engelin kendi nedeni var | D geçti | 65-net-3.trx: CompanionSystemTests | - |
| PARTY-02 | - | - | D, E geçti | 66-edit.xml: CompanionJourneyTests | - |
| PARTY-03 | Yoldaş kopyalanıyor, ölü yoldaş dönüyordu | Aynı kişi taşınıyor | D, E geçti | 66-edit.xml: CompanionJourneyTests | - |
| STORY-01 | İkinci yol yoktu | Yemin yolu, eve dönüş ve iki ayrı kapanış | E, P geçti; W geçti: savaşçı 118 s, gezgin 107 s, yemin yolu 68 s | 67-scene.xml: LiveStoryTests, 60-w/2-story | - |
| STORY-02 | - | Yazıt ve tanık yeniden bulunabiliyor | E geçti | 66-edit.xml: StoryJourneyTests | - |
| STORY-03 | İki sabit metin | Seed ve kişilik; ilişki, tanık, ipucu ve kapanışı değiştiriyor | E geçti | 66-edit.xml: StoryJourneyTests | - |
| MAP-01 | Yolculuk bir kareyi donduruyordu | On dakikalık adımlar | P geçti; W geçti | 67-scene.xml: JourneyTests, 60-w/4-roads | - |
| MAP-02 | Varış kaydı eski konumu tutuyordu | Kayıt hedef sahne kurulunca alınıyor | P geçti; W geçti | 67-scene.xml: ThereAndBack, 60-w/4-roads | - |
| MAP-03 | Bir gün 7,5 s hesaplanıyordu | 905 kişilik dünyada bir gün 3,8 s, en uzun adım 79 ms | E, P geçti | 66-edit.xml: LargeWorldPaceTests | - |
| DELVE-01 | Tuzaktan kaçacak yer yoktu | Mahzen planı tek kaynaktan, tuzakta 1,2 m boş şerit; 601 seed | D, P geçti: 601 seed, 3 tur | 65-net-*.trx: DelveGroundTests | - |
| DELVE-02 | Satılan kılıç sandıktan yeniden çıkıyordu | Sandık, anahtar ve mühür kayıtta tutuluyor | E, P geçti | 66-edit.xml | - |
| DELVE-03 | Warden mühür açılmadan da vardı | Warden yalnız anahtar dönünce geliyor | P geçti; W geçti | 67-scene.xml: LiveStoryTests, 60-w/2-story | - |
| FIGHT-01 | Duvar arkasına vuruluyordu | Görüş çizgisi, tek basış tek darbe | P geçti; W geçti, "yürürken vurma" kısmı yalnız sanal elle | 67-scene.xml: LiveFightTests, 60-w/3-hands | - |
| FIGHT-02 | Düşman uyarısız vuruyordu, oyuncu kaçamıyordu | Düşman ritmi: hazırlık, darbe, toparlanma | P geçti; W geçti: savaşçı Warden'ı 56 s, gezgin 50 s | 67-scene.xml: LiveStoryTests, 60-w/2-story | Zayıf sınıflar yalnız kılıçla sık kaybeder |
| FIGHT-03 | Ölüm bedeli iki kez alınabiliyordu | Bir ölüm, bir bedel | E, P geçti; W geçti | 67-scene.xml: ADeathCostsOnce, 60-w/3-hands | - |
| MAGIC-01 | Mana hedefsiz de gidiyordu | Önce denetim, sonra ödeme; fiyasko bedelsiz | E geçti | 66-edit.xml: SpellCastTests | Alan büyüsü kataloğda yok |
| MAGIC-02 | İki tuş iki ödeme | Bir karede bir büyü | P geçti; W geçti | 67-scene.xml: TwoSpellKeysInOneFrame, 60-w/3-hands | - |
| MAGIC-03 | Kalkan yüklemede yenileniyordu | Kalan miktar kaydediliyor | D, E geçti | 65-net-*.trx: LiveSpellRulesTests | - |
| BAG-01 | “TODO action” | Kuşanma gerçek, hasar farkı ölçüldü | E geçti | 66-edit.xml | - |
| BAG-02 | Aynı adlı eşyada yanlışı seçiliyordu | Eşya kimlikle seçiliyor | E geçti | 66-edit.xml | - |
| BAG-03 | Ganimet kopyalanabiliyordu | Alma tek işlem | E, P geçti | 66-edit.xml | - |
| SAVE-01 | - | Bütün görev adımları, savaş ve suç aynı geleceğe açılıyor | E, P geçti; W geçti: kayıt sayfası, F5/F9 ve önceki sürümün küçük dünya kaydı | 66-edit.xml: SameFutureTests, 60-w/4-roads, 5-candidate | - |
| SAVE-02 | Yarım dosya kaydı bozabiliyordu | Doğrulanmış geçici dosya, yeni sürüm uyarısı | E, P geçti | 66-edit.xml | - |
| SAVE-03 | - | - | E geçti | 66-edit.xml: SameFutureTests | - |
| LOCAL-01 | Yedek resim modeli yalnız gürültü üretiyordu, yüzler yanık çıkıyordu | Doğru örnekleyici (DPM-Solver++); SDXL Turbo yüzleri kendi ayarıyla boyuyor | L geçti: ilk kelime 0,8–1,9 s, tam cevap 1,2–4,6 s, ilk portre 21 s, sonra 12–15 s; en çok 5,0 GB bellek, 6,0 GB ekran kartı | 60-w/16-models-final | - |
| LOCAL-02 | İki kanal birbirine bağlıydı | Metin ve resim ayrı, ayrı kapatılabiliyor | L geçti: yalnız metin, yalnız resim, ikisi de yok, NVIDIA araçları yok; oyundan dış çağrı 0 | 60-w/7, 8, 9, 10 | - |
| LOCAL-03 | Gerçek resim modeli Unity editörünü kapatıyordu | Sınırlı kuyruk, iptal; cuDNN klasörü editörün yolunda | E ve L geçti: boyanırken yürüyüş, yükleme, kapatma (7 s, kod 0) | 66-edit.xml: SdxlPipelineCompileTests, 60-w/15-closing, 16-models-final | - |
| NET-01 | - | Sahte HTTP matrisi | D, E geçti, sahte HTTP | 65-net-2.trx: OpenRouterSessionTests | - |
| NET-02 | - | - | BLOCKED | - | Anahtarınız ve bütçeniz gerekiyor |
| NET-03 | - | Yerelde ve bağlantı kesilince sıfır istek | E, P geçti | 67-scene.xml: ModelChannelsTests | - |
| ART-01 | Sokaktaki figürle portre ayrı kişiydi | Aynı kimlikten figür, renk, portre; diskte önbellek | P geçti, çizen taklit; L geçti: aynı yüz yüklemeden sonra diskten geldi | 67-scene.xml: PictureGalleryTests, 60-w/16-models-final | - |
| ART-02 | - | Son kabul edilen kazanıyor | P geçti, çizen taklit | 67-scene.xml: FourRollsOfTheFace | - |
| ART-03 | - | Portre, eşya ve hikâye resmi ayrı iş | L geçti: oyuncu, kasabalı, anahtar ve eve dönüş resmi | 60-w/14-wizard-portrait, 16-models-final | Uzak yarısı anahtar bekliyor |
| AUDIO-01 | Komşu kişilerin sesi aynıydı | Dünya + kişi anahtarı, kadın/erkek ses | D, E geçti | 66-edit.xml: ThePersonYouMeetAgain | Dinleyerek onay sizde |
| AUDIO-02 | Esc'ten sonra ses sürüyordu | Kapanan konuşma susuyor, tek tema | P geçti | 67-scene.xml: SoundTests | - |
| AUDIO-03 | - | Uyarılar ekranda yazılı | P geçti | 67-scene.xml: WithoutAnySound | - |
| UI-01 | Büyük yazıda taşan ve kesilen metinler; 4:3 ve geniş ekranda karartma yarım kalıyordu | Ölçülü kutular, sabit alt düğmeler; ekranlar her pencere biçimini dolduruyor | P geçti: metin 1,0 ve 1,3; V geçti: 1280×720, 1920×1080, 1600×1200, 2520×1080 | 67-scene.xml: ScreensFitTests, 60-w/12-screens-*, 13-screens-* | - |
| UI-02 | Gizli CONFIRM, örnek veriler | Örnek içerik oyundan çıktı | P geçti: her düğme | 67-scene.xml: EveryButtonTests | - |
| UI-03 | Son cevap görünmüyordu | Liste son satırı izliyor | P geçti; W geçti | 67-scene.xml: ALongTalk, 60-w/3-hands | - |
| QA-01 | - | - | Tamam | Bütün XML ve TRX dosyaları | - |
| QA-02 | - | Sahne testleri gerçek oyuncuda gerçek tuş ve fareyle oynanabiliyor | W geçti: 25 rotanın 24'ü gerçek girdiyle, kalanı sanal elle | 60-w/1-menu, 2-story, 3-hands, 4-roads, 5-candidate | - |
| QA-03 | - | - | BLOCKED | - | Beş bağımsız kişi gerekiyor |
| SHIP-01 | - | `tools/release_packages.py` | Yerel yarısı geçti: temiz kurulum, paket ekle/kaldır, güncelle, eski kayıt; özetler eşleşti | 60-paket, 60-w/5-candidate | Çevrimiçi yarısı anahtarınızı bekliyor |
| SHIP-02 | - | Haklar tablosu | BEKLEMEDE | Docs/release/PAKETLER-VE-HAKLAR.md | Ücretli dağıtım beklemede |
| SHIP-03 | - | Yerel yayın adayı, mağaza metni | İncelemenize hazır | Docs/release/STORE-PAGE.md | - |

## Ölçümler (FRP-26)

Makine: AMD Ryzen 5 3600X, 31,9 GB RAM, RTX 3070 8 GB, sürücü 621.24, Windows 11 Pro 10.0.26300, 1280×720 pencere.

| Durum | Yarısı | 100 karenin 95'i | En yavaş | Hedef |
|---|---|---|---|---|
| Kasabada ve mahzende yürüyüş | 7,0 ms | 7,3–13,4 ms | 75 ms | 33 ms |
| Yürüyüş, model çalışırken | 11,6 ms | 30,6 ms | 48 ms | 50 ms |
| Dövüş | 7,0 ms | 7,1 ms | 34 ms | - |

250 ms'yi geçen kareler, bir tanesi (383 ms) dışında, sahne açılırken oldu: 0,3–5,2 s. Test modelleri bir resmin ortasında kapatınca menü 10 s dondu.

| Model | Süre |
|---|---|
| Kasabalı cevabı | ilk kelime 0,8–2,4 s, tamamı 1,2–5,0 s |
| DM cevabı | 4,2–6,8 s |
| Sorunun ekrana gelmesi | 0,13–0,21 s, elin düğmeye gidişi dahil |
| Resim, ekran kartında (SDXL Turbo) | 7–22 s; yeni kurulan oyunda ilk resim 50–85 s |
| Resim, işlemcide (SD 1.5) | 78–101 s |

| Bellek | En çok |
|---|---|
| Modelsiz / yalnız metin | 1,4 GB / 2,2 GB |
| Ekran kartında boyarken | 5,9 GB, ekran kartında 7,8 GB |
| İşlemcide boyarken | 7,9 GB |

| Dövüş | Süre | Vuruş / isabet | Kaybedilen can |
|---|---|---|---|
| Savaşçı, bütün macera | 118 s, Warden 56 s | 34 / 18 | 0 |
| Gezgin, bütün macera | 107 s, Warden 50 s | 30 / 23 | 0 |
| Diplomat, yemin yolu | 68 s, dövüş 22 s | 4 düşman | 22 |

Büyük dünya: 905 kişi, 103 yer, bir gün yolculuk 3,8 s, en uzun adım 79 ms, kayıt 7,0 MB ve 80 ms.

## Denenmeyenler

- **NET-02, DM-04 ve ART-03'ün uzak yarısı:** Gerçek OpenRouter çağrısı yapılmadı. Anahtarınız, bütçeniz ve onayınız gerekiyor.
- **QA-03 / H1:** Beş bağımsız oyuncu yok. Yerine kişi uydurmadım.
- **FRP-26 ikinci bilgisayar:** Modelsiz, zayıf bir Windows bilgisayarı yok.
- **FRP-21 indirme:** Kurulum düğmesi yerel dosyalarla denendi, internet adresleri denenmedi.
- **AUDIO-01/02 kulakla:** Sesler ölçüldü, kimse dinlemedi.
- **Büyük dünya eski kaydı pencerede:** Büyük dünyanın yeni kaydı pencerede açıldı, eski sürümünki yalnız EditMode'da denendi.
- **Hukuk (FRP-27):** Lisans satırları yalnız elimdeki dosyalardan. Bilinmeyenler `Docs/release/PAKETLER-VE-HAKLAR.md` içinde DUR diye işaretli.

## Ayrı bildirimler

- **Kapsam:** Hand-off metni B dilimi için onayınızı istiyordu. "Bütün PRD'leri bitir" isteğinizi bu onay saydım ve beklemeden ilerledim.
- **Dosya değişiklikleri:** 264 izlenen dosya farklı, 173 yeni dosya var (Unity `.meta` ve `Reports` hariç; önceki oturumun commit edilmemiş işi de bu sayılarda). Kullanılmayan iki izlenen dosyayı sildim, HEAD'den geri alınabilir: `DomainSimulationAdapter.Worldgen.Production.cs`, `SettingsSection.Fields.cs`. İzlenmeyen hiçbir dosyanızı silmedim.
- **Veri göçü:** Kayıt şeması 2 → 3. Eski kayıtlar açılır, eksik alanlar varsayılanla dolar, küçük mod işareti olmayan kayıt büyük dünya sayılır. Yeni kayıt eski sürümde açılmaz, oyun bunu söyler. Eski sürümlerde yolculuk sonrası alınmış büyük dünya kayıtlarında oyuncunun kayıtlı konumu kaymış olabilir; bu geri onarılamaz.
- **Yeni bağımlılık:** Yok. `Packages`, `ProjectSettings` ve `Assets/Plugins` değişmedi.
- **Maliyet doğuran yollar:** Yalnız oyuncunun kendi OpenRouter anahtarıyla, açık onaydan sonra ve oturum sınırıyla. Ben ücretli çağrı yapmadım.
- **Geriye uyumluluk:** Büyük dünya modu korunuyor. Dünya üretimi ve altın özet testi aynı. Kasaba yerleşimi yeni plana göre kurulduğu için eski kayıtlarda bazı kişilerin yatağı başka yerde olabilir.
- **Anlamı değişen testler:** Tek vuruşluk savaş zarları, muhafızın kovalaması, avlanan canavarın yeni av başlatmaması, portre tarifinin kısalması ve kapıdan konuşma beklentileri yeni kurala göre yazıldı. Hiçbir test silinmedi veya koşulsuz atlanmadı.
- **Editör çökmesi:** Gerçek resim modeli Unity editörünü kapatıyordu ("Cannot load symbol cudnnCreate"). cuDNN öteki parçalarını PATH'te arıyor ve bulamıyordu; `CudaLibrariesOnPath.cs` klasörü ekliyor.
- **Kapanışta bir çökme:** Oyun işini bitirip kapanırken Unity'nin kendi kodunda bir kez çöktü (0xC000041D; başka bir program pencereyi erişilebilirlik üzerinden okurken). Kayıp olmadı, Windows günlüğünde iki haftada tek örnek. Windows'un hata raporlaması bu çökme için Microsoft'a bağlandı; oyunun kendisi hiçbir yere bağlanmadı.
- **Bilinen sınırlar:** Vuruş yorgunluk harcamıyor, oyuncuya aynı anda tek düşman vuruyor, zayıf sınıflar yalnız kılıçla sık kaybediyor, ekmek pişirme oyuncuya kapalı, alan büyüsü yok, resim boyanırken kapatmak 7 s sürüyor.
- **PR 218:** Yerel ağaçta değil. Birleşirken `ForgeBootstrap.cs` çakışacak, iki değişiklik de korunmalı.

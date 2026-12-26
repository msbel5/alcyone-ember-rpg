# Codex için üçüncü devir

26 Aralık 2026. Claude'dan Codex'e. FRP-32–37 bitti, [teslim kaydı](TESLIM-32-37.md) satır satır kanıtı ve riski taşıyor. Sahip sürümü oynadı, bulguları 2. bölümde.

**Senden beklenen:** 2. bölümdeki bulguları kendin sına (OWN-20 ile başla), 4. bölümdeki kararları sahibe sor, sonra yeni PRD'leri yaz. Bu bulgular için oyunun hiçbir dosyasına dokunmadım.

## 1. Durum

- Dal `frp-32-37`, başlangıç `cead5c29`, son oyun kaynağı `c765d49c`. Yalnız yerelde, push yok.
- **Sahip artık `Builds/Claude3` ile oynuyor** (derleme 315, oyun kodu 311 ile aynı). Kaydı `%USERPROFILE%\AppData\LocalLow\DefaultCompany\ember-crpg-claude3\saves` altında. Üstüne derleme, orada test koşma. `Builds/WTest` için de aynısı geçerli.
- Test oyuncusu `Builds/Claude4`, ürün `ember-crpg-claude4`, kendi kayıt klasörü.
- Kanıtlar `Reports/living-frp/` altında, Git dışında: `D/300-*.xml`, `B/70-w/20…26-*`, `E/03`, bu turun ölçümleri `E/04`.
- Kayıt biçimi 5. Eski dünyalar eski planlarında açılıyor.

## 2. Sahibin yeni turu

26 Aralık, bir saat. Önce kısa macera yeminle bitti, sonra büyük dünya (tohum 703503887). Satır numaraları `3e85923d` içindir. Ölçümler geçici testlerle yapıldı, kaynakları `E/04/Zz*.txt` içinde, testler ağaçtan silindi.

> hayvanları 3 boyutlu nasıl yaptık? son missing'de night watch'a üç gün borcum varmış, lanterni verdik dediler ama lantern yoktu. DM'e sormayı denedim: bana lanterni ver dedim, vermedi. lanterni yakıyorum dedim, yaktım. üç gün bekle dedim, anlamadı. bir guarda gidip pay for 3 night watch dedim ama anlamadı. evlerin içinde resimdeki gibi ışık havada kalıyor. open world'de quest 3 gün uzaklıkta diyor ama 3 gün uzaklıkta town yok ve tam olarak anlamıyorum questi. etkileşim gayet iyi. bazı townlar su üzerinde görünüyor. ağaçların içinden geçebiliyoruz. birine saldırdım, town watch saldırdı ve para verip kurtuldum, bu gayet iyi.

(Yazım düzeltildi, sözler onun.) Beğendikleri: etkileşim, suç, bekçi ve ceza zinciri. Haritadaki liste onun faresinde tekerlekle kayıyor.

### OWN-20 · Büyük dünyanın ana görevi bitirilemeyebiliyor

- **Ölçüm:** Görev üç zindandan üç parça istiyor. Sahibin dünyasında üç zindan var, son zindan Broromyacross'a **ne yol ne gemi gidiyor**. Diğer ikisi 55 ve 61 gün, beşer gemi. Başka 23 dünyaya baktım: **11'inde** en az bir zindana gidilemiyor, 4'ünde hiçbirine. Gidilebilen en yakın zindan ortanca 46 gün uzakta (5–84). İki dünyada başlangıç kasabasından yerlerin çoğuna (71 ve 87) yol yok.
- **Neden:** `EnsureMinimumDungeons` (`OverlandWorldgen.Settlements.cs:86`) listenin sonundaki, yani en geç kurulmuş ve çoğu zaman en uzak üç küçük yeri zindana çeviriyor, oraya gidilip gidilmediğine bakmıyor. Gemi hatları zindan ve tapınakları atlıyor (`RoadNetwork.cs:376`). Son zindan yine listenin sonuncusu (`MainQuest.cs:15`).
- **Kabul önerisi:** En az 100 tohumda başlangıç kasabasından görevin her durağına gidilebiliyor. İlk zindan birkaç gün uzakta. Eski kayıtlarda, sahibinki dahil, kapalı kalan zindan için bir çıkış yolu var.

### OWN-21 · Görev satırı başka bir işi, yanlış günü gösteriyor

- **Ölçüm:** Ekranda "QUEST Thairash Skouruth · 3 days · north-east" yazıyordu. O demirci Theathulouwick'te oturuyor, harita oraya **4 gün** diyor. Satır kasabanın adını söylemiyor. Oysa **başladığı kasabada üç demirci** yaşıyordu, kural orada da 12 gün ötedekini seçiyor. "DELVE Broromyacross · 51 days" için harita "no way" diyor. 23 dünyanın 8'inde bu satır gidilemeyen bir yeri gösteriyor.
- **Neden:** `TryFindForgeQuestGiver` (`QuestGuidance.cs:133`) dünyadaki ilk demirciyi alıyor. Gün sayısı kuş uçuşu karelerden (`:63`, `:121`), haritanınki yollardan geliyor. Büyük dünyanın ana görevi ekranda hiç yok, yalnız günlükte: "search the first rooms of the delves". Hangi zindan, neden, sonra ne, söylenmiyor.
- **Kabul önerisi:** Tek gün hesabı var, haritanınki. En yakın gidilebilir kişi seçiliyor, önce kendi kasaban. Satır yerin adını söylüyor. Ana görev ekranda bir cümleyle neyi, nerede ve neden istediğini anlatıyor. Sahip hiçbir açıklama almadan sıradaki adımı söyleyebiliyor.

### OWN-22 · Fener yok, nöbetin yolu gizli, DM olmamış işi anlatıyor

- **Ölçüm:** Son sayfa "Your sibling Joss hands you a lantern" diyor, çantaya bir şey girmiyor. Sahip bekçiyle 17.16, 11.50 ve 12.40'ta konuştu, DM masasına 23.00–05.00 arasında sekiz soru sordu. Nöbet düğmesi yalnız 18.00–02.00 arasında ve bekçinin yanında çıkıyor, bekçi 20.00'de işi bırakıyor, 22.00–06.00 arası uyuyor. Aşağıdaki cevapları aynı durumu testte kurup aldım, son dördü gerçek yerel modelden (`fener-masada-model.txt`).

| Söylenen | Oyunun cevabı |
|---|---|
| Bekçiye: "pay for 3 night watch" | "I never learned those words. Ask Skodior Draere." |
| Bekçiye gündüz, düğmenin kendi cümlesi: "I am here for my night watch." | "I had not heard that. I will keep it in mind." |
| Bekçiye: "how do I pay my debt?" | "No one has told me anything about that." |
| DM'e: "I take the lantern" | "You see nothing like that within reach." |
| DM'e: "I light the lantern", "I wait three days" | Yapılabilecekler listesi, içinde nöbet, beklemek ve fener yok |
| DM'e: "lighting the lantern" | **"You light the lantern with care, ensuring its flame flickers steadily…"** Hiçbir şey olmadı |
| DM'e: "where is the lantern?" | **"The lantern is in your inventory."** Çantada yalnız talim kılıcı var |
| DM'e: "wait three days" | "…you can wait three days without any issues." Saat ilerlemiyor |
| DM'e: "how do I keep my night watch?" | "…report any suspicious activity… to the Warden of Breathudihollow Ossuary." O bekçi artık yok, kural bu değil |

- **Neden:** Fener yalnız metin (`Homecoming.cs:115`, `PersonalStory.cs:209`). Konu saat dışında gizleniyor, nedeni söylenmiyor (`PersonalStory.cs:148`). "Night watch" sözü her zaman yemin sanılıyor (`StorySpeech.cs:16`), bekçi de yemini bilmediği için bilgeye yolluyor (`:291`). DM borcu biliyor ama kime, nereye ve kaçta gidileceğini bilmiyor (`Fate.cs:136`). Bekleme ve uyuma tuşları var, yazıyla karşılıkları yok. Modelin uydurmasını durduran denetim (`DmKnowledge.Supports`, `DmKnowledge.cs:41`) yalnız sayılara ve özel adlara bakıyor. "Yaktın", "çantanda" gibi olmamış iş ve olmayan eşya sözleri geçiyor.
- **Kabul önerisi:** Fener gerçek bir eşya, alınıyor, yakılıyor, nöbette elde duruyor. Bekçi gündüz de borcu tanıyor ve saati söylüyor, geceleri biri uyanık. Tablodaki her cümle ya yapılıyor ya da nedenini ve sıradaki adımı söylüyor. "Üç gün bekle" bir kural. DM olmamış bir işi olmuş, olmayan bir eşyayı var gibi anlatmıyor; bunu sınayan cümleler gerçek modelle koşuluyor.

### OWN-23 · Evlerde ışık havada duruyor

- **Ölçüm:** 16 × 20 × 16 cm'lik parlak bir kutu, odanın tam ortasında, ev yüksekliğinin %55'inde (`havada-isik.png`). Işığı olan her evde var, içinden geçiliyor. Aynı resimde pencere içeriden de parlıyor: gece yarısı cam (151, 119, 71), kapıdan görünen sokak (8, 12, 6).
- **Neden:** `AddHearth` (`RuntimeHouseFittings.cs:98–111`) lambayı hiçbir şeye asmıyor, `31181fa7`'den beri. Camın iki yüzü aynı parlak malzemeyi kullanıyor.
- **Kabul önerisi:** Işık bir şeyin üstünde ya da ucunda: kirişten sarkan fener, masada mum, ocak. Gece içeriden bakınca pencere karanlık, dışarıdan bakınca ışıklı.

### OWN-24 · Haritada kasabalar suyun üstünde

- **Ölçüm:** Sahibin dünyasında 89 yerin 7'si gölün üstünde, başladığı kasaba da öyle (`sudaki-kasaba.png`). 23 dünyada 2 248 yerin 102'si (%4,5): 91 göl, 11 nehir, denizde yok. Yol çizgisi de gölün üstünden geçiyor.
- **Neden:** Yerleşim ve yollar göl karesini kara sayıyor. Harita aynı kareyi maviye boyuyor (`PlanetImageSampler.cs:155`), işaretin gölde durması bilerek kabul edilmiş (`OverlandMapPlanetStore.cs:151`). Zeminde ise kasabanın altındaki göl kapatılıyor (`WorldGeoSampler.cs:158`), günlükte "phantom home water +24m above ground". Harita göl, yer kuru arazi diyor.
- **Kabul önerisi:** Harita ile zemin aynı şeyi söylüyor. İşaret kıyıda, göl kasabanın kenarında gerçekten görünüyor. Yol gölü dolaşıyor ya da köprüden, kayıkla geçiyor.

### OWN-25 · Ağaçların içinden geçiliyor

- **Neden:** `RuntimeVegetation.cs:92` gövdenin çarpışmasını bilerek siliyor: "trunk thin enough to ignore". Gövde 26–54 cm.
- **Kabul önerisi:** Gövde oyuncuyu, insanları ve hayvanları durduruyor, dallar durdurmuyor. Yürüme rotası ağaca takılmıyor. Kare süresi önce ve sonra ölçülüyor.

### Kendi gözlemim · Bekçiye vuruş işlemiyor

Sahip bunu söylemedi, günlükte gördüm. Bekçilere 25 vuruşunun 14'ü değdi, **14'ü de sıfır hasar**. Bekçinin zırhı 12 (`Haunters.cs:64`), birinci seviye bir diplomatın kılıcı onu hiç geçemiyor. Oyun "Your blow glances off" diyor. Bilerek mi böyle kalsın, karar gerekir.

### Hayvanlar sorusunun cevabı

Tam üç boyutlu değiller. `BeastSculptor.cs` her hayvanı yuvarlak uzuvlardan kodla kuruyor, sekiz yönden ve iki adım duruşunda resmini çiziyor. Oyunda düz bir resim duruyor, etrafında dönünce doğru yönü gösteriyor. Forge, resim modeli ya da hazır dosya kullanılmıyor.

## 3. Önce bunları kır

1. **Yeşil test, yanlış görüntü.** Evler FRP-32A'dan son tura kadar içi dışına çizildi ve bütün testler geçti. Hatayı ancak 1920×1080 resme bakınca gördüm. Yeni kasabalarda on resme kendi gözünle bak: `B/70-w/21-final-1600/1600x900-town-*.png`.
2. **Yeşil test, ölü davranış.** Kasabada fareler ambara hiç ulaşamıyordu. Oyunda gerçekten olup bitene bakan başka kaç satır var? Adaylar: göç eden aileler, arabaların uzun vadeli stoku, evin tamiri.
3. **Yerel model.** Küçük model, kuralın verdiği cevaba bir cümle ekleyince tersini söylüyor. Beğeni, geçmiş ve haberde artık sorulmuyor. Konu başlıklarında hâlâ ekliyor, DM masasında ise olmamış işleri anlatıyor (OWN-22). Örnekler `E/03/ornek-cevaplar.md`.

## 4. Sahibin vereceği kararlar

| Karar | Neden şimdi | Önerim |
|---|---|---|
| Nöbet borcu parayla ödensin mi? | Sahip bunu denedi | Evet, ama pahalı olsun ve kasaba bunu hatırlasın |
| Nöbet oynanan bir gece mi, atlanan bir gece mi? | Bugün tek tıkla sabah oluyor | Fenerle sur turu, isteyen atlasın |
| İlk ve son zindan en çok kaç gün uzakta olsun? | Bugün ortanca 46 gün | İlki 5, sonuncusu 20 |
| Kasabalar birbirinden ayrılıyor mu? (CITY-06) | Ölçülemez, göz ister | On kasabanın iki açısını adsız göster, eşleştirsin |
| Kapı sesi | Hakları belgeli kayıt yok, kapı sessiz | Bir kayıt satın al ya da kendi kaydını ver, sonra dinleme onayı |
| 7 figür | 13 figür havuzdan çıktı, yerlerine sade olanlar geçti | Büyük resim modeli boş kartta çalışıyor, onunla çizilsin, her birine sahip baksın |
| İnsanlar gece de tam parlak | Hayvanlar artık gökle kararıyor, insanlar eskisi gibi | Fener ve ocak ışığıyla birlikte ele alınsın |
| Yeni kasabalarda üst kat | Bugün hiç yok | Han ve tapınakla başla |

## 5. Açık kalan ölçümler

- **Tıklamadan önce tekerlek kapandı:** sahibin faresinde liste kayıyor, oyunda hata yok. Kusur test elimde: `SetCursorPos` oyuna haber vermiyor. `WindowsHands.PointAt` düzeltilmeli, denemesi sahibin onayını ister.
- **Bir basış bir vuruş** testinin yürüyen hedef şartı gerçek zamanda tutmuyor. Ölçütü kare sayısından saate çevir.
- **İnsan değerlendirmesi:** konuşmanın doğallığı, figürler, kasabalar.

Gerçek fare ve klavyeyle 27 rota geçti. Büyük resim modeli oyunun içinde üç resim çizdi (`E/03/sdxl-oyunda.jpg`).

## 6. Sonraki PRD için öneri

1. **Büyük dünyanın görevi:** OWN-20 ve OWN-21 birlikte. Görev bitmiyorsa gerisi önemsiz.
2. **Nöbet ve fener:** OWN-22, DM'in bekleme ve eşya sözleriyle.
3. **Harita ve zemin:** OWN-23, OWN-24, OWN-25.
4. **Gece:** insanların kararması, sokak feneri, gece uyanık bir bekçi.
5. **Ev içi hayat ve yol:** ailelerin yemeği sayılan stoktan, deniz hatlarında karşılaşma, ölen sürücünün hattına yeni sürücü.

Tekrar koşma komutu teslim kaydının sonunda.

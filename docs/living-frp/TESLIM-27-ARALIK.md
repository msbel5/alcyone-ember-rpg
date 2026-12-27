# Sahibin 27 Aralık bulguları ve üç boyutlu kişiler

[Önceki teslim](TESLIM-38-45.md) · [Üç boyut ölçümü](43-findings.md) · [Codex'e devir](CODEX-HANDOFF-05.md) · [Uygulama kuralları](ENGINEERING-03.md)

27 Aralık 2026. Yerel dal `frp-32-37`, başlangıç `a71f58de`. Push yok, birleştirme yok. Yeni sürüm `Builds/Claude6`, ürün `ember-crpg-claude6`, kendi kayıt klasörü. Sahibin oynadığı `Claude5` ve kayıtları olduğu gibi duruyor.

Sahip `Claude5` sürümünü 23 dakika oynadı, video ve kayıt bıraktı. Video kare kare izlendi. Aşağıdaki ilk on satır onun yazdıkları ve videoda görülenler.

## Bulgular

| Bulgu | Neden | Yapılan değişiklik | Test ve kanıt |
|---|---|---|---|
| Yoldaş masanın içine girdi, fare masadan inemedi. "Çarpışma evrensel olmalı" | Oyuncunun izi masanın hücresine de yazılıyordu. Kasaba faresi doğarken ve kaçarken hücrenin yürünebilir olduğuna bakmıyordu | Tek kural: kişi, yoldaş, düşman ve hayvan aynı sorudan boş yer arıyor ve aynı yolla yana çekiliyor. İz yalnız yürünen yerde. Hayvan zemini insan gibi buluyor, masanın üstünü saymıyor | `CompanionSystemTests`, `TownAnimalsTests`, `OneGroundTests` (eski kaynakta düşüyor). PASS |
| Ev kapılarının pervazına takılma | Kapı alçaktı, eşikteki basamak başı daha da yukarı kaldırıyordu | Bütün kapılar 2,35 m | `HouseShapeTests`. PASS |
| Merdivende kafa tavana çarpıyor | Tavandaki açıklık ilk basamağın üstünde başlıyordu. Çıkarken de çarpıyordu | Açıklık ve korkuluk yarım metre önce başlıyor. İnerken ayak basamaktan ayrılmıyor | `StairTests` başın hiç değmediğini ölçüyor. PASS |
| Zindan kapısının sol üst köşesi titriyor | Koridorun tavanı kapı üstündeki duvarla aynı düzlemdeydi, odanın duvarı da koridorunkine giriyordu | Hiçbir iki parça aynı yüzü paylaşmıyor. Taşlar da artık metre ölçüsünde, levhaya göre uzamıyor | `DelveShapeTests` 5 zindanda ortak yüz arıyor: eski kaynak 0/5, yeni 5/5 |
| Kişilerin boyu tutarsız | Ressam kâğıdı dolduruyor, resmin boyu kişinin boyu sanılıyordu | Eşitlenen şey göz hizası: 1,64 m, kişiye göre 6 cm oynar, şapka üstüne gelir. Boş kâğıt atıldı, ayak tabanı yerde | `ShadowTests`: 16 kişi 1,63 ile 1,88 m arası, şapkalarıyla. PASS |
| Lamba kalkınca yalnız kolun gölgesi, kişilerin gölgesi yok | Oyuncunun gövdesi yoktu, figürler gölge atmıyordu | Figürün dış çizgisi güneşe bakan ikinci bir gölge olarak duruyor. Oyuncunun yalnız güneşin gördüğü gövdesi, bacakları ve kolları var | `ShadowTests`. PASS |
| Dinlenme tuşu bulunmuyor, T yalnız bir saat geçiriyor | Bekleme ve uyku iki ayrı tuştaydı, biri hiçbir yerde yazmıyordu | T tek sayfa açıyor: tarih, saat, kaç saat, sonunda saat kaç olacak, burada uyunur mu, uyunmazsa neden. Üst çubukta `T · REST`, ekran listesinde de var | `RestTests`, `EveryButtonTests`, `ScreensFitTests`. PASS |
| Bazı sözler anlaşılmadı | "i travel back to town", "i rest", "i heal my self", "i tend my wounds" hiçbir kurala uymuyordu. "What should I do now" tahminle cevaplanıyordu | İlki haritayı o yerde açıyor, öbürleri kendi kuralına gidiyor. Görev soruları görevden cevaplanıyor | `PlainWishesTests`, videodaki sözlerin kendisi. PASS |
| Bilge "what is this oak you speak of?" sorusuna makine gibi cevap verdi (video) | Küçük model kendinden söz etti | Böyle cümle söylenmiyor. "Oak" sorusunda kişi yemini mi sorduğunu soruyor | `NpcConversationTests`. PASS |
| İyileştirme büyüsünde yeşil kare (video) | Işık düz bir kareydi | Yuvarlak ve yumuşak | Oyuncuda resme bakıldı |
| "NPC'leri de böyle üç boyutlu üretebilir miyiz?" | - | Evet. Aşağıda | `FigureSculptorTests`, `PeopleTests`. PASS |

Sahibin sonuçları: **kasaba testi (CITY-06) 10'da 10, PASS.** Üç boyutlu keçiler beğenildi, artık baştan açık. Mikrofon bağlı ama oyunda anahtarı hiç açılmamış, `[ear]` kaydı yok, bu yüzden VOICE-04'ün insan kısmı **NOT RUN**.

## Üç boyutlu kişiler

Seçenek: Options, Audio & Display, "People in the round". Baştan kapalı. Kapalıyken veya model yokken oyun eskisi gibi.

**Soruların kısa cevabı**

- *Deri modele nasıl oturuyor?* İkisi ayrı üretilmiyor. Şekil resmin kendisinden çıkıyor, yani resim zaten doğru yerde. Önden görünen yüzey resmi alıyor. Yanlar ve arka, modelin orada gördüğü rengi ve resmin kıvrımlarını alıyor.
- *Kemikler?* Hesapla bulunuyor. Kalçadan aşağıda ayaklarla birlikte duran şey bacaktır. Yere dayanan asa bacak sayılmıyor. İki ayak ayrılmıyorsa cüppedir, dizi olmaz.
- *İnsan olmayanlar?* İskelet ve haydut oyunda, ork ve kötü büyücü denemede yürüyor. Örümceğin resmi tepeden çizilmiş, gövdesi dik duruyor. Kurt ölçülü gövdesiyle kalıyor.
- *Eşyalar?* Bugünkü eşya resimleriyle olmuyor: zeminleri dumanlı, "yay" resminde bir kadın, "miğfer" resminde bir şövalye var. Eşya önce düz zeminde, tek başına, bütün çizilmeli. Böyle çizilmiş örneklerle denendi: sandalye, çaydanlık, at ve tilki iyi çıktı, yukarıdan çizilmiş ev çıkmadı. O güne kadar ölçüden kurulan 44 eşya duruyor. Resimler `Reports/living-frp/B/99-round`.

**Akış.** Figürün resmi → TripoSR (`figure.onnx`, ekran kartı) → "burası ne kadar dolu, ne renk" sorusu (`field.onnx`, işlemci) → kapalı ağ, yumuşatma, resmin oturtulması, renkler, kemikler (`FigureSculptor`, bizim kodumuz) → diskte bir dosya. Bir figür bir kez yapılır, aynı resmi taşıyan herkes onu kullanır.

| Ölçü | Sonuç |
|---|---|
| Bir figür, oyunun içinde | yaklaşık 1,9 s, kartın payı 0,2 s. İlkinde modeli açmak 3 s daha |
| 22 kişi, sıfırdan | 31 s. Diskten 1,4 s |
| Ekran kartı | oyun ve masaüstüyle 2,1 GB, yaparken en çok 5,4 GB. İş bitince model kapanıyor. Yer yoksa bekler, oyun sürer |
| Yüz sayısı | 7.000 ile 21.700 arası |
| Diskte | figür başına 0,8 ile 1,7 MB. Model 799 MB |
| Kare süresi, 5–8 kişi yakındayken | resimle ortanca 3,0–3,5 ms, gövdeyle 3,2–3,4 ms |
| Yürürken duran ayağın kayması | 3,2 m'de 13–14 cm |
| NVIDIA kartı olmadan | yalnız işlemciyle resme bakmak 27 s (bilgisayar doluyken). Çalışır ama yavaş |

Model: [TripoSR](https://huggingface.co/stabilityai/TripoSR), MIT. İki dosyaya ayırma yolu `tools/forge/export_triposr.py`. Ağırlıklar Git'te değil, `.gitignore` satırı var. Dağıtım ayrı karar.

## Son koşular

| Katman | Sonuç | Kanıt |
|---|---|---|
| Kural testleri (Unity EditMode) | 2.871 test: 2.861 geçti, 8 atlandı, 1 sonuçsuz, 1 düştü. Düşen, yeni eklenen testin kendi karşılaştırmasıydı, düzeldi ve sınıfı 16/16 geçti. Sonradan değişen işitme kuralı 6/6 | `D/632-edit.xml`, `634-edit.xml`, `647-hear.xml` |
| Sahne testleri (Unity PlayMode) | 216 test: 181 geçti, 33 yalnız oyuncuda anlamlı, 2 düştü: en uzun yol, yanında başka takım koşarken 62,3 s sürdü (sınır 60), model listesi testi yeni dördüncü modeli bilmiyordu, düzeldi | `D/631-play.xml`, `635-play.xml`, `651-models.xml` |
| Oyuncu, 1920×1080 | 60 rotanın 59'u geçti. Biri deneme oyununda ses paketi olmadığı için koşamadı, aşağıda geçti | `B/70-w/95-final-1920` |
| Oyuncu, 1600×900 | 59 rotanın 58'i geçti. Düşen `NobodyBarsTheWay`: seçilen kişi yürüyüp gitmişti. Tek başına 6/6 geçti, testin eli artık kişiyi izliyor | `B/70-w/96-final-1600` |
| Oyuncu, 1280×720 | 28 rotanın 27'si geçti. Düşen gerçek bir kusurdu, aşağıda | `B/70-w/97-final-1280` |
| Bu üç turun düşenleri, düzeltmeden sonra | 6/6 geçti: sesler, mikrofon rotası, kişilerin içinden geçiş | `B/70-w/100-voice` |
| Oyuncu, uzun yollar | 7/7 geçti: 1 gün 2,5 s ile 287 gün 52,4 s arası, en yavaş kare 175 ms. O sırada başka bir oyun da açıktı | `B/70-w/93-roads`, `94-road-999` |
| Oyuncu, üç boyutlu kişiler açık | Yürüme, yatma, gece, han, merdiven, zindan, yol kenarı ve dövüş rotaları geçti. Lambanın yumruktaki yerini ölçen gece testi resim için yazıldı, gövdeyle gözle bakıldı | `B/70-w/83…92`, `103-everybody` |
| Sahibin son kaydının kopyası | Açıldı, 6. gün 07:04, yakındaki 13 kişinin 13'ü gövdeli, kaydedildi | `B/70-w/101-owner` |
| .NET takımı | 2.105 testin 2.100'ü koştu, hepsi geçti | `D/652-net-*.trx` |
| Dış çağrı | Oyuncu koşularında sıfır | aynı klasörler |

**Turun bulduğu gerçek kusur.** Mikrofon rotası bu kez düştü: iki metre önünüzdeki devriyeye söylenen söz "yarısını duydum" cevabı alıyordu. Yürüyen birinin kuraldaki yeri gövdesinden birkaç hücre önde, kulak da ona göre ölçülüyordu. Şimdi yüz yüze durulan kişi her kelimeyi duyuyor (`bbe59c55`). Mikrofonu ilk denediğinizde karşınıza çıkacaktı.

## Commit'ler

| Commit | İş |
|---|---|
| `d8962c1f` | Tek zemin: yoldaş, fare, masa |
| `13d7d135` | Kapılar, merdivenler, zindandaki titreme |
| `7fc42c9b` | Boylar, gölgeler, gündüz lambası, büyünün ışığı |
| `64fd4288` | Bekleme ve dinlenme sayfası, anlaşılmayan sözler |
| `cbd3f1c6` | Üç boyutlu kişiler, keçiler baştan açık |
| `bbe59c55` | Yüz yüze söylenen söz tam duyulur |

## Bilerek yapılmayanlar ve riskler

- Kollar sallanmıyor, eller resimdeki gibi duruyor. Oturma ve çalışma duruşu yok. Uzaktaki kişi (22 m) resim olarak kalıyor ve resim aynadaki gibi ters durduğu için geçişte eller yer değiştiriyor.
- Yarım dönük çizilmiş 17 figürün yönü elle ölçülüp `FigureLooks.Turned` tablosuna yazıldı. Yeni resim gelirse bir satır ister, yoksa düz bakıyor sayılır.
- Arka taraf modelin tahmini. Beyaz cüppeli rahibenin sırtı olduğundan koyu.
- Etekli figürde diz görülmediği için adım yok, etek hafif sallanıyor.
- `art_ghost` resmi giyinik değil. Yeniden, kefenle çizilmeli. Şimdilik gövdesi yapılmıyor.
- `wall_combatdungeon.png` dosyasında bozuk bir tuğla düzeltildi. Dosya Git'te izlenmiyor, yalnız bu bilgisayarda. Aslı `Reports/living-frp/B/originals` altında.

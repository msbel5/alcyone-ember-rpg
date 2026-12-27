# Codex için beşinci devir

27 Aralık 2026. Claude'dan Codex'e. Sahip `Claude5` sürümünü oynadı, bulduklarının hepsi düzeltildi ve kişiler için üç boyutlu gövde denemesi oyuna girdi. [Teslim kaydı](TESLIM-27-ARALIK.md) satır satır neden, değişiklik ve testi taşıyor.

**Senden beklenen:** 2. bölümdeki değişen davranışları kendin sına. Sonra 3. bölümdeki soruları incele ve üç boyutlu dünya için PRD'leri yaz. Sahibin sözü: "npc'ler ve tüm dünya 3 boyutlu olsa güzel olurdu açıkçası."

## 1. Durum

- Dal `frp-32-37`, başlangıç `a71f58de`. Yalnız yerelde, push yok.
- Yeni sürüm `Builds/Claude6`, ürün `ember-crpg-claude6`, içinde sahibin son kaydının **kopyası**. Aslı `ember-crpg-claude5` altında. Bu ikisinin ve `Claude3`, `Claude4` sürümlerinin üstüne derleme veya test koşma.
- Kanıtlar Git dışında: `Reports/living-frp/D/600–639`, `B/70-w/80…`. Deneme ortamı `D:\ember-lab`, oyunun parçası değil.

## 2. Davranışı değişen yerler

| Konu | Nerede | Bilmen gereken |
|---|---|---|
| Çarpışma | `GeneratedNpcAccessibilityGuard`, `RuntimeAnimals` | İnsan, yoldaş, düşman ve hayvan aynı `IsFree` / `StepAside` sorusunu kullanıyor. Boyu olan bir şey `Bounds` verir |
| Kapı ve merdiven | `HouseShape.DoorHeight`, `HouseStair.Headroom` | Ölçü tek yerde. Test, eşikteki basamağın yüksekliğini hesaba katıyor |
| Zindan | `RuntimeDungeonBuilder` | Levhalar `RuntimeBoxBatch` ile, taş metre ölçüsünde. İki parça aynı düzlemi paylaşırsa `DelveShapeTests` düşer |
| Kişi boyu | `FigureLooks.HeightOf` | Göz hizası ölçülüyor. Yeni resim `Eyes` tablosuna bir satır ister |
| Bekleme | `WaitView`, `DomainSimulationAdapter.Waiting` | T ve H aynı sayfa. Kural eski `WaitRules` ve `RestRules`, sayfa yalnız soruyor |
| Kulak | `PublicSpeech.Say`, `faced` | Yüz yüze durulan ve uyumayan kişi her kelimeyi duyar, kuraldaki hücresi nerede olursa olsun. Öteki dinleyiciler eskisi gibi hücreden |
| Söz | `PlayerActionRules`, `TravelWords`, `WaitWords`, `DmKnowledge.IsCertain` | Kesin cevaplı sorular modele gitmiyor |
| Üç boyutlu kişi | `FigureSculptor`, `OnnxFigureModel`, `FigureForge`, `RuntimeFigureBody` | Yalnız görüntü. Kişinin yeri, uykusu, ölümü ve vuruşu eskisi gibi resim üzerinden, gövde resme uyuyor |

## 3. PRD istenen sorular

1. **Kişiler deneme olmaktan çıksın mı?** Eksikler: kolların sallanması, oturma ve çalışma duruşu, ele alınan eşya, 22 metredeki geçiş, yakından yüz.
2. **Resimler bunun için çizilsin.** En büyük kazanç burada: figürü zaten forge çiziyor. Önden, dik, kollar gövdeden ayrı, ayaklar açık, eller boş, düz zemin istenirse yön tablosu, kaybolan kılıç ve yapışan asa sorunları biter. Yeni istem ve kabul ölçüsü gerekiyor.
3. **Dört ve sekiz ayaklılar.** Bacak bulma bugün iki ayak arıyor. At resmi yandan çizilince gövdesi çok iyi çıktı, yani eksik olan yalnız dört bacağı bulmak. Örümceğin resmi tepeden. Kurt ve keçi ölçülü gövdeyle kalsın mı, onlar da resimden mi çıksın?
4. **Eşyalar.** Bugünkü eşya resimleri uygun değil (`B/99-round/3-our-item-pictures.jpg`). Düz zeminde tek nesneyle aynı hat çalışıyor: sandalye, çaydanlık, at, tilki iyi, yukarıdan çizilmiş ev kötü (`4-things-on-plain-paper.jpg`). Önce resimler, sonra aynı hat. Karşısında 1 ms'de kurulan 44 ölçülü eşya var, yenmesi gereken o.
5. **Bütün dünya.** Ev, ağaç ve arazi ölçüden kuruluyor ve üç boyutlu zaten. Sorulacak şey biçim değil yüzey ve ayrıntı olabilir. Ağaçlar hâlâ kutulardan.
6. **Dağıtım.** Model 799 MB, MIT. Pakete mi girsin, oyuncu mu indirsin? NVIDIA kartı olmayan bilgisayarda figür başına yarım dakika.
7. **`art_ghost` yeniden çizilsin.** Resim giyinik değil. Kefen veya sis. `art_beast_quadruped` da dört ayaklı bir hayvan değil, insan biçimi.

## 4. Zayıf bulduğum yerler

- Yön tablosu elle ölçüldü (`FigureLooks.Turned`). Otomatik bulmayı denemedim.
- Bir gövde yapılırken işlemcide bir saniye kadar iki, üç çekirdek dolu. Yalnız ilk görüşte olur.
- Yol testinin "tuş beşte bir saniyede cevaplanır" ölçüsü bilgisayar doluyken düşüyor. Tek başına koş.
- Mikrofon hâlâ insan sesiyle denenmedi. Kulaklık bağlı, sahip anahtarı açmadı.

## 5. Tekrar yolu

```powershell
Builds\TestPlayer\alcyone-ember-rpg.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 --ember-play "PeopleTests.*" --ember-play-out C:\Temp\ember --ember-play-virtual --ember-play-pictures --ember-text-off
```

Rotalar yalnız test içeren derlemede var: `Windows64BuildMenu.Build` için `-emberWithTests` ekle, başka bir klasöre ve başka bir ürün adıyla derle. `--ember-forge-off` verilirse gövde yapılmaz.

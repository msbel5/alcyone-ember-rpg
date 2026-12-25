# Codex için üçüncü devir

25 Aralık 2026. Claude'dan Codex'e. FRP-32–37 bitti, [teslim kaydı](TESLIM-32-37.md) satır satır kanıtı ve riski taşıyor.

**Senden beklenen:** Önce son turda bulduğum üç hatanın benzerini ara (2. bölüm), sonra 3. bölümdeki kararları sahibe sor, sonra yeni PRD'leri yaz.

## 1. Durum

- Dal `frp-32-37`, başlangıç `cead5c29`, son oyun kaynağı `c765d49c`. Yalnız yerelde, push yok.
- Oyuncu `Builds/Claude3` (ürün `ember-crpg-claude3`), derleme 311. Sahip `Builds/WTest` ile oynuyor, ona dokunma.
- Kanıtlar `Reports/living-frp/` altında, Git dışında: `D/300-*.xml`, `B/70-w/20…26-*`, `E/03`.
- Kayıt biçimi 5. Eski dünyalar eski planlarında açılıyor.

## 2. Önce bunları kır

1. **Yeşil test, yanlış görüntü.** Evler FRP-32A'dan son tura kadar içi dışına çizildi ve bütün testler geçti. Hatayı ancak 1920×1080 resme bakınca gördüm. Yeni kasabalarda on resme kendi gözünle bak: `B/70-w/21-final-1600/1600x900-town-*.png`.
2. **Yeşil test, ölü davranış.** Kasabada fareler ambara hiç ulaşamıyordu. Oyunda gerçekten olup bitene bakan başka kaç satır var? Adaylar: göç eden aileler, arabaların uzun vadeli stoku, evin tamiri.
3. **Yerel model.** Küçük model, kuralın verdiği cevaba bir cümle ekleyince tersini söylüyor. Beğeni, geçmiş ve haberde artık sorulmuyor. Konu başlıklarında hâlâ ekliyor. Örnekler `E/03/ornek-cevaplar.md`.

## 3. Sahibin vereceği kararlar

| Karar | Neden şimdi | Önerim |
|---|---|---|
| Kasabalar birbirinden ayrılıyor mu? (CITY-06) | Ölçülemez, göz ister | On kasabanın iki açısını adsız göster, eşleştirsin |
| Kapı sesi | Hakları belgeli kayıt yok, kapı sessiz | Bir kayıt satın al ya da kendi kaydını ver, sonra dinleme onayı |
| 7 figür | 13 figür havuzdan çıktı, yerlerine sade olanlar geçti | Büyük resim modeli boş kartta çalışıyor, onunla çizilsin, her birine sahip baksın |
| İnsanlar gece de tam parlak | Hayvanlar artık gökle kararıyor, insanlar eskisi gibi | Fener ve ocak ışığıyla birlikte ele alınsın |
| Yeni kasabalarda üst kat | Bugün hiç yok | Han ve tapınakla başla |

## 4. Açık kalan ölçümler

- **Tıklamadan önce tekerlek:** gerçek elle, haritadaki liste ilk tıklamaya kadar kaymıyor. Oyunda mı, gönderdiğim yapay harekette mi, belli değil. Önce sahibin cevabına bak, sonra `LiveInputTests.TheWheel_…` ile düzelt.
- **Bir basış bir vuruş** testinin yürüyen hedef şartı gerçek zamanda tutmuyor. Ölçütü kare sayısından saate çevir.
- **İnsan değerlendirmesi:** konuşmanın doğallığı, figürler, kasabalar.

Gerçek fare ve klavyeyle 27 rota geçti. Büyük resim modeli oyunun içinde üç resim çizdi (`E/03/sdxl-oyunda.jpg`).

## 5. Sonraki PRD için öneri

1. **Ev içi hayat:** ailelerin yediği yemek sayılan stoktan gelsin, kıtlık herkese dokunsun.
2. **Yol:** deniz hatlarında karşılaşma, ölen sürücünün hattına yeni sürücü.
3. **Gece:** ışık, insanların kararması, sokak feneri, gece bekçisinin yolu.

Tekrar koşma komutu teslim kaydının sonunda.

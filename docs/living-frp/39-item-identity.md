# FRP-39 · Alınan eşya kaybolmasın

[İnceleme](REVIEW-04.md) · [Eşya ve hayvan](34-goods-and-animals.md) · R4-01 · P1 · Birleşim engeli

## Tekrar üretim

EditMode ve saf C# yolunda SettlementTradeServiceTests ile başla. Tohum 7, satıcı 17, tezgâh kimliği 1. Üçlü mum yığını kimlik 5001, birim fiyat 2, başlangıç 240 altın. Önce tüm çantayı mağazadan bağımsız kur. Bir mum alıp tamamını x=0'da bırak. Aynı tezgahtan bir mum daha alıp x=7'de bırak. Mevcut sonuç iki ayrı kayıt için 5002. İkinci noktada Take ilk noktaya çözümleniyor ve “far” dönüyor. WorldSaveMapper.ToData → ToWorld sonrası da aynı. Bu deneme saf kurallarda yapıldı. Ekranda oluşan gövde sayısını ayrıca ölç.

## 39A · Kimlik alanı

- SettlementTradeService.TryBuy ve TrySell, Goods.FreshId, Goods.Piece, LooseItemRules.LetGo/Find, WorldItemCatalog, RuntimeLooseItems, sandık, ganimet ve görev ödülü yollarını incele. Kimlik kapsamı bütün dünya olmalı. Tek başına o anda seçili çanta ile tezgâhın en yüksek kimliği yeterli değildir.
- Tekil eşya ve yığın kimliği ile tür kimliği ayrıdır. Tam transferde aynı örneğin kimliği korunur. Kısmi ayırmada yeni örneğe kullanılmayan kimlik verilir. Birleşen yığın sonrasında kaldırılan kimliğe bağlı başvurular geçerli kalmamalı. İki ayrı eşya yükleme, alışveriş veya yere bırakmayla aynı kimliği alamaz.
- Mevcut merkezi üreticiyi genişlet. Ayrı tezgâhlar, yolcu yükü, yerdeki, masadaki ve kaplardaki eşyalar, kuşanılmış parçalar ve kalıcı ödül referansları kapsam dışı kalmamalı. Her karede dünya envanteri tarama. Bir sayaç seçilirse kayda girsin, soğuk yüklemede en yüksek geçerli kimliğin gerisine düşmesin. Taşmada kısmi işlem yapma.
- Eşya sahibini, çalıntı işaretini, miktarını, kondisyonunu, konumunu ve o eşyaya bağlı suçu koru. Taşıma ile kopyalama ayrı işlemlerdir. İnceleme, fiyat sorma ve reddedilen işlem envanteri değiştirmez. İşlem kimliği ve hedef işlem anında doğrulanır.
- Eski v5 kayıtta çakışan iki örneği kararlı sırayla ayır. İlk geçerli referansı koru. Kalanlara yeni kimlik ata, gerçek bağlamla ilişkilendirilebilen referansları güncelle. Belirsiz bir referansı başka eşyanın sahibine yakıştırma. Kurtarma sırasında malları silme veya bir araya toplama. İkinci yüklemede yeni düzeltme yapılmamalı.

## 39B · Doğrulama

| ID | Ölçülebilir kabul |
|---|---|
| ITEM-01 | Yukarıdaki tekrar yolunda mağazada bir, yerde iki mum, oyuncuda 236 altın. İki ayrı kimlik ve iki erişilebilir gövde. İkisini ters sırada al. Tekrarlanan giriş yeni mal vermez |
| ITEM-02 | Aynı akışı farklı dükkânlar, gezgin, masa, sandık, düşman ganimeti ve iki ayrı zindan ödülüyle dene. Miktar, kasa ve kayıtlı sahip tutarlı |
| ITEM-03 | Eski çakışan v5 örneği, yeni kayıt, soğuk açılış ve ikinci açılış. Veriler aynı, iki ayrı etkileşim çalışıyor, eski dosya korundu |
| ITEM-04 | Windows oyuncusunda E ve yazıyla birer tur. Nesneye bakınca doğru yığının sayısı görünür. Uzak nesneye el uzatma, çift tık, çanta dolu ve satış reddi sayı veya ücret değiştirmez |
| ITEM-05 | Yeni fener, görev öğesi, ikinci satıcı ve yolculukta bırakılan eşya aynı kimlik denetiminden geçer. Üç kayıt döngüsünde yinelenen canlı kimlik sıfır |

Tamamlama kaydında görünen, veri deposundaki ve kayda geçen kimlikleri karşılaştır. Yalnız kaybolan görünümü yeniden çizerek kayıttaki hatayı saklama.

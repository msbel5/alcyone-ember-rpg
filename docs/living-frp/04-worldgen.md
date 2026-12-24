# FRP-04 · Kişisel dünya, coğrafya, tarih ve başlangıç üretimi

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-03  
Kodda başlangıç noktaları · WorldgenParameters.ForShortAdventure, WorldgenService.ShortAdventure, PlanetWorldService, WorldGenesisMapper, OverlandWorldgen, DomainSimulationAdapter.Worldgen

## Hedef

Aynı dünyayı paylaşan iki oyuncunun kişisel bağları farklı olabilir. Üretim, harita önizlemesi, görülen yerleşim ve kayıt aynı kimliklere dayanır.

## Üretim sözleşmesi

1. Seed, mod, stil, tür ve üretim sürümü fiziksel dünyanın anahtarıdır. Kişisel profil ikinci girdidir. Dünya önbelleğinde mod veya stil farklıysa eski sonuç okunmaz. NPC görsel ve hikâye anahtarları ayrıca kişiliği içerir.
2. Küçük modda hedef 16 yerleşik NPC, bir kasaba, karadan ulaşılabilir tek komşu mahzen. Simülasyonun saydığı canlı sakinler, görsel temsil ve üretilmiş isim listesi tutarlı olmalı. Savaş yaratıkları ve oyuncu nüfusa dahil edilmez.
3. Demirci, bilge, hancı, muhafız, tüccar, şifacı ve gıda üreticileri erişilebilir olmalı. Rol kimliği baskın mesleği belirler. Görev bağlamı gerçek ActorId ile çözülür. Aynı role sahip ikinci NPC'ye yanlış geçmiş aktarılmaz.
4. Atmosfer iklimi ve malzemeyi, çağrı toplumsal çatışmayı, başlangıç fiziksel doğma noktasını belirler. Cevaplar en az bir önceden tanıdık, bir kuşkulu ilişki, kayıp kişi ve politik çıkarı etkiler. Dün gerçekleşmiş bilgi ile oyuncunun henüz bilmediği gerçek ayrı tutulur.
5. Kuruluş, yer altı geçidinin keşfi ve yakın tarihli kayıp gibi en az üç birbirine bağlı olay üret. Her olayın yer, zaman, taraf ve bilgi kaynağı bulunur. AI bu doğrulanmış çekirdeğin adlarını ve ayrıntılarını zenginleştirebilir. Kabul edilmiş içerik kayıtla sabit kalır.
6. Büyük modda gezegensel üretime, eski seed'lere ve geçmiş kayıtlara dokunma. Küçük dünyada arka planda tam gezegen ve yüzlerce NPC üretme.

## Kabul

- WORLD-01 · En az 0, 42 ve uint.MaxValue ile desteklenen stil/tür çiftlerinde iki yerleşim, ulaşılabilir kara, 12–20 sakin ve geçerli kimlikler.
- WORLD-02 · Önizleme, başlangıç ve soğuk yüklemede isim, hedef, nüfus, coğrafya ve bağlar eşleşir.
- WORLD-03 · Aynı seed ile farklı cevaplarda ilk beş dakika içinde iki görünür fark ve bir mekanik fark. Büyük modda iki yerleşim sınırı yok.

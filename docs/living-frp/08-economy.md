# FRP-08 · Tarımdan pazara, üretim, ticaret ve koloni görünümü

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-07  
Kodda başlangıç noktaları · PlantingSystem, PlantGrowthSystem, FarmingJobRequestFactory, RecipeSystem, DomainSimulationAdapter.Trade, DomainSimulationAdapter.Crafting, ColonyView

## Değer zinciri

Oyuncu tarladaki hasatla hanın stoğu arasında bağ kurabilmeli. Kıtlık, hırsızlık ve yardım kararları ekonomik sonuca dönüşür. Küçük macerada koloni yönetimi zorunlu bir eğitim ekranı olmaz.

## İşlevler

- Ekim uygun hücre, mevsim/koşul, tohum ve işgücü ister. Bir ekim eylemi bir kez kaynak tüketir. Büyüme oyun zamanından hesaplanır. Olgun ürün hasat edilince aynı bitki ikinci kez ürün vermez.
- Hasat miktarı ve varış deposu kayıtlı olmalı. Taşınan ve rezerve mal satılamaz. Hanın yemeği ve pazarın satış teklifi aynı kaynağı bağımsız çoğaltamaz.
- Tüccar alım ve satımında fiyat, adet, toplam, oyuncu ve tüccar kapasitesi görünür. Onay anında stok, sahiplik ve bakiye tekrar doğrulanır. Başarısız işlem iki tarafı da aynı durumda bırakır. Konuşmayı kapatmak satın alma sayılmaz.
- Üretim ekranında mevcut tarif, gereken alet/tezgâh, eksikler ve çıktı gösterilir. Başlangıçta ayrılan girdiler tamamlanma veya kesilme sırasında tek kez hesaplanır. Üretilen eşya ekipman ve görev sistemlerince tanınır.
- Koloni görünümü bulunulan kasabanın çalışanlarını, yiyeceğini ve son sorununu canlı veriden okur. Yetkisiz komutlar gizlenir veya gerekçeli kilitlidir. Kaynağı olmayan 0/0 satırları çıkarılır.
- Kıtlık ve yardım ilgili mağaza, söylenti ve tanıkların gözlemlerine girer. Gizli stok sayıları herkesin konuşmasına eklenmez.

## Kabul

- ECO-01 · Tohumdan hasada, depodan bir öğüne kadar miktar muhasebesi. Hasat öncesi kayıt ve sonrasındaki yüklemede ikinci hasat yok.
- ECO-02 · Yetersiz para, dolu çanta, değişmiş fiyat ve aynı son ürüne iki alıcı. Geçerli tek işlem dışında altın ve stok değişmiyor.
- ECO-03 · Bir eşya üret, kuşan veya sat. Kayıt sonrasında girdi, çıktı, altın, görev ve koloni sayıları tutarlı.

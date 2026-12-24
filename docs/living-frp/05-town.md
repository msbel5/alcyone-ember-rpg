# FRP-05 · Kasaba, fiziksel yerleşim ve görsel yön

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-04  
Kodda başlangıç noktaları · WorldSceneDirector, RuntimeTerrainBuilder, RuntimeBuildingBuilder, RuntimeFunctionalInteriors, RuntimeMaterialPalette, RuntimeLightingRig, GeneratedNpcAccessibilityGuard

## Sahne hedefi

İlk kare oyuncuya ayağının bastığı zemini, yolun nereye gittiğini ve yardım isteyebileceği insanı gösterir. Yağmurlu gündüzde bile hancı, muhafız ve ev girişleri okunur. İlk bakış için ekranın ortası boş bir duvar, masa veya direk olamaz.

## Yerleşim kuralları

- Mevcut birinci şahıs ve resimli karakter estetiğini koru. Meydan, han, atölye, pazar ve karanlık geçide giden yol farklı siluet ve işaretlerle ayrılır. Yürünebilir zemin dokusu yakın, orta ve uzak planda kesilmeden devam eder. Açık renkli ufuk, yansıtıcı beyaz zemin ve havada duran temel hatalarını kontrol et.
- Başlangıç etiketini sahne anchor'ına çöz. Tavern seçildiğinde hanın erişilebilir eşiği ve kapıya bakış, forge için güvenli atölye yaklaşımı, crossroads için açık kavşak. Kapsül çakışıyorsa deterministik yakın boş nokta ve görünür hedef kullan.
- Yerleşim geometrisi ile navigasyon aynı kapı genişliklerini kullanır. Kapı iki taraftan açılır. Yürüme hattı karakter kapsülünün çapından geniştir. Kapanan kapı oyuncuyu sıkıştırmaz. İç mekândaki görevli içeride kalabilir.
- Billboard ayağını gerçek yürüme yüzeyine oturt. Kuyu, çatı, masa, başka aktör ve tetik hacmi zemin değildir. Konum düzeltmesi görünüm ve etkileşim menzilini birlikte günceller. Önceki karede yapılan düzeltme her karede tekrar eklenmez.
- Aynı yürüyüşte yağmur, gün ışığı, gece feneri, iç mekân gölgesi ve tabela okunurluğunu dengele. Farklı mahallelerde aynı malzeme paletini sürdür. AI görselleri gelmediğinde de mimari işlevler ayırt edilebilir.

## Kabul

- TOWN-01 · En az üç seed ve her başlangıç türünde kapsül engel dışında. Spawn → han → meydan → atölye → çıkış rotası yürünür.
- TOWN-02 · NPC'nin başı veya ayağı katı cisme girmiyor. Han masasında duran görevliye kapıdan konuşulamıyor, yanına gelince E çalışıyor.
- TOWN-03 · Aynı koordinattan gündüz/gece/yağmur ve giriş-çıkış ekranları. Kamera transformu değiştirilmeden 360 derece turda kayan zemin, boş gökyüzü dikişi ve kaybolan kapı yok.

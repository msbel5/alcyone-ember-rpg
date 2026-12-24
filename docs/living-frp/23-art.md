# FRP-23 · Üretken sanat, portreler ve görsel süreklilik

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-03, FRP-04, FRP-21, FRP-22  
Kodda başlangıç noktaları · NpcLikeness, IAssetForge, AssetForgeCache, PlayerPortraitHandoff, GeneratedAssetProvenance, DomainSimulationAdapter.WorldProjection, EmberWorldHost.Sprites

## Sanat hedefi

Bir aktörü sokakta görüp diyalog portresinden tanıyabilmeliyim. Portre, dünyadaki tam boy karakter ve günlük resmi aynı yaş, siluet, saç, giysi, palet ve ayırt edici nesneyi taşımalı. Kasabanın tarihi, iklimi ve kişisel hikâye resimlere yansır.

## Kimlik ve işleme

1. Dünya kimliği, ActorId, rol, onaylı görünüş ayrıntıları, stil, portre seed'i ve prompt sürümünü kalıcı tanımda birleştir. Aynı adlı iki kişi farklı aktörlerdir. Ekran açılma sayısı, gün ve model cevabının geliş sırası kimliği değiştirmez.
2. Portre, tam boy sprite, önemli eşya ve hikâye illüstrasyonu için ayrı görev türleri ve kadrajlar kullan. Portrede yüz okunur. Billboard tek figürdür, ayak tabanı ve saydamlık doğrudur. Envanter ikonu NPC yüzüne düşmez.
3. Önce kayıtlı onaylı görüntü, sonra doğrulanmış yerel cache, sonra seçilmiş üretici. Geçici görsel açıkça geçicidir. Dosya bozuksa kayda zarar vermeden yenileme öner. Ücretli yeniden üretim için onay al.
4. Oyuncu portresini yeniden attığında yalnız yeni seçim kabul edilir. Dünya oluşturma sırasında son onaylı portreyi karakter kâğıdına taşı. Görüntü geç dönerse yalnız aynı profil ve seed bekliyorsa güncelle.
5. Yakında görünen ilk aktörü öne al. Kamera dışındaki tüm nüfusa aynı anda iş açma. Bellek içi doku sınırı ve serbest bırakma politikası olmalı. Diskte model, kaynak ve sürüm bilgisi korunur. Anahtar ve özel metin tutulmaz.
6. Hikâye görseli gerçek olaya bağlıdır. Kurtarılmamış biri finalde gösterilmez. Stil ve kişilik bağları görünür olmalı. Statik kütüphaneden rastgele seçim tek başına üretim kabulü değildir.

## Kabul

- ART-01 · Aynı kişiyi sokakta, konuşmada, ikinci karşılaşmada ve yeniden yüklemede karşılaştır. Kimlik tutarlı, ikinci karşılaşmada yeni ücretli istek yok.
- ART-02 · Üç portreyi hızlı sırayla yenile, cevapları ters sırayla döndür. Son kabul edilen kazanır. İki farklı kişilik görünür farklılık sağlar.
- ART-03 · Yerel ve uzak sağlayıcıda ayrı temiz-cache testi. Oyuncu, NPC, önemli nesne ve bir hikâye görselinin gerçek üretim kanıtı alınır. Bozuk çıktı ana oyunu durdurmaz.

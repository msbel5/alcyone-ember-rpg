# FRP-20 · Kalıcı kayıt, eski sürüm ve sahne tutarlılığı

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-03, FRP-04  
Kodda başlangıç noktaları · WorldSaveData.*, WorldSaveMapper.*, WorldState.CopyFrom, WorldSaveRehydration, DomainSimulationAdapter.Save, EmberSaveService.Load

## Dayanıklılık ilkesi

Oyuncu oyunu kapatıp geri geldiğinde oyuna ait olgular, yaralar, hatıralar ve ödeme sonuçları aynı kalır. Kaydı yüklemek yeni dünya üretimi gibi görünmemeli.

## Asgari kalıcı içerik

- Kayıt sürümü, mod, dünya/portre seed'leri, üretim sürümü, yerleşim kimliği, saat, RNG ve güvenli fiziksel konum/yön.
- Karakterin ham profili, onaylı portre, sınıf/özellikler, etkili değerler, yaralar, XP, bilinen büyüler ve süreli etkiler.
- Aktör kimlikleri, konum, yaşam, işler, kaynaklar, ilişkiler, tanık ve söylenti kaynağı, parti üyeleri, deneme sonuçları ve kişisel olgular.
- Envanter örnekleri, yuvalar, sandıklar, anahtar, mühür, mahzen ve düşman durumları. MainQuest aşaması, tanık, yemin teklifi/kabulü, kapı, eve dönüş ve ödül tekilliği.
- Model oturumu, API anahtarı, bekleyen istek, GPU nesnesi, imleç kilidi ve ham sağlayıcı cevabı kayda girmez.

## Yükleme ve göç

1. Mevcut sürümleyiciyi genişlet. Her alan için export → DTO → import → CopyFrom → rehydrate → görünen UI zincirini doğrula. Enum sayıları yer değiştirmez. Eski kaydın eksik küçük mod bayrağı büyük dünya olarak yorumlanır.
2. Önce yeni geçici duruma oku ve doğrula. Geçersiz sürüm, kesik dosya ve kırık ilişki varsa eski canlı oyunu bozmadan açıklama ver. Başarılı yeni kayıt doğrulanmadan tek sağlam kaydı ezme. Otomatik ve kullanıcı kaydını ayır.
3. Farklı seed veya mod yükleniyorsa üretim önbelleğini geçersiz kıl. Hedef dünya ve saat kurulmadan SceneDirector çağırma. Aynı Unity sahnesi olsa bile kasaba ve mahzen geometrisi farklı olabilir.
4. Yükleme sürecinde konuşma, eski model işi, ses ve hedef seçimi iptal edilir. Kaybolan görsel cache oyun olgularını veya yüz tanımını değiştirmez. Satın alınmış uzak üretimi otomatik tekrar çağırma.
5. Seyahat varış kaydı hedef sahnenin güvenli spawn noktasından sonra alınır. Taslaktaki TravelRoutine içinde eski sahneden Save çağrısını özellikle denetle.

## Kabul

- SAVE-01 · Önceki sürüm büyük dünya kaydı, yeni küçük dünya kaydı, her görev adımı ve savaş sonrası kayıt. Sıcak yükleme ile tamamen kapatıp açma eşdeğer.
- SAVE-02 · Bilinmeyen sürüm, yarım dosya, eksik görsel, yarım işlem ve bekleyen AI yanıtı. Eski kayıt korunur. Geç yanıt işlenmez.
- SAVE-03 · Aynı kayıt iki kez yüklenir. Sonraki ilgili zar, envanter, görev, NPC tanıklığı ve ödül durumu değişmez.

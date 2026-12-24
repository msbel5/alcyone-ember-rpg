# Ember · Üçüncü tur için uygulama kuralları

[Ortak sözleşmeler](CONTRACTS.md) · [İnceleme ve sıra](REVIEW-03.md) · [Doğrulama](37-proof-and-runtime.md)

## Tek sorumluluk, tek doğru kaynak

Oyuncu pencereyi kırdığında odadaki kişinin sesi duyması, birinin cam parçalarına basması ve ertesi gün aynı kırığı görmemiz aynı olayın sonuçlarıdır. Bir arayüz düğmesinin yerel boolean alanı bunları belirleyemez. E, serbest metin ve NPC eylemi aynı dünya kuralına ulaşır. Dünya kaydı yüklenince görünüm yeniden kurulabilir.

| Sınır | Sahip olduğu bilgi | Dışarıda kalacak iş |
|---|---|---|
| Domain | Sabit kimlik, konum, içerik, durum ve koşullar | Unity, dosya erişimi, servis arama, metin üretimi |
| Simulation | İzin, menzil, bedel, zar, sonuç ve oyun olayları | Ekran metni, prefab, ses, model çağrısı |
| Mevcut adaptör | Girdi, hedef adayı, komut, gözlenebilir sonuç | İkinci envanter, ikinci suç hesabı, bağımsız RNG |
| Presentation | Yakınlık ve görüş ölçümü, seçim, görüntü, ses, günlük özeti | Altın, görev, kilit veya ün değiştirmek |
| Kayıt ve içerik | Sürüm, eski kaydı dönüştürme, kaynakları çözme | Yeni oyun etkisi üretmek, geçmişi yeniden zarla belirlemek |

## Var olan kodu genişletme yolu

1. Girdiden kayda kadar mevcut çağrı zincirini ve testini bul. Örneğin TownPlan, RuntimeBuildingBuilder, MerchantTradeService, PlayerActionRules, StorySpeech, WorldSaveMapper ve RoadEvents. Önce mevcut davranışı kırmızı testle göster.
2. Nesne yöneliminde nesne kendi geçerli durumunu korur. Kapı izni ile eşya sahipliğini yalnızca ortak kimlik ve erişim sözleşmesinde buluştur. Bütün türlere Open, Trade, Attack ekleyen bir temel sınıf kurma. Yapamadığı eylemi vaat eden bir alt tür oluşturma.
3. Girdi için küçük bir komut değeri kullan. Durum geçişi için tek kural yolunu çağır. Kilitli ve kilitsiz geçişlerin farklı sonuç üretmesi basit bir koşulla çözülebiliyorsa ayrı sınıf açma. Birden fazla değişebilen algoritma varsa küçük bir Strategy sınırı uygundur. Örneğin iki plan sürümü veya farklı duruma göre erişim kararı. Bağımlılık yönü çekirdeğe doğru olsun.
4. Birlikte değişen alanları bütün tut. Oyuncuya sunulan önizleme etkisizdir. Onay anında gerçek girdiler yeniden okunur. Sonuç kaydı, stok, maliyet ve anı birbirinden kopmaz. Sunum olayı işlem tamamlanınca yayımlanır. Aboneliği sahne kapanınca kaldır.
5. Kayıtlı olgudan yalnızca gözlemcinin bildiği kısmı NPC ve DM bağlamına ver. Model önerileri kapalı fiil listesiyle ve geçerli hedeflerle sınırlı. Serbest metin hiçbir koşulda doğrudan komut, kod, nesne kimliği veya yetki oluşturmaz.

## Dosya boyutu ve günlük

- En az satırla anlaşılır çözümü yaz. Bir dosya bir ana davranış veya tür ailesi taşısın. Yeni üretim dosyasında yaklaşık 150–200 etkin satırı, metotta 30–40 satırı geçtiğinde ikinci sorumluluk var mı incele. Bunlar inceleme işaretleri. Satır sıkıştırma, gereksiz partial parçaları ve tek çağrılı geçiş sınıflarıyla sayıyı düşürme. Özellikle RoadNetwork, DomainSimulationAdapter.Travel ve InGameUiController içine yeni sistem yığma.
- Yardımcı işlev önce kullanıldığı türde private ve saf olsun. Aynı anlamı taşıyan ikinci kullanım çıkarsa mevcut sahip sınıfa veya dar kapsamlı bir yardımcıya taşı. Mesafe, yön, para, depo ve oyun zamanı dönüşümlerinde mevcut birimleri ve hesapları kullan. Utils, Common veya Manager adında her işi toplayan sınıf, servis bulucu, ikinci olay altyapısı ve yeni genel DI çatısı ekleme.
- Her yeni dosyanın sorumluluğunu ve dışarıya açık kuralın önemli değişmezini kısa yorumla belirt. Özellikle birimler, işlem sırası, yeniden yükleme ve tekrar deneme gerekçesini açıkla. Açık kodu satır satır çevirmeden İngilizce proje üslubunu sürdür.
- Her oyuncu akışı gözlenebilir olmalı. Mevcut EmberLog ve oyun olayı yollarında karar sınırında bir kez yaz. Saf yardımcı aynı kararı tekrar günlüğe basmaz. Örnek alanlar `action=take actor=17 target=42 quantity=1 result=denied reason=blocked tick=…`. Bir hatayı izlemeye yetecek kadar yaz. Ham konuşma, prompt, anahtar, hesap, bilgisayar adı, dosya yolu ve kişisel kayıt içeriği yok. Saniyede yüzlerce aynı satır yok. Beklenen ret tanı düzeyinde, kurtarılan bozuk kayıt uyarı, başarısız kayıt hata düzeyinde.
- Kayda giren kimlik için Transform adı, dizi sırası, yerelleştirilmiş metin, GetHashCode ve duvar saati kullanma. Aynı tohum, aynı sürüm ve aynı komutlar başka kare hızında da aynı sonucu vermeli.

## Her küçük teslimde

- Değişen kuralın doğru, ret, eski kayıt ve tekrar çağrı denemelerini yap. Dünya değişiyorsa JSON gidiş dönüşü ve soğuk yükleme ekle. Sunum varsa sahnede ve yeni oyuncuda da çalıştır. Etiketi görünen ama arkası çalışmayan eylem kabul edilmez.
- PRD maddesi, değişen dosyalar, önceki başarısız sonuç, düzeltme sonrası ölçüm, önceki kayıt etkisi ve açık risk raporlansın. Dosya büyüdüyse gerekçe ve hangi sorumluluğun taşındığı yazılsın. Test ve değişiklik aynı bağımsız commit'te olsun.
- FieldOwnershipRegistry bazı yazma noktalarını dosya, satır ve tam çağrıyla izler. Satırlar kaydıysa önce eski ve yeni çağrı metinlerini karşılaştır. Aynı çağrı için yalnız konumu güncelle. Yeni bir yazıcıyı testi geçirmek için doğrudan izin listesine ekleme. FieldOwnershipRegistryTests grubunu çalıştır.
- Mevcut veriyi kurtarmak için doğrudan oyuncu kaydını kullanma. Ayrı üründe test kaydı üret. Yanıltıcı başarı, kabul sınırını gevşetme ve istisnayı sessizce yutma yok.

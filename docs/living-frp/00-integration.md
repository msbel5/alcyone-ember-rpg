# FRP-00 · Çalışma ağacını kurtarma ve derleme

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · Mevcut çalışma ağacı  
Kodda başlangıç noktaları · DomainSimulationAdapter.PersonalStory, EmberWorldHost, EmberSaveService, Windows64BuildMenu, Logs/living1.log

## İlk teslim

Açık işlerin üstüne güvenle devam edilebilen, derlenen ve test seçebilen bir Unity projesi. Başlangıç noktası D sürücüsündeki **yerel değişiklikler dahil** proje. Sadece GitHub'dan alınan fcf64656, bu işin öncesidir. Çalışma ağacında taslaklar yoksa önce yerel kopya ile farkı bildir. Eksik kodu tamamlanmış sayma.

## Uygulama sırası

1. Branch, HEAD, izlenen ve izlenmeyen dosyaları listele. Profile, PersonalStory, PlayerActionRules, ShortAdventure, OpenRouterSession ve ember_input.py dosyalarının varlığını kontrol et. Başlangıç farkını koru. Unity kaynaklarına ait izlenmeyen .meta dosyalarını kaybetme.
2. Son çalıştırmada Unity 6000.3.13f1 testlere ulaşmadan durdu. PersonalStory.cs içindeki ActorId kullanımlarında CS0246 çıktı. Tür EmberCrpg.Domain.Core altında. TryHandleStoryTopic başarılı anlatım kolunda CS0161 verdi. Tanınan konu işlendiğinde true, konu bu işleyiciye ait değilse false dönmeli. Bu hataları güncel kaynak üzerinde yeniden kontrol et. Başka hata yok varsayma.
3. Sahne çağrılarını izle. Yeni oyun için mod → seed → hydration → profil → kişisel giriş → ilk tick → fiziksel sahne. Devam için kayıt → profil ve harita → saat → sahne. Seyahat için canlı dünya → hedef sahne → varış kaydı. Her yol tek adaptör ve tek oyuncu oluşturmalı.
4. EditMode derlemesi temizlendikten sonra test filtrelerinin gerçekten test seçtiğini XML üzerinden doğrula. Başarısız testi silerek, koşulsuz atlayarak veya kanıt sürücüsünde durumu değiştirerek ilerleme.
5. Testlerden sonra yeni, ayrı bir yerel Windows çıktısı üret. Önceki çalışabilir build'i yedek olarak koru. Çalıştırdığın exe ve Managed DLL'lerinin tarihini, kaynak farkını ve sürümü kaydet.

## Kabul

- INT-01 · Aynı proje iki kez açıldığında derleme hatası, kırık GUID veya yeni kayıp referans yok.
- INT-02 · En az bir Domain ve bir Presentation testi Unity XML'inde gerçekten çalışmış. Bağımsız .NET testleri ayrı kaydedilmiş.
- INT-03 · Normal Windows başlangıcı menüyü gösteriyor. Kapatıp yeniden açma temiz. Eksik model ve eksik kayıt çökmeye yol açmıyor.
- INT-04 · Eski test projesinin açık dosya listesi varsa yeni derleme birimlerini doğru katmana ekle. Unity'ye özel testleri Unity'de tut, saf C# kapsamını daraltma.

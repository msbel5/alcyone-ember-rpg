# FRP-34 · Görünen mal, yerel dükkân ve hayvanlar

[İnceleme](REVIEW-03.md) · [Uygulama](ENGINEERING-03.md) · [FRP-33](33-interactions.md) · OWN-18, TUR-04

## Deneyim

Oyuncu tezgahta gördüğü son mumu alır. Mum tezgâhtan kalkar. Başka dükkâna girdiğinde ilk dükkânın kasasını görmez. Depodaki fareye bakıp kayıp buğdayın nedenini anlayabilir. Eşyalar küçük üç boyutlu nesneler, hayvanlar insanlarla uyumlu yönlü iki boyutlu figürler olarak sunulur.

## 34A · Malın sahibi ve miktarı

- WorldState.MerchantInventory ve MerchantGold kullanan tüm yolları listele. MerchantTradeService, SettlementTradeService, özel izin belgesi, arayüz önizlemesi, al/sat, stok yenileme, ganimet ve kayıt aynı gerçek sahibin stok ve kasasını kullanır. Yerleşim, dükkân/tezgâh ve satıcı kimliği ayrı. Bir kişinin iki şubesi varsa kasa paylaşımı ancak açık bir oyun kuralıyla olur.
- FRP-33 taşıma ve sahiplik kuralını kullan. Toptan depo, perakende stoğu, yolcu yükü ve oyuncu çantası birbiriyle karışamaz. Tezgahtaki nesne gerçek stok satırına görünüm sağlar. Yüklemede veya kameradan çıkınca çoğalmaz. Teşhirde aynı türden tek temsilci ve gerçek miktar kabul edilir. Satışı yapılabilen her tür etiket, 3B biçim, bedel ve mevcut sayıyla bulunabilir.
- Başlangıç malları mevcut yasal içerik kataloğundan, yerel üretim, ithalat, meslek ve erişimle seçilir. İlk kabulde güncel satılabilir 24 türün her birini en az bir yerde göster. Katalog farklıysa farkın nedenini listele. Arşivdeki yüzlerce tanımı topluca etkinleştirme. Kullanım ve dağıtım kanıtı olmayan görsel veya veri dışarıda kalır.
- Alışveriş öncesi iki tarafın miktar, para, yük kapasitesi, yetki ve mesafesini kontrol et. İşlem tam birim ve oyun para biriminde yürür. Sıfır, negatif, büyük sayıda taşma ve fiyatın son anda değişmesi reddedilir. Mal ve bedel birlikte geçer. İlk teklif değiştiyse yeni onay iste. Çalıntı mal görünümü ve suç sonucu ticaret yoluyla kendiliğinden silinmez.
- Stok ikmali etkin üretim, depo, gelen kervan veya kaynağı belirli teslimattır. Sahnenin yeniden kurulması teslimat değildir. İşlem sırasında kişinin veya dükkânın kapanması halinde değişiklik olmaz.

## 34B · Kayıt geçişi

WorldSaveMapper.Economy, WorldState.CopyFrom ve yeniden yükleme adımlarında tüccar kimliği, kasa, yığın, köken, son işlem, konum ve tüketim korunur. Eski dünya kasası ve envanteri yalnız bir defa taşınır. Önce eski kayıttaki gerçek bağlı satıcıya, yoksa sabit kimlikle belirlenmiş tek bir mevcut tezgâha aktar. Uygun hedef yoksa kayıtlı emanette tut. Her tüccara kopyalama. Diğer dükkânların ilk ikmalini ayrı ve izlenebilir kaynaktan yap. Geçiş tekrar çalışınca değer artmaz. Özel görev malını kaybettirme.

## 34C · Hayvanın davranışı görüntüde karşılık bulur

1. AmbientLifeSystem'daki fare ve kediyle başla. O anda ilgili bölgede canlı bir hayvan varsa tek kimlik ve tek görünüm vardır. Başka bölgedeyken simülasyon devam eder. Yaklaşınca ikinci bir hayvan doğmaz. Tür, duruş, ayak hizası ve ölçek rolüyle uyumlu olmalı. Mahzen kurduna insan gövdesi atanamaz.
2. Fare hedefi gerçek depodur. Bir birim buğday kaybı tek olaydır. Oyuncu tanıksa gözlem, değilse daha sonra kemirilmiş çuval gibi bir iz öğrenebilir. Kedi yaklaşır, farenin davranışını değiştirir. Kediye yaklaşma ve okşama mesafe, sahiplik, korku ve güvenle sınırlı. Başarısız yaklaşma ilişkiyi değiştirebilir. DM görünmeyen bir olayı kesin bilgi olarak sızdırmaz.
3. Sonra en az bir evcil çiftlik türü ve uygun bir yaban türü ekle. Örneğin keçi ve geyik. Nüfus dağılımı tohum, biyom, gıda ve barınma ile ilişkili. Her yerde aynı sayıda hayvan üretme. Şehir duvarı, deniz, kapalı ahır, dolu geçit ve kayalıkta doğma denetimleri oyuncuyla aynı planı kullanır.
4. Uzak varlıkları her karede güncelleme. Görsel havuz yeniden kullanıldığında kimlik ve abonelikleri sıfırla. Gerekli olguları kaydet, görünümün anlık motor nesnelerini kaydetme.

## Kabul

| ID | Deneme ve ölçüt |
|---|---|
| GOODS-01 | İki kasaba ve aynı kasabada iki satıcı. A'nın son tuzunu satın al, başka yere sat, dön. Altın ve mal toplamı işlem günlüğüyle birebir. A ve B kasa/ürün kimlikleri farklı |
| GOODS-02 | Görselden ve listeden ayrı turlarda aynı yığın alınır. Son birim giderse görünüm ve etkileşim kalkar. Dolu çanta, çift tık, iptal ve satıcı yokken kısmi işlem sayısı sıfır |
| GOODS-03 | Eski kaydı üç kez aç/kaydet. İlk aktarım bir defa, aynı altın ve benzersiz kimlikler. İzin belgesi ve görev alışverişi normal koşulda çalışır |
| LIFE3-01 | İki gün boyunca aynı depodaki fare, kedi, buğday, iz ve tanık kayıtları karşılaştırılır. Boş depo eksiye inmez. Gözlenen kaybın gerçek hayvanı bulunur |
| LIFE3-02 | Gece ve gündüz iki bölgede giriş, ayrılma ve soğuk yükleme. Beklenen canlı kimlikleri ve sahne kimlikleri eşit. Kediye temas, ürkme, kaçma ve yeniden karşılaşma denenir |
| LIFE3-03 | Tezgâh ve hayvan sayısı yükseldiğinde kare süresi, tahsis ve üretim kuyruğu önceki sürümle karşılaştırılır. Yeniden giriş başına artan nesne veya işlem sayısı yok |

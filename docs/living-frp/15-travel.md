# FRP-15 · Harita, yolculuk, günlük ve hedef takibi

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-04, FRP-06, FRP-14  
Kodda başlangıç noktaları · WorldMapView, OverlandMap, TryBeginTravelToSettlement, AdvanceTravelDay, TravelRoutine, QuestGuidanceRow, JournalView

## Hedef

İlk kez oynayan biri geliştirici yardımı olmadan tanığa, mahzene ve yeniden kasabaya gidebilir. M haritası gerçek yerleşimlerle çalışır. Günlük oyuncunun ne bildiğini ve hangi sözü verdiğini hatırlatır.

## Akış

- İki yerleşim bitişik olduğu için küçük haritada sembolleri ayırt edilebilir göster. Yakınlaştırma veya isimli hedef listesi sağla. Seçim aynı adlı başka yeri açmamalı. Hedef yerleşim kimliği asıldır. Oyuncu konumu, yön, süre ve onay ayrı okunur.
- Aynı hedefe gereksiz yolculuğu ve çift tıklamayı reddet. Savaş veya kritik eylem kilidi varsa gerekçeyi açıkla. İptalde zaman ve kaynak değişmez. Küçük modda komşu yolculuk bir oyun günüdür.
- Hedef doğrulanınca mevcut dünya taşınır. Süre simülasyonda parçalara ayrılır. Arayüz gerçek ilerlemeyi gösterir. Hedef görsel olarak kurulmadan eski kamera koordinatlarını yeni dünya ile kaydetme. Varış başarılıysa ayrı otomatik kayıt yaz.
- Yerel yönlendirme oyuncunun fiziksel izdüşümünden hesaplanan metre ve yönü kullanır. Uzak hedef harita hücresiyle ifade edilir. Odaya gelince “M to travel” yerine yapılacak işlem görünür. Görev ipucu başka ekranın eski olayını ezmez.
- Günlük bilinen olayları kronolojik kaydeder. Henüz duyulmayan çözümü ve gizli nedeni açmaz. Aktif adım, son teyit, hedef kişi/yer ve sonuç okunur. DM'in son repliği günlüğün tamamını değiştirmez.

## Kabul

- MAP-01 · Fareyle iki yöne seyahat. Her yönde tek gün geçer, aynı kimlikte oyuncu ve yoldaş gelir. Yeni sahnede gün sıfırlanmaz.
- MAP-02 · Varış kaydını soğuk aç. Doğru konum, yön, harita işareti ve görev. Dönüş ödülü yalnız bir defa.
- MAP-03 · Büyük dünyada uzak hedef ve 14 günü aşan yolculuk. Planlanan süre, gerçekten işlenen süre ve duvar saati ayrı raporlanır. Pencere yanıt verir.

# FRP-13 · Yoldaşlık ve ortak yolculuk

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-06, FRP-09, FRP-12  
Kodda başlangıç noktaları · CompanionSystem, CompanionService, DomainSimulationAdapter.Dialog.Source, WorldState.CompanionIds, PartyAgentToolSurface

## Oyuncu deneyimi

Bir yoldaş kabul ettiğinde sahnedeki aynı kişi işini bırakır, oyuncuya yaklaşır ve maceranın sonuçlarını hatırlar. Reddedildiğinde sosyal neden ile fiziksel engel ayrıdır.

## Durum ve kurallar

- Konuşma hedefi, görülen kişi ve CompanionIds içindeki kimlik aynıdır. Mevcut üst sınır iki. Oyuncu, ölü, düşman, zaten katılmış kişi veya geçersiz aktör kabul edilmez. Kısa menzili tek kaynak belirler. Varsayılan üç hücreyi dünya ölçeğine aynı dönüşümle uygula.
- E seçeneği ve serbest ikna aynı eylem yolundan geçer. Dolu grup, uzaklık, yanlış yerleşim, aktif düşmanlık veya aranan oyuncu gibi nedenler ayrı sonuçlar döndürür. Görüşme sırasında NPC hareket etmişse son konumu tekrar doğrula.
- Katılım bir kez listeye ekler, mevcut iş rezervasyonunu güvenle bırakır, bir anı ve görünür parti satırı oluşturur. Oyuncunun önünü kapatmadan takip eder. Fiziksel kapıda takıldığında güvenli erişilebilir nokta kullanılır.
- Yolculukta ve mahzende aynı aktör taşınır. Eski ve yeni yerleşimde iki kopya olamaz. Savaş desteği mevcut hedefleme ve hasar kurallarına bağlıdır. Yeni düşman uydurmaz. Bilgisi dışında kalan olayları hatırlamaz.
- Ayrılma, ölüm ve yükleme durumlarında üyelik, plan, görevli rolü ve görsel tek sefer uyarlanır. Bilge partiye alınırsa gerekli konuşma seçeneği kaybolmaz. Ölümde gerçek bir yedek bilgi kaynağı erişilebilir kalır.

## Kabul

- PARTY-01 · Boş grup ve yanındaki uygun Fraide. Kontrollü başarıda parti 0 → 1, takip başlar. Başarısızlıkta gerçek neden görünür. “too far, or your company is full” şeklinde birleşik yanıt yok.
- PARTY-02 · İki yoldaşla üçüncü istek, birini bırakma ve yeniden konuşma. Konum, anı ve üyelik yüklemede doğrulanır.
- PARTY-03 · Kasaba → mahzen → çatışma → dönüş. Yoldaş gördüğü bir olayı anımsar. Ölü yoldaş bir sonraki sahnede yeniden doğmaz.

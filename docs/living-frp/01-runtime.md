# FRP-01 · Motor, durum sahipliği, zaman ve deterministik zar

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-00  
Kodda başlangıç noktaları · WorldState, EmberTickDriver, WorldTickComposer, DomainSimulationAdapter.Clock, IDeterministicRng, ToolCallRouter

## Oyuncu vaadi

Dünya oyuncunun seçimlerini hatırlar. Aynı kaydı başka donanımda açmak, AI yanıtının gecikmesi veya bir ekranı iki kere çizmek mekanik sonucu değiştirmez.

## İşleyiş

- WorldState aktörler, zaman, envanter, ilişkiler, görevler, bilinen olaylar ve sonuçların sahibidir. Domain kuralları Unity veya HTTP referansı almaz. Simulation geçerli komutu uygular. Presentation girdiyi çevirir ve sonucu gösterir.
- Var olan tick sırasını ve kayıtlı RNG durumunu envanterle. Saat ilerletme yalnız mevcut saat komutundan geçer. Sıfır veya eski hedef tick dünya saatini geri alamaz. Duraklatma sırasında oyuncunun aleyhine gizli zaman birikmez.
- Girdi alındığında oyuncu, hedef, dünya oturumu ve geçerli durumdan eylem kimliği oluştur. Önkoşul kontrolü zar tüketmez. Uygun kontrol bir kez yapılır. Sonuç, maliyet, durum değişikliği ve olayı birlikte uygula. Başarısızlık da saklanır.
- Karakterin 4d6 en düşük zarı bırakma mekanizmasını, savaş ve büyünün mevcut isabet kurallarını koru. Sosyal kontrolde ilgili yetenek ve mevcut koşullar uygulanır. Aynı hedef ve koşullarda tekrar ifadeye izin ver, ikinci mekanik sonuç üretme. Yeni hedef, iyileşmiş veya yeniden yaralanmış durum, kazanılmış kanıt gibi gerçek değişiklikler yeni girişim açabilir.
- Uzak model, portre, hava efekti ve ses farklı zamanlarda dönebilir. Bunlar oyun RNG akışını tüketmez. Dünya değişmişse eski asenkron sonucu at. Simülasyon güncellemesi sırasında ağ, model veya dosya bekleme.
- Uzun bekleme ve yolculuğu kalan tick sayısını koruyarak parçala. Menü ve yükleme animasyonuna her karede fırsat ver. Aynı saat aralığını iki farklı uygulama yolundan ilerletme.

## Kabul

- SIM-01 · Aynı başlangıç ve komutlar ile tek tek ve parçalı 24 saat ilerletmede aktör konumları, kaynaklar, görevler, olay sırası ve sonraki zar aynı.
- SIM-02 · On kez soru, yeniden çizim ve iptal sonraki savaş zarını etkilemez.
- SIM-03 · Zaman aşımı ve geç gelen yanıtlar çift eşya, ikinci ücret, ikinci ölüm veya geçersiz aktör erişimi yaratmaz.
- SIM-04 · Oturum değiştirdikten sonra önceki dünyanın çağrısı bu dünyanın NPC'sine bağlanamaz.

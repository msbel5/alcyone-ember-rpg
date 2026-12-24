# FRP-06 · FPS hareketi, kamera, hedefleme ve erişilebilirlik

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-02, FRP-05  
Kodda başlangıç noktaları · EmberFirstPersonController, EmberInputHardware, EmberPlayerInteractRaycaster, InGameUiController, WorldSpaceProjection

## Kontrol sözleşmesi

Oyuncu oyunu öğrenmek için test aracına ihtiyaç duymaz. Kontroller İngilizce yardımda ve bağlama göre ekranda gösterilir. Aynı karede bir eylemi yalnız tek tüketici işler.

| Girdi | Beklenen davranış |
|---|---|
| W A S D | Kamera yönüne göre ileri, sol, geri, sağ. Çapraz hız normalize edilir. |
| Fare | Yatay gövde, dikey kamera. Hassasiyet ayarlanır, dikey açı güvenli sınırda kalır. |
| E | Görüş hattındaki tek erişilebilir NPC, sandık veya kapı. Hedef adı ve fiil önceden görünür. |
| Sol tık | Oyun odağında saldırı, menüde yalnız UI. |
| C I M R | Karakter, çanta, harita ve DM. Yazı alanı bu kısayolları tüketir. |
| Esc / Enter | En üst pencereyi kapat, geçerli seçimi onayla. Alttaki oyuna aynı kare iletme. |

## Uygulama

- Girdi sahibi oyun, metin, modal, geçiş veya odak dışı durumlarından biridir. Alt+Tab, ESC, ölüm ve yükleme sonrasında ilk birikmiş fare deltasını at. Kilit yeniden kazanılırken kamera yönünü koru. Menü açıldığında basılı yön ve saldırı temizlenir.
- Farklı FPS'de aynı toplam fiziksel fare hareketi yaklaşık aynı dönüşü vermeli. Taslak varsayımı 0,2 derece/piksel. UI ölçeği veya kare süresini iki defa çarpma. Dikey tersleme ayarı ayrı.
- E kararında kamera merkezinden kapanma kontrolü yap. Collider, görülen actor ve simülasyon kimliği uyuşmalı. Mesafe gerekçesini aynı örneklenmiş konumla hesapla. Öndeki NPC yerine arkadakini seçme. Birden fazla UI dinleyicisi aynı konuşmayı başlatamaz.
- Bilgi renk dışında metin ve simgeyle de belirtilir. Tuş değiştirme varsa yardım metni de güncellenir.

## Kabul

- INPUT-01 · Karakter 2 saniye boşta. W A S D ayrı, ardından çapraz ve ters hareket. Çarpışma dışında yön ve mesafe doğru, tuş bırakınca duruyor.
- INPUT-02 · Yatay/dikey iki yön, üç aç-kapat, bir odak kaybı. Kalıcı yukarı/aşağı kilit yok. R alanına “wasd crime” yazıldığında kamera ve oyuncu kımıldamıyor.
- INPUT-03 · Aynı görüşte iki NPC ve bir kapı. E bir hedef, tek konuşma, tek AI isteği. Testler normal Windows oyuncusunda kayıt altına alınır.

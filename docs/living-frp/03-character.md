# FRP-03 · Karakter yaratımı, kişilik, beceriler ve karakter kâğıdı

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-02  
Kodda başlangıç noktaları · CharacterCreationController.*, PlayerCreationProfile, CharacterCreationCatalog, AttributeRoller, ApplyCharacterCreation, CharacterView, PlayerPortraitHandoff

## Sorun ve hedef

Eski oyuncu turunda Diplomat, The Kiln ve üç beceri seçildi. Oyunda The Ember ve farklı beceriler göründü. On sorunun her cevabı, oyuncunun son tercihleri ve kabul ettiği zarlar aynı profile bağlanır. Sınıf önerisi oyuncunun seçimini ezmez.

## Veri ve kurallar

- Oluşturma sırası mevcut sihirbazda kalır. Ad, atmosfer, çağrı, başlangıç, on sıralı cevap, sınıf, burç, eğilim, geçmiş, seçilen beceriler, altı ham zar, dünya ve portre seed'leri, onaylı portre tanımı ve görüntü referansı taşınır. Seçim kimliklerini çevrilmiş metinlerden türetme.
- Zar ekranı dört zarın üçünü, atılan düşük zarı ve toplamı gösterir. Geri/ileri, görüntü yeniden çizimi ve kayıt yükleme yeni zar üretmez. Açık yeniden atma yalnız karakter kesinleşmeden önce.
- Taslaktaki denge kuralını başlangıç varsayımı olarak kullan. Her stat için sınıf değeri + 2 × (ham toplam − 12) + tek burç bonusu, 1–100 aralığı. Eksik eski profilde kayıtlı efektif değer geçerli. İlerleme ve mevcut yaralar yüklemede tekrar hesaplanmaz.
- Özet ve C ekranında ham toplam ile efektif değer ayrılır. Maksimum can, enerji, mana, hasar, isabet ve savunma aynı etkili değerlerden mevcut servisle hesaplanır. Aktif beceri vurguları gerçekten kontrol bonusu veren becerilerdir.
- Cevaplardan geçmiş, korku, arzu, değerler, kayıp kişi ilişkisi ve yerel bağlar üretilir. Her soru için hangi özelliği etkilediğini tablo/testle belgele. Sadece hash farkı oyuncu etkisi sayılmaz. Oyuncunun ahlaki tercihi seçenekleri gereksiz kilitlemez.
- Portre değiştiğinde yalnız portre seed'i değişir. Kabulden sonra geç gelen eski sonuç portreyi değiştiremez. Geçerli görüntü yoksa üretim durumu dürüstçe gösterilir.

## Kabul

- CHAR-01 · Cinder Vey, Diplomat, The Kiln, Neutral Good, athletics/deception/history. MIG/AGI/END/MND/INS/PRE ham 15/11/13/6/16/8 → taslak formülle 41/43/52/43/68/67. Özet, C, kayıt ve yeniden yükleme aynı.
- CHAR-02 · Aynı seed ve sınıfta winter_hunger cevabını değiştir. Sibling ve old friend varyantlarını açılışta ve ilgili tanığın hafızasında gözle.
- CHAR-03 · Yara al, kaydet, yükle. Yaralar, üç beceri, burç ve görsel korunur. Profil öncesi kayıtta hayali özellik eklenmez.

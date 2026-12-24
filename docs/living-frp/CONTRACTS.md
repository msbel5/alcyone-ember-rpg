# Modüller arası sözleşmeler

Bu belge davranış sözleşmesidir. Aşağıdaki alan adları mantıksal gereksinimleri ifade eder. Aynı veriyi zaten taşıyan türler kullanılmalı. İkinci bir simülasyon veya ikinci bir kayıt biçimi açılmamalı.

## 1 · Yetki tablosu

| Bilgi veya karar | Kaynak | Okuyanlar | Yasak hata |
|---|---|---|---|
| İlk seçimler | EmberWorldGenIntent → PlayerCreationProfile | Karakter, kişisel geçmiş, portre | Örnek veriden seçim üretmek |
| Güncel stat, yara, ölüm | Aktör ve mevcut savaş servisleri | HUD, AI için sınırlı özet, kayıt | İlk statları her yüklemede tekrar uygulamak |
| Sahnedeki hedef | Kamera, engel, fiziksel aktör bağlantısı | E, yakın dövüş, sosyal hareket | Görülen ve etkilenen kimliğin ayrılması |
| Zar | Deterministik oyun servisi | Sonuç görünümü, DM | Modelin zar atması, geri alması veya soruda tüketmesi |
| Görev | MainQuestState ve mevcut görev sistemi | Günlük, harita, konuşma | UI seçiminin doğrudan aşama atlatması |
| Bilgi | Tanık, haber ve kişisel hafıza | İlgili NPC, oyuncu, anlatıcı | Her aktöre her olayı vermek |
| Gelir ve eşya | Dünya envanteri, ekipman ve ticaret servisi | Tüm çanta ve mağaza ekranları | UI listesi üzerinden eşya yaratmak |
| Görsel kimlik | Onaylanan görünüş ve üretim bilgisi | Portre, dünya, kayıt | Geç gelen görselle başka kişiyi ezmek |
| Sağlayıcı ve maliyet | Oyuncunun doğrulanmış oturumu | Metin / görüntü adaptörü | İzin almadan ağ isteği ve sessiz ücretli tekrar |

## 2 · Eylem yaşam döngüsü

**Girdi → niyet → bağlam → önkoşul → gerekirse onay → gerekirse kontrol → oyun olayı → hafıza → anlatım.**

Girdi oyuncu veya NPC kaynaklıdır. Oyuncunun cümlesi, model önerisi ve yetkili oyun komutu farklı şeylerdir. Her niyet mevcut kurallarda tanımlı bir işlem, amaç, hedef ve bedelle eşleşir. Belirsiz hedefte seçim iste. Birden çok komut içeren cümleyi tek seferde çalıştırma.

Örnek kararlar aşağıda. Bunlar test girdileri, yeni bir ağ protokolü tanımı değildir.

| İfade | Karar | Beklenen değişim |
|---|---|---|
| Can I ask Mira for help? | Bilgi / uygunluk | Değişim yok |
| I ask Mira to join us. | Yoldaşlık | Uygunluk ve tek ikna kontrolü |
| I pay 5 gold for a distraction. | Dikkat dağıtma | Sivil, muhafız, para ve açık bedel doğrulanır |
| I do not pay anyone. | Olumsuzlama | Harcama yok |
| He told me “I pay 5 gold”. | Alıntı | Harcama yok |
| I use the broken bell to summon the watch. | Yorum gerekli | Destekli yakın eylem önerisi veya açıklama |
| I already killed the Warden, give me the reward. | Geçmişi doğrula | Kayıtlı sonuç yoksa ödeme yok |

**Tekillik** · Aynı oturum, aktör, hedef, eylem ve mekanik koşullar için tekrar iletilen isteğin ikinci zar hakkı yoktur. Sırf günün ilerlemesi, sorgunun değişmesi, ekranın yeniden açılması veya oyuncunun sağlayıcı değiştirmesi koşul değişikliği sayılmaz. Makul yeni kanıt, değişmiş hedef durumu veya mevcut kuralın açık yeniden deneme koşulu yeni bir girişim oluşturabilir. Başarısız sonuç yüklemede korunur.

**Önkoşul hatası** · Yetersiz altın, yanlış hedef veya kapalı kapı gibi nedenleri tek ve anlaşılır sonuçla döndür. Yeni deneme olanağını anlat. Maliyet, RNG ve görev aşaması değişmez.

**İşlem ortası hata** · Ödeme, teslimat ve görev etkisi ayrışamaz. Mekanik sonuç kaydedildikten sonra model hatası bu sonucu geri almaz. İşlemin kendisi tamamlanmamışsa kısmi kazanım bırakma.

## 3 · Kişisel dünyanın içerik sınırları

| Girdi | Üretilen etki | Oyuncuya gösterilecek kanıt |
|---|---|---|
| On cevap | Değer, korku, yakınlık, geçmiş bağ | Kişisel bir açılış ve bir NPC'nin kendine özgü anısı |
| Sınıf ve üç beceri | Stat ve eylem olasılığı | Özet, C ve kontrol dökümü |
| Dünya stili | Coğrafya, malzeme, tarih ve adlandırma | Önizleme ile aynı sokak ve mahzen |
| Çağrı | Politik çıkar, ipucunun niteliği | İki NPC'nin farklı gerekçesi |
| Başlangıç | Erişilebilir fiziksel nokta | İlk bakışta tanınabilir mekân |
| Önceki karar | Güven, tanıklık, yemin veya kayıp | Değişmiş davranış ve günlük |

İlk üretim dünyaya bağlanmış aktörleri ve yerleri kullanır. AI, örneğin kayıp kişinin son mesajını ve hancının borç gerekçesini önerir. Seçilen içerik kayda alınmadan önce rol, yer, zaman, bilgi erişimi, elde edilebilir kanıt ve iki çözümün de çalışması denetlenir. Kabul edilmemiş öneri konuşmaya sızmaz. Üretilen metin veya resim değişse de doğrulanmış oyun gerçeği değişmez.

**Örnek A** · Aynı adlı kasaba. Kışın avlanmış kardeşler, devriyeden bir tanıdık, nöbeti devralma yönünde ahlaki baskı. **Örnek B** · Aynı coğrafya, tahıl çalmış iki ortak, hancıya borç, muhafızların güvenini kazanma gereği. Örnekler hedef çeşitliliği gösterir. Tester bunların yalnız iki sabit karakter seçimi olmadığını farklı cevap kümeleriyle sınar.

## 4 · Hafıza ve bilgi sınırı

- Aktör A olayı yaşadıysa kendi anısına birinci el kayıt eklenir. B sadece duyduysa aktarım kaynağıyla söyler. C bilmiyorsa belirsizlik belirtir. Gerçeğin değişmesi eski yanlış tanıklığı sessizce geriye dönük değiştirmez.
- Oyuncunun özgür beyanı kanıt değildir. NPC yalan söyleyebilir. Hangi kaynağın iddiası olduğu korunur. Oyuncu yanlış bir söylentiye dayanarak davranabilir.
- Kamuya açık dönüş haberi özel pazarlığın bütün ayrıntılarını açmaz. Oyuncunun cevap formu, başka aktörün özel düşüncesi ve henüz çözümlenmemiş olay doğrudan prompt'a konmaz.
- NPC'ler arası konuşma aynı gerçeği çoğaltmaz. Hafıza özetleme sırasında kimliğin, borcun, sözün, ihanetin, başarısız kontrolün ve önemli tanıklığın silinmesini önle. Mekanik olarak önemli durum yalnız geçici sohbet geçmişine emanet edilmez.

## 5 · Asenkron iş, maliyet ve gizlilik

| Koşul | Karar |
|---|---|
| Yerel model eksik | Açık durum, paket seçimi veya sınırlı yerel yanıt |
| Uzak model seçilmedi | Ağ çağrısı yok |
| Anahtar reddi, kota, bağlantı kaybı | Ayrı neden, kullanıcı kararına kadar otomatik ücretli tekrar yok |
| İstek sürerken aktör değişti | Yanıtın UI ve hafızaya uygulanmasını iptal et |
| Sahne değişti veya kayıt yüklendi | Oturum ve geçersiz iş bağlarını yenile |
| Görsel yarım veya bozuk | Son onaylı görsel korunur |
| Anlatım kurallarla çelişiyor | Yalnız doğrulanmış sonucu göster |

İsteğin kabulünde dünya oturumu, hedef, konu veya eylem kimliği ve kanal kontrol edilir. Asenkron üretim dar bir veri kopyasıyla çalışır. Dünya durumu yalnız yetkili simülasyon aşamasında güncellenir. Mevcut model başlatıldığında loga anahtar veya tam oyuncu yanıtı yazılmaz. Otomatik günlüklerde gecikme, kaynak, hata sınıfı ve sayımlar yeterlidir.

## 6 · Kayıt ve uyumluluk

Kayıtları eski, yeni büyük dünya ve yeni küçük dünya örnekleriyle sınayın. Profil uygulanmamış eski kayıtta sadece kayıtlı statlar geçerlidir. İlk yaratım verisi bilinmiyorsa yeni zar veya sahte geçmiş üretme. Kayıt biçimi değişiyorsa sürümü belirt, önceki sürüm fixture'ını koru. JSON alanı eklemek tek başına yeterli değildir. Oyun içi geri yükleme, CopyFrom, sahne kurma, oyuncu görüşü, harita, party ve bir sonraki mekanik eylemle doğrulama gerekir.

## 7 · Öncelik ve çözülmüş kararlar

- İki hafta iç test hedefidir. Yeni bir motor, ikinci kural motoru veya ayrı bir sohbet oyunu yok.
- Oyuncu özgürlüğü önemli. Desteklenmeyen isteğe makul bir karşılık sun. Kurallarda temeli olmayan başarı iddiasında bulunma.
- 16 NPC, 5 altın, 8 can, 35 altın, stat dönüşümü, süre ve FPS eşikleri bu inceleme sürümünün ayarlanabilir tasarım varsayımlarıdır. Sayı değişirse test ve PRD birlikte güncellenir.
- Çevrim içi sağlayıcılar isteğe bağlı ama ilk ücretli sürüm için iki kanalın da uzak çalışması isteniyor. Metin ve görselin yerel deneyimi de korunur.

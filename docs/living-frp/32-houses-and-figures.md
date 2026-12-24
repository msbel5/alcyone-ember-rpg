# FRP-32 · İçeri girilebilen evler ve tutarlı figürler

[İnceleme](REVIEW-03.md) · [Uygulama kuralları](ENGINEERING-03.md) · [FRP-28](28-actor-grounding.md) · [FRP-33](33-interactions.md)

## Sonuç

Oyuncu sokaktan bir odanın ışığını görür, kapıyı kendisi açar, eşikten geçer, yan odaya girer ve çıkar. İçeri girmeden uzaktaki rahipten tedavi alamaz. Birinin elindeki eşya yürürken el değiştirmez. Kapsam OWN-09–15 ile TUR-04–09. Aynı karede iki yerleşim TUR-03 için [FRP-35](35-settlements.md) geçerli.

## 32A · Geometri ve geçiş

- RuntimeBuildingBuilder.AddWindows ve eşik kurulumu, TownPlan.IsWall, yerleşim mobilyası ve karakter rotaları aynı duvar açıklıklarını kullansın. Planlanan giriş, yan oda geçidi, arka oda geçidi ve pencerenin kapladığı aralıklar tek duvarda çakışamaz. İç odaya bağlanan duvar dış cephe değildir. Çerçeve, cam ve pervazın çarpışmaları da açıklığın dışında kalır.
- Eşik arazi, iç döşeme ve basamakla aynı düzlemde yüz paylaşmaz. Düz yerde gereksiz basamak üretme. Eğimli girişte ayağın ulaşabileceği basamak ve kesintisiz geçiş sağla. İkinci çizimi görüntü sırası hilesiyle maskeleme.
- Yan odayı kapalı hacim sayan simülasyon kuralını da düzelt. Kullanım amacına göre yatak odası, işlik veya kiler yerleştir. Yatak erişimini, geçiş genişliğini ve dönüşü koru. Eski kayıtta evin merkezi, hane, yatak kimliği ve eşya kimliği değişemez.
- Dış pencere gerçek duvar açıklığıdır. İki taraftan görünür. Kapatıldığında camın geçirgenliğiyle fiziksel engelin ayrımını koru. İç ışık yanınca dışarıdan görülsün, sönünce kaybolsun. Açma, bakma ve kırma [FRP-33](33-interactions.md) ile aynı kurala bağlı.
- Hizmet için geçerli oda, mesafe, erişilebilir görevli, mesai ve erişim kontrolü gerekir. RuntimeBuildingBuilder içindeki 0,9 m toleransı oyuncunun dışarıdan tedavi veya ticaret almasına izin veremez. İşlem anında da denetle. Oyuncunun yardım aldığı kişi uzaklaşırsa bedel kesilmez.

## 32B · Kapı ve ses

- RuntimeDoorView yakınlık algısını yalnız etkileşim adayı için kullanır. E bir kez basılınca açıkça gösterilen eylem uygulanır. E basılı tutmak aç/kapa döngüsü üretmez. Kilit, kapı çalma, izin, zorla girme ve kayıt kuralları FRP-33'e aittir. Önce onun kapı sözleşmesini kur. Sahneye ikinci kilit alanı koyma.
- NPC kendi rotası kapıdan geçerken kurala göre açar. Yalnız yakınından geçen biri açamaz. Kanat oyuncuyu, takipçiyi veya ikinci NPC'yi sıkıştırmaz. Oyuncunun açtığı kapıyı sonradan geçen NPC zorla kapatmaz. Mahzen mührü ve özel görev kapıları mevcut kurallarını korur.
- Hedef yalnız oyuncunun kullandığı kapıya ait kısa menteşe ve mandal sesidir. Hareket başlangıcı ile ses başı ve kanadın durması ile mandal eşleşir. Aynı hareket tek kez çalar. Yakındaki NPC geçişleri bir ses korosu üretmez. Otomatik müzik veya telli çalgı sentezi ekleme. Hakları belgelenmiş mevcut efekt yoksa sessiz devam et ve ses onayını açık bırak. Yeni efekt ancak yetkili üretim yolu ve dinleme onayıyla kabul edilir.

## 32C · İnsanlar, hayvanlar ve metinler

- BillboardGearMarkView içindeki beyaz meslek işaretini kaldır. Bir NPC'ye silah ekleniyorsa gerçek kuşanılmış eşya ve art katmanı eşleşsin. Resimde eski silah kalmışsa üzerine ikinci silah bindirme. BillboardWalkAnimView adımlarda tüm figürü ters çevirmesin. Elde taşınan nesnenin tarafı sabit. Uyuyan, duran ve dövüşen kişi için yalnız o duruma ait hareketi uygula.
- GeneratedNpcBillboardResolver içinde incelemeden kalmış veya uygunsuz görselleri kaynağa göre ayır. Eski muhafız, haydut, hırsız, dilenci, çiftçi, havada kılıç, zeminden parça, elektrikli çalgıya benzeyen ozan ve insan görünümlü kurt tek tek gözden geçirilsin. Her role iki güvenli seçenek hedefle. Yoksa onaylı tarafsız alternatif ve eksik listesi ver. humanApproved bayrağını topluca doğru yapma. İnsan incelemesi gerçek olmalı. Canlı üretilen kişisel portre ile dağıtım havuzunun onayını karıştırma. Eski kayıtta bozuk görsel yerine aynı kimliğe kararlı bir eşleme kullan.
- Yüklemede worldgen satırı, oyuncu metninde seed ve sınıf kodları, DM anlatısında “in an ancient mythology world” gibi üstveri görünmesin. Görsel tema bilinen ortam özellikleri üzerinden anlatılsın. Bildirim, odak etiketi, nişangâh ve savaş komutu ayrı okunabilir alanlarda. Karakterin yüzü metnin arkasında kalmasın.

## Kabul ve karşı test

| ID | Ölçüm |
|---|---|
| HOUSE-01 | 7, 11, 2453608692 büyük tohumları ve küçük macera. Planlanan tüm yan ve arka geçitlerde oyuncu kapsülü iki yönde geçer. Geometri, simülasyon ve oda yolu arasında sıfır çelişki. Önceki 469 yan oda ve 193 arka oda gözlemi referans. Sayım evreni ve payda raporda yer alır |
| HOUSE-02 | Yeni Windows oyuncusunda bir yan oda ve arka odaya WASD ile gir çık. Yağmurda ve kuru havada üç bakış açısından eşik kaydı. Sabit yüzeyde değişen üçgenler, zemin altı basamak ve görünmez engel yok |
| HOUSE-03 | Tapınak dışında, duvar arkasında ve kapı eşiğinde hizmet yok. İçeride yetkili kişi varken var. Görevli yok veya işlem sırasında uzaklaşırsa sıfır ücret. E'nin önceliği hedefe uygun |
| HOUSE-04 | Yaklaş ve uzaklaş, fareyle bak, E, basılı tut, çık, NPC ile aynı anda geç, yeniden yükle. Açık/kapalı durumu, açıklık, NPC rotası ve ses olay sayısı uyuşur. Tek başına yakınlık sıfır açılma |
| HOUSE-05 | Açık gece ışığı ve söndürülmüş ışık aynı pencerede gözlenir. Bir NPC aynı evde çalışır veya uyur. İçeriden de dışarısı görünür |
| FIG-01 | Toplu seçim ve eski kayıt çözümünde reddedilen örneklerden sıfır görünüm. En az 10 adım ve yön değiştirme içeren klipte el aynı. Temsili muhafız, yoksul, büyücü, kurt ve ozan gösterilir |
| FIG-02 | 1280×720, 1600×900 ve 1920×1080'de açılış, tedavi, ani bildirim ve mahzen savaşı. Ham anahtar, şablon cümlesi ve örtülmüş E yazısı yok. Dinleme ve insan sanat onayı ayrı raporlanır |

House geçiş testleri yalnız yaklaşma ile geçen eski otomatik testleri günceller. SceneDriver kapıyı kural dışında açamaz. Gerekirse hedefe bakar ve E'ye basar. Eski yemin, savaş, takip, eve dönüş ve gece testleri de geçmelidir.

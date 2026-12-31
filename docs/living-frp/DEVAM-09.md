# Ember · İnceleme, daha iyi resimler ve gövdeler

[Önceki karar](DEVAM-08.md) · [Codex'in son karşılaştırması](GPU-KARSILASTIRMA-11.md) · [Kişiler](50-people-in-motion.md)

Codex'in `3c4839ed` sürümü okundu, sınandı, düzeltildi ve yerel `main` dalına birleştirildi. Uzak depoya gönderilmedi. Karar aynı: kişiler yalnız yerel Forge resminden, TripoSR ile yapılır. Gövde hazır olana kadar resim görünür.

## Codex'in işinde ne bulundu

Kalabalık, düşman saldırıları, suç ve oda akışı, mikrofon ve niyet okuma kodu iyi. Oynamayı durduran bir hata yok. Seçilmiş testler yerine testlerin tamamı koşulunca on PlayMode testi kaldı:

- Yeni karakter testi menü sahnesini açık bırakıyordu. Beş test bu yüzden kaldı. Sahne sürücüsü artık temizliyor.
- Üç test, bilerek değiştirilen ekranlara uyarlanmamıştı.
- İki test ortamdandı: model dosyası olmayan kopya ve yük altında süre sınırı.

## Gövdelerdeki çıkıntı ve bozulma

| Görülen | Neden | Şimdi |
|---|---|---|
| Yürürken paltodan kopan, uzayan parçalar | Belirli bir kutunun içindeki her şey kol sayılıyordu | Kol, gövdenin gerçek biçiminden bulunur. Cepteki veya beldeki el gövdeye bağlı kalır |
| Havada kırıntı, paltoda ten rengi leke | Modelin kopuk parçaları ve elin rengi paltoya geçiyordu | Kopuk parçalar atılır, elin arkası paltonun rengini alır |
| Kambur sırt | TripoSR omuzları başın gerisine koyuyor | Sırt yükseklik boyunca düzeltilir |
| Uzun, sivri çizmeler | Resimde yukarıdan görünen çizme derinlik sanılıyor | Baldırdan parmak ucuna boyun sekizde birini geçmez |
| Kapkara sırt | Işık önden geliyor | Sırt, önün ışığına yaklaştırılır |

Yirmi gövdenin yürüyüşünde 1,8 kattan fazla uzayan kenar 800'den 165'e, en kötü tek kenar 72 kattan 18 kata indi. Çalışma duruşunda 402'den 10'a indi.

## Resimler

- Kişi başına üç aday çizilir. Dış çizgisi en düzgün olan (iki ayrı ayak, gövdeden ayrı kollar, yerde sürünmeyen etek) seçilir.
- Yüz ayrıca 512 noktalık büyük bir resim olarak yeniden boyanır, hem resme hem gövdeye yerleştirilir. Birbirine karışan göz ve yüz sorununun asıl çözümü bu.
- Modelin adımları, SDXL Turbo'nun öğrenildiği aralığa getirildi. Eskiden son adımın yapacak işi kalmıyordu.
- Tarifte pantolon ve çizme adıyla anılıyor. Anılmayınca ressam dizlerde bitiriyordu ve hancı kadın dokuz denemede de reddedildi. Yirmi iki rolde kabul oranı %61'den %72'ye çıktı, hepsi çizildi.
- Ayak tabanının kâğıdın altına değmesi artık ret nedeni değil. Kesik baldır, şapka ve kol hâlâ reddedilir.
- SDXL Turbo ekran kartında çalışıyorsa kütüphanedeki eski çizimli kişiler de yeniden boyanır. Ressam yoksa, vazgeçtiyse veya iki dakika yer bulamadıysa kütüphane resmi gövdeye yeter.

## Hız ve bellek

| Ölçü | Codex | Şimdi |
|---|---|---|
| Beş kişi, boş önbellekten resim ve gövde | 203–259 sn | 84 sn. Model dosyaları diskten ilk kez okunurken 118 sn |
| Bir gövdenin yüzey sayısı | 7–22 bin | 9 bin |
| Kumaşın ekran kartındaki yeri | 5,6 MB | 1,4 MB, iki kat ayrıntıyla |
| Diskteki gövde | 0,7–1,7 MB | 0,45–0,68 MB |
| 100 kişi 3B, 1280×720 | ölçülmemişti | 5,6 ms (aynı kişiler resimken 4,0 ms) |

Boş önbellekle yeni bir kasabaya girince yakındaki kişiler iki buçuk dakikada 3B oldu, kasabadaki on üç görünümün dokuzu da boyanmıştı. Bu sırada karelerin yarısı 6,9 ms, yüzde 95'i 9,3 ms içinde çizildi. En yavaş kare 0,6 saniyeydi: model karta yüklenirken arada bir kısa bir takılma kalıyor. Sonraki girişlerde hepsi diskten birkaç karede gelir.

Bu sırada bulunan hata: ressam ile gövde modeli ekran kartını aynı anda kullanınca bellek taşıyor, oyun toplam dört saniye duruyordu. Üstelik biri ötekinin yerini kendi ihtiyacı sanıyor, o oturumda resim yapımı durabiliyordu. Artık sırayla çalışıyorlar ve yer ölçüsü yanlış öğrenilirse kendini düzeltiyor.

## Kanıt

Kod `8cdc7b21`, `b7a4d823` ve `8c17d873`. Ham sonuçlar `Reports/living-frp` altında, Git dışında.

- **EditMode, tamamı** (920) 3008 testte 2995 geçti, 2 sonuçsuz, 10 atlandı, 1 kaldı. Kalan test ressamın eski adım aralığını sınıyordu, yeni aralığa getirildi. Son koddan sonra resim ve gövde testleri (927) 85/86, biri model istediği için atlandı.
- **.NET, tamamı** (921, 922) yalnız aynı eski aralık iki yerde kaldı. Düzeltmeden sonra bu grup (924) 127/127.
- **PlayMode, tamamı** (925) 249 testte 220 geçti, 28 atlandı, 1 kaldı. Model dosyası isteyen on test ana projede (923) 10/10.
- **Kalan bir test açık:** 287 günlük en uzun yol, Unity düzenleyicisinde tek başına 60,6 sn sürüyor. Sınır 60. Oyunun kendisinde 51,9 sn ile geçiyor. Bu tur yolculuk koduna dokunmadı.
- **Pencereli oyunda, ekran kartıyla** beş kişilik üretim, kasaba, kalabalık, resim ve gövde karşılaştırması, yirmi iki rolün dört yönden görünüşü geçti (303, 309, 311, 313).
- **Rota grupları, üç pencere boyunda** (320, 321, 322) 1920×1080 70 rotada 68, 1600×900 59'da 59, 1280×720 36'da 34. Kalan dört rota düzeltmeden sonra geçti (323, 325). Ressamsız davranış da geçti (326). İkisi teste, ikisi oyuna aitti: yeniden boyanan bekçinin feneri eski resimdeki yumruğun yerinde, başının yanında asılı kalıyordu. Artık yeni resimdeki elinde.

Tekrarlamak için ayrı bir ürün adıyla test derlemesi yap. Var olan kayıt ve çizimleri silme.

1. `-batchmode -force-d3d11 --ember-play-local-paintings --ember-play "PeopleTests.LocalForge_PaintAndSculptFive" --ember-play-virtual --ember-play-fps 30 --ember-text-off --ember-play-out <klasör>`
2. `-force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 --ember-play "PeopleTests.TheTown_IsFullOfThem" --ember-play-virtual --ember-text-off --ember-play-out <klasör>`
3. Aynı pencerede `PeopleTests.ACrowdInTheRound_IsDrawnInTime` ve `PeopleTests.LocalForge_InTownVisualCheck` (`--ember-play-local-paintings` ile).
4. Ressamsız davranış: `PeopleTests.WithoutTheGoodPainter_ThePictureOfTheLibraryGetsTheBody` ve `--ember-pictures-cpu`.

## Açık kalanlar

- **İnsan onayı bekliyor:** yeni kişilerin görünüşü ve yürüyüşü, kapı sesi.
- Açık renk kumaşların sırtında hafif kırmızımsı lekeler kalıyor. TripoSR'ın arka yüz tahmini böyle.
- Uzun etekli kişiler adım atmaz, kayarak yürür. Etek içinde bacak yoktur.
- Kasabada iki kişi aynı kütüphane görünümünü taşıyorsa aynı resmi ve gövdeyi paylaşır.
- Arka plan ayırıcı (U²-Net) hâlâ dağıtımda yok, bu bilgisayardaki dosya kullanılıyor.
- Model dosyaları mekanik diskte. Bilgisayar yeni açıldığında ilk resim bir dakikayı bulabilir.

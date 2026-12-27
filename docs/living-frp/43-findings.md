# FRP-43 · İlk ölçüm ve öneri

[PRD](43-geometry-providers.md) · [Maliyet](FORGE-04.md) · [Keçi](42-forge-animal.md) · Ölçüm 26 Aralık 2026, sahibin bilgisayarı, RTX 3070 8 GB

## Karar

Modelsiz yol kalsın. 44 özgün nesnenin 44'ü elle düzeltme olmadan kullanılabilir çıktı. Bir nesnenin gövdesi ortanca 1 milisaniyeden kısa sürede kuruluyor, dosya, ekran kartı ve başkasının hakkı gerekmiyor. Resimden şekil çıkaran bir model ancak düzenli parçalardan kurulamayan şeyler için (yüz, kumaş kıvrımı, kök) denenmeye değer. Sıradaki tek aday TripoSR idi. 27 Aralık'ta denendi ve kişiler için işe yaradı, aşağıdaki ek.

Bu turda model indirilmedi, sağlayıcı arayüzü yazılmadı. Tek uygulama varken arayüz yazmak boş iş olurdu.

## 27 Aralık eki · TripoSR denendi

Sahip indirmeye izin verdi, model `D:\ember-lab` altında oyunun dışında ölçüldü, sonra oyuna alındı. İlk 8 saatin üç sorusu:

1. *Düzeltmesiz geçiyor mu?* 32 figür resminin 30'u kapalı ve kullanılabilir gövde verdi. Örümcek dik duruyor (resmi tepeden), hayalet bilerek denenmedi.
2. *Arkası düzgün mü?* Şekil olarak evet. Renkler modelden lekeli geliyordu, komşularıyla yatıştırılınca ve resmin kıvrımları eklenince düzeldi.
3. *1.500 üçgende tanınıyor mu?* Denenmedi, gerek kalmadı: 8 kişi yakındayken kare süresi değişmiyor.

Modelin kendi ölçeği her figürde başka (yüzde 5 ile 27 küçük), bu yüzden resim gövdeye boyundan oturtuluyor. Yeni bir üretici gelirse aynı `IFigureShape` sorusuna cevap vermesi yeter: şu nokta ne kadar dolu, ne renk.

Ayrıntı ve sayılar: [27 Aralık teslimi](TESLIM-27-ARALIK.md).

## MESH-01 · Aynı ölçekte yöntemler

| Yöntem | Süre | Üçgen | Bellek | Disk | El düzeltmesi | Hak | Durum |
|---|---|---|---|---|---|---|---|
| Ölçüden ağ, kasa | 1,7 ms | 300 | Ekran kartı 0, ağ 19 KB | 0 | Yok | Kendi kodumuz | PASS |
| Ölçüden ağ, el feneri | 21 ms (boya resmi dahil, sonrakiler 0,1–0,5 ms) | 270 | Ekran kartı 0, ağ 17 KB | 0 | Kapı bir kusur buldu, düzeldi | Kendi kodumuz | PASS |
| Ölçüden ağ, keçi (FRP-42) | Arka planda 1,1 s | 7.308 | Post 512² | 0 | Yok | Kendi kodumuz | PASS, sahnede deneme anahtarı arkasında |
| Tek resimden ağ (TripoSR, 27 Aralık) | Oyunda 1,9 s, kartta 0,2 s | 7.000–21.700 | Kartta en çok 3,3 GB | Model 799 MB, figür 0,8–1,7 MB | Yok, yalnız yarım dönük çizilen figürün yönü tabloda | MIT, model sayfasındaki beyan | PASS kişiler için, deneme anahtarı arkasında. Eşya: bugünkü resimlerle FAIL, düz zeminde çizilmiş 6 örneğin 5'inde kullanılabilir |
| Yüksek ayrıntı (TRELLIS.2) | - | - | Kaynağa göre en az 24 GB | - | - | - | BLOCKED, bu karta sığmıyor |
| Doğrudan yüz üretimi (MeshAnything V2) | - | En çok 1.600 | Kaynağa göre 8 GB | - | - | Kodun ticari kullanımı izne bağlı | BLOCKED, hak net değil |
| Küçük öğrenen model | - | - | - | - | - | - | NOT RUN, eksik bir ihtiyaç gösterilmedi |

Son üç satırdaki bellek ve hak bilgisi FORGE-04 kaynaklarından. Burada ölçülmedi.

## MESH-02 · Kullanılabilir çıktı oranı

| Grup | Adet | Geçen | Üçgen, en az / ortanca / en çok | Kurma, ortanca |
|---|---:|---:|---|---|
| Küçük eşya | 15 | 15 | 20 / 100 / 270 | 0,5 ms |
| Meydan simgesi | 26 | 26 | 36 / 268 / 738 | 1,0 ms |
| Önce düşünülmemiş: kasa, fıçı, merdiven | 3 | 3 | 132 / 300 / 350 | 0,3 ms |

İlk koşuda 44'ün 40'ı geçti. Kapının bulduğu gerçek kusur: mum, fener ve kristalin ucundaki çok küçük yüzlerin yönü yoktu, yani ışığı yanlış alıyorlardı. Düzeldi. Bir de yan yatan taşın gömülü ayağı ve meşenin geniş tacı için sınır gevşetildi. O ikisi kusur değil, tasarım.

İki uzaklık sınıfı: elde veya masada duran küçük eşya ve meydanın karşısından görülen simge. Resimler `Reports/living-frp/B/70-w/04-towns/sheet-marks.jpg` ve `sheet-towns.jpg` (Git'te değil).

## Bir üreticinin geçeceği kapı

`MadeShapesTests.Refusal`: köşe numaraları geçerli, bütün sayılar sonlu, her üçgen dışa bakıyor, her köşenin resimde bir yeri var, ayağı yerde, boyu ve üçgeni bütçede. Bozuk altı dosya denendi, hepsi geri çevrildi. Dışarıdan gelecek bir dosya da önce bundan geçmeli. O gün geldiğinde kapı testten oyunun koduna taşınır. Dosya boyutu, açılmış bellek ve dış bağlantı denetimi GLB okuyan kod olmadığı için henüz yok.

## Diğer kabul satırları

- MESH-03 · Paket ve içe aktarma olmadığı için NOT RUN. Oyun bu yollara hiç bakmıyor. Keçi postu için model yokken kendi çizimimiz kullanılıyor, bu FRP-42'de sınandı.
- MESH-04 · Oyuna yeni bir ağ dosyası girmedi. Dağıtılacak üçüncü taraf parça yok.
- MESH-05 · Aday TripoSR. Gerekçe: 8 GB karta sığdığı bildirilen, MIT beyanlı tek yol. İlk 8 saatin sorusu: aynı kasa ve fener için düzeltmesiz kapıdan geçiyor mu, arkası düzgün mü, 1.500 üçgene inince tanınıyor mu? Bunlardan biri hayırsa iş orada biter. Gerekenler: indirme izni ve bir oyun dışı Python ortamı.

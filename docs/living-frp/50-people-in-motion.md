# FRP-50 · Kişiler, eşyalar ve Forge görünümü

[Önceki deney](CODEX-HANDOFF-05.md) · [Son durum](TESLIM-27-ARALIK-2.md) · [Dağıtım](43-geometry-providers.md) · [Ölçüm](53-proof-and-performance.md)

## Teslim kararı

Desteklenen bilgisayarda varsayılan seçim Otomatik ve **bütün kişiler gerçek 3B**. Oyuncu istediğinde hafif görünüme geçebilir. Bu değişiklik yalnızca yeni dünyalara veya belli başlı mesleklere uygulanmaz. Yeni, eski, yeniden üretilen dünyalar, ev içi, gece, yol, mahzen ve geçici karşılaşmalar aynı kurala uyar. Hâlihazırda açıkça hafif görünümü seçenin tercihini değiştirme. Eski kayıtta tercih yoksa Otomatik kullan.

İlk geliştirme kontrolü bir bekçi, bir hancı ve bir zanaatkâr. Oyuncu gece nöbetinde birinin elindeki feneri takip eder, handa birinin oturduğunu görür, tezgâhta doğru aleti tanır. Sonra bütün kişi kaynaklarına yay. Üç kişilik deneme tek başına teslim sayılmaz.

### Otomatik seçim ve tam kapsama

- Otomatik, 3B ve hafif seçimlerini ayarlarda açıkça göster. Kayıt dosyası donanım seçimini kilitlemez. İlk açılışta kısa, çevrimdışı hazırlanmış bir örnekle gerçek çizim, ayrılabilir bellek ve kare bütçesi ölçülür. Üretim yeteneği ile hazır gövdeyi çizme yeteneğini ayır. Model veya belirli ekran kartı markası yok diye hazır gövde yolunu kapatma.
- Destek ölçütü FRP-53'teki 40 kişilik referans sahne bütçesi, desteklenen çizim özellikleri ve hazır gövdelerin açılabilmesi. İlk ölçüm sonucu sürüm ve cihaz değişimine kadar yerel kalır. Otomatik düşüşü oyuncuya açıkla, yeniden deneme seçeneği ver. Ölçüm başarısızsa oyun kilitlenmez. Aynı anda birden çok seçim değişirse yalnız son tercih geçerlidir.
- Bütün insan kaynaklarını görünüm kimliğine göre listele. Her biri için hakları doğrulanmış hazır gövde veya aynı kimliği koruyan parametrik 3B karşılık, saç/giysi/renk ve el yuvaları bulunur. Yeni üretilen resim işlenene kadar bu karşılık hazırdır. Kullanılmayan görünüm, yoldaş, haydut, yoldaki tüccar ve yeni göçmen dahil hiçbir etkin kişi çözümsüz kalmasın. Aynı iskelet ve ağı paylaş, kimlik farklılıklarını koru. Tüm dünyayı aynı anda çizme.
- Destekli varsayılanda uzaklıkla önce daha basit 3B gövdeye geç. Mevcut 22/26 metre geçişini bu amaçla kullan. Etkileşim mesafesinde kart görünümü kalmasın. İsteğe bağlı hafif kipte mevcut yönlü çizimler tam işlevli. Hata veya bellek sıkışması halinde geri dönüşü ve nedenini say. Geçici düşüşü başarılı 3B kapsam diye kaydetme.

### Gövde ve hareket

- RuntimeFigureBody, FigureSculptor.Bones, Skin, Cloth, FigureLooks.HeightOf ve ActorView akışını incele. Kalıcı kimlik ve meslek simülasyondan, görünüm seçimi mevcut varlık kaydından, kemik hareketi gövdeden gelir. Yeni bir NPC kopyası oluşturma. Görünümün ilk karenin sonunda hazır olmasını bekleme.
- Aynı gövde için ayakta bekleme, yürüme, oturma ve kalkma, el işi, elde nesne, uyku. Yürüyüş hızı gerçek yer değiştirmeden gelir. Sol bacakla sağ kol, sağ bacakla sol kol ilerler. El meşgulse taşıma pozu o kolu devralır. Otururken pelvis oturağa, ayak uygun zemine, uyurken gövde yatağa dayanır. Kol veya diz ters bükülmez. Baş ve gözler konuşma hedefine sınırlı döner. Eşya duvara saplanıyorsa pozun erişimini kısalt.
- Eşya için sağ/sol el bağlantısı, tutma doğrultusu, ağırlık ve iş pozu tanımla. Elde gerçekten bulunan fener, kupa ve çekici bağla. Çizilmiş kılıç üstüne ikinci silah ekleme. Eşyayı düşür, el değiştir, kaldır, ölüm ve kayıt dönüşünü dene. Işık, ses, gölge, kullanım noktası ve görünen nesne aynı konumu izler. Sunum değişimi ekipman üretmez.
- Bugünkü yaklaşma 22 m ve uzaklaşma 26 m ayrımını ölç. Her iki yönde de göz yüksekliği, yüz, kıyafet, eldeki eşya ve renkler kalır. Aynı uzaklıkta iki görünüm üst üste çizilmez. Üretim sürüyorsa hazır 3B karşılık ve etkileşim açık kalır. Karakter yok olduğunda geciken gövde başka karaktere bağlanmaz.
- Önceki hayvan ve canavarların ölçülü gövdeleri korunur. Kişilerle ortak çizgiyi palet, yüzey pürüzü, ışık ve gölgeyle kur. Dört veya sekiz bacak için insan iskeletini zorlama. İsteğe bağlı bir yandan at deneyi ayrı. Başarısız üretim mevcut kurt, keçi ve örümceği değiştirmez.

### Forge girdisi, dünya ve dağıtım

- İnsan için kimliği tarif eden mevcut özelliklerden önden, dik, ayakları görünür ve aralıklı, boş elleri gövdeden ayrık, düz ve kontrastlı arka planlı görüntü iste. Portre ve gövde aynı yaş, kıyafet, belirgin yüz özelliği ve renkten türesin. Göz düzeyi ve yön belirsizse işaretle. FigureLooks.Turned tablosunu doğrulamadan kaldırma. İnsan onayı gerekli yedi figürün listesini önceki teslimden al, tek tek takip et.
- Kaynak resmi, hak durumu, model ve dönüşüm sürümü, yön, iskelet ve doku parametreleri önbellek kimliğine girer. Sürüm değişiminde eski kaydın görünümünü kendiliğinden değiştirme. Mükerrer hazırlama, yarım dosya ve bozuk önbellek için güvenli dönüş göster. Model kapalıyken önceden doğrulanan yerel gövde çalışabilsin.
- İlk eşya deneyi tek başına düz fonda kupa, çekiç ve sandalye. Mevcut 44 ölçülü eşyanın hızına, tutuşuna ve kimliğine karşı ölç. Daha iyi görünüm ve yeterli performans olmadan varsayılanı değiştirme. Evin geometrisi, arazi ve kapı çarpışması korunur. Tek ağaçta gövde, dal ve kabuk ayrıntısı dene. Kutu çiziminin değişmesi yürünebilirliği değiştirmez.
- Hayaletin eski görseli yerine mevcut kapüşonlu kefen, sis veya onaylı yeni kapalı figür. Yanlış türdeki art_beast_quadruped ve art_ghost herhangi bir hata dönüşünde bile otomatik seçilmez. Eski dosyaları silme.
- Paketleme kararı verilene kadar yaklaşık 799 MB'lık üretici zorunlu değil. Ağırlıklar, dönüştürücü, bağımlılıklar ve çıktı hakları FRP-43 kaydında doğrulanır. Oyun açıldığında ağ veya indirme başlatma. Hazır doğrulanmış içerik, mevcut hafif görünüm ve kullanıcının izinli yerel modeli ayrı yollar. Kuruluma izin vermek dağıtım hakkı vermez. Yeni model veya satın alma yok.

## Kabul

| Kimlik | Kanıt |
|---|---|
| BODY-01 | Her kişi 2, 8, 21, 24, 27 metrede ve geri yürüyüşte, önden/yandan/arkadan. Aynı kişi, elde tek nesne, ışık ve gölge. Baş/ayak yüksekliğinde geçiş anı sıçraması en fazla 5 cm |
| BODY-02 | Oturup kalkmada oturak ile temas farkı ve elde tutuş kayması en fazla 5 cm. Kısa video ve ardışık kare ölçümü. Geçit, merdiven ve uyku regresyonu yok |
| BODY-03 | Eşyayı indir, sakla, kuşan, bırak ve yeniden yükle. Eşya kimliği, el, ışık ve görev durumu aynı. Görünüm kapalıyken oynanış aynı |
| BODY-04 | Yedi figürün insan onayı ayrı. Üç kişilik deneme, bir ağaç ve üç eşya eski-yeni karşılaştırmalı. Otomatik kontrol tek başına sanat onayı vermiyor |
| BODY-05 | Soğuk ve sıcak önbellek, CPU, uygun GPU, model yok, bozuk kayıtlı gövde. İlk kontrol beklemez. 40 kişide kare ve bellek FRP-53'e göre. Destekli cihazda tam kapsam zorunlu |
| BODY-06 | Temiz ayarda destekli makine, açıkça hafif seçilmiş eski ayar ve destek dışı makine. Yeniden başlatmada seçimler doğru. Bütün etkin insan kaynaklarının ve o anda görünür kişilerin 3B kapsamı destekli varsayılanda %100. Başarısız kaynakları paydadan çıkarma |
| BODY-07 | Karakter konuşurken, eşya taşırken, yoldayken ve uyurken görüntü kipini değiştir. Kimlik, ilişki, görev, can, konum ve envanter aynı. Yalnız sunum değişir. FPS, bellek ve düşüş nedenleri rapora girer |

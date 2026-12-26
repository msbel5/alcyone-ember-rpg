# Forge · 3B, ses ve mikrofon için mühendislik kararı

[İnceleme](REVIEW-04.md) · [Keçi](42-forge-animal.md) · [Model paketleri](43-geometry-providers.md) · [Konuşma ve işitme](44-voice-and-hearing.md)

## Karar

İlk yatırımı mevcut oyunun görev ve envanter hatalarına ayır. Saydamlığı bağımsız düzelt. 3B için tek keçinin gövdesini mevcut matematiksel şekilden çıkar, Forge'a post dokusunu ürettir. İkinci deney için resimden ağ çıkaran bir modeli oyun dışında değerlendir. İndirme, eğitim, lisans satın alma veya servis harcaması yapılmadı. Müşteri talebi veya gelir bu raporla doğrulanmış sayılmaz.

### Neden mümkün?

Unity dünyasında kamera, zemin ve yapılar zaten 3B. Birçok canlı figürü ise düz bir yüzeye çiziliyor. İstenen doku giydirme yönteminde üçgenler biçimi, UV koordinatları resmin nereye geleceğini, malzeme ışığa tepkiyi, iskelet ve ağırlıklar hareketi belirler. Bir görüntü modeli tek başına bu parçaların hepsini sağlamaz.

BeastSculptor beş tür için ölçülü uzuvlar ve yumuşak yüzey hesabı içeriyor. İlk model için veri kümesi toplamaya gerek yok. Aynı geometri üzerinde kişiye özel doku ve işaretler üretilebilir. İleride yeni veri üretilecekse bu kaynak, telif zinciri izlenebilen bir başlangıç sağlar. Sadece bu beş türden yapılan varyasyonlar evrensel 3B veri kümesi sayılmaz.

Mevcut hayvan sorunu doğrudan ölçüldü. Unity'de 80 görünümde görünen 514.871 pikselin **0** adedi tam opaktı. Alfa değeri en az 204 olan keçi piksellerinde bile ortalama opaklık %87,5. Bu değer ekrandaki son renk ölçümü değil, çizimden önceki gerçek görüntü verisidir. Renk ve alfa akışını düzeltmek için 3B eğitim beklenmez.

## Adaylar ve ticari sınır

Aşağıdaki satırlar teknik ön elemedir. Sürümü sabitlenmemiş bir model veya dosya için dağıtım onayı verilmez. Kaynak kodu, ağ ağırlıkları, kullanılan alt modeller, işletim kütüphaneleri, sesler, eğitim girdileri ve çıkan varlıklar ayrı kayıtlardır. Oyuncunun ayrıca indirmesi yalnız teslim yolunu değiştirir. Kullanım haklarını genişletmez.

| Yol | Gerçek çıktı ve gereksinim | Ember'de karar |
|---|---|---|
| Mevcut şekil + Forge postu | Ölçülü ağ ve UV. İsteğe bağlı doku üretimi. Geometri için model gerekmez | En ucuz ilk aday. Dağıtım için yalnız doğrulanmış doku sağlayıcısı veya kendi postumuz |
| [TripoSR uygulaması](https://github.com/VAST-AI-Research/TripoSR) ve [ağırlıklar](https://huggingface.co/stabilityai/TripoSR) | Tek resimden nesne çıkarır, yüzey ağı ve doku çıktısı alınabilir. Varsayılan uygulama yaklaşık 6 GB VRAM bildiriyor. Proje ve model MIT beyanlı | Önce editör dışı bir kasa. Girdi hakkı, bildirimler, alt bileşenler ve çıkan nesnenin benzerliği denetlenirse aday. Hareketli veya üretime hazır bir iskelet garanti edilmez |
| [TRELLIS.2](https://github.com/microsoft/TRELLIS.2) ve [4B model kartı](https://huggingface.co/microsoft/TRELLIS.2-4B) | Dokulu 3B nesne üretimi. Depo en az 24 GB NVIDIA belleği istiyor. Ana depo ve kart MIT beyanlı | 8 GB kart için temel yol olamaz. İleride uygun makinede çevrimdışı içerik hazırlama deneyi. Gerekli alt modeller ayrıca incelenir |
| [MeshAnything V2](https://github.com/buaacyw/MeshAnythingV2) | Bir şekil veya normalli nokta bulutu üzerinden sıralı yüz üretir. Bildirilen sınır 1.600 yüz. Örnek donanım A6000 üzerinde yaklaşık 8 GB ve 45 saniye | Doğrudan üçgen fikrine yakın. [Ağırlık kartı](https://huggingface.co/Yiwen-ntu/MeshAnythingV2) MIT diyor. [Kod lisansı](https://github.com/buaacyw/MeshAnythingV2/blob/main/LICENSE.txt) ticari kullanım için geliştiricilerle iletişim istiyor. Net izin olmadan ticari yola alma |
| [Whisper](https://github.com/openai/whisper) ve [whisper.cpp](https://github.com/ggml-org/whisper.cpp) | Konuşmadan metin. Whisper kodu ve ağırlıkları MIT. whisper.cpp tablosu tiny için yaklaşık 75 MiB dosya ve 273 MB bellek, base için 142 MiB ve 388 MB veriyor | İlk aday CPU'da İngilizce bas-konuş. Yerel paketi izinli ağırlık, sürüm ve bildirimlerle doğrula. Tanıma süresi bu makinede ölçülmedi |
| [Piper](https://github.com/rhasspy/piper), [yeni Piper projesi](https://github.com/OHF-Voice/piper1-gpl), [LibriTTS-R ses kartı](https://huggingface.co/rhasspy/piper-voices/blob/main/en/en_US/libritts_r/medium/MODEL_CARD) | Mevcut oyunda Piper ve Windows konuşma yolu var. Eski ve yeni uygulama lisansları farklı. Ses kartında veri kaynağı için CC BY 4.0 yer alıyor | Kurulu piper.exe ve bağımlılıklarını sürüm bazında doğrula. Ses kartı tek başına DLL'lerin dağıtımına izin vermez. Yeni bir TTS altyapısı kurmadan mevcut akışı ölç |
| [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M) | Model kartı Apache-2.0 bildiriyor. Konuşmayı seslendirir | Mevcut kalite yetmezse sonraki aday. Seçilen sesler, ses kullanım hakları ve metni sese hazırlayan bileşenler ayrıca kontrol edilir |
| [Stable Audio Open 1.0](https://huggingface.co/stabilityai/stable-audio-open-1.0) | Metinden ses efekti üretme adayı. [Modelin sözleşmesi](https://huggingface.co/stabilityai/stable-audio-open-1.0/blob/main/LICENSE.md) sınırlı ticari kullanıma koşullar getiriyor | İlk kapıyı yerel mekanik sentezle çöz. Yeni model satın alma veya otomatik indirme yok. Gelir eşiği tek başına izin kararı değildir |

[Mevcut paket envanteri](../release/PAKETLER-VE-HAKLAR.md) SDXL Turbo ONNX kopyasının ticari olmayan koşulla geldiğini gösteriyor. [Asıl model kartı](https://huggingface.co/stabilityai/sdxl-turbo) ve [sağlayıcının lisans sayfası](https://stability.ai/license) ile tam dosya, sürüm, kullanım ve yeniden dağıtım hakkı ayrı doğrulanmalı. Doğrulama yoksa o dosya veya ondan kaynağı belirsiz çıktı ücretli pakete eklenmez. Deney için kendi üretilen prosedürel doku yeterli bir yedektir.

## Süre ve emek

Tek geliştirici, günde yedi verimli saat. Rakamlar doğrulanmış iş teslim süreleri veya sağlayıcı fiyat teklifi değildir. İlgili testler dahildir. Yayın, bağımsız insan onayı, yeni içerik üretimi ve hukuki inceleme ayrıca süre alır. Paralel işler ve alternatif deneyler doğrudan toplanmamalı.

| İş | Mühendis-saat | 7 saatlik gün | Durdurma ölçütü |
|---|---:|---:|---|
| FRP-38 erişim, eski kayıt, görev yönü | 24–56 | 3,4–8 | 101 sabit ve 20 ayrı dünya ile gerçek son. Kapalı ana görev sürerken kapsam genişletme |
| FRP-39 eşya ve eski kayıt onarımı | 6–14 | 0,9–2 | İki mum, iki erişim, soğuk yükleme |
| FRP-40 nöbet, ödeme, DM ve eşya | 32–64 | 4,6–9,1 | Üç çözüm, sıfır hayali işlem |
| Görsel saydamlık | 2–4 | 0,3–0,6 | 80 görünüm ve üç mesafe |
| Tek gerçek 3B keçi | 20–40 | 2,9–5,7 | 8–16 gövde/UV, 4–8 hareket, 4–8 doku, 4–8 sahne ve test |
| Kalan dört hayvan, ilk araçlar işe yararsa | 32–80 | 4,6–11,4 | Her tür için ayrı ayak, animasyon ve davranış kontrolü |
| Hazır resimden 3B üreticiyi çevrimdışı deneme | 12–32 | 1,7–4,6 | İlk 8 saatte kurulum ve ilk çıktı kararı. Yeniden dağıtım dahil değil |
| Kurulabilir sağlayıcı, önbellek ve hata yönetimi | 40–100 | 5,7–14,3 | Model olmadan da açılan oyuncu. İndirme ve sürüm güvenliği ayrıca sınanır |
| İlk kapı efekti ve mevcut TTS düzeltmeleri | 8–20 | 1,1–2,9 | Dinleme, altyazı ve kaynak ölçümleri |
| Yerel STT ve bas-konuş | 16–40 | 2,3–5,7 | 30 ifade, gecikme, izin ve yanlış eylem testi |
| NPC işitme ve dünyada tepki | 24–56 | 3,4–8 | Duvar, kat, gürültü, tanık ve yankı testi |
| Dar kapsamlı öğrenen biçim deneyi | 80–200 | 11,4–28,6 | Parametreleri öğrenme, aynı topoloji. Üretim kalitesi garantisi yok |
| Sıfırdan değişken topolojili üçgen üreteci araştırması | 400–1.200+ | 57–171+ | Veri izinleri, eğitim, geçersiz ağlar, genelleme ve çıktı hattı. Tam oyun dönüşümü dahil değil |

İlk üç görev ile saydamlık **64–138 saat**, yaklaşık **9–20 çalışma günü**. 98 saatlik iki haftalık çalışma penceresinde hepsinin bitmesi garanti edilemez. İlk maliyet kesintisi yeni model eğitimidir. Oynanabilirlik engellerini kapattıktan sonra kalan kapasiteyle tek keçi denenebilir. Bu plan ücretli çıkış tarihi vermez.

İnsanları, kıyafetleri, ekipmanı, düşmanları ve tüm özel varlıkları 3B'ye taşımak için önce benzersiz varlık ve iskelet sayısı çıkarılmalı. İlk kaba hesap için ortak iskelet, animasyon, ekipman ve içerik araçlarına 120–300 saat, ayrı gövde ailesine 16–48 saat, ortak iskeleti kullanan kıyafet/rol varyantına 4–16 saat ve özgün küçük eşyaya 1–4 saat ayır. Örnek 5 gövde + 20 varyant + 30 eşya → 310–980 saat, yaklaşık 44–140 gün. Bu sayılar depo envanteri değildir. Kalite, hazır varlık düzeyi ve testlerle güncellenir. İlk keçi iskeleti insan karakter maliyetini temsil etmez.

### Oyun genelinde 3B'ye geçiş ne kadar sürer?

İlk karar için örnek kapsam aşağıda. Bu bir envanter sayımı veya takvim taahhüdü değildir. Aynı iskeleti paylaşabilen insanlar, mevcut 3B yerleşimler ve basit, stilize görsel kalite varsayıldı. Sayılar kişi-saat cinsinden. Mevcut beş hayvan ilk iki satırda yukarıdaki tahminlerden alınmıştır.

| Örnek kapsam | Alt | Üst |
|---|---:|---:|
| İlk keçi ve ortak araçlar | 20 | 40 |
| Diğer dört hayvan | 32 | 80 |
| Ortak insan gövdesi, iskelet, ten, saç ve giysi bağlantıları | 50 | 110 |
| 12 meslek görünümü × 4–10 saat | 48 | 120 |
| 10 ortak hareket × 4–12 saat. Oturma, uyuma ve elde eşya dahil | 40 | 120 |
| Beş ek yaratık biçimi × 12–30 saat | 60 | 150 |
| Sahneye geçiş, uzaklıkta ayrıntı azaltma, ışık, kayıt, performans ve oynanış kontrolü | 60 | 140 |
| **Örnek toplam** | **310** | **760** |

Günde yedi saatle yaklaşık **44–109 çalışma günü**. Ek insan görünümü için 4–10, yeni iskelet isteyen yaratık için 12–30 saatlik ilk payı, denemeden sonra gerçek süreyle değiştir. Maliyet 310H–760H, H bir saatlik emek değeri. Ekipman çeşitleri, tüm üretilebilir NPC'ler, yüz animasyonu, tam dudak uyumu, yeni model eğitimi ve ses kapsam dışında. Keçi ve bir insan üzerinde ölçüm yapmadan tüm oyuna sabit bedel verme. İlk ticari denemeyi bu dönüşüme bağlama.

## Nakit senaryoları

- Mevcut bilgisayarda, mevcut hakları doğrulanmış kaynaklarla çalışan ilk yöntem için yeni API, model satın alma ve kiralık GPU bütçesi **0 USD** seçilebilir. Elektrik ve zaman ücretsiz değildir. Ek tüketim = ölçülen priz gücü (kW) × çalışma saati × tarife. Örnek 0,30 kW × 20 saat = 6 kWh. Bu örnek makinenin ölçümü değildir.
- [Runpod yayımlanan GPU fiyatında](https://www.runpod.io/pricing) inceleme sırasında RTX 4090 24 GB için 0,89 USD/saat görüldü. Tek cihazın 10 saati 8,90 USD, 100 saati 89 USD, 500 saati 445 USD. Bunlar yalnız kiralama senaryosu. Vergi, disk, başlatma, trafik, yeniden eğitim ve personel hariç. Uygun GPU bulunacağı veya modelin bu sürede eğitileceği varsayılmıyor. Harcama açılmadı.
- Eğitim tahmini için örnek deneme bütçesi 50–200 GPU-saat, yukarıdaki birim fiyatla 44,50–178 USD. Sıfırdan araştırma için 500–3.000 GPU-saat ayırmak 445–2.670 USD eder. 24 GB'a sığmayan bir eğitim için bu örnek geçersizdir. İlk iş bir saatlik küçük ölçümle bellek ve adım/saniye belirlemek. Yeni bir eğitim projesi otomatik başlatılmaz.
- Birim emek değeri H ise prototipin zaman maliyeti 20H–40H. İlk işe yarar modelin maliyetinde başarısız üretimler, el düzeltmesi, iskelet, oyun testi ve saklama da vardır. Kabul edilen varlık başına toplam maliyet = bütün deneme ve düzeltme maliyeti / oyuna girebilen örnek sayısı. Başarılı örnek yoksa yöntem başarısızdır.

## Karar deneyi

1. Aynı keçinin mevcut figürü, düzeltilmiş figürü ve gerçek 3B gövdesini aynı ışıkta göster. İki görüntü arasındaki görsel kazancı, gerçek çalışma maliyetini, yüklemeyi ve cihazı kaydet.
2. Ardından dışarıya içerik göndermeden basit bir fener için hazır model ile ölçülü geometriyi karşılaştır. Hakları doğrulanmayan yol kapalı kalır. İlk karşılaştırma 10 nesne ve varyasyonlarıyla yapılır.
3. Sabit biçimde öğrenen modelin çıktısı boy, kulak, omuz ve bacak oranları olabilir. Değişken topolojili modelin çıktısı köşe ve yüz dizileridir. İkisini aynı vaatle sunma. İkinci yönteme ancak gerçekten eksik bir kategori, izinli veri ve ölçülebilir iyileşme hedefi varsa geç.
4. Ses için önce yazılı kamusal söz ile dinleyici tepkisini kur, ardından aynı olaya çevrimdışı bas-konuş ekle. Mikrofon izni olmadan sosyal sistem test edilebilir.

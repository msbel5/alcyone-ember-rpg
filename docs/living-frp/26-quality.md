# FRP-26 · Test otomasyonu, performans ve oyuncu kabulü

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-00, FRP-01  
Kodda başlangıç noktaları · Assets/Tests/EditMode, Assets/Tests/PlayMode, EmberProofScreenshotDriver, tools/ember_input.py, Reports/recovery/PRD-10

## Test katmanları

1. Saf C# ile deterministik kurallar, seed, zamana bağlı tutarlılık, doğrulayıcılar ve veri dönüşümü.
2. Unity EditMode ile gerçek assembly bağımlılığı, save mapper, adaptör ve kontrol bağları.
3. PlayMode ile sahne geçişi, odak, UI, asenkron iptal, görünüm ve aktör bağlama.
4. Yeni Windows oyuncusunda normal menü ve işletim sistemi girdileri. Gerçek hareket, fare dönüşü, saldırı, kapı, diyalog, çanta, seyahat, dönüş ve yeniden yükleme.
5. Beş bağımsız insanla ilk deneyim. Otomasyon ve ekip içi test bu sayıya dahil edilmez.

## Ölçüm ve performans bütçesi

- İlk hedef makine RTX 3070 8 GB sınıfı, gerçek CPU/RAM/driver, çözünürlük ve model sürümlerini raporla. İkinci makine yerel model paketi olmayan düşük donanımlı Windows. Aynı güçlü makinede modelleri kapatmak düşük donanım doğrulaması değildir.
- Taslak hedefler 1280×720'de sakin kasaba yürüyüşü p95 kare süresi ≤33 ms, aktif üretimli yürüyüş ≤50 ms. İlk yükleme ayrı ölçülür. Normal hareket sırasında 250 ms üstü her kare nedenlendirilir. Beş dakika donan pencereye başarı verme.
- Gönderim ve ilk UI belirtisi ≤200 ms. İlk anlamlı metin, toplam yanıt, görüntü üretimi, sıcak cache ve soğuk başlangıç ayrı. 30 saniyelik metin bekleyişinden önce iptal veya yeniden deneme yolu görünür. Ölçümleri ürün hedefiyle karıştırma.
- Aynı kayıtla boşta, yürüyüş, üretim sırasında kapıya girme, savaşa geçiş ve en az beş sahne geçişi. Bellek, GPU, kuyruk derinliği, p50/p95/en kötü kare ve geçersiz yanıt sayısını özetle. Tam dünya performansını küçük dünyayla karıştırma.
- Ağ kullanımı yalnız açık yetkili canlı denemede. Kayıtlar sınırlı boyutta, kişisel metinler ve anahtarlar çıkarılmış. Kapsamlı izleyicinin kendisi performansı değiştiriyorsa ayrı sonuç ver.

## Kabul

- QA-01 · Her test gerçek XML veya çalışma kanıtı içerir. Sıfır test, atlanmış CUDA, eksik ağ veya boş çıktı ilgili katmanı geçirmez.
- QA-02 · PLAYTEST.md rotaları yanında normal Windows giriş kanıtı bulunur. ProofConsultSage, ProofFinishBoundEncounter ve doğrudan kamera oynatımı kabul kanıtı olamaz.
- QA-03 · En az 4/5 bağımsız kişi ilk macerayı yardımsız bitirir. Beş kişiden veri olmadan bu madde beklemededir. Kayıp kayıt, ilerleme kilidi, gizlilik veya izinsiz ücret sorunu sıfır.

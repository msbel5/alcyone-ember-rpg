# FRP-53 · Kanıt, kalabalık ve birleşim kararı

[İnceleme](REVIEW-06.md) · [Önceki kabul](45-release-proof.md) · [Mühendislik](ENGINEERING-03.md)

## Kabul sırası

**Önce veri güvenliği.** SAFE-01–05 için hem başarısız başlangıç hem düzeltilmiş sürüm kanıtı zorunlu. Hedef kaybıyla ödeme riskini JOB-01 ile kapat. Kaybolan konuşmacının sesiyle ilgili UI6-05 tekrarını incele. Sonraki özellikleri ayrı yerel commit'lerde tut. Hiçbir test otomatik birleştirme, yayın veya satın alma yetkisi vermez.

## 53A · Kalabalık

PersonalSpace.Yield her görünür kişi için ActorView.Shown listesini birkaç defa geziyor. 40 ve 400 kişide aynı süre için çağrı, aday çift, gerçek komşu, kare başına ayrılan bellek ve işlemci süresini ölç. Simüle edilen, görünür ve etkin 3B kişi sayılarını ayrı yaz. Önce mevcut uygulamayı ölç. Test amacıyla 400 kişiyi aynı noktaya yığıp bunu olağan şehir sayma.

- Aynı kayıt, kamera yolu, çözünürlük, cihaz, saat ve ışıkta hafif ile otomatik görünümü karşılaştır. Sabit yoğunlukta 40/100/400, dar kapı ve meydanda ters yönler, aynı noktada üç kişi, rıhtım, merdiven, uyku ve ölüm. 400 kişilik stres ile gerçek 40 kişilik sahne ayrı sonuçlar.
- Gerekirse görünürlerin sabit hücreli yakınlık dizinini karede bir kez oluştur veya mevcut güvenilir dizini yeniden kullan. Komşu hücreler, kat ve yükseklik, olası adım ve toplam kaçınma payını kapsasın. Adayları kararlı kimlik sırasıyla çöz. Tüm kişileri tekrar tarayan ikinci bir liste kurma. İlk doğrulama küçük sahnede eski tüm çiftler hesabına karşı. Çalışma alanını tekrar kullan, sahne boşalınca eski başvuruları bırak.
- Yarım metre sunum sınırı, engeller, ayak teması, yatağa yerleşme ve mevcut PersonalSpaceRoutes eşikleri korunur. Görselin yana kayması kural hücresini, suçu veya konuşma hedefini değiştirmez. Birini saklayarak, fizik kapatarak veya nüfusu düşürerek performans kazanma.

## 53B · Tekrarlanabilir koşular

1. Derleme öncesi dal, commit, proje ve benzersiz ürün adı. Kendi boş klasörün, kendi test kayıtların. Eski kullanıcı kaydını kopyalama. Sentetik eski kayıtlar ile gerçek dosya açılışı. Tüm cihaz ve model izinlerini denetle. Çevrimiçi bağlantı, API, mikrofon ve pencere girişi ayrı açık onay gerektirir.
2. Saf C#, Unity EditMode ve PlayMode, ardından aynı kaynakta Windows test oyuncusu. Başarı, hata, atlama, sonuçsuz ve çalıştırılmamış satırları ayır. Model listesi testi ağırlıkların gerçekten bulunduğu ortamda koşsun. Büyük görsel üretimi yük altındaki ekran kartında başlatma.
3. Ayrı Windows ürününde menü → kişilik → karakter → ücretli iş → kayıt ve yükleme → hırsızlığa tepki. İki kısa son ve büyük dünya finalinin iki yolu. Anlatı, durum ve kalıcı sonuç karşılaştırması. Test için yerleştirilen aktör ve doğal karşılaşmayı ayrı raporla. Duyulmamış ses veya gözlenmemiş davranışa insan onayı verme.
4. Sanal girdiyle görsel kanıt gerekiyorsa ayrı oyuncu penceresi çizim yapmalı. Tek renk veya yinelenen kare, gerçek oyuna ait olmayan görüntü ve sahne yüklemesi sırasındaki kare başarı kanıtı olamaz. Kullanıcının masaüstünü ele geçirme. Ekran uyarılarını say, normal çizimle karşılaştır. 1280×720 ve 1920×1080, metin taşması, gece, yağmur, oda ve açık alan.
5. Yol tepkisi testi yanında başka test, derleme veya GPU üretimi yokken üç kez. Durdurma girdisinden ilk görünür tepkiye gerçek zaman üst sınırı 0,2 saniye. Önceki uzun yol ölçümlerini yeni kodda yinele. 60 saniye otomatik seyahat sınırı korunur. Açık karar süresini ve simülasyon süresini ayır. Yüklü koşunun hatasını silme, tekrarın koşullarını yaz.

## Ölçülebilir kabul

| Kimlik | Koşul |
|---|---|
| PERF6-01 | 40 kişilik aynı yürüyüşte 10 sn ısınma ardından 60 sn × 3. Kare ortancası, p95, p99, en uzun kare, CPU/GPU, bellek ve ilk kontrol süresi. İlk otomatik 3B hedefi 1600×900'de p95 ≤ 33,3 ms. Daha sıkı mevcut kabul varsa onu koru. Ölçümde 30 FPS kilidini performans kazancı sayma |
| PERF6-02 | 400 kişide sabit yoğunlukta kişi başına yakın aday sayısı 40 kişilik tabanın iki katını aşmıyor. Yoğun tek meydanda en kötü durum ayrıca raporlanır. Isınmış yakınlık döngüsünde sürekli kare başına yönetilen bellek tahsisi yok. Doğrulanan komşu kaybı sıfır |
| PERF6-03 | Bütün görünür kişi kaynakları otomatik 3B ve hafif kipte kimlik bazında sayılır. İlk gövde üretimi, yeni sahne, 10 kez gir/çık ve düşük bellek. Bozuk önbellek veya yokluk temel oyunu durdurmaz |
| PERF6-04 | Yol süresi ve kontrol gecikmesi önceki sınırda. Sıcak ve soğuk kayıtlar, erken Warden, mumlar, nöbet, mikrofon, pencere ve düşman ölüm regresyonları aynı kodda |
| PERF6-05 | TESLIM-46-53.md ve CODEX-HANDOFF-07.md içinde her kabul kimliği, başlangıç, sonuç, ölçüm, kaynak commit, komut ve kalan risk. Aynı rotanın tekrarları ayrı, benzersiz rota sayısını şişirme |

Görsel kalite, kapı sesi, insan mikrofonu, şehir eşleştirmesi, dağıtım hakları, çevrimiçi hizmet ve beş bağımsız oyuncu halen kendi kabulünü gerektirir. Tamamlanamayanı nedeni ile açık bırak.

# Birleşik kabul ve kanıt rehberi

## Kanıt sınıfları

| Kod | Anlamı |
|---|---|
| S | Kaynak ve bağlantı incelendi |
| D | Saf C# kural testi geçti |
| E | Unity EditMode geçti |
| P | Unity PlayMode geçti |
| W | Yeni Windows oyuncusunda girişle görüldü |
| L | Gerçek yerel model üretimi doğrulandı |
| N | Gerçek uzak hizmet üretimi izinli testte doğrulandı |
| H | Bağımsız insan oyuncu tamamladı |

Bir satırın farklı sütunları birbirinin yerine geçmez. Sonuç değerleri PASS, FAIL, BLOCKED, NOT RUN. Resmî kabulde kullanılan build, dünya seed'i, profil kodu, kanal, çözünürlük ve zaman kaydedilir. Kişisel metin, anahtar ve yetkisiz görüntü toplama.

## Başlangıç araçları

- Proje kökü · D:/projects/alcyone-ember-rpg
- Kurulu düzenleyici için doğrulanacak yol · E:/Program Files/Unity/Hub/Editor/6000.3.13f1/Editor/Unity.exe
- Derleme girişi · EmberCrpg.Editor.Ember.Build.Windows64BuildMenu.Build. Çıktı yolunu kontrol et, önceki çalışan sürümü sakla.
- Unity test seçenekleri · `-batchmode -nographics -projectPath <root> -runTests -testPlatform EditMode -testFilter "<fixtureA>;<fixtureB>" -testResults <xml> -logFile <log>`. PlayMode ayrı koşu. Aynı Unity proje kilidinde eşzamanlı süreç başlatma.
- İlk odak · MainQuestStateTests, PlayerCreationProfileTests, ShortAdventureWorldTests, TownPlacementTests, PlayerPackTests, PlayerActionRulesTests, OpenRouterSessionTests, WorldSaveMapperGoldenRoundtripTests, WorldStateCopyFromTests. Çalıştırmadan önce güncel fixture adlarını kaynakta doğrula.
- Normal Windows giriş aracı · `python -B tools/ember_input.py --pid <PID> --exe "<tam exe yolu>" --run town --portrait-wait 20`. Önce komut yardımını ve ekran boyutunu kontrol et. 1280×720 pencere, doğru PID ve odak gerekli. F12, odak veya tanınmayan ekran durumunda dur. Oyuncunun masaüstüne kör tıklama yapma. Bu araç temel rota yardımcısıdır, tam macera testi değildir.
- Tam macerayı gerçek klavye ve fareyle oynatma · Oyuncuyu `-emberWithTests` ile ayrı klasöre ve ayrı `-emberProductName` ile derle, sonra `--ember-play "LiveStoryTests.*;LiveInputTests.*" --ember-play-out <klasör> --ember-play-pictures` ile aç. PlayMode sahne testleri aynı koddan üretilen oyuncuda, Windows üzerinden basılan tuş ve fareyle oynar. Kare sürelerini de yazar. F12 veya öne gelen başka pencere koşuyu durdurur. Bu, yayın adayının kendisi değildir; adayın menüsü ve karakter oluşturması `ember_input.py` ile ayrıca denenir. Klavye ve fareye dokunmadan gerçek modelleri denemek için aynı oyuncuyu `--ember-play "RealModelTests.*" --ember-play-virtual --ember-play-fps 30` ile aç; hız sınırı oyunun saatini gerçek saate bağlar, sınırsız koşuda model cevap veremeden süre dolar.
- Gerçek oyun denemelerinde ayrı test kayıtları kullan. Kullanıcının mevcut karakterlerinin üstüne otomatik kayıt yazma. Ücretli API anahtarını komut satırına koyma.

## W1 · Karakter ve fiziksel kontrol

1. Yeni üretilen oyuncuyu normal menüden çalıştır. The Missing seç. Profil A için CHAR-01 değerlerini kontrollü testte kullan. Normal koşuda rastgele gelen gerçek değerleri kaydet. Belirli sonucun gelmesi için zorla zar değiştirme.
2. On soruyu aşama aşama cevapla. Sınıfa geri dönüp yeniden ilerle. Portreyi kabul et. Özet, doğulan yer, C ve sonraki yüklemede beceri, burç ve statları karşılaştır.
3. Başlangıçta eller serbest bekle. W, A, S, D, çapraz yürüyüş, duruş. Fareyle iki tarafa dön, yere ve göğe bak, ufka geri gel. Gerçek koordinat ve yön farkını görüntülerle eşleştir.
4. Han kapısından gir ve geri çık. E, C, I, M, R ve ESC. R açıkken WASD harflerini içeren soru yaz. Kapatınca imleç kilidi ve açının normale döndüğünü doğrula.
5. Yeni bir seed ve başka cevaplarla tekrarla. Aynı fiziksel seed karşılaştırmasını ayrıca deterministik entegrasyon testinde yap.

## W2 · Sosyal sonuç

1. Tanığın adını ve rolünü kaydet. “Who was with the caravan?” sor, ayrıl ve geri dön. Bir önceki konuşmayı doğal hatırlıyor mu?
2. Muhafıza henüz öğrenmediği bir bilgiyi sor. A ile B arasında gerçek haber aktarımı oluşana kadar zaman geçir. Aynı bilgiyi B ve bilmeyen C'ye yeniden sor. Aktarım kaynağını gözle.
3. R ile “Can I persuade them to join me?” sor. Sonra açık davet et. İlk soru parti ve RNG'yi değiştirmemeli. Uygunluk, zar ve sonuç ayrı okunmalı.
4. Dikkat dağıtma, ilk yardım ve blöf ya da gizlilikten en az üç eylemi gerçek metinle dene. Birini farklı cümleyle, birini yüklemeden sonra tekrarla. Tek girişim ve tek maliyet kanıtı al.
5. NPC'nin DM'e başvurduğu bir çatışma oluştur. Oyuncunun bilmediği sır hiçbir konuşmada erken görünmemeli.

## W3 · Çatışma ile dönüş

Tanıkla konuş → M ile mahzen → E ile ilk oda sandığını aç → kılıcı kontrol et → yazıtı al → M ile kasaba → bilgeye E ile okut → savaşı seç → mahzene dön → anahtar → kapı → gerçek saldırılar ve büyüyle Warden → M ile eve dön → sonucu gör → devam et → kaydet ve soğuk yükle.

Her aşamada bir sonraki adımın görünür olduğunu kaydet. Bilgeyi test metodu ile çağırma. Boss canını doğrudan azaltma. Dolu çantayla ikinci koşu yap. Bir ölüm ve güvenli geri dönüş ekle. İki ayrı ödülü ve ölü düşmanın kalıcılığını kontrol et.

## W4 · Verilen sözle dönüş

Aynı karardan önceki kayıtla bilgeye dön. Tanığın kanıtı veya geçiş bilgisiyle yemin iste. Yükümlülüğü kabul et. Kapıya gitmeden final gelmemeli. Kapıda doğru seçenekle çöz, kasabaya dön ve akşamı bekle. Üç kişi kurtuldu mu, yemin kayda geçti mi, tanık ve hancı farklı tepki veriyor mu? Warden öldürme ödülü yok. Yeniden yüklemede ikinci ödül ve kapanış yok.

## W5 · Sağlayıcı matrisi ve hata testleri

| Metin | Görüntü | Beklenen kanıt |
|---|---|---|
| Yerel | Yerel | İnternet kapalı, temiz cache, gerçek konuşma ve üretilmiş yüz, W1–W4 |
| Uzak | Uzak | Yerel ağırlıklar olmadan izinli hesapla W1–W4, gerçek maliyet ve istek sayısı |
| Uzak | Yerel | NPC cevabı uzaktan, portre yerelden, diğer kanala harcama yok |
| Yerel | Uzak | Konuşma yerelden, portre uzaktan, diyalog için ücret yok |
| Devre dışı | Devre dışı | Açık sınırlı çalışma, kayıt bozulmuyor. AI kabulüne sayılmaz |

Bağlantı kopması, 401/402/429, hatalı görsel, eksik dosya, dolu disk, odak kaybı ve kayıt sırasında yarım model yanıtı dene. Canlı masraf doğuran testleri taklit HTTP ile yapılanlardan ayır.

## W6 · Geniş dünya ve eski kayıt

Önceki sürümün kopya kaydını aç. Harita, nüfus, envanter ve önceki görevleri doğrula. Küçük mod kaydından büyük moda ve tersine geç. Harita ve portre karışmamalı. Büyük dünyada birkaç gün seyahat, dinlenme, tekrar yükleme ve NPC'yle yeniden konuşma. Tamamlanmış kayıtlar göç sırasında yeniden ödüllendirilmez.

## H1 · İnsan kabulü

Beş bağımsız katılımcı, gönüllü ve yönlendirilmemiş deneme. Yalnız “Kendi karakterini yarat ve kaybolanlara ne olduğunu öğren” denir. İpucu gerekiyorsa nerede verildiğini kaydet. Tamamlama süresi, ilk anlamlı seçim, takılma, geri dönüş, kimin neyi hatırladığı ve oyuncunun kendi cümlesiyle anlatabildiği kişisel an kaydedilir. İsim yerine anonim test kimliği kullan. Hedef en az dört yardımsız bitiriş. Süreyi uzatmak için bekleme ekleme.

## Hata sınıfları ve teslim

- P0 · Kayıp kayıt, çökme, izinsiz ücret, sır veya anahtar sızıntısı. Yayın adayı durur.
- P1 · Macera kilidi, yanlış karakter, kırık kontrol, görev atlama, çoğalan ödül, AI vaadinin sağlanmaması. İlgili kabul kapanmaz.
- P2 · Okunabilirlik, bağlamsız tekrar ve performans sapması. Tekrar yolu ve düzeltme sahibi yazılır.
- P3 · Küçük sunum kusuru. Ekran ve çözünürlük kaydedilir.

Her bulguda rotayı, bekleneni, gözleneni, yeniden üretim oranını, kaydı, anonim kanıt yolunu ve son doğrulama sonucunu belirt. Açık P0/P1, doğrulanmamış yerel/uzak AI, eksik insan testi veya haklar belirsizliğinde ücretli yayın yapılmaz.

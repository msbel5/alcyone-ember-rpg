# A dilimi son raporu

23 Aralık 2026. Dal `codex/ember-living-town`, HEAD `fcf64656` ve onun üstündeki commit edilmemiş çalışma ağacı.

**Ana akış yeni Windows oyuncusunda normal klavye ve fareyle çalıştı:** karakter oluşturma, kasabada doğma, WASD ve fare, karakter kâğıdı, kayıt, oyunu tamamen kapatma ve yeniden yükleme. Bazı kabul maddeleri hâlâ kısmi veya denenmemiş. Bu yüzden A diliminin bütün PRD maddeleri kapanmış sayılmaz.

- **Denenen sürüm:** `Builds/SliceA`, 23 Aralık 01:22. Kendi kayıt klasörünü kullandı.
- **Girişi kim verdi:** Ben, işletim sistemi klavye ve fare olaylarıyla. İnsan katılımcı yoktu.
- **Sonradan değişen kod:** Aynı klasörde B dilimi üzerinde çalışan başka bir oturum 04:56'dan sonra kaynakları değiştirdi. Aşağıdaki test ve oyuncu sonuçları o değişiklikleri kapsamıyor.

## Kabul tablosu

Kanıt yolları `Reports/living-frp/A/` altındadır. **O** oyuncuda normal girişle, **T** yalnız otomatik testle demektir.

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| FRP-00 derleme | 4 Unity derleme hatası. .NET projesinde 4 test dosyası derlenmiyordu | Eksik `using` ve `return`, 4 test dosyasına Unity koruması | T: EditMode 1843/1845 (0 hata, 1 atlanan, 1 sonuçsuz), PlayMode 28/28 | `06-edit.xml`, `06-play.xml` | Üç gerçek model test sınıfı bu koşunun dışında |
| INT-01 | Yok | Yok | Ayrı iki temiz açılış YAPILMADI | Yok | **Kısmi** |
| INT-02 | Testler derlenmiyordu | FRP-00 | T: Domain ve Presentation geçti. .NET 1720 geçti, 0 hata, 4 atlandı | `06-edit.xml`, `harness/` | **Mevcut** |
| INT-03 | Bilinmiyor | Yok | O: menü açıldı, üç temiz kapanış, kayıtsız ve bozuk kayıtla çökme yok | `player1a`, `player12`, `player19` | Modelsiz başlangıç denenmedi. **Kısmi** |
| INT-04 | .NET derlenmiyordu | 4 dosyaya koruma | T: .NET 0 hata | `harness/final-*.trx` | O dört dosyanın saf testleri artık yalnız Unity'de. **Kısmi** |
| BOOT-01 | Kayıt yokken veya bozukken yeni oyun başlıyordu | Menü durumu açıklıyor | O: kayıtsız açıklama, kayıtlı liste ve bozuk kayıttan kurtarma çalıştı. T: 4/4 | `player1a`, `player12`, `player19` | Modelsiz başlangıç eksik. **Kısmi** |
| BOOT-02 | Aynı seed'de başka stilin dünyası geliyordu | Önbellek anahtarı seed, stil, tür | T: 1/1 | `06-edit.xml` | Küçük ↔ büyük geçiş oyuncuda denenmedi. **Kısmi** |
| BOOT-03 | Açılış metni oyunu durdurmuyordu | Metin kapanana kadar kipli | O: açılış metni ve Enter çalıştı. T: 1/1 | `player1b/23`, `24` | İlk saldırı denenmedi. **Kısmi** |
| CHAR-01 | Profil testleri derlenmiyordu, Geri bozuktu | Derleme, Geri, zar metni | O: özet, C, sıcak ve soğuk yükleme aynı: 35/45/58/47/60/87. T: 41/43/52/43/68/67 değerli profil 3/3 | `player1b/22`, `33`, `player8`, `player13` | PRD'nin belirli değerleri oyuncuda değil testte. Oyuncuda gerçek zar kullanıldı. **Mevcut** |
| CHAR-02 | Derleme | Derleme | O: "old friend" açılış metni göründü. T: fark testi geçti | `player1b/23` | Sibling ve tanık hafızası denenmedi. **Kısmi** |
| CHAR-03 | Derleme | Derleme | O: beceri, burç ve portre yüklemede korundu | `player13` | Yara denenmedi. **Kısmi** |
| WORLD-01 | Yok | Değiştirmedim | T: bütün stil/tür çiftleri 2 yerleşim, 12–20 sakin | `06-edit.xml` | Üç seed yalnız bir çiftte. **Kısmi** |
| WORLD-02 | Önbellek hatası | Önbellek anahtarı | O: soğuk yüklemede dünya verisi eşleşti, yalnız geçen süreye bağlı alanlar değişti | `player-saves/` | Önizleme karşılaştırılmadı. **Kısmi** |
| WORLD-03 | Bilinmiyor | Yok | YAPILMADI | Yok | **Eksik kanıt** |
| TOWN-01 | Derleme | Yok | O: Freshamyardford'da, hanın önünde doğdu, hana ve dışarı yürüdü. T: 6/6 | `player1b/24`–`28`, `player17` | Bir seed. Atölye ve çıkış yürünmedi. **Kısmi** |
| TOWN-02 | Bilinmiyor | Yok | O: hancının yanında E çalıştı | `player16` | Kapıdan konuşamama denenmedi. **Kısmi** |
| TOWN-03 | Bilinmiyor | Yok | YAPILMADI | Yok | **Eksik kanıt** |
| INPUT-01 | Bilinmiyor | Yok | O: W, A, S, D ayrı ve ters yön, 2 saniye boşta sabit | `player1b/25`–`28`, `player17` | Çapraz denenmedi, mesafe ölçülmedi. **Kısmi** |
| INPUT-02 | Bilinmiyor | Yok | O: iki eksen, odak kaybı ve "wasd crime" yazarken kamera sabit | `player3`, `player17`, `player18` | İlk harf kayboldu (hata 2). **Kısmi** |
| INPUT-03 | Bilinmiyor | Yok | O: birden çok NPC varken E tek konuşma açtı | `player16`, `player17/01` | Kapı aynı görüşte değildi, AI istek sayısı ölçülmedi. **Kısmi** |
| SAVE-01 | Hep "quick" seçiliyordu, varış kaydı eski konumu tutuyordu | En yeni okunabilir kayıt, varıştan sonra otomatik kayıt | O: sıcak ve soğuk yükleme çalıştı. T: eski kayıt kopyaları 5/5 | `player8`, `player13`, `player-saves/` | Konum bazen kayıyor (hata 1). Görev ve savaş sonrası denenmedi. **Kısmi** |
| SAVE-02 | Bozuk kayıt canlı oyunu bozabiliyordu | Önce geçici dünyada doğrulama | O: 5 dosya yarıda kesildi, Resume yedekten açtı, dosyalar `.corrupt` olarak saklandı. T: 2/2 | `player19` | Eksik görsel ve geç AI yanıtı denenmedi. **Kısmi** |
| SAVE-03 | Bilinmiyor | Yok | O: aynı kayıt iki kez yüklendi, envanter ve görev farkı yok | `player-saves/` | Sonraki zar ve ödül denenmedi. **Kısmi** |
| FRP-26 | Tam koşu yoktu | Eskimiş test beklentileri güncellendi | Yukarıdaki toplamlar | `03`–`06` XML | Test değişikliklerini gözden geçirin |

## Oyuncuda bulduğum hatalar

1. **FRP-20 / FRP-05, düzeltilmedi:** Yüklemeden sonra oyuncu kayıtlı yerden 1,3–1,8 m kaydı. Hancı bir süre eski yerinde görünüp sonra gerçek yerine geçiyor. Kapının önünde duran oyuncuyu ittiğini düşünüyorum, ancak bunu ayrı bir testle kanıtlamadım. Handa alınan başka bir kayıt aynı noktaya yüklendi.
2. **FRP-06, düzeltilmedi:** R alanına hemen yazınca ilk harf kayboluyor ("asd crime"). Alanın dışına tıklayıp yazınca M tuşu haritayı açıyor.
3. **FRP-25 / FRP-20:** Duraklatma menüsündeki Load Game, SAVE sekmesini açıyordu. Yanlış tıklama kaydın üstüne yazabilir. Diğer oturum kaynakta menüyü "Save / Load" olarak birleştirmiş. Yeni oyuncuda doğrulanmadı.
4. **FRP-25:** F5 kaydediyor ama "Saved." görünmüyordu. Diğer oturum kaynakta görünür bildirim eklemiş. Yeni oyuncuda doğrulanmadı.
5. **FRP-05:** "FORGE & SHOP" yazısı duvarların arkasından görünüyor.

## Önceden bilinen açık sorunlar

- **FRP-21 / FRP-26:** Filtresiz EditMode koşusu gerçek ONNX modellerinde Unity'yi çökertti (`cudnnCreate`). `OnnxAssetForgeTests`, `SdxlPipelineCompileTests`, `EmbeddingClientTests` son koşuya alınmadı.
- **FRP-20:** Eski `slot_0.json` açılıyor ama listede görünmüyor. Her kayıt Windows kayıt defterine de yazılıyor. Bozuk kayıttan kurtarma bu kopya sayesinde çalıştı.

## Gözden geçirmenizi istediğim değişiklikler

- `FieldOwnershipRegistry.cs`: 14 satır numarası güncellendi ve **3 yeni yazıcı izin listesine eklendi**. Bu liste borcu ölçüyor. Borcu azaltmadım, görünür yaptım.
- Karakter sırası, portre yenileme, `tavern`, `logo_full` ve bir metin parçasıyla ilgili test beklentileri güncel davranışa göre değişti.

## Ayrı bildirimler

- **Dosyalar:** Benden önce 81 izlenen dosya değişikti. Yeni dosyalarım `SliceASaveFlowTests.cs`, `SliceARuntimeTests.cs`, meta dosyaları ve `Reports/living-frp/A/`.
- **Veri göçü:** Ayrı bir göç adımı yok. Devraldığım farkta kayda yeni alanlar eklenmişti. Bu alanları içermeyen eski kayıtların kopyası açıldı.
- **Yeni bağımlılık:** Eklemedim.
- **Maliyet doğuran yollar:** Eklemedim. Oyuncu günlüklerinde çevrimiçi çağrı izi yok, konuşma yerel Qwen modeliyle üretildi.
- **Geriye uyumluluk:** Gerçek kayıtlarınız test sonrasında yedekle aynı.
- Commit, push ve yayın yapılmadı.

## En kısa deneme yolu

1. `Builds/SliceA/alcyone-ember-rpg.exe` dosyasını açın ve New Game · The Missing'i seçin.
2. Karakteri bitirin, WASD ve fareyle yürüyün, C ile kâğıdı açın.
3. Esc, Save Game, Manual 1. Oyunu kapatıp açın, Load Game listesinden Manual 1'i yükleyin.

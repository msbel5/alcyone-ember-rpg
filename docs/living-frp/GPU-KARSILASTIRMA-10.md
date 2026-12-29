# Ember · NPC görüntü kontrolü 10

**5/5 tamamlandı.** Oyun kodu `55533584`. Önceki [09 karşılaştırmasında](GPU-KARSILASTIRMA-09.md) açılan üç görsel sorunun yeniden sınaması.

1. İnsan sprite’ının sağ yönünü 0°, 73° ve 180° açılarda sınadım. Nöbet fenerini iki farklı muhafızda kontrol ettim.
2. Yüz kaplamasını dik duruşa hizaladım. Sprite ve gövde aynı ortam ışığını kullanıyor. Hazır portre korunuyor, geçici eskiz Forge çizimi gelince yenileniyor.
3. İnce sap ve bağları çizimin dış hatlarından kapalı halkalarla tamamladım. Eski gövdeler yeni anahtarla bir kez yeniden hesaplanır. Kayıt dosyası değişmez.
4. Windows oyuncusunda RTX 3070, D3D11 ve CUDA ile aynı beş kaynağı yeniden karşılaştırdım. Sabit noktadaki tüccar, muhafız, bilgin, demirci ve zanaatkârın ardından oyunun oluşturduğu bir çiftçi de görüntülendi. Çiftçi yürürken sırtını döndüğü için yüz değerlendirmesi ilk beş örnekle sınırlı. Demircinin sapında daha önce boş kalan 413. satır dahil 380–502 aralığındaki her satırda sap görünüyor.
5. 86 EditMode ve 6 portre PlayMode testi geçti. Windows oyuncusunda 1 görsel, 3 önbellek ve mesafe, 7 çevrimdışı rota geçti. Tüccar ve demirci tekrar açılışta sırasıyla 4 ve 5 karede yüklendi.

## Kanıt ve sınırlar

- Oynanabilir Windows test derlemesi `Builds/CodexForge10`. Ayrı ürün adı `ember-crpg-forge10`. Oyun kayıtlarına ve eski derlemelere dokunulmadı.
- RimWorld açıktı. GPU denemesi için aynı oyun dosyalarının ayrı kopyasında yalnız gereken modeller tutularak çakışma önlendi. Demircide önceki yerel Forge PNG’si kullanıldı. Bu turda sıfırdan SDXL üretimi sınanmadı. TripoSR gövdeleri yeniden üretti. CUDA görsel özellikleri çıkarıyor, hesapların bir kısmı CPU’da. Tam derlemede yedi rota model üretimi kapalıyken koştu.
- Yerel kanıtlar Git dışında. `Logs/r10front5/Ember-GPU.html` kaynak, sprite ve gövdeyi birlikte gösterir. Diğer kayıtlar `Logs/r10front5-gpu.csv`, `Logs/r10warm`, `Logs/r10off2`, `Logs/r10edit2.xml`, `Logs/r10play1.xml` ve `Logs/r10build6.log`.
- Tek açıdan tahmin edilen arka yüz, parmaklar ve küçük aksesuar uçları çizimle birebir örtüşmeyebilir. Doğrulama beş kaynakla sınırlı. Yeni çizimler için özellikle ince, saydam veya gövdeyle kesişen eşyalara tekrar bakılmalı.

# FRP-51 · Görünce anlaşılabilen canavar saldırıları

[Final](48-warden-finale.md) · [Gövde](50-people-in-motion.md) · [Kabul](53-proof-and-performance.md)

## Kural ile hareketin buluştuğu an

Oyuncu kurt dişini göstermeden, örümcek ağ salmadan ve hayalet dokunmadan önce farklı bir hazırlık görür. Tepki süresinde çekilme, savunma veya örtü kullanabilir. Ekranda gördüğü ile gerçek zarar aynı anda anlaşılır.

- Mevcut FoeRhythm.Tick, DrawsBack ve Lands kaynak olsun. Bugünkü normal hazırlık 0,6 sn, Warden 1,1 sn. Toparlanma sırasıyla 1,8 ve 2,2 sn. İlk görsel geçişte bu değerler aynı. Kural değişiyorsa ayrıca dengele ve kaydet. Süre oyun zamanından gelir. Görüntü karesi, sesin bitmesi, model gecikmesi ve duvar saati zar atamaz.
- Her girişim için saldıran, tür, hedef, başlangıç yönü ve hareket alanı, başlangıç ve temas anı ile tekil sonuç tutulur. Tek bir sistem ölüm, sersemleme, kaybolan hedef ve duvar için iptali belirler. Vuruş anında gerçek mesafe, görüş ve savunmayı yeniden değerlendir. Sonucu mevcut hasar ve zar yolundan geçir. İki gövde veya efekt aynı isabeti iki kez işleyemez.
- Önce bugünkü isabet kurallarına eşlenen ısırma ve dokunuş. Sonra yeni taktik getiren sıçrama ve ağ. Görünüm RuntimeBeastBody.Foe ve hafif figür karşılığında aynı hazırlık ve sonuç olaylarını tüketir. Görünüm hazırlanamazsa basit okunur işaret ve altyazı kalır.

## Dört hareket

| Hareket | Hazırlık | Temas, karşı hamle ve sonuç |
|---|---|---|
| Kurt ısırır | Arka ayak yüklenir, boyun gerilir, baş hedefe döner | Ön adım ve çene kapanması. Mesafe açılırsa boşa gider. Ayaklar zemine döner |
| Büyük kurt sıçrar | Çömelir, düz iniş yönü sabitlenir. Yan kaçış anlaşılır | Geçerliliği denetlenmiş kısa uçuş. Baş ve beden engelleri, yükseklik ve boş iniş kontrolü. Duvar, kapalı kapı ve hedefin içinden geçmez. Boş inişten sonra açık toparlanma |
| Örümcek ağ atar | Ön bacaklar kalkar, gövde ve ağın çıkış noktası yönelir | İlk engelde kesilen görünür atış. Hedefi kaçırabilmeli. Geçici yavaşlama veya kurtulma denemesi mevcut etkilerle. Aynı ağ sınırsız süre eklemez, çıkış her zaman mümkün |
| Hayalet dokunur | Kefen toplanır, el ve sis belirginleşir | El erişiminde tek kontrol. Arkadaki oyuncuya veya kapalı duvar arkasına vurmaz. Geri çekilince el çözülür. Görünür kalır, ses kapalıyken de anlaşılır |

Düşüşte geçişler kesilir. Ölü örümceğin bacakları kapanır, kurdun gövdesi yana, kefen boşalarak aşağı iner. Çarpışma ve ganimet doğru konumda kalır. Tür başına satın alınmamış, hakları izlenebilir yerel ses deneyi. Oynanış sessiz de tamamlanabilir. Mikrofonda döngü veya işitme zincirinde sahte oyuncu sözü yaratma.

## Kabul

- FOE-01 · Dört saldırı × 15/30/60 FPS × yerinde bekleme, son anda kaçınma, engel, savunma, saldıranın ölmesi. Aynı girdilerde aynı zar çağrıları, isabet ve can farkı. Geçerli temasta tek sonuç, iptalde sıfır.
- FOE-02 · Hazırlık ortasında duraklat, yükle, sahne değiştir, uzak görünümü aç. Görünmez hasar, art arda fazladan saldırı, sonsuz ağ ve yerde kayma yok.
- FOE-03 · Dar mahzen, kapı ve köşede ayaklar zeminde ve saldırı çizgisi davranışla uyumlu. Önceki ölüm ve yürüyüş ölçümleri korunur. Üç açıdan kısa hareket kaydı ve hasar anı aynı zaman ekseninde.
- FOE-04 · Windows oyuncusunda tehdidi görüp kaçınma ve karşı vuruş. Yardımsız insan testi saldırıları yalnız görüntüden ayırana kadar insan değerlendirmesi açık. Son Warden ve kısa maceranın iki sonu gerilemez.

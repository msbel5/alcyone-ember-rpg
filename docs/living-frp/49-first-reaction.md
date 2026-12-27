# FRP-49 · Ev sahibinin ilk tepkisi ve geride kalan izler

[Devir](CODEX-HANDOFF-06.md) · [Hırsızlık](33-interactions.md) · [İşitme](44-voice-and-hearing.md) · [Kabul](53-proof-and-performance.md)

## Oynanış

Cam kırılır, birisi uyanır. Oyuncu karanlıkta yalnızca “Who’s there?” duyabilir. Ev sahibi kapıyı açınca oyuncuyu görürse açıklama isteyebilir, yardım çağırabilir veya kaçabilir. Oyuncu gitmişse kırık cam ve boş sandık hâlâ bir olaydır. Kimse faili görmemişse devriye gerçek adı öğrenmez. Oyuncunun kendi hafızası kasaba için bilgi kaynağı olamaz.

## 49A · Algıdan davranışa

1. PropertyCrimeRules, CaughtRules, PlayerCrimeRules.Sees, mevcut duyma, uyku, tanıklık ve devriye akışını izle. Bir suç için kök olay anahtarı, tür, dakika, yerleşim, ev, değişen kapı/pencere/eşya ve görülebilen iz kalsın. Aynı kırık her dakika yeni suç üretmez. Tek kalıcı olaydan kişiye özgü anı oluştur.
2. Doğrudan göz, ses, keşfedilen iz, başkasının sözü ve oyuncunun kendi eylem kaydı ayrı. Camın içinden görülebilen ile duvarın arkasından duyulabilen aynı değildir. Olay anında önceki ve sonraki duvar durumu arasındaki görüşü test et. Yanlış bir suç isnadı üreten eski test varsa kanıtını kaydet ve açıkça ürün kararına taşı.
3. Ev sahibi işitirse uyanabilir. Uyuyan, ölü, başka şehirde olan veya olaya erişemeyen biri anında ihbar yapamaz. Tanık gelene kadar doğal süre ilerler. Evde sonradan görülen yabancıya izinsiz giriş sorulabilir. Kimlikli hırsızlık için ayrı kanıt gerekir. Davet, kiralık oda ve yasal anahtar denetlenir.
4. İlk tepki aynı simülasyon adımında karara bağlanır. Görünür sahnede bir sonraki uygun animasyon karesinde yönelme, uyanma veya geri çekilme başlar. Model beklenmez. Cesur ve güvende olan kişi yaklaşmayı durdurup uyarır. Yaralı ya da silahla tehdit edilen kişi açık çıkıştan kaçar. Çıkış yoksa güvenli mesafe bulur ve yardım çağırır. Başkası yolunu kapatırsa yeniden planlar. Çarpışmayı kapatma veya duvarın arkasına taşıma yok.
5. Bağırış konumlu bir ses olayıdır. Anlam kişi ve dile, sesin erişimi oda, kapı, pencere ve çevreye bağlı. Duyabilen devriye mevcut yürüyüş yolunu izler. Haber zinciri tek kök olay taşır. İkinci kişi duymadığı adı, miktarı veya eylemi eklemez. Ses kapalıyken aynı kurallar ve yönlü altyazı çalışır. Etkin mikrofona oyun repliğini geri verme.

## 49B · Oyuncu gittikten sonra

- Açık kapı, kırık cam, stok açığı ve son doğrulanmış envanter farkı ev sahibinin eve dönüşünde veya ilk uygun kontrolünde keşfedilir. CaughtRules için her dakika bütün NPC'leri tüm suç geçmişiyle çarpma. Evi veya iş yerini kullanan kişi, evin değişmiş kayıtlarını inceler. Şehir başka sahnedeyken de bu kontrol gerçekleşir.
- Keşif olayı geçmiş suçun kanıtına eklenir. Faili bilinmeyen olay için söylenti, tamir, kayıp mal ihtiyacı veya devriye isteği mümkündür. Kimliği belirsiz oyuncuya otomatik ceza yok. Oyuncu dönünce kapı, replik, davranış ve günlük kayıttan gelir.
- Oyuncunun açıklaması, eşyayı iade etmesi, tamir bedelini ödemesi, teslim olması ve kaçması mevcut kurallardan en az ikisine bağlanır. Yoksul oyuncudan negatif para çekme. Geri ödeme malı veya parayı çoğaltmaz. Aynı olayın aynı tanıklığı iki ceza doğurmaz. DM yalnız erişilebilir sonucu anlatır.
- Eski did_crime kaydında dış kanıt eksikse geriye dönük tanık üretme. Gerçek olguları sınırlı sakla. Tekrarlı haberler, uzak bölge ve 30 günlük hızlı ilerlemede sınırsız olay listesi yok.

## Kabul

| Kimlik | Senaryo | Beklenen |
|---|---|---|
| REACT-01 | Gündüz görülen cam, gece yalnız duyulan cam, kapalı taş duvar, ev boş | Dört ayrı bilgi kümesi. Kimliği doğrulayabilen tanık ve duyabilen kişi ayrı raporlanır |
| REACT-02 | Aynı tohumda silahlı/yaralı, silahsız/güvende, çıkış kapalı | Tepki gerekçesi, izlenen yol, ilk söz ve ses kaynağı gözlenir. TTS kapalıyken sonuç aynı |
| REACT-03 | Oyuncu şehirden çıkar, sahibi sabah eve gelir. Kaydet/yükle ve geri dön | Hasar, kayıp, söylenti ve en fazla bir ihbar. Kanıtsız isim ve ceza sıfır |
| REACT-04 | Üç kişinin haber zinciri, çağrı sırasında kayıt, iade ve ikinci teslim denemesi | Tanığa göre bilgi doğru. Olay, mal, altın ve itibar bir kez değişir |
| REACT-05 | Windows oyuncusunda camı kır, uyananı gör, konuş veya uzaklaş, başka gün geri dön | İki farklı kişilikle iki sonuç. DM sırrı bilmez. Model veya ses aygıtı yokken rota sürer |

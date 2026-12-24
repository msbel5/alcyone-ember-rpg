# FRP-28 – FRP-31 teslim kaydı

[İnceleme](REVIEW-02.md) · [Kabul tablosu](31-playtest.md)

Ortak bilgiler: Windows 11, RTX 3070, test oyuncusu `ember-crpg-test` (geliştirme derlemesi, kendi kayıt klasörü). "Sanal girdi" tuşların oyunun içinden gönderildiği, fare ve klavyeye dokunulmadığı anlamına gelir. Ham görüntü, video ve günlükler yereldedir, Git'te yoktur.

## FRP-28 · Evine varan, yatağında uyuyan figürler

| PRD / kabul | Önceki hata | Yapılan değişiklik | Test ve sonuç | Kanıt yolu | Açık risk |
|---|---|---|---|---|---|
| BODY-01, FIELD-01 | Yedi kasabanın hepsinde 2–4 kişi gece evin dışında ya da duvarın içinde yatıyordu | Her evin planı yatak ve minder yerlerini, yanında durulan hücreyle birlikte veriyor. Herkesin kendi yeri var. Figür dünyanın yürüdüğü hücreleri sırayla geçiyor ve ancak varınca yatıyor | `AtNight_EverybodyIsSeenAsleepAtHome` 7 tohum, `EveryBerth_…` 3041 ev. **PASS** | `Reports/living-frp/D/01-figures-red.log`, `12-scene.log`, `B/55-dry/1` | Yatağı olmayan evde yer minderi kullanılıyor |
| BODY-02 | Duran figürler evde 1,7–6,0 cm yukarı aşağı oynuyordu. Üç ayrı bileşen aynı konumu yazıyordu | Konumu karede bir kez yalnız `ActorView` yazıyor. Zemin ve engel hesabı ona yardım ediyor, boştaki yaylanma kaldırıldı | `WhoeverRests_KeepsTheirHeight` 30 ve 60 kare, 12:00 ve 3:00, sınır 5 mm. **PASS** | `B/60-w/28-height/routes.txt` | Yok |
| BODY-03 | Figür son hücreye düz çizgi çekip duvardan geçebiliyordu | Yol kapıdan geçiyor. Kimse dolu yere gezinmiyor. Bakılan kişi, dibinde olsa da konuşulabiliyor | `TheWayToBed_LeadsThroughTheDoor` 2 kasaba, `WhoeverIsWokenOrGetsUp_…`, `AnOldSave_GivesEverybodyABed`. **PASS** | `B/55-dry/1` ve `2` | 24 hücreden uzun bir ara, saat atlanmış sayılıyor ve figür yerine konuyor |
| BODY-04 | – | Savaş, yoldaş ve kasaba yürüyüşü aynı figürü kullanıyor | Tüm sahne testleri 103/101, editör testleri 2067/2064, .NET 1869/1864, hata yok. **PASS** | `D/12-scene.xml`, `14-edit.xml`, `13-net-*.trx` | Yok |

**FIELD-01 kaydı.** Tohum 7, sanal girdi, saniyede 30 kare, metin ve görsel modeli kapalı. Oyuncu bilgenin evinin kapısında duruyor. Film: `Reports/living-frp/B/60-w/28-evening/aksam.mp4` (saniyede 10 resim, 26,6 s). Önceki hali: `Reports/living-frp/C/titreme.mp4`.

| Oyun saati | Filmde | Dünya kaydı | Figür |
|---|---|---|---|
| 14:15 | 0–2 s | (9, −10), sokakta | (7,7, −9,0), evin dışında, oyuncunun yanından geçiyor |
| 14:18 | 3 s | (11, −13), yatağın yanı | (10,5, −11,5), 17 numaralı evin içinde |
| 22:00 | 13 s | (11, −13) | (10,9, −12,3), ayakta |
| 22:09 | 16–24 s | (11, −13), uyuyor | yatağın üstünde (10,7, −13,9), 0,50 m yükseklikte. Beş saniyede 0,0 mm oynuyor |
| 06:03 | 25 s | (9, −11), kahvaltıya gidiyor | (9,8, −11,8), yatağın yanından kalkmış, evin içinde |

**Kayıt taşıma.** Eski kayıt açılınca herkese kendi evinde bir yatak verilir, uyuyanlar ve ayırttıkları yatak birlikte taşınır. Kayıt biçimi değişmedi.

**Denenmeyen.** Gerçek fare ve klavyeyle akşam turu. İki kişinin aynı anda dar kapıda karşılaşması yalnız kasabanın toplu eve dönüşünde görüldü, ayrıca kurulmadı.

Tekrar komutu:

```powershell
& "Builds\WTest\alcyone-ember-rpg.exe" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 --ember-play "FiguresTests.*" --ember-play-out "$PWD\Reports\living-frp\B\tekrar" --ember-play-virtual --ember-play-fps 30
```

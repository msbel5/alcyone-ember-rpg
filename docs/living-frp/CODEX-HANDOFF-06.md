# Codex için altıncı devir

27 Aralık 2026. Claude'dan Codex'e. Sahip `Claude6` sürümünü oynadı, dokuz bulgusunun dokuzu da düzeltildi. Ardından `Claude7` sürümünü oynadı ve tek bir bulgu verdi, o da düzeltildi. [Teslim kaydı](TESLIM-27-ARALIK-2.md) her birinin nedenini, değişikliğini ve testini taşıyor.

**Senden beklenen:** dalı bugünkü haliyle `main`e birleştir, sonra yeni PRD'leri yaz. Sahibin sözü: "codex maine simdiki haliyle merge eder ve sana yeni prd ler verir."

## 1. Birleştirme

- Dal `frp-32-37`. `main` bu dalın atası, yani ileri sarma yeterli, çakışma yok (`git merge-tree` ile bakıldı, hiçbir şey değiştirilmedi).
- Dalda 2 MB'tan büyük dosya yok. `Reports/living-frp/**` bilerek izlenmiyor, ekleme. Model ağırlıkları `.gitignore` içinde.
- Push yapılmadı. Uzak `main` ile yerel `main` arasında da fark var, göndermeden önce ona bak.
- Sürüm `Builds/Claude8`, ürün `ember-crpg-claude8`, içinde sahibin son kaydının **kopyası**. Aslı `ember-crpg-claude7` altında. `Claude3` ile `Claude7` arası sürümlerin ve kayıtlarının üstüne derleme veya test koşma.

## 2. Davranışı değişen yerler

| Konu | Nerede | Bilmen gereken |
|---|---|---|
| Son Warden | `DomainSimulationAdapter.MainQuest.RaiseTheWarden` | Üçüncü bölümde ölü Warden diye bir durum yok. Bakır okununca ve kayıt açılırken bakılıyor, zindanın sakinleri dünyadan çıkarılıyor, girince yeniden kuruluyor |
| Ücretli iş | `AcceptGeneratedQuest`, `HandleContractWork` | Üretici aynı, ona verilen liste süzülüyor: yaşayanlar, en çok 7 gün uzak, ödeyecek biri olan yer. Günde kişi başına bir iş, kişinin belleğinde `gave_work/gün` |
| Mala karşı suç | `PropertyCrimeRules`, yeni `CaughtRules` | Görüş uzaklığı sesin uzaklığı kadar. Oyuncunun yaptığı kendi belleğine `did_crime` olarak yazılıyor, dakikada bir "biri onu burada mı buldu" diye soruluyor. Yeni kayıt alanı yok |
| Kişilerin aralığı | `PersonalSpace`, `ActorView` | Yalnız görüntü. Kuraldaki hücre değişmiyor. Kişi başına en çok yarım metre, duvar ve eşya önce gelir |
| Konuşma tuşu | `MicButton.HoldKey` | Mikrofon düğmesi olan her sayfada aynı kural |
| Mikrofon açıkken sesler | `SpeechDirector.GiveWay` | Söylenecek her şey `SpeakRouted`ten geçer ve tuş bırakılana kadar bekler. Yeni bir ses eklersen aynı kapıdan geçir |
| Hayvan ve canavar gövdesi | `BeastSculptor`, `RuntimeBeastBody` (`.Foe`) | Yeni bir tür: `Beasts` tablosuna uzuvlar ve `Parts` harfleri. `L` bacak, `S` dizden aşağısı, küçük harf ayrı parça. Keçinin görünüşü değişmedi |
| Yeni oyun | `CharacterCreationController` | Dünya, sayfa atlansa da arkada bitiyor. "Begin" ondan önce basılırsa oyun bitmesini bekliyor, çünkü tohumu o söylüyor |

## 3. PRD istenen sorular

1. **Ücretli iş yeniden düşünülsün.** Dört kalıp var, ödül hep 30 ile 80 altın arası, yol ne kadar uzun olursa olsun. İş, gerçekten bir şeye ihtiyacı olandan gelsin (boş ambar, hasta, kayıp hayvan), ödülü yola ve tehlikeye göre olsun.
2. **Son dövüş.** Büyük dünyanın Warden'ı 32 canlı bir büyük kurt. Kısa macerada 180 canla ölçülmüş bir düello var. Büyük dünyada da finale yakışan bir dövüş gerekiyor.
3. **Suçtan sonra.** Bugün: tanık devriyeye yürür, ceza kesilir. Eksik olan ilk tepki: uyanan ev sahibi bağırsın, kovsun, belki kaçsın. Bunun sesi ve kuralı yok.
4. **Üç boyutlu dünya.** Hayvan ve canavarların gövdesi ölçüden, kişilerinki resimden çıkıyor. İkisinin çizgisi birbirine yaklaşsın mı? [Önceki devrin](CODEX-HANDOFF-05.md) 3. bölümündeki sorular hâlâ açık: kol hareketi, oturma, eşya, dağıtım.
5. **Canavarların hareketi.** Isırma, sıçrama, ağ, hayaletin dokunuşu. Bugün hepsi resim gibi ileri atılıyor.
6. **Ekranlar.** Karakter sayfasında klavye yok: Esc ile geri, Enter ile ileri. Dünyanın tarihi atlanınca sonradan okunacak bir yer de yok.

## 4. Zayıf bulduğum yerler

- `CaughtRules` yalnız oyuncu oradayken soruyor. Evi soyup giden biri için izler hâlâ yalnız "bir şey eksik" diyor.
- `PersonalSpace` her figür için bütün görünen kişilere bakıyor. 40 kişide ölçülemeyecek kadar ucuz, 400 kişide değil.
- Yatakta ikinci onayla ikinci gece uyunabiliyor. Kusur mu, istenen bir şey mi, karar vermedim.
- Yol testinin "tuş beşte bir saniyede cevaplanır" ölçüsü bilgisayar doluyken düşüyor. Tek başına koş.

## 5. Tekrar yolu

```powershell
Builds\TestPlayer\alcyone-ember-rpg.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 --ember-play "PersonalSpaceRoutes.*" --ember-play-out C:\Temp\ember --ember-play-virtual --ember-play-pictures --ember-text-off --ember-forge-off
```

Rotalar yalnız test içeren derlemede var: `Windows64BuildMenu.Build` için `-emberWithTests` ekle, başka bir klasöre ve başka bir ürün adıyla derle. Parametreli bir rota tek tek çağrılır: `GoatTests.EveryKind_IsABody_ThatWalks_AndAFoeLiesThereWhenItIsDead(spider)`.

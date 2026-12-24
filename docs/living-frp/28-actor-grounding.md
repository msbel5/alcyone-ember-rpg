# FRP-28 · Eve varan ve yatağında uyuyan kasabalılar

[İnceleme](REVIEW-02.md) · [FRP-05](05-town.md) · [FRP-07](07-living.md) · OWN-01/02 · TOWN-02 ve LIFE-01 yeniden açık

## Oyuncu sonucu

Akşam takip ettiğim kasabalı kapıdan girer, kendi yatağına ulaşır ve orada sabit uyur. Evin dışından duvarın arkasındaki biriyle konuşamam. Sabah aynı kişi yatağın erişilebilir yanından kalkar. Görsel ve simülasyon aynı yerdeki kişiyi tarif eder.

## Önce hatayı dondur

- [İlk ölçüm](../../Reports/living-frp/C/olcumler-editor.txt) içinde ev kimliği eşleşse bile iç mekânda 0,017–0,060 m yüksekliğe gidip gelen figür var. Yerel titreme.mp4 dosyasında ilk saniyede figür art arda yükselip düşüyor. Piksel ölçüsü dünya birimi değildir.
- Aynı evin iç duvarına ulaşmak ile dış duvarına dayanmayı ayır. Konum ölçümüne beklenen bina, görülen bina, kapıdan geçiş, yatağın kimliği ve görünür ayak/gövde yüksekliğini ekle. Sorunu yalnız ActorRecord.Position üzerinden sınayan test eksiktir.
- Kaynakta Views/ActorView.cs içindeki MoveTowards ve Lerp, GeneratedNpcAccessibilityGuard.LateUpdate ve BillboardGroundingView.LateUpdate aynı Transform üzerinde çalışıyor. Sonuncu her 0,25 saniyede örnekleyip fark 0,05 m'yi aşınca geri alıyor. En son yazanın kim olduğunu birkaç kare boyunca ölç.

## Uygulama

1. Mevcut TownPlan ve bina erişim verisinden her evin içine giren kapı eşiği, erişilebilir yürüyüş hücresi, yatağın yatış yüzeyi ve kalkış noktası üret. Eşlemeyi yerleşim ve kalıcı aktör kimliğiyle tut. Her zaman iki ev arkadaşı aynı yatağı kullanamaz. Eksik yatak için ev içinde ayrı uyku minderi ve geçerli yaklaşma noktası üret.
2. Dünya saatinin ilerlemesiyle birden fazla hücre geçildiyse figür son hücreye düz çizgi çekmesin. Yürünebilir güzergâhın dönüş ve kapı noktalarını sakla. Görünür aktör son geçerli konumdan sıradaki noktaya yürür. Hedef doluysa bekle veya aynı taraftan yeniden yol bul. Kapalı duvarı geçmek ya da dışarıdaki aktörü uyku pozuna çevirmek çözüm sayılmaz.
3. Tek görünüm güncellemesi yatay hareket, çarpışma düzeltmesi ve son yüksekliği sırasıyla uygular. ActorView içinde yatay düzlemde yaklaş, ayrı yardımcılar hedef yüzeyi ve engel düzeltmesini hesaplasın. Dönüşümün kök konumunu karede bir kez yaz. Zemin probe'u sıfır Y hedefine doğru çekişmesin. Uyurken yatağın gerçek üst yüzeyi ve gövde pivotu belirleyicidir. Yan duvar, masa, başka kat veya çatıya yapışma yok.
4. Yatma yalnız doğru evde, ayrılmış yatak yanında ve yaklaşma bitince görünür. Uyanınca erişilebilir kalkış noktasına dön. Savaş, ölüm ve partiye katılma yatağı serbest bırakır. Yoldaş, gezgin ve kampı gerçek ev sakininden ayır.
5. Uzaktaki dünya için simülasyon mevcut düzende sürer. İlk görünüm, bekleme ve yüklemede uyuyan NPC doğrudan doğru yatağa kurulabilir. Her kare kalabalığı tarama, aktör başına fizik sorgularını sınırla. Normal hareketi veya yerdeki yenilmiş düşman pozunu bozma.

## Kabul ve kanıt

| ID | Kurulum ve gözlem | Geçiş şartı |
|---|---|---|
| BODY-01 | İki eski örnek kasaba ve en az beş seed. Akşam kapı sonrasında, gece ve sabah her sakini say | Evinde uyuyor görünen her aktörün gövdesi doğru iç hacimde ve kendisine ayrılan yatak üstünde. Yanlış tarafta veya açıkta sıfır |
| BODY-02 | Sabit kamerayla bir saniye yerleşme, ardından on saniye 30 ve 60 FPS. İç zemin ve yatak ayrı ölçülür | Hareketsiz kökte Y farkı en fazla 0,005 m. Tekrarlanan düşüş yok. Hareketli kamera denemesinde referans duvarla karşılaştır |
| BODY-03 | Dar kapı, karşılıklı geçen iki kişi, dolu yatak, eve dönüşü izleme, yükleme | Duvar kesme, yatak paylaşma, kaybolma veya dışarıdan E yok. Uyanınca rota devam ediyor |
| BODY-04 | Eski kasaba yürüyüşü, yoldaş takibi ve mahzen savaşı | Gerileme yok. Windows oyuncusunda kesintisiz akşam/gece kaydı, koordinat özeti ve önce/sonra karşılaştırması var |

Ölçüm testleri kalıcı kalsın. Ham video ve kullanıcı yolunu repoya ekleme. Karakterlerin yüksekliğini sadece toleransı artırarak gizleme.

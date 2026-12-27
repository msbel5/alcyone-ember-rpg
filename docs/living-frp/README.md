# Ember · Tek başına oynanan FRP

**Ürün gereksinimleri · İnceleme sürümü 6**
Unity 6000.3.13f1 · Windows x64 · İngilizce oyuncu arayüzü · Türkçe teknik tarif

Ember'in amacı, birlikte masaüstü FRP oynayacak bir grup bulamayan kişiye kendi dünyasında hareket etme, birine güvenme, yaratıcı bir çözüm önerme ve sonuçlarıyla yaşama özgürlüğü vermektir. Oyuncu ayrıldığında başkasına anlatabileceği kişisel bir anı kalmalı.

**Önce [Claude için çalışma talimatı](CLAUDE-HANDOFF.md), ardından [ortak sözleşmeler](CONTRACTS.md) ve ilgili PRD okunur.** [Kabul rotaları](PLAYTEST.md) ve [makine tarafından okunabilen dizin](index.json) aynı numaraları kullanır. FRP numaraları eski recovery PRD'lerinden bağımsızdır.

## Hangi oyun teslim edilecek?

- **The Missing** · Baştan sona 30–60 dakika hedefli, tek kasaba, tek mahzen, 12–20 yaşayan yerleşik karakter. Soru cevaplarıyla oluşan geçmiş, doğal konuşmalar, araştırma, yoldaşlık, güçlü Warden, savaş veya söz verme, değişmiş kasabaya dönüş.
- **Open World** · Geniş gezegensel dünya ve kayıtlar korunur. İki başlangıç aynı simülasyon, karakter, DM, yapay zekâ ve görünüm sistemlerini kullanır.
- **Mekanikler** · Geçerli oyun kuralı ve mevcut zarlar sonucu belirler. DM olanları anlatır, bilgi verir ve açık kuralın yetmediği noktada uygun bir yorum önerir. Her NPC kişisel amaç ve sınırlı bilgiyle hareket eder.
- **Üretim** · Karakter, portre, görsel kimlik, konuşma ve kabul edilmiş kişisel hikâye AI desteği alır. Yerel metin ve görsele alternatif olarak iki kanal da oyuncunun kendi hesabıyla uzaktan çalışır. Oyuncu karma kurulum seçebilir.
- **Kapsam** · Aynı Unity reposu. Yeni motor, sıfırdan oyun, başka oyunun varlıklarını kopyalama, zorunlu abonelik, geniş dünya silme, pazarlama kampanyası ve otomatik yayın kapsamda yok.

## Altıncı devir ve sıradaki iş

[İnceleme](REVIEW-06.md) · [Claude'a görev](CLAUDE-HANDOFF.md) · [Altıncı devir](CODEX-HANDOFF-06.md) · [Teslim](TESLIM-27-ARALIK-2.md) · [Kabul](53-proof-and-performance.md)

**Birleşim bekliyor.** frp-32-37 dalındaki 74825910 sürümünde kişisel yedek kaybı doğrulandı. İlk iş [FRP-46](46-safe-save-ownership.md). Sonraki kontroller ölü sayılan kayıp av hedefi (47A) ve kaybolan konuşmacının sesi (52, UI6-05). Düzeltmeleri ayrı yerel commit'lerde teslim et.

Kasaba ihtiyaçları ve ücretli iş (47), savaş veya önceki kararlara bağlı bedelli Warden sonu (48), suçta ilk tepki ve izler (49), destekli cihazlarda herkes için varsayılan 3B görünüm ve isteğe bağlı hafif kip (50), düşman hareketleri (51), klavye, geçmiş, X ve uyku (52). Her aşamada 53. Önceki [inceleme](REVIEW-04.md), [teslim](TESLIM-38-45.md), [beşinci devir](CODEX-HANDOFF-05.md) ve [3B maliyet tahminleri](FORGE-04.md) tarihsel bağlamdır.

## Teslim sırası

| Dilim | Kapsam | Çıkış kanıtı |
|---|---|---|
| A · Çalışır temel | 00–06, 20 ve 26'nın ilk kontrolleri | Menüden yeni oyun, doğru C ekranı, yürüyüş, kayıt ve tekrar giriş |
| B · İlk anlamlı ilişki | 07–13, 21, 23 | İki profilde farklı geçmiş, tanığın anısı, NPC aktarımı, DM sorusu ve gerçek beceri denemesi |
| C · Tam macera | 14–19, 20, 25 | Normal girdilerle iki son, geri dönüş, aynı kaydı tekrar açma |
| D · AI ve donanım | 21–24 | Aynı maceranın yerel ve uzak sürümleri, kimlikli görseller, kesinti testi |
| E · Ücretli sürüm kararı | 26–27 | Performans, beş bağımsız oyuncu, haklar tablosu, temiz dağıtım |

İlk 14 gün ve yaklaşık 98 saat iç test hedefidir. 15–21. gün uzaktan metin ve görseller, 22–28. gün optimizasyon ve dış test tahminidir. Bu sıralama mevcut taslaklara göre yeniden ölçülecek. Gerçek AI, kişisel dünya, görseller ve baştan sona oynanış oluşmadan ücretli çıkış yapılmaz. Zaman daralırsa ek içerik, ses çeşitliliği ve büyük dünyaya yeni özellikler ertelenir.

## Modül dizini

| Belge | Sahip olduğu iş | Önkoşul numaraları |
|---|---|---|
| [FRP-00](00-integration.md) | Çalışma ağacını kurtarma ve derleme | — |
| [FRP-01](01-runtime.md) | Motor, durum sahipliği, zaman ve deterministik zar | 00 |
| [FRP-02](02-boot-menu.md) | Açılış, menü, mod seçimi ve sahne yaşam döngüsü | 00, 01 |
| [FRP-03](03-character.md) | Karakter yaratımı, kişilik, beceriler ve karakter kâğıdı | 01, 02 |
| [FRP-04](04-worldgen.md) | Kişisel dünya, coğrafya, tarih ve başlangıç üretimi | 01, 03 |
| [FRP-05](05-town.md) | Kasaba, fiziksel yerleşim ve görsel yön | 04 |
| [FRP-06](06-input.md) | FPS hareketi, kamera, hedefleme ve erişilebilirlik | 02, 05 |
| [FRP-07](07-living.md) | Yaşayan kasaba, ihtiyaçlar, işler ve zaman çizelgeleri | 01, 04, 05 |
| [FRP-08](08-economy.md) | Tarımdan pazara, üretim, ticaret ve koloni görünümü | 07 |
| [FRP-09](09-npc.md) | NPC kimliği, kişisel hafıza ve konuşma | 03, 04, 06, 07 |
| [FRP-10](10-society.md) | NPC etkileşimi, tanıklık, söylenti, suç ve DM başvurusu | 07, 09 |
| [FRP-11](11-dm.md) | DM anlatıcısı, sorular ve son çare | 01, 09, 10 |
| [FRP-12](12-actions.md) | Serbest eylemler, beceri kontrolleri ve doğrulama | 01, 03, 11 |
| [FRP-13](13-companions.md) | Yoldaşlık ve ortak yolculuk | 06, 09, 12 |
| [FRP-14](14-story.md) | The Missing, kişisel hikâye ve sonuçlar | 04, 09, 11, 13 |
| [FRP-15](15-travel.md) | Harita, yolculuk, günlük ve hedef takibi | 04, 06, 14 |
| [FRP-16](16-dungeon.md) | Mahzen, çevre etkileşimi, anahtar ve Warden | 05, 06, 14, 15 |
| [FRP-17](17-combat.md) | Birinci şahıs savaş, yaratıklar, ölüm ve gelişim | 01, 03, 06, 16 |
| [FRP-18](18-magic.md) | Büyü, mana, etkiler ve savunma | 01, 03, 17 |
| [FRP-19](19-inventory.md) | Çanta, ekipman, tüketilebilir eşyalar ve ganimet | 01, 03, 06 |
| [FRP-20](20-save.md) | Kalıcı kayıt, eski sürüm ve sahne tutarlılığı | 01, 03, 04 |
| [FRP-21](21-ai-runtime.md) | Yerel model, yönlendirme ve üretim kuyruğu | 01, 02 |
| [FRP-22](22-openrouter.md) | İsteğe bağlı OpenRouter metin ve görsel hizmeti | 02, 21 |
| [FRP-23](23-art.md) | Üretken sanat, portreler ve görsel süreklilik | 03, 04, 21, 22 |
| [FRP-24](24-audio.md) | Ses dünyası, müzik, NPC konuşması ve erişilebilirlik | 09, 11, 17, 21 |
| [FRP-25](25-ui.md) | HUD, ekranlar, seçenekler ve oyuncu yönlendirmesi | 02, 06, 14, 19, 20 |
| [FRP-26](26-quality.md) | Test otomasyonu, performans ve oyuncu kabulü | 00, 01 |
| [FRP-27](27-release.md) | Paketler, lisanslar ve itch.io yayın hazırlığı | 20, 21, 22, 23, 24, 25, 26 |
| [FRP-28](28-actor-grounding.md) | Eve varan ve yatağında uyuyan kasabalılar | 05, 07 |
| [FRP-29](29-dialogue-and-oath.md) | Konuşma sürekliliği ve bilgenin yemini | 09, 11, 14 |
| [FRP-30](30-overland-journey.md) | Gerçek ölçekli yolculuk, yol üstünde durma ve gemiler | 01, 04, 15, 20, 26 |
| [FRP-31](31-playtest.md) | Oyuncu gözünden regresyon ve yolculuk kabulü | 26, 28, 29, 30 |
| [FRP-32](32-houses-and-figures.md) | İçeri girilebilen evler ve tutarlı figürler | 05, 06, 23, 25, 28, 31 |
| [FRP-33](33-interactions.md) | Dünyaya dokunmak ve sonuçlarını yaşamak | 09, 10, 11, 12, 19, 20, 29, 32 |
| [FRP-34](34-goods-and-animals.md) | Görünen mal, yerel dükkân ve hayvanlar | 07, 08, 19, 20, 33 |
| [FRP-35](35-settlements.md) | Tarihinden büyüyen yerleşimler | 04, 07, 08, 20, 30, 34 |
| [FRP-36](36-road-meetings.md) | Yol üstünde dur, tanış, ticaret yap veya savaş | 13, 15, 30, 33, 34 |
| [FRP-37](37-proof-and-runtime.md) | Görüntü, oyun kuralları ve bellek güvenliği | 21, 23, 26, 31, 32, 33, 34, 35, 36 |
| [FRP-38](38-reachable-quest.md) | Bitirilebilir büyük dünya ve güvenilir görev yönü | 14, 15, 20, 30, 35 |
| [FRP-39](39-item-identity.md) | Alınan eşya kaybolmasın | 19, 20, 33, 34, 36 |
| [FRP-40](40-watch-and-dm.md) | Fener, nöbet ve DM'in doğru anlatımı | 11, 14, 29, 39 |
| [FRP-41](41-land-and-night.md) | Su, ağaçlar, gece ve kasaba hayatı | 32, 35, 38, 40 |
| [FRP-42](42-forge-animal.md) | Forge kaplamalı gerçek 3B keçi deneyi | 21, 23, 34, 37 |
| [FRP-43](43-geometry-providers.md) | İsteğe bağlı 3B üreticiler ve model paketleri | 21, 22, 27, 42 |
| [FRP-44](44-voice-and-hearing.md) | Forge sesleri, konuşan kişiler ve dünyada duyulan oyuncu | 09, 11, 21, 25, 40 |
| [FRP-45](45-release-proof.md) | Dördüncü tur kabul ve birleşim kararı | 37, 38, 39, 40, 41, 42, 43, 44 |
| [FRP-46](46-safe-save-ownership.md) | Kayıt, yedek ve doğru dünyaya dönüş | 20, 35, 38, 39 |
| [FRP-47](47-living-work.md) | Kasabanın ihtiyacından doğan ücretli işler | 07, 08, 19, 34, 38, 39, 46 |
| [FRP-48](48-warden-finale.md) | Büyük dünyanın son Warden karşılaşması | 14, 16, 17, 38, 40, 46, 47 |
| [FRP-49](49-first-reaction.md) | Ev sahibinin ilk tepkisi ve geride kalan izler | 10, 33, 44, 46 |
| [FRP-50](50-people-in-motion.md) | Kişiler, eşyalar ve Forge görünümü | 23, 28, 32, 42, 43 |
| [FRP-51](51-monster-attacks.md) | Görünce anlaşılabilen canavar saldırıları | 16, 17, 42, 48, 50 |
| [FRP-52](52-input-and-chronicle.md) | Klavye, dünya tarihi ve kesintisiz konuşma | 02, 03, 04, 06, 25, 44, 46 |
| [FRP-53](53-proof-and-performance.md) | Kanıt, kalabalık ve birleşim kararı | 37, 45, 46, 47, 48, 49, 50, 51, 52 |

Önkoşullar ilgili sözleşmenin mevcut olmasını belirtir. Bir ekranı test etmek için bütün sağlayıcıların bitmesini bekleme. Test çiftleriyle izole sonuç al, sonra birleşik kabulü ayrıca kanıtla.

## Eski sistem atlası ile karşılıklar

| Atlas başlığı | FRP belgesi |
|---|---|
| 01 zaman, 19 adaptörler | 00, 01, CONTRACTS |
| 02 ihtiyaçlar, 03 program ve hareket | 05, 06, 07 |
| 04 suç, 07 tarih ve söylenti | 04, 09, 10, 13 |
| 05 ekonomi, 06 bitki ve hasat | 08, 19 |
| 08 görevler, 09 büyü ve savaş | 12, 14–18 |
| 10 kayıtlar, 11 üretim ve harita | 03, 04, 15, 20 |
| 12 sahne, 13 aktör görünümleri | 05, 06, 23 |
| 14 diyalog, 15 model çalışma zamanı | 09–12, 21, 22 |
| 16 konuşma, 17 görsel üretim | 23, 24 |
| 18 kullanıcı arayüzü, 20 kanıt araçları | 02, 25, 26 |

[Önceki atlas](../atlas/INDEX.md) ve [kurtarma durumu](../recovery/CURRENT_STATE.md) tarihsel başvuru içindir. Güncel çalışma ağacını yeniden incele.

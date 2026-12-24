# FRP-17 · Birinci şahıs savaş, yaratıklar, ölüm ve gelişim

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-03, FRP-06, FRP-16  
Kodda başlangıç noktaları · CombatActionResolver, CombatHitRollService, RealtimeCombatActionScheduler, WorldBestiaryCatalog, DomainSimulationAdapter.Combat.*, WorldEncounter, DeathView, LevelUpView

## Deneyim

Darbeyi kime, ne zaman ve neden vurduğum anlaşılmalı. Savaş kararı oyuncunun nişanına, mesafeye, karaktere ve mevcut zarlara dayanır. DM yalnız önemli anı aktarır.

## Savaş sırası

1. Girdi anında oyuncu odağı, hedef görünürlüğü, düşmanlık, menzil, enerji ve bekleme koşullarını doğrula. Yakındaki rastgele sivili kameranın önündeki düşman yerine seçme. Sivil saldırısı bilinçli ve suç sistemiyle bağlantılı olmalı.
2. Hazırlık → etki anı → toparlanma akışında etki anında menzili yeniden doğrula. Mevcut isabet, kaçınma, zırh, vücut bölgesi ve silah bonuslarını tek çözümleyicide kullan. Arayüzden ikinci hasar uygulanmaz.
3. Hasar, ıskalama, blok, koruma ve yetersiz menzil farklı görsel, yazılı ve sesli geri bildirim alır. Yakındaki düşman adı ve canı gerçek ActorId üzerinden izlenir. Ölen hedef kilidi bırakılır.
4. Yaratık tipi mahzen atmosferine uyar. Warden belirgin hazırlık, korunma veya geri çekilme fırsatı ve toparlanma penceresi sunar. İlk sürüm için hedef hazırlıklı oyuncuya 45–120 saniyelik karşılaşma. Bu bir ayar hedefidir, mevcut performans iddiası değildir.
5. Normal saldırı, büyü ve yoldaş son vuruşu aynı ölüm işleminden geçer. Ceset veya yenilgi görünümü, ganimet, XP, görev ve ses yalnız bir kez yayınlanır. Yeminle çözüm öldürme başarısı vermez.
6. Ölümde girişler kapatılır. Kayıt veya mevcut bedelli geri dönüş seçeneği gösterilir. Ceza ve geçen saat uygulanmadan önce açıklanır. Yeniden doğuşta eski mahzen düşmanı kasabadan vuramaz.
7. Seviye artışında kazanılan XP, eşik, seçilen gelişim ve yeni efektif değerler kayıtla korunur. Karakterin ilk zarları değişmez.

## Kabul

- FIGHT-01 · Boşa saldır, menzile gir, hareketli düşmana vur, kapı arkasına çık. Aynı saldırı iki isabet üretemez.
- FIGHT-02 · En az iki sınıfla, gerçek tuşlar ve fareyle Warden'ı yen. Doğrudan HP düzenleme ve otomatik son vuruş kullanılmaz. Süre, isabet ve kaynak kaydı alınır.
- FIGHT-03 · Öl, dön, seviye kazan, kaydet, tekrar aç. Ceza, XP ve ödül bir kez. Son vuruşu yoldaş yaptığında da görev ilerler.

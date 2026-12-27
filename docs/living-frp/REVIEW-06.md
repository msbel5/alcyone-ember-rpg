# Ember · Altıncı devir incelemesi

[Claude'a görev](CLAUDE-HANDOFF.md) · [Altıncı devir](CODEX-HANDOFF-06.md) · [Teslim raporu](TESLIM-27-ARALIK-2.md) · [Kabul](53-proof-and-performance.md)

27–28 Aralık 2026. İncelenen dal frp-32-37, kod 74825910. Yerel main cead5c29 bu dalın 64 commit gerisinde ve doğrudan atası. Teknik olarak ileri sarma mümkün. **Kayıt yedekleri kaybolabildiği için birleştirme bekliyor.** Bu teslim yalnız inceleme ve gereksinimleri içerir. Push, yayın, PR 218, model satın alma, kullanıcı kayıtları ve eski oyuncu derlemeleri bu çalışmanın dışında.

## Öncelikler

| Önem | Kanıt | İş |
|---|---|---|
| P0 · Doğrulandı | Kayıt silince oyuncunun kendi yedekleri de siliniyor. Geçersizleşen meta, v5 kurtarma dosyasına v6 yazılmasına yol açabiliyor | [FRP-46](46-safe-save-ownership.md) |
| P1 · Kod riski | Bulunamayan av hedefi ölü sayılıyor. Erken ölen Warden yeniden kurulurken yanındaki canlılar da kaldırılabiliyor. İş veren olarak başka bir kişi kayda geçebiliyor | [FRP-47](47-living-work.md) |
| P1 · Aralıklı | Konuşmacı ortadan kalkınca konuşma veya kuyruk bir kez etkin kaldı. Aynı test tek başına ve grup tekrarında geçti | [FRP-52](52-input-and-chronicle.md) UI6-05 |
| Tasarım | Büyük finalde savaş ve önceki seçimlere bağlı bedelli çözüm. Evde ilk tepki ve oyuncu gittikten sonra bulunan izler | [FRP-48](48-warden-finale.md) ve [49](49-first-reaction.md) |
| Görünüm | Destekli cihazlarda tüm kişiler varsayılan 3B, hafif kip korunacak. Düşmanların hazırlık ve temas hareketleri türe özgü olacak | [FRP-50](50-people-in-motion.md) ve [51](51-monster-attacks.md) |

## Kayıt güvenliği için bağımsız deney

Doğrudan bu daldaki FileSaveRepository ve SaveSlot kaynaklarını kullanan ayrı .NET 8 programı yalnız geçici dizindeki sentetik veriyi işledi. Oyun menüsünde bir kullanıcı kaydı silinmedi. Tekrar adımları [FRP-46](46-safe-save-ownership.md) içinde.

| Durum | Gerçek sonuç |
|---|---|
| Auto silindi | auto.json.bak, auto.json.keep ve auto.json.v5.personal kayboldu. Kontrol dosyası auto.json2.bak kaldı |
| Auto yokken silme | Delete false döndü, sonradan koyduğum auto.json.bak yine silindi |
| v5 → v6 | İlk sürüm kopyasında beklenen v5 vardı |
| Önceki meta dosyasını geri koyup ikinci v6'yı yazma | .v5 içinde v6 vardı. Eksik meta güncellemesi sentetik olarak oluşturuldu, elektrik kesintisi yaşanmadı |

FileSaveRepository.cs 100–108 ve 217–226 silmede artık dosya adı ve noktadan sonraki her şeyi kapsıyor. main dalında aynı yol .corrupt önekiyle sınırlıydı. Satır 58–65 ve 201–204 sürümü belirlerken meta bilgisine güveniyor. Eski meta ile yeniden yayınlama ilk yedeği değiştirebiliyor. Bu koşullar mevcut yuvayı normal yükleme testlerinin dışında.

## Kendi oyun ve test sonuçlarım

- Yeni Windows x64 test ürünü Builds/CodexR6, ember-crpg-codex-r6. Görüntülü Unity oyuncusu, 1280×720, RTX 3070, 30 FPS hedefi. Oyun içi sanal giriş, sentetik mikrofon, yerel konuşma üretimi ve tanıma. Metin modeli ve resim Forge kapalı. Gerçek mikrofon, Windows sistem sesleri, masaüstü klavyesi/fare ve GPU görsel üretimi denenmedi.
- İlk Windows koşusu 12/12, ikincisi 4/4. Üç rota tekrarlandı, **13 benzersiz rota**. Menü ve 11 adım, büyük dünya tarihini geçme, kapalı mikrofon ve yazı, X ile konuşma ve susturma, kişi aralığı, örümcek ve hayalet, iki mum, üç nöbet yolu, NPC yazılı sorusu, hızlı kayıt/yükleme ve yazılı yemin sonu.
- Yeminli diplomat beşinci gün 51/56 can ve 365 altınla döndü. Kardeşten alınan fener elde yandı. Üç gece için 108 altın ödendi. Ana menüden yükleyince 257 altın ve kapanmış borç geri geldi. Ayrı rota devriyeyi, hızlı nöbeti ve ödemeyi aynı oyunda denedi.
- İlk gizli pencerenin başlangıç kareleri siyah çıktı. Bunları görüntü kanıtı saymadım. Pencereyi odağı almadan çizdirdim. Örümcek hareketi, dinleme ekranı ve elde feneri görüntülerden doğruladım. İkinci çalışmada tekrarlanan D3D11 PresentFrame uyarıları var. Performans veya kusursuz görüntü onayı verilmedi.
- Unity EditMode **104/104**. Suç 23, eşya 9, erişilebilirlik 5, kişi aralığı 2, büyük hikâye 6, nöbet 25, ücretli iş 4, dosya ve yuva 12, gövde 17, profil 1. Büyük dünyayı bu turda baştan sona masaüstü oyuncusunda oynamadım. Zorunlu erişim ve Warden akışını testler denetledi.
- Unity PlayMode ilk grup **3/4**. Model listesi, X dinleme ve oyuncu konuşurken susma geçti. SoundTests.AVoice_EndsWithTheTalk_WithTheDanger_AndWithTheScene “somebody speaks on after they were gone” ile düştü. Aynı test tek başına **1/1**, aynı grup yeniden **4/4**. SpeechPlaybackHost.Speaking bir kuyruk veya oynatma bildirdi. Gerçekten ses duyulduğunu tek başına kanıtlamıyor. İlk koşuda Windows oyuncusu da çalışıyordu. Nedeni belirlenmedi.

## Ek kod incelemesi ve sınırlar

- DomainSimulationAdapter.WorldQuests.TryTurnInGeneratedQuest 115–130, hedef kayıtta bulunamazsa ödemeye devam ediyor. MainQuest.RaiseTheWarden 68–81 son zindandaki tüm ilgili kimlikleri çıkarıyor. Aynı koşulların doğal bir teklif ve erişilebilir hedefte birleştiğini oyuncuda göstermedim. Öncelik kalıcı kural testi. WorldQuestGenerator 53–58 ile HandleContractWork 75–83 aynı veren kimliğini kullanmıyor.
- Sıcak yükleme için DomainSimulationAdapter.Save 51–54 profil ve sayı karşılaştırması, X için MicButton 62–81 imleçten karakter çıkarma kodu incelenecek. Bu iki uç durum henüz doğrulanmadı.
- Önceki teslimin yerel sonuç dosyalarında EditMode 2885 geçti, 10 atlandı, 2 sonuçsuz. PlayMode 193 geçti, 34 atlandı, model listesi bir kez düştü. Ayrı model grubu 8/8. .NET 2135/2140 çalıştırıldı ve çalıştırılanlar geçti. Windows klasörlerinde 65 + 59 + 35 başarılı rota var. Bunlar Claude'un sonuçları. Bu turda tüm takımlar tekrar koşulmadı.
- Yerel kanıtlar Logs/CodexR6Audit, Logs/c6build.log, Logs/c6play, Logs/c6seen, Logs/c6edit.xml, Logs/c6scene.xml, Logs/c6isolated.xml ve Logs/c6recheck.xml. Kişisel yollar ve ham görüntüler commit dışı. Geçici dosyalar olmadan yeniden üretmek için [kabul](53-proof-and-performance.md) ve ilgili PRD'lerdeki adımları kullan.

# FRP-07 · Yaşayan kasaba, ihtiyaçlar, işler ve zaman çizelgeleri

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-04, FRP-05  
Kodda başlangıç noktaları · ScheduleSystem, NeedsSystem, NeedConsumptionSystem, NeedRecoverySystem, JobAssignmentSystem, FoodPileCache, AmbientLifeSystem, Movement

## Oyun deneyimi

Oyuncu kimseyle konuşmasa da hancı işine gider, çiftçi yiyecek üretir, muhafız devriye gezer. Bir kişinin gününü etkileyen bir olay diğerlerinin davranışına yansır. Dünyanın yaşamı metin modeli olmadan da sürer.

## Günlük döngü

1. Mevcut tick düzeni içinde ihtiyaç → amaç → uygun iş veya rezervasyon → erişilebilir rota → varış → tüketim/üretim → hafıza sırasını koru. Süreleri mevcut oyun zamanı yapılandırmasından al.
2. Her NPC için ev, meslek, çalışma noktası, dinlenme, yemek ve boş vakit hedefleri bağlanır. Kritik ihtiyaçlar programı geçici olarak kesebilir. İki kişi son öğünü aynı anda rezerve edemez.
3. Oyuncu konuşurken muhatap güvenli yerde kısa süre bekler. Pencere kapanınca sıradaki işe döner. Tehlike ve ölüm konuşmayı geçersiz kılar. Yoldaşın öncelikleri iş döngüsüne göre açıkça belirlenir.
4. Erişilemez iş için sınırlı yeniden deneme, sonra alternatif nokta. Hayalet üretim yapma. Başarısızlık rezervasyonları bırakır. Sıkışan görevli ve bozuk rotayı kimlik ve hedefle teşhis edilebilir kıl.
5. Sürekli LLM çağrısı yapma. Yakındaki anlamlı değişim etkileşim veya haber olayı doğurur. Uzak ve sessiz saatler aynı simülasyon kurallarıyla ilerler. Kayıt yükleme yarım kalmış işi devam ettirir veya tekrarsız iade eder.

## Kabul

- LIFE-01 · Küçük dünya bir gün gözlenir. En az bir gerçek yemek, çalışma, yer değiştirme ve uyku kaydı aynı NPC'nin konumu ve kaynaklarıyla tutarlı.
- LIFE-02 · Son öğüne iki talip, bloke kapı, iş sırasında konuşma, seyahatte zaman ilerlemesi. Kaynaklar negatif olmaz, iki kez tüketilmez.
- LIFE-03 · Oyuncu üç gün dışarıda kalır. Kasaba donmaz. Hikâye için gerekli kişilere ulaşılamıyorsa fiziksel bir alternatif kaynak gösterilir. Yaşayan NPC arka planda nedensizce yeniden doğmaz.

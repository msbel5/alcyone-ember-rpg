# FRP-10 · NPC etkileşimi, tanıklık, söylenti, suç ve DM başvurusu

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-07, FRP-09  
Kodda başlangıç noktaları · NpcExchangeService, CascadeSystems, RumorMillSystem, GuardInteractionService, DmAgentEscalationService, NpcAgentToolSurface

## Hedef senaryo

Bir kavganın tanığı olayı pazarda anlatır. Haberi duyan muhafız olayın kaynağını sorgular. Meydanda bulunmayan bir kişi bu konuşma gerçekleşmeden suçlunun adını bilemez. Oyuncu orada olmasa bile aktarım mümkündür.

## Olay ve bilgi akışı

1. Olgu, doğrudan gözlem, aktarılan iddia ve yorum ayrıdır. Kaynak olay, gören, dinleyen, zaman, yer ve aktarım zinciri kaydedilir. Kimliği çıkarılamayan fail “unknown” kalır. Gizli geçiş başarıyla tamamlanmışsa muhafızın tanıklığı oluşmaz.
2. Var olan sosyal kadansta aynı erişilebilir çevrede, uygun durumda iki canlı aktör seçilir. Öncelik yeni ve önemli bilgiye, ardından ortak işe veya ilişkiye verilir. Uyuyan, karşılıklı ulaşamayan, dövüşen veya zaten meşgul aktörler seçilmez.
3. İlgili aktör bilgiyi paylaşabilir, saklayabilir, itiraz edebilir veya yardım isteyebilir. Tavır bağlılıktan ve amaçtan türetilir. Aynı haber A → B → A şeklinde sınırsız dolaşmaz. Aktarım ilk kaynağı daha kesin bilgiye dönüştürmez.
4. Oyuncu yakınsa en fazla kısa bir karşılıklı konuşma üret. Uzakta simülasyon kayıtları yeterli. Konuşma metni eylemi kendiliğinden gerçekleştirmez. Gözlem ve söylenti kayıtları kaydet/yükle ile korunur.
5. Suç → tanık → rapor → doğrulama → muhafız tepkisi → olası ceza akışında tek olay bir kez değerlendirilir. Duyum tek başına mahkûmiyet değildir. Oyuncu yardım veya telafiyle sonucunu gözleyebilir.
6. İki çelişkili bilgi veya desteklenmeyen NPC niyeti için sınırlı DM başvurusu yap. Gönderenin bilebileceği olgular ve mevcut seçenekler verilir. DM açıklama, izinli öneri veya pas döner. Aynı istekte ikinci DM zinciri ve NPC'ye gizli gerçek aktarımı yasak.

## Kabul

- SOC-01 · A tanık, B sonradan öğrenen, C ilgisiz. Önce ve sonra üç hafızayı ve diyalogları karşılaştır. Yüklemede aynı zincir korunur.
- SOC-02 · Aynı rapor on kez işlenince bir suç ve tek ceza. Tanıksız başarılı gizlilikte sıfır rapor.
- SOC-03 · İki NPC oyuncu komutu olmadan haber aktarır. Anlaşmazlık bir DM isteği doğurur. Model kapalı veya cevapsızken de işlerine dönerler.

# FRP-14 · The Missing, kişisel hikâye ve sonuçlar

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-04, FRP-09, FRP-11, FRP-13  
Kodda başlangıç noktaları · MainQuestState, DomainSimulationAdapter.PersonalStory, MainQuest, QuestGuidance, Journal, RuntimeMainQuestFinale

## Dramatik hedef

İlk beş dakikada oyuncu kimin kaybolduğunu, neden önemsediğini ve kiminle konuşabileceğini bilir. Hikâye aynı fiziksel kasabada farklı karakterlerle farklı ilişkilere ve çözümlere sahiptir. Aşağıdaki macera ilk çalışır çekirdektir. Başarı için NPC'lerin oyuncu kararlarına görünür tepkileri gerekir.

## Oyun başına gerçekler

Dünya ve profil üzerinden kayıp kişinin kalıcı kimliği, oyuncuyla bağı, iki yol arkadaşı, son tanık, ilgili çıkar grubu, borç veya yemin ve bilgenin bildiği ipucu seçilir. Hancı veya muhafızın oyuncuyu tanıması somut bir geçmişe dayanır. AI bu sınırlı kadroya uygun gerekçe, replik, belge ve atmosfer önerir. Kabulden önce aktörler var mı, bilgi kime açık, ipucu ulaşılabilir mi, iki çözüm de mümkün mü kontrol edilir. Kabul edilen olgu sonradan model değişti diye değişmez.

## Aşamalar

| Durum | Oyuncunun yapabildiği | İlerleme koşulu |
|---|---|---|
| 1 · Kayıp | Tanığa sor, yardım iste, doğrudan araştır | İlk odadaki sandıktan bakır yazıt tek kez alınır |
| 2 · Yazıt | M ile dön, bilgeye E ile göster | Aynı dünyadaki gerçek bilge yazıtı okur |
| 3 · Karar | Anahtar ve çatışma ya da öğrendiğin yemin | Doğru mahzende Warden düşer veya mühürlü kapıda söz tutulur |
| 4 · Kurtuluş | Kasabaya geri dön | Ev yerleşimine ilk geçerli varışta sonuç uygulanır |
| Dönüş | Kurtarılanların ve tanıkların tepkilerini gör | Enter ile devam, kayıt ve yeniden ziyaret açık |

- Tanık konuşması isteğe bağlı. Tanığın haberi veya ilgili muhafız geçiş bilgisi bilgeyle yemin seçeneğini açar. Oyuncu yükümlülüğü açıkça kabul eder. Sadece konuşmak karşılaşmayı bitirmez.
- Savaşta Warden yenilince tutsaklar kurtulur. Kasaba 35 altın dönüş ödülünü bir kez öder. Yemin yolunda öldürme ödülü yok. Gece nöbeti kayda geçen bir görev ve akşam NPC tepkisi yaratır. Ölü muhafızı sahneye getirerek çözümü zorlamaz.
- Dönüş sonucu şehirde bir kamu olayı ve ilgili kişilerde ayrı anılar üretir. Sadece tanıklar özel ayrıntıları bilir. Boş masaya geri dönen insanlar, yeni görev çizelgesi veya nöbet değişimi gibi en az bir görsel ve bir mekanik değişiklik gerekir.
- DM gerçekleşen kararlardan kısa kapanış üretir. Oluşturulan kapanış başarısızsa doğrulanmış metin gösterilir. Görüşmeyi kapatma, aynı kasabaya tekrar seyahat ve tekrar yükleme ikinci ödül veya jenerik oluşturmaz.
- Büyük dünyanın çoklu yazıt kuralı korunur. E ile bilgeye danışma her iki modda da gerçek oyuncu yoludur.

## Kabul

- STORY-01 · Aynı karakterle başlangıç kaydından iki rota. Her bölümde kayıt ve yeniden yükleme. Sonuç, altın, hayatta kalanlar ve sosyal tepki farklı, ilerleme kilitlenmiyor.
- STORY-02 · Tanığı atla, çanta dolu gelsin, bilge partiye katılsın veya ölmeden önce yazıt kaybolsun. Kritik bilgi yeniden erişilebilir, para veya eşya çoğaltılamaz.
- STORY-03 · Başka seed ve kişilikte kayıp ilişkisi, tanık nedeni, bir ipucu ve kapanış değişir. Önceden sabitlenmiş iki metin tek başına AI hikâye kabulü değildir.

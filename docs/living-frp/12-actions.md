# FRP-12 · Serbest eylemler, beceri kontrolleri ve doğrulama

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-01, FRP-03, FRP-11  
Kodda başlangıç noktaları · PlayerActionRules, DomainSimulationAdapter.TryPlayerAction, ToolRegistry, ToolCallValidator, CompanionService

## Amaç

Oyuncu bir çözümü kendi cümlesiyle önerebilir. İlk sürümün yapabildikleri açıkça görülebilir olmalı. Sadece kelime eşleşmesiyle ücret kesme veya oyuncunun adına geri alınamaz karar verme.

## Çözüm sırası

1. Açık eylem beyanını bilgi sorusu, olumsuz ifade, alıntı ve varsayımdan ayır. R üzerinden hedef verilmemişse yalnız tek geçerli aday varsa onu göster. E konuşmasında öncelik aktif ActorId. Çelişen isim, birden çok aday veya hedef yoksa açıklama iste.
2. Bilinen eylemleri doğrudan mevcut kurallara ilet. “I hire the drunk at the inn to start a fight while I slip past the guard” gibi bileşik istekte DM ilk izinli adımı önerir. Bedeli, hedefi ve riski açıkça göster. Kabulden önce mekanik sonuç yok. İkinci adım yeni duruma göre yeniden değerlendirilir.
3. İzinli araç, erişim, aktör, kaynak, risk ve daha önceki girişimi doğrula. Hedef değişmiş veya ölmüşse dur. Yalnızca hareketin başarısı belirsizse mevcut zar mekanizmasına git. İstek metni, model sağlayıcı ve kare numarası girişim kimliği olamaz.
4. Sonuç, kullanılan özellik, beceri, zar, eşik ve değişen değeri göster. Koşulları aynı olan girişimde kayıtlı sonucu döndür. Başarısız denemeden sonra hangi gerçek değişikliğin yeni fırsat doğuracağını belirt.

| Niyet | Önkoşul | Başarı | Başarısızlık |
|---|---|---|---|
| Yoldaşlığa ikna | Yakın, uygun kişi, boş yer | Bir kez partiye katılır | Ret ve anı |
| Para karşılığı dikkat dağıtma | Yakında sivil ve muhafız, açık 5 altın onayı | 5 altın gider, ilgili geçiş açılır | Kabul yoksa ödeme yok |
| Blöf | Yanında muhafız ve çözümlenmemiş geçiş | Sözlü izin | Şüphe, gizli geçiş kazanılmaz |
| Gizlice geçme | İzlenen geçit | O geçit aşılır | Fark edilme işlenir |
| İlk yardım | Yaralı, yaşayan hedef | En çok 8 can, maksimumu aşmaz | Can artmaz |

Geçiş yetkisini ilgili kapı ve hikâye durumu ile sınırla. Eski global GuardDoorAccessGranted bayrağı bütün dünyadaki kilitleri açmamalı. Blöf ile anlaşmayı tamamlamak veya başka kapıyı açmak kendiliğinden gerçekleşmez.

## Kabul

- ACT-01 · Üç farklı niyetin her biri için İngilizce iki doğal ifade, bir soru ve bir olumsuz ifade. E ve R eşdeğer sonuç verir.
- ACT-02 · 4 altın, 5 altın ve belirtilmemiş miktar. Eksik veya onaysız durumda sıfır zar ve harcama. Çift tıklamada tek ödeme.
- ACT-03 · Kayıt, yükleme, farklı ifade, AI zaman aşımı ve oyuncu hedef değiştirme. Yeni koşul oluşmadan aynı kontrol tekrarlanmaz.

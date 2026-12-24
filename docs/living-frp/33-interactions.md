# FRP-33 · Dünyaya dokunmak ve sonuçlarını yaşamak

[İnceleme](REVIEW-03.md) · [Uygulama](ENGINEERING-03.md) · [FRP-12](12-actions.md) · [FRP-32](32-houses-and-figures.md) · OWN-12, OWN-16

## Oyuncunun yapabilecekleri

Bir yabancının kapısını çalabilir, cevap gelmezse izin arayabilir, kilidi zorlayabilir veya pencereye gidebilir. Evdeki sandığı açar, içinden bir parça ekmek alır, bırakır veya çantasına koyar. Biri görürse ne gördüğünü hatırlar. Kimse görmezse ev sahibi eksikliği fark edebilir. Oyuncunun adını kendiliğinden bilemez.

## 33A · E ile serbest metin aynı karara ulaşır

- Mevcut etkileşim ışını ve seçim ekranını genişlet. Görüş alanındaki en uygun tek hedef, adı, yapılabilir birincil fiili ve kısa engel nedeni varsa görünür. Yakın iki nesne arasında kullanıcı seçim yapabilir. Duvar ötesi, başka kat, ekrandan kalkmış hedef, görünmeyen içerik ve başka sahnenin kimliği reddedilir. Hedef adları oyuncunun bildiği kelimelerden oluşur.
- Bir eylem için oyuncu veya NPC, gözlenen hedef, fiil, gerekirse araç, miktar, hedef kap ve onay durumu taşınır. Yetki ve gerçek değerler modelden alınmaz. Model yalnız izinli eylem ve görünür aday önerebilir. Kural katmanı menzil, sahiplik, hedef durumu, bedel ve eşya varlığını işlem anında tekrar denetler.
- Soru açıklama alır. Olumsuz, varsayımsal veya başkasının sözünü aktaran cümle eylem değildir. “I knock, then force the door” aynı anda iki etki oluşturmaz. Önce ilk adımı öner ve devamını yeniden sor. “I accept the trade” ve “I confirm the names are wrong” açık yemin teklifini kabul etmez. “Do you sell copper pans?” veya “I am missing a ring” de kervan ve bakır levha görevini ilerletmez. Doğru görev konusunu olumlu örneklerle koru.
- İzin, açık rıza veya geçerli anahtar varken gereksiz zar yok. Riskli eylemde önce başkasına ait olduğunu ve olası suçu göster. Olumlu onaydan sonra mevcut karakter, koşul ve zar fonksiyonunu kullan. Aynı girişin farklı söylenişi ve kaydı açma yeni zar vermez. Aynı aktör, hedef, niyet ve ilgili koşulların sürümünü kullan. Geçerli yeni araç veya gerçekten değişen bir koşul varsa yeni deneme gerekçesi görülebilir.
- DM sonucu ve varsa neden yapılamadığını anlatır. Kuralı olmayan bir eyleme yapılmış gibi cevap vermez. Bilinen seçeneklerden en yakınını sunabilir. Mekanik kararı model beklerken geciktirme. Sonradan dönen yanıt eski hedefi değiştiremez.

## 33B · Durum ve sınırlar

| Hedef | Asgari davranış | Kalıcı sonuç |
|---|---|---|
| Ev kapısı | Çal, aç, kapat, anahtar kullan, kilit açmayı dene, zorla | Açıklık, kilit, hasar, izin, onarım ve gürültü kaydı |
| Pencere | Bak, aç, kapat, kır | Kanat, cam, gürültü, görüş ve tehlike. Küçük açıklık geçit sayılmaz |
| Ev sandığı | İncele, aç, kapat, bir veya birkaç parça al/koy | İçerik, mülkiyet, kilit. Görev sandığına kendi kuralı uygulanır |
| Masa, tezgâh, zemin | Bak, al, bırak, taşı, uygun yüzeye koy | Konum ve aynı eşya kimliği, taşınan miktar ve yük sınırı |
| Sandalye, bank, yatak | Otur, kalk, uyu, uyan | Kullanıcı kimliği, izin, süre, dinlenme. Dolu veya tehlikeli yer reddedilir |
| Kuyu | Bak, iç | Güvenli su koşulu, gerçek ihtiyaç kaydına etki ve tekrar sınırı |

Önce kapı, kapalı pencere ve izinsiz sandık ile küçük bir tam tur teslim et. Sonra kalan satırları ekle. Yeni etkileşimler NPC konuşması, yoldaş, mahzen tuzağı, merdiven, savaş ve mühür komutlarını örtemez. Hedef değiştiğinde eski onay iptal edilir.

## 33C · Sahiplik, hareket ve tanıklık

Her nesnenin kayıtta değişmeyen bir kimliği, sahibi, bulunduğu tek yer ve uygulanabilir durumu vardır. Eşyanın sahibi ile taşıyan ayrı olabilir. Bir eşya aynı anda zeminde ve çantada bulunmaz. Alt kap üst kabını içeremez. Çanta dolu, yol kapalı veya yetersiz miktarda işlem bütünüyle reddedilir. Ev yüklenince yeni stok doğmaz. Eşyası olmayan eski ev, sürüme bağlı ilk oluşturmayı yalnız bir kez yapar.

Şahit için görüş, duvar, ışık, bilinç, mesafe ve olay anındaki konum değerlendirilir. Kilit sesi duymak failin yüzünü görmek değildir. Yalnız duyana ses ve yaklaşık konum, görene ayırt edebildiği kişi ile fiil yazılır. Şikâyet, söylenti, güven ve muhafız tepkisi mevcut suç ve hafıza kurallarını kullanır. Başarısız zorlamada da duyulabilecek ses olabilir. Aynı tanığın aynı olayı iki kere işlemesi ünü iki kez değiştiremez. Sahibin geri alması, hediye, satın alma ve izinli kullanım hırsızlık sayılmaz.

## 33D · Sabit dil deneyi

Başlangıç ölçümü PlayerActionRules.Parse üzerinden **5/20**. Buradaki liste Claude'un önceki 3/20 listesiyle farklıdır. Bu oran yalnızca kural eşlemesini ölçer. Doğru hedef, bedel, ret ve dünya değişimi ayrıca sınanır.

| No | Metin | Hedef |
|---|---|---|
| 01 | I knock twice on the inn door | Han kapısını çal |
| 02 | I force open the locked door | Riskli zorlama |
| 03 | I peer through the shutters | Görüş sorgusu |
| 04 | I open the window | Pencereyi aç |
| 05 | I smash the window with a stone | Taşla cam kırma |
| 06 | I unlock the chest with my key | Anahtar ve kilit |
| 07 | I search the chest | İçeriği ara |
| 08 | I take one loaf | Bir ekmek al |
| 09 | I pocket the merchant's salt | Sahibinden izinsiz alma |
| 10 | I drop a candle | Yere bırak |
| 11 | I put my rope in the chest | İçine koy |
| 12 | I sit on the bench | Otur |
| 13 | I sleep in my own bed | Uyu |
| 14 | I drink from the well | İç |
| 15 | I pet the cat | FRP-34 ile yakınlaş |
| 16 | I persuade Mira to come with me | Yoldaşlık |
| 17 | I tend to my injuries | Tedavi |
| 18 | I bribe the drunk to start a brawl | Dikkat dağıtma |
| 19 | I lie to the sentry | Aldatma |
| 20 | I slip past the patrol | Gizlilik |

## 33E · Bilgeyle gerçekten konuşabilmek

Yerel model denemesinde bilge aynı cümleyi bir yanıtın içinde iki kez söyledi. “What will I owe?” sorusunda bedeli hemen söylemek yerine uzun görev tarifini yeniden okudu. “Do you like stew?” sorusuna mesleğini tarif ederek yanıt verdi. Mekanik doğruluk yanında karşıdakinin kişi olarak hissedilmesi de gereklidir.

- Mevcut StorySpeech ve SpokenLineGuard sınırını koru. Bilgi sorusunu, açık teklifi, onayı ve gündelik sohbeti ayır. Bedel sorusuna önce kaç gece ve neden olduğunu, yön sorusuna önce yer ile yönü söyle. Tam koşullar teklif anında her zaman görünür olsun. Kısa cevap isteyen oyuncuya her seferinde aynı paragrafı verme.
- Bilge, demirci ve hancıya aynı gündelik soruları sor. Varsa bilinen alışkanlığına, işine, ilişkiye veya önceki ortak olaya bağlı kısa bir cevap üret. Yeni birinin kişisel geçmişi oluşturulacaksa mevcut kişilik üretiminde doğrula ve o karaktere kaydet. Konuşma sırasında rastgele öğretmen, bina, görev veya gizli akraba ekleme. Bilmediği bir konuyu bilmediğini kendi üslubuyla söyleyebilir.
- Yan yana tekrar eden aynı üretilmiş cümleyi oyuncuya veya hafızaya iki kez ekleme. Oyuncunun kendi isteğiyle tekrar sorduğu kritik bilgi erişilebilir kalmalı. Model cevabını reddetme gerekçesi geliştirici tanısıdır. Normal diyalog içinde model, prompt veya filtre açıklaması yer almaz.

## Kabul

- ACT3-01 · Aynı kayıt üzerinde E ve metin aynı hedefe uygulanır. Sonuç, kullanılan zar sayısı, envanter, tanık ve olay kimliği eşdeğerdir. Kuralı olmayan eylem ve modelin uydurduğu kimlik sıfır değişimle kapanır.
- ACT3-02 · Bu 20 ve bağımsız hazırlanmış 20 yeniden ifade iki ayrı kümede en az 15/20. Mevcut beş mekanik korunur. Sadece sözcük veya fiil eşleşmesi puan getirmez. Geçerli ortamda gerçek kural çalışmalı. Her desteğin bir de yanlış nesne, soru veya olumsuzluk denemesi bulunur. Yanlışlıkla suç, ödeme, görev veya yemin başlatma sıfır.
- ACT3-03 · Kapıyı çal, cevap bekle, izin iste, alternatif kayıtta kilidi zorla. Tanıklı, yalnız duyulan ve tamamen görünmeyen üç kayıt ayrı sonuç verir. Kaydet, yükle, ev sahibinin dönmesini bekle. Bilgi kaynağı ve ceza değişmemiştir.
- ACT3-04 · Sandık → çanta → zemin → başka kap. Miktar toplamı eşit, tek yerde bulunur. İki kez Enter, taşıma sınırı ve işlem sırasında kapanan ekran çoğaltma veya kayıp yaratmaz.
- ACT3-05 · Her hedef satırı gerçek bir etkileşime sahiptir. Gece dolu yatak, kırık cam, uygun olmayan anahtar, uzaktan kapı ve görünmeyen eşya olumsuz testlerdir. Oyuncu penceresinde bir tur, yerel metin açık bir tur ve model kapalı bir tur ayrı raporlanır.
- ACT3-06 · Üç meslekte yemek, okuma, değirmen ve ortak geçmiş sorularını iki buluşmada yerel modelle dene. Aynı yanıtta yinelenen cümle, uydurulmuş taahhüt ve görünmeyen bilginin sızması sıfır. Yeniden yüklemede kişinin bildirilen tercihi tutarlı. Bedel, yön ve açık teklif ayrı ayrı sınanır. Doğallık için kişisel verisiz örnek cevaplar ve insan değerlendirmesi bırak.

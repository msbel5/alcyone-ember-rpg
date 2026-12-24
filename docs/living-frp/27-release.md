# FRP-27 · Paketler, lisanslar ve itch.io yayın hazırlığı

[Ürün](README.md) · [Ortak sözleşmeler](CONTRACTS.md) · [Kabul rotaları](PLAYTEST.md)

Önkoşullar · FRP-20, FRP-21, FRP-22, FRP-23, FRP-24, FRP-25, FRP-26  
Kodda başlangıç noktaları · Windows64BuildMenu, StreamingAssets/Models, ModelBootstrap, GeneratedAssetProvenance, itch.io taslağı

## Hedef sürüm

İngilizce Windows x64. Önce iç test, sonra koşulları sağlayan ücretli sürüm. 3,99 USD yalnız mağaza denemesi için başlangıç varsayımı. Yayın, fiyatlandırma, hesap açma ve ödeme kabulü bu dokümanla yetkilendirilmez.

## Dağıtım

- Çekirdek oyun, yerel metin, görsel ve isteğe bağlı ses paketlerini ayır. Temiz makinede model dizini yokken ana menü, sağlayıcı ayarları ve kayıt yönetimi açılır. Oyuncuya kurulacak boyut ve çevrim içi kullanım maliyeti ayrı anlatılır.
- Her paket için sürüm, uyumlu oyun sürümü, kaynak, hash, lisans, boyut, yükleme yolu ve kaldırma davranışı kaydet. Çekirdek pakette büyük ağırlıkların ikinci kopyası, geliştirici anahtarı, kişisel kayıt veya geçici rapor bulunmasın.
- Ticari dosya listesi oluştur. Unity, eklentiler, DLL'ler, metin ve resim ağırlıkları, türev modeller, font, müzik, ses, TTS, hazır sanat ve üretim çıktıları ayrı satırlar. Ticari kullanım, yeniden dağıtım, atıf ve üretilen içerik hakları ayrı değerlendirilir.
- Yerel SDXL Turbo LICENSE araştırma/ticari olmayan kullanım ibaresi taşıyor. İndirilen tam sürüm ve geçerli şartlar belgeyle eşleşmeden paketi dağıtma. Modelin dışarıda bırakılması çıktının haklarını kendiliğinden çözmez.
- Ember adı ve olası karışıklık, Estonya şirketi üzerindeki eser hakları, Türkiye'deki kayıt ve dağıtım yükümlülükleri uygun uzmanla doğrulanır. Bunlar hukuki uygunluk belgesi değildir.
- itch.io sayfasında gerçek oyundan görüntüler, desteklenen serbest eylemler, yapay zekâ beyanı, veri akışı, internet ve API gereksinimleri, donanım, kaydetme, bilinen kısıtlar ve destek bilgisi bulunur. Evrensel özgürlük veya “dünyada ilk” gibi kanıtsız iddialar kullanılmaz.

## Kabul

- SHIP-01 · Temiz klasörde kur, modeli ekle/çıkar, çevrim içi ve yerel koşulları ayrı oyna, güncelle, eski kaydı yükle. Paket ve doğrulama özetleri eşleşiyor.
- SHIP-02 · Haklar tablosunda belirsizlik, anahtar sızıntısı, kırık kayıt, çökme veya eksik oyuncu testi varsa ücretli dağıtım bekler.
- SHIP-03 · Sahip incelemesi için yerel yayın adayı ve mağaza metni. Harici yayın ya da hesap işlemi ayrıca yetkilendirilir.

Yayın tarihinde tekrar doğrulanacak kaynaklar · [Unity](https://unity.com/legal/editor-terms-of-service/software) · [Stability](https://stability.ai/license) · [Telif Hakları](https://telifhaklari.ktb.gov.tr/TR-332371/zorunlu-kayit-tescil.html) · [itch.io beyanı](https://itch.io/docs/creators/quality-guidelines) · [Ödeme koşulları](https://itch.io/docs/creators/payments)

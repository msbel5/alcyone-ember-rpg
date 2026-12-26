# Paketler, haklar ve sürüm kararı

24 Aralık 2026 taslağı, FRP-27 için. Hukuki uygunluk belgesi değildir. "Dosyada" yazan bilgiyi dosyanın içinde gördüm, "doğrulanacak" yazanı yerelde doğrulayamadım.

**Karar: ücretli dağıtım BEKLEMEDE (SHIP-02).** Aşağıdaki "DUR" satırları çözülmeden ne satış ne de açık indirme yapılmalı. İç test paketi hazırlanabilir.

## Paketler

`python tools/release_packages.py <oyuncu klasörü> <yeni klasör> <sürüm>` ayırır, her paketin içine dosya listesi, boyut, SHA-256, sürüm, kaynak ve lisans yazar. `--check` ile kurulu oyun ya da paket listesiyle karşılaştırılır. Kurmak için klasör oyunun üstüne kopyalanır, kaldırmak için listedeki dosyalar silinir. Kayıtlar başka yerde durduğu için etkilenmez.

| Paket | İçinde | Boyut | Olmazsa |
|---|---|---|---|
| core | Oyunun tamamı | 366 MB | Oyun başlamaz |
| text | Qwen 2.5 1.5B | 986 MB | Kişiler ve DM oyunun kendi notlarından konuşur |
| pictures | Stable Diffusion 1.5, işlemcide de çalışır | 2,1 GB | Portreler taslak kalır |
| pictures-nvidia | SDXL Turbo, CUDA ve cuDNN dosyaları | 7,7 GB | Portreler `pictures` ile, yavaş |
| voices | Piper ve 904 ses | 107 MB | Altyazı; istenirse Windows sesi |
| ear | whisper.cpp ve küçük İngilizce modeli | 151 MB | Mikrofon düğmesi görünmez, yazarak oynanır |

Çevrimiçi kullanım (OpenRouter) kuruluma boyut eklemez. Bedelini oyuncu kendi hesabından öder, oyun oturum başına istek sınırı koyar.

Pakete girmeyenler: hata ayıklama klasörü, MiniLM (oyun artık okumuyor), resim modellerinin kullanılmayan yarısı, piper'ın Arapça yardımcı modeli, eski oyundan kalan 42 içerik dosyası ve eşya listesinin oyunda hiç görünmeyen satırları. Son ikisinde D&D, Harry Potter ve Final Fantasy adları vardı.

## Haklar tablosu

| Parça | Kaynak | Lisans | Ticari kullanım | Yeniden dağıtım | Atıf | Durum |
|---|---|---|---|---|---|---|
| Unity çalışma dosyaları | 6000.3.13f1 | Unity şartları | Plan ve ciro sınırına bağlı | Oyunla birlikte evet | Açılış logosu plana bağlı | Yayın günü doğrulanacak |
| URP, Input System, Cinemachine, Burst vb. | Unity paketleri | Unity Companion | Evet | Evet | Bildirimde | Uygun |
| D3D12Core.dll | Microsoft Agility SDK | Microsoft şartları | Evet | Oyunla birlikte | Bildirimde | Metin doğrulanacak |
| ONNX Runtime 1.26, LLamaSharp 0.27, llama.cpp/ggml, .NET kitaplıkları, Json.NET | NuGet | MIT | Evet | Evet | Bildirimde | Uygun |
| ONNX Runtime CUDA ve TensorRT eklentileri | NuGet | MIT | Evet | Evet | Bildirimde | Uygun, ama NVIDIA dosyaları olmadan çalışmaz |
| cuDNN 9.22 (10 dosya) | NVIDIA | cuDNN SDK lisansı | Koşullu | Koşullu | NVIDIA metni | **DUR**: şartlar doğrulanacak. Ayrıca CUDA 13 için derlenmiş, oyunun eklentisi CUDA 12 istiyor |
| Qwen2.5-1.5B-Instruct | Hugging Face, adresi listede | Apache-2.0 (dosyada) | Evet | Evet | Lisans metni pakette | Uygun |
| Stable Diffusion 1.5 (ONNX) | Dönüşümün indirildiği adres kayıtlı değil | CreativeML OpenRAIL-M (README'de) | Evet, kullanım yasaklarıyla | Evet, aynı yasaklar oyuncuya da aktarılır | Lisans metni eklenmeli | Lisans metni ve kaynak adresi eksik |
| SDXL Turbo (ONNX) | rocca/SDXL-Turbo-ONNX-FP16 | Stability araştırma lisansı, 28.11.2023 (dosyada) | **Hayır** | Yalnız ticari olmayan | Bildirim satırı | **DUR** |
| Piper 1.2.0 | GitHub | MIT | Evet | Evet | Bildirimde | Doğrulanacak: yanında lisans dosyası yok |
| espeak-ng (piper kullanıyor) | GitHub | GPL-3.0 | Evet | Lisans metni ve kaynak kod sunumu gerekir | GPL metni pakette | Doğrulanacak: ayrı program olarak çağrılıyor |
| whisper.cpp 1.9.2 (whisper-cli.exe, whisper.dll, ggml*.dll) | GitHub ggml-org/whisper.cpp, `whisper-bin-x64.zip`, SHA-256 `49dcc16d…674a` | MIT | Evet | Evet | Lisans metni yanında, bildirimde | Uygun |
| ggml-base.en.bin (OpenAI Whisper base.en) | Hugging Face ggerganov/whisper.cpp, SHA-256 `a03779c8…d002` | MIT | Evet | Evet | Lisans metni yanında, bildirimde | Uygun. Model eğitim verisinin listesini vermiyor |
| Ses modeli en_US-libritts_r | LibriTTS-R (dosyada) | CC BY 4.0 | Evet | Evet | Bildirimde | Model kartı doğrulanacak |
| Jost, Spectral, Liberation Sans | Yazı tipinin içinde yazıyor | SIL OFL 1.1 | Evet | Evet | Lisans metni pakette | Uygun |
| TextMesh Pro örnek yazı tipleri (5 adet) | Yalnız bu bilgisayardaki, Git'e girmeyen klasör | Dördü OFL/Apache, "Electronic Highway Sign" belirsiz | Belirsiz | Belirsiz | - | Klasör silinmeli: `Assets/TextMesh Pro/Examples & Extras`. Oyun kullanmıyor, sizin dosyanız olduğu için silmedim |
| EmojiOne örnek simgeleri | TextMesh Pro | Sitesindeki şartlar | Belirsiz | Belirsiz | Gerekir | Oyun kullanmıyor, çıkarılabilir |
| Müzik, ortam sesleri, efektler | Oyunun kendi kodu çalarken üretiyor | Projenin | Evet | Evet | - | Uygun, kayıt yok |
| 14 kasabalı resmi | 24.12.2026, SD 1.5, istem ve tohum kayıtlı | Model çıktıda hak iddia etmiyor | Evet | Evet | - | Uygun |
| 41 simge, eşya, kapı, pencere | Kayıtta SDXL Turbo | Model ticari kullanıma kapalı | Belirsiz | Belirsiz | - | **DUR** |
| 38 figür, arka plan, duvar, çatı, logo, DM portresi | Kayıtta "sd15-lcm" | O yol yalnız gürültü üretiyordu, büyük olasılıkla SDXL Turbo | Belirsiz | Belirsiz | - | **DUR** |
| 27 eski figür kaydı (`art_*`) | Nisan 2026, model kayıtlı değil | Belirsiz | Belirsiz | Belirsiz | - | **DUR** |
| Oyuncunun makinesinde üretilen metin ve resim | Seçilen model | Modelin şartları | Oyuncunun sorumluluğu | - | - | Mağaza metninde yazıyor |
| Uzak üretim | openai/gpt-4.1-mini, black-forest-labs/flux.2-klein-4b | OpenRouter ve model şartları | Doğrulanacak | - | - | Gerçek çağrı yapılmadı |

Kodda "Gerald Brom" ve "Planescape" geçen iki eski istem var (`IPromptComposer.cs`, `PromptComposers.cs`). Oyunun kullandığı yol bunlara uğramıyor, yalnız editör araçları kullanıyor.

## Sizin kararınız gerekenler

1. **SDXL Turbo:** Paketi hiç dağıtmamak en basiti. `pictures` paketi ekran kartı olmadan da çalışıyor. İsterseniz Stability'den ticari lisans sorulur.
2. **Eski resimler:** 79 + 27 kayıt için ya lisans netleşir ya da resimler SD 1.5 ile yeniden yapılır.
3. **Ad:** "Ember" adının karışıklık riski, Estonya şirketinin eser hakları ve Türkiye'deki kayıt ve dağıtım yükümlülükleri uzmana sorulmalı.
4. **Şirket ve ürün adı:** Pencere başlığı ve kayıt klasörü bugün `DefaultCompany / ember-crpg-unity`. Değişirse eski kayıtların taşınması gerekir, bu yüzden dokunmadım.
5. **Yapay zekâ beyanı:** Mağaza taslağındaki "Made with AI" bölümünü doğrulayın.

## Kabul

| Madde | Durum |
|---|---|
| SHIP-01 temiz klasör, paket ekle/çıkar, eski kayıt, özet eşleşmesi | Bu bilgisayarda, son adayla: boş klasöre kurulum, metin ve resim paketini ekleme, metni listesiyle kaldırma, önceki oturumun çekirdeği üstüne güncelleme çalıştı, bütün özetler eşleşti, oyundan dış çağrı çıkmadı. Önceki sürümün kaydı aday pencerede açıldı. Çevrimiçi yarısı anahtarınızı bekliyor |
| SHIP-02 | Ücretli dağıtım beklemede, yukarıdaki DUR satırları |
| SHIP-03 | Yerel yayın adayı ve [mağaza metni taslağı](STORE-PAGE.md) incelemeniz için hazır. Yayın yapılmadı |

Yayın günü yeniden bakılacak adresler: [Unity](https://unity.com/legal/editor-terms-of-service/software), [Stability](https://stability.ai/license), [Telif Hakları](https://telifhaklari.ktb.gov.tr/TR-332371/zorunlu-kayit-tescil.html), [itch.io beyanı](https://itch.io/docs/creators/quality-guidelines), [ödeme koşulları](https://itch.io/docs/creators/payments).

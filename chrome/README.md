# SoundBuff Chrome 0.4.2

Masaüstü Chrome 116 ve üzeri için yerel deneme sürümü. [Windows için SoundBuff](https://github.com/AygnAyx/SoundBuff-Releases/releases/latest/download/SoundBuff.exe) ile birlikte veya tek başına çalışır. Android bağlantı sayfası hazır. Android uygulaması henüz yayımlanmadı.

[Yayımlanmış Chrome 0.4.0 sürümünü indir](https://github.com/AygnAyx/SoundBuff-Releases/releases/download/v1.3.0/SoundBuff-Chrome-0.4.0.zip) · [Sürüm notları](https://github.com/AygnAyx/SoundBuff-Releases/releases/tag/v1.3.0)

## Yükleme ve güncelleme

Windows 1.3.1 kullanıyorsan **Ayarlar → Bağlantılar → Uzantıyı indir ve kurulumu hazırla** ile arşivi doğrulayıp klasörü açabilirsin. Windows 1.3.0’da Bağlantılar, Uygulama sekmesindedir. Derlediğin 0.4.2 sürümünü kullanmak için aşağıdaki adımlarda bu deponun extension klasörünü seç. [Chrome’un yerel uzantı yükleme kılavuzu](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world#load-unpacked) bu adımı açıklar.

1. Chrome'da `chrome://extensions` sayfasını aç. Geliştirici modunda Paketlenmemiş öğe yükle ile `extension` klasörünü seç. ZIP kullanıyorsan önce dosyaları çıkar ve manifest.json bulunan klasörü göster.
2. Önceki sürüm aynı klasördeyse kaydı bitir, ZIP içeriğini o klasöre çıkar ve uzantı kartındaki yenile simgesine bas. Sekme logoları için Chrome'un yerel favicon izni eklenmiştir.
3. Bir web sekmesinde SoundBuff simgesine tıkla veya Alt+Shift+B kullan. Açılışta seçili sekme otomatik bağlanır. Chrome yeni bir sekmenin sesini almadan önce o sekmede kullanıcı etkileşimi ister. Chrome iç sayfaları ve bazı korumalı yayınlarda ses yakalanamaz.
4. Başka bir siteye geçince eski bağlantı kesilir. Tarayıcı yeniden başlatılınca tercihlerin saklanır. Ses yakalamayı yeniden başlatmak için ilgili sekmede uzantıyı aç.

## Genel ve Sekmeler

- Küçük görünümün altındaki Genişlet ile ayrıntılara ulaş. Alttaki Daralt ile küçült. Sağ üstteki Aktif veya Pasif düğmesi ses işlemeyi açar ve kapatır. Ayarlar → Görünüm bölümünde açılış boyutunu belirleyebilirsin.
- Üst çubuk bağlı sekmelerin genel seviyesidir. Alt çubuk yalnızca açık sekme içindir. Genel seviyeyi değiştirdiğinde sekmeler son elle ayarladığın oranda değişir. Örneğin genel seviye %200 iken sekmeyi %80’e getirirsen genel seviyeyi %100’e düşürdüğünde sekme %40 olur. Son kazanç site sınırını ve %500 karşılığı +20 dB'yi geçmez. %100 kazancı değiştirmez. Windows ve diğer uzantılardaki kazanç ayrıca uygulanır.
- Aktif mod başlangıçta açıktır. Pasif modda her iki çubuk en çok %100'e ulaşır ve efektler devreden çıkar. Yeniden etkinleştirince önceden seçilmiş yüksek sesler geri gelebilir. Ani ses koruması varsayılan olarak kapalıdır. Koruma satırından mod seçilebilir. Yüksek kazanç seste bozulmaya neden olabilir.
- Sekmeler'de önce seçili sekme, sonra sesi algılanan sekmeler ve listeye eklediklerin görünür. Bağlı olan veya daha önce ses veren sekmeler aynı sitede kaldıkları sürece, ses dursa ya da pencere değişse bile tarayıcı oturumu boyunca listede kalır. Normal ve gizli pencereler ayrı listelenir. Üstteki rozet o anda ses gelen sekmeleri sayar. Liste başlığı toplam sekme sayısını da gösterir. Tüm sekmeler ile listeni düzenle. Bağlanmamış bir sekmeyi de denetlemek için Sekmeler ekranındaki **Diğer sekmeleri denetlemeye izin ver** düğmesiyle site erişimine izin ver. Araç çubuğundaki simgenin rengi sekmenin ses seviyesini gösterir.
- Arka plan denetimi için Chrome bir kez site erişim izni ister. İzin verildiğinde desteklenen medya oynatıcılarının kendi ses seviyesini %0–100 arasında ayarlayabilir, oynatıp duraklatabilirsin. Sekmeye geçmen gerekmez. Oynatıcı sesi sitenin kendi denetimini değiştirir. Doğrudan oynatıcı sesi, bağlı sekmelerin genel/ortak kazancına ve kayıt kaynaklarına dahil edilmez. %100 üzeri ses, efektler ve kayıt için ilgili sekmeye bir kez bağlan. İzni Ayarlar → Genel → Arka plan denetimi ile kaldırabilirsin.
- Aynı sitenin listedeki sekmeleri tek kartta görünür. Site adına tıklayarak sekmeleri gizleyip açabilirsin. Ortak ses, bu karttaki bağlı sekmeleri aynı seviyeye getirir ve en düşük üst sınırı aşmaz. Her sekmenin çubuğunu ayrıca kullanabilirsin. Seviyeler ayrışınca kartta en düşük ve en yüksek değer gösterilir. Bağlantı bekleyen bir sekme için o sekmede SoundBuff’ı aç. Kayıtlı site tercihleri, sessize alma ve çıkış seçimi kendi kurallarını korur.
- Sekmeler’de başlığın altındaki kulaklık simgesine veya aygıt adına tıklayarak o sekmenin ses çıkışını seç. Bu seçim sekme bağlantısı boyunca geçerlidir. Aynı sitedeki diğer sekmeler kendi çıkışlarını korur. Site için kalıcı bir çıkış seçmek istersen site hatırlamayı aç ve dişli simgesini kullan.
- Yuvarlak düğmeyle erişim verilen sekmenin video veya ses oynatıcısını duraklatıp sürdürebilirsin. SoundBuff, Sekmeler görünümündeki oynatıcıları denetlemek için Chrome’un `scripting` iznini ve sekmeye verilen geçici veya isteğe bağlı site erişimini kullanır. Birden çok oynatıcı varsa öncelik sesi açık, oynatılan medyadadır. Ulaşılamayan gömülü oynatıcılarda ve yalnızca Web Audio kullanan sayfalarda düğme devre dışı kalabilir.
- Dişli simgesinden çıkış, sınır ve özel efektler seçilebilir. Genel karıştırıcı özel efekti etkin olmayan sekmeler için geçerlidir. Ekolayzer, Efektler ve Denge ayrı panellerde açılır. Chrome, çıkışları listelemek için mikrofon izni isteyebilir. İzin sayfasında mikrofon hemen kapatılır.
- Site hatırlama açıksa aynı alan adının yeni sekmelerinde son seviye ve aygıt geri yüklenir. Açık sekmeler ayrı yönetilir. Ayarlar → Kayıtlı siteler bölümünden adres ekle veya yüzdeye gelerek seviyeyi değiştir.

## Kayıt ve veriler

- Kayıt düğmesiyle hazırlığı aç. Sekmeler, Mikrofon ve Kayıt sesi bölümlerine doğrudan tıklayabilirsin. Seçimden sonra Kaydı başlat düğmesine bas. Sekme kaydı için mikrofon izni gerekmez. Mikrofon izni verirsen Sekmeye dön düğmesine basıp SoundBuff’ı tekrar aç. Seçimlerin aynı sitede 10 dakika boyunca korunur. Ayarlardan tek tıkla kaydı ve varsayılan mikrofonu ayrıca etkinleştirebilirsin. Duraklat ve Sürdür için üçüncü düğmeyi kullan. Kayıt sesi bölümünde İşlenmiş ses seçilirse SoundBuff ses ayarı, ekolayzer ve efektler kayda yansır. Orijinal ses seçilirse sekme sesi bu işlemlerden önce alınır. Ayarlar → Kayıt bölümünde varsayılanı belirleyebilirsin. Kayıt hazırlığı sırasında değiştirdiğin seçim yalnızca o kayıt için geçerlidir. Dinlemeyi sessize almak kaydı susturmaz.
- Bitir, kaynakları tek WebM/Opus dosyası olarak indirir. Hedef 192 kb/sn, sınır 256 MB. Son kaynak kapanınca kayıt sonlandırılır. Chrome'u kapatmadan önce kaydı bitirip indirmeyi doğrula. Devam eden kayıt bellekte tutulur.
- Uygulama sayfasından JSON yedeği alabilir, yedeği yükleyebilir ve ayarları sıfırlayabilirsin. Yedek dosyası site adlarını, tercihleri ve seçili aygıt kimliklerini içerir. Kayıt içermez. İçe aktarınca mevcut ayarlar değiştirilir.
- Site tercihleri yerel saklanır. Gizli sekmelerin profilleri kaydedilmez. Uzantı sesi sunucuya göndermez.

## Platform bağlantıları

Windows SoundBuff 1.3.0 veya üzeri ve uzantı aynı kullanıcı hesabında çalışıyorsa otomatik bağlanır. Windows uygulaması, yerel iletişim aracını ilk açılışta kendi kurar. Chrome güncellemeden sonra yerel uygulamalarla iletişim için izin isteyebilir. Yeniden deneme yaklaşık bir dakika içinde yapılır. Beklemeden denemek için **Ayarlar → Bağlantılar → Yeniden dene** düğmesini kullan.

- Üstteki Windows simgesi ilk bağlantıdan önce ayarları açar. Eşleşme sonrasında bağlantıyı açıp kapatır. **Ayarlar → Bağlantılar** sayfasından Windows uygulamasını indirebilir veya bağlıyken karıştırıcıyı açabilirsin. Android simgesi aynı sayfadaki Android bölümünü açar.
- Windows’ta **Uygulamalar → Google Chrome** kartında bağlı ve ses üreten sekmeler görünür. Site erişimi verilen desteklenen arka plan oynatıcıları %0–100 arasında Windows’tan da denetlenebilir. Karttaki genel seviye ile bağlı Chrome satırı, uzantının genel seviyesini ve sessiz durumunu paylaşır. Açılan kartta her bağlı sekmenin sesini ayrı ayarlayabilirsin. Yeni bir sekmeyi bağlamak için o sekmede SoundBuff’ı aç.
- Genel seviye değişikliğini uzantı uygular. İkinci kez Windows ses düzeyine yazılmaz. Windows çıkışının ve uygulamanın mevcut fiziksel karıştırıcı ayarları duyulan sesi etkilemeye devam eder. Uzantıda **Sekmeler** sayfası, Windows’ta açık ses oturumu bulunan diğer uygulamaların adını ve seviyesini gösterir.
- Bağlantı, Chrome Native Messaging ve geçerli kullanıcıyla sınırlı yerel iletişim kanalı kullanır. Gizli sekmeler, tam adresler, uygulama dosya yolları ve ses verisi gönderilmez. Bağlı normal sekmelerin başlığı, alan adı, sekme kimliği ve ses ayarları Windows SoundBuff’a iletilir. Bağlantı tercihi bir yedekten değiştirilemez.

## Derleme ve doğrulama

Uzantı doğrudan `extension` klasöründen çalışır. `python package.py` dağıtım arşivini `artifacts` klasöründe oluşturur. Windows derlemesi için SoundBuff proje kökünde `derle.ps1` betiğini çalıştır. Yeni bir uzantı sürümünde `ChromeSetup.cs` içindeki sürümü, indirme adresini ve SHA-256 değerini de güncelle.

- `python tests/background.py` ile sekmeye geçmeden oynatıcı sesini, duraklatma ve sürdürmeyi doğrula.
- `node --test tests/model.test.js` ile seviye ölçeğini ve sınırları doğrula.
- `python tests/browser.py --windows` ile geçici profilde test bağlantısı, ses eşitleme, uygulama listesi, bağlantı kesme ve tekrar bağlanmayı sına.
- `python tests/browser.py --retain` ile farklı pencerelerdeki sessiz sekmelerin listede kalmasını, `python tests/browser.py --recordmode` ile iki ses seçeneğinin kaydedilen dosyaya etkisini doğrula.
- `python tests/browser.py --layout` ile açılış tercihlerini ve kayıt sırasında boyut değişimini doğrula.
- `python tests/browser.py --fullscreen` ile ses işlenirken pencere geçişlerini sına.
- Python Playwright ve Chromium kuruluysa `python tests/browser.py` ile geçici profilde iki sekme, ses sinyali, kayıt indirme ve çözümleme sınanır. `python tests/browser.py --mic` sahte mikrofon kaynağı kullanır. Kullanıcının mikrofonuna veya Chrome profiline erişilmez.
- Derlemeden sonra `powershell.exe -NoProfile -STA -File tests/bridge.ps1` ile Windows satırını ve yerel iletişim protokolünü kayıt defterine dokunmadan sına.

Bu ilk sürümde MP3/WAV dışa aktarma, aynı sekmeyi eş zamanlı birden fazla fiziksel çıkışa kopyalama ve Windows ile birleşik kazanç sınırı henüz yoktur.

- `python tests/settings.py` yedekleme ve yeniden başlatmayı, `python tests/output.py` mikrofon iznini, seçimlerin korunmasını, karma kaydı ve iki sanal çıkışa atamayı sınar. `python tests/youtube_probe.py` çevrimiçi YouTube oynatıcısıyla ekran görüntüsü alır. `--group` iki sekmeli kartı, `--group --partial` ise ikinci sekmenin bağlanmasını sınar.

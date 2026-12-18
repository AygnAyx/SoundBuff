# SoundBuff

<img src="SoundBuff-Logo.svg" width="88" alt="SoundBuff">

SoundBuff, Windows için bir ses denetim uygulamasıdır. Sistem sesini ve uygulama düzeylerini yönetir. Equalizer APO üzerinden ses yükseltme, ekolayzır ve ani ses koruması sunar. Ana pencere, yüzen denetim ve sistem tepsisi aynı ayarları kullanır.

## Yüzde göstergesi

Ses ve mikrofon göstergelerinde %0–100 arası Windows seviyesini izler. Yükseltme aralığı ekranda %100–500 arasına orantılı olarak dağıtılır. En yüksek ayar %500 olarak gösterilir ve +20 dB (10 kat sinyal genliği) kazanca karşılık gelir. Yüzde, çubuktaki konumu gösterir. Önceden kaydedilen seviyeler, hızlı seçimler, adımlar ve uyarı eşikleri aynı kazanç değerlerini kullanır.

## Uygulama çıkışları

**Uygulamalar** sekmesinde bağlı çıkışların başlığına tıklayarak o aygıtın listesini açıp kapatın. Uygulama önce bir ses oturumu başlatmalıdır. Sistem sesleri ayrı uygulamalar gibi taşınamaz.

- **Genel ses** listelenen tüm bağlı çıkışları birlikte ayarlar. Seviyeler farklıysa çubuk en yüksek değeri gösterir. Her uygulama ve kopyası kendi çıkışının seviyesini, aygıt sınırını ve genel üst sınırı aşmadan çalışır. Equalizer APO etkin olmayan çıkışlar en fazla %100’e ulaşır. Windows ile eşitleme kapalıyken yalnızca kazanç ayarlanır.
- **Sessize al** bu sekmede tüm çıkışları susturur. Sesi yeniden açtığınızda önceden sessizde olan çıkışlar sessiz kalır.
- **Yüzen karıştırıcı** ek çıkışta ses çalarken uygulama adının altında aygıtı gösterir. Aynı uygulamayı iki çıkışta ayrı satırlardan ayarlayabilirsiniz.
- **Taşı** seçilen uygulamanın Windows çıkışını değiştirir ve ek kopyalarını kapatır. Uygulama önceki çıkışta kalırsa oynatmayı veya uygulamayı yeniden başlatın. Kendi ses aygıtını doğrudan seçen uygulamalar Windows tercihini yok sayabilir.
- **Kopyala** mevcut çıkışı korur. Her ek çıkış için tekrarlayın. SoundBuff çalışırken, seçilen işlemin sesini ve alt işlemlerini WASAPI üzerinden diğer aygıtlara iletir. Kaynak sessize alındığında kopyalar da susar. Bir kopyayı tek başına kısabilir veya **Kaldır** ile durdurabilirsiniz.
- **Sistem varsayılanına dön** uygulamanın çıkış atamasını ve kopyalarını kaldırır. Alttaki ortak ses seviyesi kutusu yalnızca seviyeleri paylaşır.
- Kopyalama için Windows 20348 veya daha yeni bir sürüm gerekir. Aygıtların gecikmeleri farklı olabilir. Korumalı veya özel moddaki akışların kopyalanması garanti edilmez.

### Çıkış efektleri

**Ayarlar → Ses işleme** bölümünden **Ses iyileştirme** anahtarını açıp **Efekt** listesinden seçim yapın. Efekt, ses profili ve ekolayzer ile birlikte seçili çıkışa uygulanır. Cihazlar için ortak ayarlar etkinse efekt de ortaktır. Çıkışın Equalizer APO bağlantısı gerekir.

- **Bas vurgusu**, **Parlak**, **Radyo** ve **Sinema** frekansları şekillendirir.
- **Çapraz besleme** sol ve sağ kanalı %18 oranında karıştırır. **Sol ↔ Sağ** iki kanalı değiştirir. **Geniş sahne** sağ kanala 8 ms gecikme ekler. Bu üç seçenek stereo çıkışlar içindir.
- **Kapalı** yalnızca seçilen efekti kaldırır. Ani ses koruması efektlerden sonra çalışır.

## Mikrofon

**Mikrofon** sekmesindeki aygıt seçimi SoundBuff’ın yönettiği girişi belirler. Windows varsayılanını takip edebilir veya belirli bir aygıt seçebilirsiniz. Seçilen aygıt ayrılırsa SoundBuff başka bir aygıta kendiliğinden geçmez. Üstteki %0–100 çubuğu ve sessize alma düğmesi seçili Windows girişini kullanan tüm uygulamaları etkiler. Arka plan göstergesi Windows’un bildirdiği sinyali gösterir.

**Test et** üç saniye boyunca sesi belleğe alır, ardından o anki varsayılan çıkıştan bir kez çalar. Dosya oluşturmaz. Durdur düğmesi, mikrofonu sessize alma veya sekmeden çıkma testi sonlandırır.

### Mikrofon efektleri

**Ayarlar → Mikrofon** ekranındaki efektler başlangıçta kapalıdır. Yalnızca SoundBuff’ın testi ve bağladığınız sanal mikrofonlara gönderilen ses işlenir. Fiziksel girişi doğrudan kullanan uygulamalar bu efektleri almaz. Canlı arka plan göstergesi Windows girişindeki düzeyi gösterir.

- **Gürültü engelleme** sürekli arka plan seslerini azaltır. Azaltma miktarı −10 ile −30 dB arasında seçilebilir. Mikrofon ana ekranındaki anahtar aynı ayarı değiştirir. Satıra tıklayarak ayrıntıları açabilirsiniz.
- **Gürültü kapısı** sinyal eşiği geçtiğinde açılır. 150 ms bekleyip yumuşak biçimde kapanır. Kelimelerin başı kesiliyorsa eşiği düşürün.
- **Otomatik ses dengesi** konuşma seviyesini dengeler. **Kompresör** −12 dBFS üzerindeki tepeleri 4:1 oranında sıkıştırır.
- **Mikrofon yükseltme** açıldığında çubuğun ortası %100, sağ ucu %500 olur. %100’e kadar Windows seviyesi değişir. Üstünde yalnızca yazılım kazancı artar. Yüksek kazanç seste bozulma oluşturabilir. Özelliği kapatınca ek kazanç sıfırlanır.
- **Yankı engelleme** etkin test veya sanal aktarım sırasında varsayılan çıkışın sesini WASAPI üzerinden referans alır. Bu ses diske yazılmaz. Hoparlörden gelen sesin mikrofondaki etkisini azaltmaya çalışır. Gecikme ve aygıta göre sonuç değişir.

Gürültü engelleme, otomatik dengeleme veya yankı engelleme açıkken konuşma tek kanalda işlenip iki kanala gönderilir. Mikrofon testi için sanal kablo gerekmez.

**Ayarlar → Mikrofon → Ses işleme** altındaki **Ani ses koruması** yükseltme, ekolayzer ve efektlerden sonra her iki kanalın tepe değerini birlikte sınırlar. −1, −3, −6, −9 veya −12 dBFS seçebilirsiniz. Daha düşük değerler tepeleri daha fazla kısar. Kayıt aygıtında zaten bozulmuş sesi geri getiremez.

**Ayarlar → Mikrofon → Efektler ve denetim** bölümünden şu seçeneklere erişebilirsiniz.

- **Mikrofon efekti** için Radyo, Robot, Yankı ve Tremolo seçenekleri vardır. Yankı, 180 ms gecikmeli tekrar ekler. Ses işleme bölümündeki yankı engelleme hoparlörden gelen sesi azaltır.
- **Ekolayzer** yedi frekans bandını ayrı ayrı −6 ile +6 dB arasında ayarlar. Kapattığınızda değerleri korur. Sıfırla yalnızca mikrofon bantlarını temizler.
- **Mikrofon açma / kapama sesi** SoundBuff üzerinden mikrofon açıldığında yükselen, kapatıldığında alçalan bir bildirim çalar. Windows ses düzeyini değiştirmez.
- **Bilgisayar kilitlenince sessize al** seçili Windows girişini kapatır. Oturumun kilidini açmak mikrofonu kendiliğinden açmaz. Bu seçenek ve bildirimler sanal mikrofon gerektirmez.

### Uygulamaya özel mikrofon

Sanal mikrofon başlangıçta kapalıdır. Standart kontroller sürücü gerektirmez. Bağımsız kontrol için her uygulamaya ayrı bir [VB-CABLE](https://vb-audio.com/Cable/) hattı gerekir. Sürücü SoundBuff paketine dahil değildir.

1. VB-CABLE kuruluysa fiziksel girişinizi seçip **Sanal mikrofon** seçeneğini açın. Kabloyu Windows’un varsayılan hoparlörü yapmayın.
2. Hedef uygulamanın giriş aygıtı olarak **CABLE Output** veya ayrı bir A–D hattını seçin. Uygulamada mikrofon kullanımını başlatın.
3. SoundBuff’ın Mikrofon sekmesindeki uygulama satırında **Bağla** düğmesine tıklayın. Ses düzeyini ve sessiz durumunu bu satırdan yönetin. **Uygulamalar** sekmesinden de bağlı mikrofonu susturabilirsiniz. Sağ tıkla bağlantıyı kaldırabilirsiniz.
4. SoundBuff seçilen giriş, kablo ve uygulama eşleşmesini hatırlar. Paylaşılan bir hat algılandığında, uygulama mikrofonu bıraktığında, SoundBuff pasife alındığında veya sanal özellik kapatıldığında aktarım durur. Uygulamayı tekrar doğrudan kullanmak için giriş aygıtını eski haline getirin.

Ayrı düzeyler yalnızca SoundBuff üzerinden aktarılan sesi etkiler. Uygulamalar fiziksel mikrofonu doğrudan açabilir. Kablolar ses erişimini engellemez. Aynı tarayıcıdaki sekmeler tek uygulama olarak görünebilir.

## Klavye kısayolları

**Ayarlar → Kısayollar → Genel tuşlar** bölümünde bir işlem için **Tuş ata** seçeneğine tıklayın. Ctrl veya Alt ile bir tuşa basın. Shift de ekleyebilirsiniz. İşlev tuşları tek başına kullanılabilir. F12 Windows için ayrılmıştır. Esc ile iptal edin. Atamayı kaldırmak için yanındaki × düğmesini kullanın.

**Bas-konuş / Bas-sustur** satırında soldan modu seçip sağdan tuş atayın. Bas-konuş atanınca seçili mikrofon sessize alınır ve yalnızca tuş tutulduğu sürece açılır. Bas-sustur tuşu bırakıldığında önceki durum geri gelir. Kapalı modu tuşu Windows’a bırakır ve atamayı hatırlar. Bas-konuş kapatıldığında gizlilik için mikrofon kendiliğinden açılmaz. Bu komutlar aynı fiziksel girişi kullanan tüm uygulamalara etki eder.

**Ayarlar → Kısayollar → Yüzen düğme** altında sol veya sağ küçük düğmeye **Mikrofon aç / kapat** atanabilir. Bas-konuş etkinken manuel açma devre dışıdır.

Kısayollar başlangıçta boştur. SoundBuff çalışırken, pencere gizli olsa da seçtiğiniz tuşlar Windows genelinde çalışır. Çakışma durumunda farklı bir birleşim seçin. Windows kayıt sırasında yeni birleşimi reddederse eski atama korunur.

- Ses açma, kısma ve sessize alma varsayılan ses çıkışını kullanır. Ses adımı ve sınırları **Ses düzeyi** sekmesinden ayarlanır.
- Mikrofon kısayolu Mikrofon sekmesinde seçilen aygıtın sessiz durumunu değiştirir. Mikrofon kaydı başlatmaz.
- **Öndeki uygulama** bölümünde sesi artırma, azaltma, sessize alma ve mikrofonu açıp kapama işlemlerine ayrı tuşlar atayabilirsiniz. Kısayol tuşa basıldığında önde bulunan uygulamanın ses oturumlarını kullanır. Eşleşme bulunmazsa genel ses değişmez. Mikrofon kısayolu için bağlantı gerekir.
- Ani ses koruması, etkin çıkışın geçerli profilini kullanır. SoundBuff pasifken ses düzeyi ve koruma kısayolları devre dışıdır.
- SoundBuff’ı etkinleştirme, duraklatma, ana pencereyi ve karıştırıcıyı açma işlemlerine de tuş atayabilirsiniz.

## Yüzen düğme

**Ayarlar → Kısayollar → Yüzen düğme** bölümünde sol ve sağ kısayolların tek tık görevini ve çift tık hedefini ayrı ayrı seçebilirsiniz. Çift tık menüsünden **Yok** seçerseniz pencereye geçiş kapanır. **Otomatik** seçildiğinde aygıt düğmesi Aygıtlar sayfasını, karıştırıcı Uygulamalar sekmesini açar. Sessize alma ve sabitleme varsayılan olarak pencere açmaz. Kısayola özel bir sekme atarsanız uygulamayı kapatma gibi işlemler çift tıklama süresi dolduğunda gerçekleşir.

## Canlı ses göstergesi

Genel ve Mikrofon sekmelerinde ses seviyesi yaklaşık 32 milisaniyede bir okunur. Ortadaki iki sütun son ölçümü gösterir. Diğer sütunlar aynı değeri daha kısa çizer. Ses düştüğünde yalnızca bir önceki seviyenin güncel seviyenin üstünde kalan blokları yarım saniye içinde saydamlaşarak kaybolur. Gösterge yeniden değiştiğinde eski iz hemen silinir.

Gösterge 10 sütun ve 15 sabit sıradan oluşur. Seviyeye göre renklendirme açıkken renkler aşağıdan yukarıya mavi, yeşil, sarı ve kırmızıya geçer. %100’de en yüksek ses 15. sıraya ulaşır. %100 ile %500 arasında bu sınırın üstüne 5 ek sıra çıkabilir. Bu sıralar ses yükseldiğinde giderek daha parlak kırmızı yanar ve boşken görünmez. Normal sıraların yeri ve aralığı değişmez.

Genel sekmesindeki [Windows çıkış ölçeri](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudiometerinformation) ana ses kısılmadan önceki sinyali ölçer. Mikrofon sekmesi seçilen girişin düzeyini izler. İki gösterge de yalnızca seviye bilgisi alır ve ses kaydetmez. Sessize alındığında, pencere küçültüldüğünde veya kart gizlendiğinde ölçüm durur.

**Uygulamalar** sekmesinde ve yüzen karıştırıcıda, ses sürgüsünün altındaki ince çubuk o uygulamanın anlık sesini gösterir. Bir uygulama birden fazla çıkışta çalıyorsa her kopya ayrı ölçülür. Genel çubuk o anda en güçlü olan sinyali izler.

**Ayarlar → Göstergeler** bölümünde ana ekran, uygulamalar ve yüzen karıştırıcı göstergelerini ayrı ayrı açabilir, renk ve belirginliği değiştirebilirsiniz. İnce çubukların kalınlığı ve düşüş hızı da ayarlanabilir.

## Derleme

64 bit Windows, .NET Framework 4.8 ve PowerShell kullanın. Proje klasöründe şu komutu çalıştırın.

```powershell
.\derle.ps1
```

Derleme, aynı klasörde SoundBuff.exe oluşturur. Ses yükseltme ve filtreler için [Equalizer APO](https://sourceforge.net/projects/equalizerapo/) ilgili çıkış aygıtında etkin olmalıdır.

### Mikrofon işlemcisini yeniden derleme

SoundBuffVoice.dll ve SpeexDSP-LICENSE.txt çalıştırılabilir dosyaya gömülür. [SpeexDSP 1.2.1](https://www.speex.org/downloads/) kaynak arşivinin SHA-256 değeri 8c777343e4a6399569c72abc38a95b24db56882c83dbdb6c6424a5f4aeb54d3d. Arşivi açtıktan sonra Zig 0.13.0 ile yeniden derleyebilirsiniz.

```powershell
.\derle.ps1 -SpeexSource .\speexdsp-1.2.1 -Zig zig
```

## Testler

```powershell
Start-Process .\SoundBuff.exe -ArgumentList '--test' -Wait
Get-Content .\result.txt
python .\check_dynamics.py
```

İlk test geçici ayarlarla çalışır ve başarılı olduğunda result.txt dosyasına OK yazar. İkinci test 64 bit Python ile ses işlemcisini bellekte sınar.

## Kaynaklar

- Ses.cs, ui.xaml ve ShellUI.cs ana pencereyi ve sistem tepsisini yönetir.
- Float.cs, float.xaml ve FloatMixer.cs yüzen denetimi oluşturur.
- Mixer.cs ve SessionAudio.cs uygulama seslerini yönetir.
- MicPanel.cs, Microphone.cs ve MicStream.cs giriş seçimini, sanal mikrofonu ve test akışını yönetir.
- MicBehavior.cs kilit ve bildirimleri, AudioExtras.cs efekt ayarlarını, VoiceFx.cs mikrofon filtrelerini yönetir.
- Dynamics.c ses işlemcisinin kaynağıdır. Derleme betiği SesArtiDynamics.dll dosyasını uygulamaya gömer. DLL dosyasını yeniden derlemek için Zig kurulu bir ortamda `.\derle.ps1 -RebuildDynamics` komutunu çalıştırın.
- SoundBuff-Logo.svg vektör logodur. ses.ico Windows simgelerini içerir.

Önceki sürümlerin ayarlarıyla uyumluluk için bazı iç dosya adlarında SesArti adı korunmuştur.

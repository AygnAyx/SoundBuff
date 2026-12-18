# SoundBuff

<img src="SoundBuff-Logo.svg" width="88" alt="SoundBuff">

SoundBuff, Windows için bir ses denetim uygulamasıdır. Sistem sesini ve uygulama düzeylerini yönetir. Equalizer APO üzerinden ses yükseltme, ekolayzır ve ani ses koruması sunar. Ana pencere, yüzen denetim ve sistem tepsisi aynı ayarları kullanır.

## Uygulama çıkışları

**Uygulamalar** sekmesinde bağlı çıkışların başlığına tıklayarak o aygıtın listesini açıp kapatın. Uygulama önce bir ses oturumu başlatmalıdır. Sistem sesleri ayrı uygulamalar gibi taşınamaz.

- **Genel ses** listelenen tüm bağlı çıkışları birlikte ayarlar. Seviyeler farklıysa çubuk en yüksek değeri gösterir. Her uygulama ve kopyası kendi çıkışının seviyesini, aygıt sınırını ve genel üst sınırı aşmadan çalışır. Equalizer APO etkin olmayan çıkışlar en fazla %100’e ulaşır. Windows ile eşitleme kapalıyken yalnızca kazanç ayarlanır.
- **Sessize al** bu sekmede tüm çıkışları susturur. Sesi yeniden açtığınızda önceden sessizde olan çıkışlar sessiz kalır.
- **Yüzen karıştırıcı** ek çıkışta ses çalarken uygulama adının altında aygıtı gösterir. Aynı uygulamayı iki çıkışta ayrı satırlardan ayarlayabilirsiniz.
- **Taşı** seçilen uygulamanın Windows çıkışını değiştirir ve ek kopyalarını kapatır. Uygulama önceki çıkışta kalırsa oynatmayı veya uygulamayı yeniden başlatın. Kendi ses aygıtını doğrudan seçen uygulamalar Windows tercihini yok sayabilir.
- **Kopyala** mevcut çıkışı korur. Her ek çıkış için tekrarlayın. SoundBuff çalışırken, seçilen işlemin sesini ve alt işlemlerini WASAPI üzerinden diğer aygıtlara iletir. Kaynak sessize alındığında kopyalar da susar. Bir kopyayı tek başına kısabilir veya **Kaldır** ile durdurabilirsiniz.
- **Sistem varsayılanına dön** uygulamanın çıkış atamasını ve kopyalarını kaldırır. Alttaki ortak ses seviyesi kutusu yalnızca seviyeleri paylaşır.
- Kopyalama için Windows 20348 veya daha yeni bir sürüm gerekir. Aygıtların gecikmeleri farklı olabilir. Korumalı veya özel moddaki akışların kopyalanması garanti edilmez.

## Mikrofon

**Mikrofon** sekmesindeki aygıt seçimi SoundBuff’ın yönettiği girişi belirler. Windows varsayılanını takip edebilir veya belirli bir aygıt seçebilirsiniz. Seçilen aygıt ayrılırsa SoundBuff başka bir aygıta kendiliğinden geçmez. Üstteki %0–100 çubuğu ve sessize alma düğmesi seçili Windows girişini kullanan tüm uygulamaları etkiler. Arka plan göstergesi Windows’un bildirdiği sinyali gösterir.

**Test et** üç saniye boyunca sesi belleğe alır, ardından o anki varsayılan çıkıştan bir kez çalar. Dosya oluşturmaz. Durdur düğmesi, mikrofonu sessize alma veya sekmeden çıkma testi sonlandırır.

### Uygulamaya özel mikrofon

Sanal mikrofon başlangıçta kapalıdır. Standart kontroller sürücü gerektirmez. Bağımsız kontrol için her uygulamaya ayrı bir [VB-CABLE](https://vb-audio.com/Cable/) hattı gerekir. Sürücü SoundBuff paketine dahil değildir.

1. VB-CABLE kuruluysa fiziksel girişinizi seçip **Sanal mikrofon** seçeneğini açın. Kabloyu Windows’un varsayılan hoparlörü yapmayın.
2. Hedef uygulamanın giriş aygıtı olarak **CABLE Output** veya ayrı bir A–D hattını seçin. Uygulamada mikrofon kullanımını başlatın.
3. SoundBuff’ın Mikrofon sekmesindeki uygulama satırında **Bağla** düğmesine tıklayın. Ses düzeyini ve sessiz durumunu bu satırdan yönetin. **Uygulamalar** sekmesinden de bağlı mikrofonu susturabilirsiniz. Sağ tıkla bağlantıyı kaldırabilirsiniz.
4. SoundBuff seçilen giriş, kablo ve uygulama eşleşmesini hatırlar. Paylaşılan bir hat algılandığında, uygulama mikrofonu bıraktığında, SoundBuff pasife alındığında veya sanal özellik kapatıldığında aktarım durur. Uygulamayı tekrar doğrudan kullanmak için giriş aygıtını eski haline getirin.

Ayrı düzeyler yalnızca SoundBuff üzerinden aktarılan sesi etkiler. Uygulamalar fiziksel mikrofonu doğrudan açabilir. Kablolar ses erişimini engellemez. Aynı tarayıcıdaki sekmeler tek uygulama olarak görünebilir.

## Klavye kısayolları

**Ayarlar → Kısayollar → Genel tuşlar** bölümünde bir işlem için **Tuş ata** seçeneğine tıklayın. Ctrl veya Alt ile bir tuşa basın. Shift de ekleyebilirsiniz. İşlev tuşları tek başına kullanılabilir. F12 Windows için ayrılmıştır. Esc ile iptal edin. Atamayı kaldırmak için yanındaki × düğmesini kullanın.

Kısayollar başlangıçta boştur. SoundBuff çalışırken, pencere gizli olsa da seçtiğiniz tuşlar Windows genelinde çalışır. Çakışma durumunda farklı bir birleşim seçin. Windows kayıt sırasında yeni birleşimi reddederse eski atama korunur.

- Ses açma, kısma ve sessize alma varsayılan ses çıkışını kullanır. Ses adımı ve sınırları **Ses düzeyi** sekmesinden ayarlanır.
- Mikrofon kısayolu Mikrofon sekmesinde seçilen aygıtın sessiz durumunu değiştirir. Mikrofon kaydı başlatmaz.
- **Öndeki uygulama** bölümünde sesi artırma, azaltma, sessize alma ve mikrofonu açıp kapama işlemlerine ayrı tuşlar atayabilirsiniz. Kısayol tuşa basıldığında önde bulunan uygulamanın ses oturumlarını kullanır. Eşleşme bulunmazsa genel ses değişmez. Mikrofon kısayolu için bağlantı gerekir.
- Ani ses koruması, etkin çıkışın geçerli profilini kullanır. SoundBuff pasifken ses düzeyi ve koruma kısayolları devre dışıdır.
- SoundBuff’ı etkinleştirme, duraklatma, ana pencereyi ve karıştırıcıyı açma işlemlerine de tuş atayabilirsiniz.

## Yüzen düğme

**Ayarlar → Kısayollar → Yüzen düğme** bölümünde sol ve sağ kısayolların tek tık görevini ve çift tık hedefini ayrı ayrı seçebilirsiniz. Çift tık menüsünden **Yok** seçerseniz pencereye geçiş kapanır. **Otomatik** seçildiğinde aygıt düğmesi Aygıtlar sayfasını, karıştırıcı Uygulamalar sekmesini açar. Sessize alma ve sabitleme varsayılan olarak pencere açmaz. Kısayola özel bir sekme atarsanız uygulamayı kapatma gibi işlemler çift tıklama süresi dolduğunda gerçekleşir.

## Canlı ses göstergesi

Genel sekmesinde yüzde değeri ayarlanan seviyeyi gösterir. Arkadaki 15 sütun varsayılan çıkışın son yaklaşık 1,5 saniyedeki sinyal tepelerini soldan sağa sıralar. Yeni örnekler sağda görünür. [Windows çıkış ölçeri](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudiometerinformation) ana ses kısılmadan önceki sinyali ölçer. Gösterge mikrofon kullanmaz veya ses kaydetmez. Sessize alındığında, pencere küçültüldüğünde veya kart gizlendiğinde ölçüm durur.

**Uygulamalar** sekmesinde ve yüzen karıştırıcıda, ses sürgüsünün altındaki ince çubuk o uygulamanın anlık sesini gösterir. Bir uygulama birden fazla çıkışta çalıyorsa her kopya ayrı ölçülür. Genel çubuk o anda en güçlü olan sinyali izler.

**Ayarlar → Göstergeler** bölümünde ana ekran, uygulamalar ve yüzen karıştırıcı göstergelerini ayrı ayrı açabilir, renk ve belirginliği değiştirebilirsiniz. İnce çubukların kalınlığı ve düşüş hızı da ayarlanabilir.

## Derleme

64 bit Windows, .NET Framework 4.8 ve PowerShell kullanın. Proje klasöründe şu komutu çalıştırın.

```powershell
.\derle.ps1
```

Derleme, aynı klasörde SoundBuff.exe oluşturur. Ses yükseltme ve filtreler için [Equalizer APO](https://sourceforge.net/projects/equalizerapo/) ilgili çıkış aygıtında etkin olmalıdır.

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
- Dynamics.c ses işlemcisinin kaynağıdır. Derleme betiği SesArtiDynamics.dll dosyasını uygulamaya gömer. DLL dosyasını yeniden derlemek için Zig kurulu bir ortamda `.\derle.ps1 -RebuildDynamics` komutunu çalıştırın.
- SoundBuff-Logo.svg vektör logodur. ses.ico Windows simgelerini içerir.

Önceki sürümlerin ayarlarıyla uyumluluk için bazı iç dosya adlarında SesArti adı korunmuştur.

# SoundBuff

<img src="SoundBuff-Logo.svg" width="88" alt="SoundBuff">

SoundBuff, Windows için bir ses denetim uygulamasıdır. Sistem sesini ve uygulama düzeylerini yönetir. Equalizer APO üzerinden ses yükseltme, ekolayzır ve ani ses koruması sunar. Ana pencere, yüzen denetim ve sistem tepsisi aynı ayarları kullanır.

**Ayarlar → Uygulama** bölümünde açık temayı, yüksek ses uyarısını, Windows sesiyle eşitlemeyi, genel üst sınırı ve ses adımını ayarlayabilirsiniz. Yüzen düğmenin görünürlüğünü **Yüzen düğme** sekmesinden, ses göstergelerini **Göstergeler** sekmesinden yönetin.

Bu depoda Windows 1.3.1, [Chrome 0.4.2](chrome/README.md) ve [Android 0.1.0](android/README.md) kaynakları bulunur. İndirme bağlantıları yayımlanan Windows 1.3.0 ve Chrome 0.4.0 paketlerine yönlendirir.

## İndirme ve güncelleme

[SoundBuff.exe indir](https://github.com/AygnAyx/SoundBuff-Releases/releases/latest/download/SoundBuff.exe) · [Sürüm notları](https://github.com/AygnAyx/SoundBuff-Releases/releases/latest)

Windows x64 ve .NET Framework 4.8 gerekir. İlk kullanımda SoundBuff.exe dosyasını çalıştırın. %100 üzerinde ses yükseltme ve çıkış filtreleri için ilgili aygıtta Equalizer APO etkin olmalıdır.

**Ayarlar → Uygulama → Güncellemeler** satırındaki **Denetle** düğmesi GitHub üzerinden son kararlı sürümü sorgular. GitHub hesabı gerekmez. Denetim yalnızca düğmeye bastığınızda çalışır. Yeni sürüm varsa **Sürümü aç** ile GitHub indirme sayfasına gidin.

Güncellemek için devam eden kaydınızı kaydedin, sistem tepsisindeki SoundBuff menüsünden **Çıkış** seçeneğini kullanın ve eski EXE dosyasını indirdiğiniz sürümle değiştirin. Kullanıcı ayarları ayrı saklanır.

## Android uygulaması

Android 0.1.0 geliştirme sürümünün kaynak kodu ve derleme bilgileri [android/README.md](android/README.md) bölümündedir. Android ve Windows arasındaki bağlantı sonraki aşamadadır.

## Ayarları aktarma

**Ayarlar → Uygulama → Ayar yedeği** satırından XML dosyası dışa aktarabilir veya geri yükleyebilirsiniz. Yedek uygulama ve aygıt tercihlerini, ses profillerini, kısayolları ve kayıt ayarlarını içerir. Dosyada uygulama yolları ve aygıt adları bulunabilir. Ses kayıtları dosyaya eklenmez. Windows başlangıç kısayolu, kurulum, güncelleme kaynağı ve Chrome bağlantı izni bu bilgisayarda korunur.

Kayıt sürerken içe aktarma yapılmaz. Onaydan sonra önceki ayarlar `%LOCALAPPDATA%\SesArti\preferences.xml.before-import.bak` dosyasına yazılır ve SoundBuff yeniden başlar. Geri dönmek için bu .bak dosyasını içe aktarabilirsiniz.

## Chrome uzantısı ve bağlantılar

[Chrome 0.4.0 indir](https://github.com/AygnAyx/SoundBuff-Releases/releases/download/v1.3.0/SoundBuff-Chrome-0.4.0.zip) · [Uzantının kaynak kodu ve kullanım kılavuzu](chrome/README.md)

Uzantı kendi başına da çalışır. Sekme seslerini ayrı ayrı ayarlayabilir, ses profili ve çıkış aygıtı seçebilir, mikrofonla birlikte kayıt yapabilirsiniz.

1. Üst çubuktaki Chrome simgesinden veya **Ayarlar → Bağlantılar** bölümünden **Uzantıyı indir ve kurulumu hazırla** düğmesine basın. Windows 1.3.0’da bu bölüm **Ayarlar → Uygulama → Bağlantılar** altındadır. SoundBuff, GitHub paketinin SHA-256 değerini denetler ve klasörü gösterir.
2. Chrome’da `chrome://extensions` sayfasında **Geliştirici modu** ve **Paketlenmemiş öğe yükle** ile bu klasörü seçin. Uzantı mağazada yayımlanana kadar son adımı Chrome’da tamamlamanız gerekir.
3. İki uygulama aynı kullanıcı hesabında açıkken bağlantı otomatik kurulur. Windows ilk çalıştırmada yerel iletişim aracını kaydeder. Uzantı tanındığında üst çubuktaki Chrome simgesi bağlantıyı açıp kapatır. Android simgesi bağlantı sayfasını açar. Android uygulaması henüz yayımlanmadı.

<img src="chrome/docs/windows-connections.png" width="330" alt="Windows bağlantı ayarları"> <img src="chrome/docs/chrome-connections.png" width="330" alt="Chrome bağlantı ayarları">

**Uygulamalar → Google Chrome** başlığı sekmeleri gösterir ve gizler. Chrome 0.4.2 ile ses üreten ve bağlı sekmeler listelenir. Site erişimi verdiğiniz desteklenen oynatıcıları Windows’tan %0–100 arasında ayarlayabilirsiniz. Tam ses işleme için ilgili sekmede uzantıyı açın. Bağlıyken Chrome satırı ve kartın genel ses çubuğu uzantının genel sesini ayarlar. Seviyeyi uzantı uygular. Windows çıkışının ses seviyesi, önceden ayarlanan uygulama kısıtları ve APO kazancı fiziksel çıkışta geçerli kalır.

Bağlı normal sekmelerin başlıkları, alan adları, kimlikleri ve ses ayarları yerel olarak paylaşılır. Gizli sekmeler ve ses verisi bağlantı üzerinden gönderilmez. Uzantının Sekmeler ekranı diğer Windows uygulamalarının adlarını ve ses düzeylerini gösterir.

## Yüzde göstergesi

Ses ve mikrofon göstergelerinde %0–100 arası Windows seviyesini izler. Yükseltme aralığı ekranda %100–500 arasına orantılı olarak dağıtılır. En yüksek ayar %500 olarak gösterilir ve +20 dB (10 kat sinyal genliği) kazanca karşılık gelir. Yüzde, çubuktaki konumu gösterir. Çubuğun altındaki yüzde işaretlerine tıklayarak seviye seçebilirsiniz.

**Genel** sekmesinde çubuğun altında **Sessize al**, **Kayıt** ve **Pasife al** bulunur. SoundBuff pasifken **Aktif et** düğmesiyle ses denetimini yeniden açabilirsiniz.

## Uygulama çıkışları

**Uygulamalar** sekmesinde bağlı çıkışların başlığına tıklayarak o aygıtın listesini açıp kapatın. Uygulama önce bir ses oturumu başlatmalıdır. Sistem sesleri ayrı uygulamalar gibi taşınamaz.

- Her çıkış başlığının altındaki ses çubuğu yalnızca o aygıtı ayarlar. Genel sekmesindeki aygıt yüzdesinin üzerine gelince küçük bir çubuk açılır ve fare tekerleğiyle seviye değiştirilebilir.
- **Genel ses** listelenen tüm bağlı çıkışları birlikte ayarlar. Seviyeler farklıysa çubuk en yüksek değeri gösterir. Her uygulama ve kopyası kendi çıkışının seviyesini, aygıt sınırını ve genel üst sınırı aşmadan çalışır. Equalizer APO etkin olmayan çıkışlar en fazla %100’e ulaşır. Windows ile eşitleme kapalıyken yalnızca kazanç ayarlanır.
- Çubuklardaki sarı çizgi uygulamanın, açık mavi çizgi aygıtın ses sınırını gösterir. Yüzdeyi ve ilgili aygıtı görmek için çizginin üzerinde bekleyin. Aynı noktadaki sınırlar tek balonda listelenir. **Genel ses** çubuğunda bağlı aygıtların sınırlarını birlikte görebilirsiniz.
- **Sessize al** bu sekmede tüm çıkışları susturur. Sesi yeniden açtığınızda önceden sessizde olan çıkışlar sessiz kalır.
- **Yüzen karıştırıcı** ek çıkışta ses çalarken uygulama adının altında aygıtı gösterir. Aynı uygulamayı iki çıkışta ayrı satırlardan ayarlayabilirsiniz.
- **Sarı nokta** uygulama simgesinin yanında görünür. Nedenini ve önerilen işlemi görmek için üzerine gelin. **Genel** sekmesinin üstündeki bildirim altı saniye sonra kaybolur. Tıklayarak da kapatabilirsiniz.
- **Taşı** Windows’a seçilen çıkışı bildirir ve ek kopyaları kapatır. SoundBuff, uygulamanın oynayan asıl ses oturumlarını iki kez hedefte gördüğünde taşımayı doğrular. Oynatma durmuşsa doğrulama bekler. Uygulama önceki çıkışta kalırsa oynatmayı veya uygulamayı yeniden başlatın. Kendi ses aygıtını doğrudan seçen uygulamalar Windows tercihini yok sayabilir.
- **Kopyala** mevcut çıkışı korur. Her ek çıkış için tekrarlayın. SoundBuff çalışırken, seçilen işlemin sesini ve alt işlemlerini WASAPI üzerinden diğer aygıtlara iletir. Kopyanın sürgüsü hedefteki sesi ayrıca kısar. Kaynak uygulamanın sesini kısmanız kopyalara da yansıyabilir. Kaynak sessizde veya %0 ise kopyalar da susar. Bir kopyayı tek başına kısabilir veya **Kaldır** ile durdurabilirsiniz.
- **Sistem varsayılanına dön** uygulamanın çıkış atamasını ve kopyalarını kaldırır. Alttaki ortak ses seviyesi kutusu yalnızca seviyeleri paylaşır.
- Kopyalama için Windows 20348 veya daha yeni bir sürüm gerekir. Aygıtların gecikmeleri farklı olabilir. Korumalı veya özel moddaki akışların kopyalanması garanti edilmez.

### Uygulamaya özel ayarlar

**Uygulamalar** sekmesinde uygulamanın dişlisine tıklayın. Açılan küçük pencerenin sağ üstünden **Gelişmiş ayarlar**’ı seçin. Değişiklikler anında uygulanır ve otomatik kaydedilir. Aygıt ve efekt listeleri sayfanın üzerinde açılır. Liste dışına tıklayınca veya Esc tuşuna basınca liste kapanır. Başka bir pencereye geçip döndüğünüzde seçili sayfa korunur. Liste kapalıyken geri oku veya Esc uygulama listesine döner.

- **Varsayılan aygıt** yalnızca seçtiğiniz uygulamanın çıkış tercihini belirler. SoundBuff uygulamanın Windows ses oturumunu gördüğünde bu tercihi kontrol eder. Aygıt bağlı değilse Windows varsayılanını kullanır, tekrar bağlandığında seçimi geri yükler. Tercih ve gerçekten çalan aygıt ayrı gösterilir. Kendi çıkışını zorlayan uygulamalarda oynatmayı yeniden başlatmak gerekebilir.
- Aygıt listesinde her çıkışın **ani ses koruması** görünür. Bu ayar aynı çıkıştaki tüm uygulamalar için geçerlidir. Bir uygulamayı bu korumanın dışında tutmak için koruması kapalı başka bir fiziksel çıkış seçebilirsiniz.

- **Ses seviyesi**, **Uygulama ses sınırı** ve sessize alma düğmesi ana oturuma ve uygulamanın kopyalarına birlikte uygulanır. **Uygulama ses sınırı** aygıt değiştirildiğinde de geçerlidir. Eski kayıtlarda aynı uygulama için farklı sınırlar varsa SoundBuff en düşük sınırı kullanır. Sınırı değiştirdiğinizde veya kaldırdığınızda tüm çıkışlardaki kayıtlar güncellenir. Her çıkış ayrıca kendi aygıt sınırını korur. **Kayıtlı seviyeyi unut** uygulama üst sınırını korur. Windows taşınan bir oturumun sesini kısmayı reddederse SoundBuff gerçek seviyeyi gösterir ve sınırı uygulamayı tekrar dener. Uygulama listesindeki sürgülerle kopyaları ayrı ayrı ayarlayabilirsiniz.
- Ses çubuğunun taralı bölümü o anda kullanılamayan aralığı gösterir. Nedenini görmek için fareyi taramanın üzerine getirin. **Gelişmiş ayarlar → Uygulama** sayfasında aynı açıklama çubuğun altında sarı renkte görünür. Uygulama sınırını yükseltmek çıkışın genel sesini değiştirmez.
- **Pasife al** seçildiğinde SoundBuff o anki ses oturumunu bir kez %100’e getirir. Çıkış daha düşükse çıkışı yükseltmez. Ardından ses denetimi, otomatik aygıt seçimi, kopyalar ve uygulamaya bağlı sanal mikrofon aktarımı durur. Aygıt değişmez. Uygulama logosunun sağ üstündeki gri nokta ortak APO işlemesinin devam edebileceğini hatırlatır. Denetimi açınca kayıtlı ayarlar geri gelir.
- **Ani ses koruması** yalnızca kopyalarda, aygıtın kendi kazanç ve efektlerinden önce −6 dBFS sınırı uygular. **Ses efektleri ve ekolayzer** yine sadece kopyaları işler. Dört ekolayzer profili, yedi frekans bandı ve sekiz efekt bulunur. Henüz kopya yoksa ayarlar sonraki kopya için saklanır.
- **Mikrofon** sekmesi uygulama mikrofon kullanırken etkinleşir. Ayrı düzey ve sessize alma denetimleri için uygulamaya bağlı bir sanal giriş gerekir.

**Yükseltme doğrulanamadı** uyarısı, tek bir uygulama oynarken uygulama ve çıkış ses göstergeleri birkaç ölçümde birbirine çok yakın kaldığında görünür. Bu kontrol ses kaydetmez ve deneme sesi çalmaz. Windows ölçümü yükseltmeden önce yapabilir. Bu durumda gösterilen yüzde hedef ayardır. Sessizlik ve birden fazla ses kaynağı güvenilir karşılaştırmayı engeller.

Bir uygulama kendi sesini Windows karıştırıcısı üzerinden değiştirdiğinde SoundBuff, o ses oturumu boyunca uygulamanın seçtiği oranı korur. Genel sesi artırıp azaltmak bu oranı değiştirmez. SoundBuff’ta uygulamanın kendi sürgüsünü ayarladığınızda yeni seviye kaydedilir. Yeni oturumda kayıtlı seviye kullanılır.

### Çıkış efektleri

**Ayarlar → Ses işleme** bölümünden **Ses iyileştirme** anahtarını açıp **Efekt** listesinden seçim yapın. Efekt, ses profili ve ekolayzer ile birlikte seçili çıkışa uygulanır. Cihazlar için ortak ayarlar etkinse efekt de ortaktır. Çıkışın Equalizer APO bağlantısı gerekir.

- **Bas vurgusu**, **Parlak**, **Radyo** ve **Sinema** frekansları şekillendirir.
- **Çapraz besleme** sol ve sağ kanalı %18 oranında karıştırır. **Sol ↔ Sağ** iki kanalı değiştirir. **Geniş sahne** sağ kanala 8 ms gecikme ekler. Bu üç seçenek stereo çıkışlar içindir.
- **Kapalı** yalnızca seçilen efekti kaldırır. Ani ses koruması efektlerden sonra çalışır.

## Ses kaydı

**Genel → Kayıt** ve **Mikrofon → Kayıt** sağ üstte **Kayıt kaynakları** panelini açar. Soldaki simgeli düğmelerle ses çıkışını, mikrofonu ve uygulamaları tek tek veya birlikte seçin. Sağdaki listelerden aygıtı, mikrofonu ya da birden fazla uygulamayı seçebilirsiniz. Kayıt yalnızca **Kaydı başlat** düğmesine bastığınızda başlar.

Panelin dışına tıklarsanız veya fare üç saniye panelin dışında kalırsa panel küçülür. Küçülen simgeye veya **Kayıt seçimi** çubuğuna basarak seçtiğiniz kaynaklara geri dönebilirsiniz. × düğmesi seçimleri iptal eder. Kayıt sırasında ayrıntı panelinin küçülmesi kaydı etkilemez.

**Uygulama kaydı** listesinde önce öndeki uygulama, ardından son üç saniyede ses algılanan uygulamalar ve son olarak diğerleri alfabetik sırayla görünür. Sadece seçtiğiniz uygulamaların sesini almak için **Ses kaydı** seçimini kaldırın. Seçilen çıkışta çalan uygulamanın sesi ikinci kez eklenmez.

**Mikrofon** sekmesinden başlatılan kayıtta seçtiğiniz girişe SoundBuff mikrofon efektleri uygulanır. Mikrofonu başka bir uygulamanın kullanması gerekmez. Başlangıçta ilgili kaynak sessizde veya %0 düzeyindeyse kayıt başlamaz. Mikrofon izni ve bağlantısı kontrol edilir. Kayıt sırasında 15 saniye boyunca ses algılanmazsa uyarı çıkar. Ek kaynaklar çalarken de mikrofonun sessizliği ayrıca izlenir.

- Kayıt sırasında alttaki iki listeden çıkış aygıtlarını ve uygulamaları ekleyip çıkarabilirsiniz. Sesler tek dosyada birleşir. Seçili bir çıkıştan zaten gelen uygulama bağlantı simgesiyle işaretlenir. Böyle bir uygulamaya tıklarsanız o çıkışın tamamı yerine yalnızca bu uygulama seçilir. Aynı çıkıştan başka uygulamalar da ekleyebilirsiniz. Uygulama seçimi Windows’un işlem bazlı ses yakalama desteğini gerektirir.
- Genel ses kaydına mikrofon eklemek için sol sütunda **Ses çıkışları** altındaki **Ses girişleri** listesinden mikrofonunuzu seçin. Başlangıçta seçtiğiniz mikrofon da bu listede işaretlidir. Tekrar tıklayarak mikrofonu çıkarabilirsiniz. Bu seçim Windows’un varsayılan girişini değiştirmez. Eklenen mikrofonun bağlantısı kesilirse diğer kaynaklar kaydedilmeye devam eder.
- Kayıt sırasında **Genel** sekmesinde **Pasife al** düğmesinin yerinde, **Mikrofon** sekmesinde **Test et** düğmesinin yerinde **Duraklat** görünür. **Devam et** ile aynı dosyada sürdürün. Duraklatılan süre kayda eklenmez.
- Kayıt sırasında pencere ve yüzen düğme kırmızı çerçevelidir. Yüzde yerine süre görünür. Üst çubuk kayda dahil olan kaynak türlerini gösterir ve kaynaklar değişince güncellenir. Kaydı bitirmek için sayacın yanındaki kare düğmeye basın. Ana kartta kullanılan alan ve sınır, yüzen düğmede kaynak adları gösterilir. Sekmeleri gezebilirsiniz. Pencereyi küçültüp açınca kaydın başladığı sekmeye dönersiniz.
- **Kaydı bitir** düğmesine veya üstteki sayaca basınca Windows’un **Farklı Kaydet** penceresi açılır. İptal ederseniz SoundBuff silmeden önce onay ister. Mikrofon kaydında giriş kaybolursa, son kaynak kapanırsa, SoundBuff pasife alınırsa veya oturum kilitlenirse kayıt durur.

**Ayarlar → Kayıt** bölümünde Windows’un klasör seçicisinden konumu belirleyin. WAV veya MP3 biçimini, boyut sınırını ve isteğe bağlı süre sınırını seçin. Boyut için **MB** veya **GB**, süre için **dk** veya **saat** seçin. Birimi değiştirdiğinizde mevcut değer dönüştürülür. GB ve saat alanlarında virgül veya nokta ile ondalık değer girebilirsiniz. Sınırlar en yakın tam MB ve dakikaya yuvarlanır. Boyut aralığı 32–4095 MB ve süre aralığı 0–360 dakikadır. Enter ile veya alandan ayrıldığınızda kaydedilir. Esc son değişikliği geri alır. 0 dakika süre sınırını kapatır. Varsayılan süre 0 dakikadır. Duraklatılan süre sayılmaz. Boyut ve süre sınırlarından hangisine önce ulaşılırsa kayıt o noktada biter. **Kayıt bitince sorma** açıkken SoundBuff seçilen klasöre tarih ve saat içeren bir adla kaydeder. Aynı adlı dosya varsa sıra numarası ekler. Dosya ve sınır ayarları sonraki kayıt başladığında geçerli olur.

### Kayıt göstergesi

**Ayarlar → Kayıt → Sağ üstte göster** seçeneği ekranın sağ üstündeki göstergeyi açar. Görünüm değişiklikleri anında uygulanır.

- **Kırmızı nokta** kayıt sırasında yanıp söner, duraklatıldığında sabit sarıya döner. Üzerinden alttaki pencereye tıklayabilirsiniz.
- **Yüzen görünüm** süreyi ve kaydedilen kaynakları gösterir. **Yüzen simge** mikrofon veya hoparlör simgesini gösterir. İki görünüm için opaklığı ayrı ayrı değiştirebilirsiniz.
- **Otomatik simgeye küçült** açıkken yüzen görünüm önce küçük bir kartla açılır. Yüzen simge seçeneği doğrudan simgeyle açılır. Fareyi simgenin üzerine getirince küçük kart açılır. Fare ayrıldığında kart önce simgeye daralır, ardından seçtiğiniz opaklığa döner. Tıklayınca ayrıntılar açılır. Dışarıya tıkladığınızda veya fare üç saniye dışarıda kaldığında ayrıntılar da aynı sırayla küçülür. Opaklık %0 iken fareyi simgenin konumuna getirerek yeniden görünür hale getirebilirsiniz. Bu ayar kırmızı noktayı etkilemez.
- Karta veya simgeye tıklayarak kaynakları, süreyi ve kullanılan alanı görebilir, kaydı duraklatabilir, sürdürebilir veya bitirebilirsiniz. **Kaynakları ayarla** kayıt yapılan sekmeyi açar. **Kayıt ayarları** doğrudan ilgili ayarlara götürür.
- **Yalnızca kayıtta göster** kapalıysa yüzen kart veya simge kayıt dışında da görünür. Tıklayarak kayıt kaynaklarını seçebilirsiniz. Normal ses düğmesinin görünürlüğü bu seçenekten bağımsızdır.

Varsayılan 1 GB sınır, 48 kHz 16 bit stereo geçici WAV dosyasına uygulanır. Dakikada yaklaşık 11 MB kullanılır. Sınıra ulaşılınca kayıt biter. MP3 seçerseniz Windows kaydı bitirirken yerel olarak 192 kbit/sn biçimine dönüştürür. Dönüştürme sırasında geçici dosya ve son dosya için yeterli yer gerekir. MP3 oluşturulamazsa WAV kaydetme seçeneği sunulur. Geçici dosya işlem tamamlanınca silinir.

## Mikrofon

İlk kurulum tamamlandığında Windows mikrofon erişimi kapalıysa SoundBuff izin sayfasını açar. Mikrofon ve masaüstü uygulaması erişimini Windows’ta açın. Bu sayfaya Mikrofon sekmesindeki **İzin ayarları** düğmesinden de ulaşabilirsiniz. Erişim açıldığında **Test et** düğmesi geri gelir.

**Mikrofon** sekmesindeki aygıt seçimi SoundBuff’ın yönettiği girişi belirler. Windows varsayılanını takip edebilir veya belirli bir aygıt seçebilirsiniz. Seçilen aygıt ayrılırsa SoundBuff başka bir aygıta kendiliğinden geçmez. Üstteki %0–100 çubuğu ve sessize alma düğmesi seçili Windows girişini kullanan tüm uygulamaları etkiler. Arka plan göstergesi Windows’un bildirdiği sinyali gösterir.

**Test et** mikrofonu varsayılan çıkıştan canlı dinletir. Hoparlörde ötme oluşabileceği için kulaklık kullanın. Dosya oluşturmaz. Durdur düğmesi, mikrofonu sessize alma, çıkışı değiştirme, pencereyi gizleme veya küçültme ve Genel veya Uygulamalar sekmesine geçme testi sonlandırır. Ayarlar açıkken canlı dinleme devam eder. Ayarlar başlığındaki **Testi durdur** düğmesiyle sonlandırabilirsiniz.

### Mikrofon efektleri

**Ayarlar → Mikrofon** ekranındaki efektler başlangıçta kapalıdır. Efektler canlı teste, mikrofon kaydına ve bağladığınız sanal mikrofonlara uygulanır. Fiziksel girişi doğrudan kullanan uygulamalar bu efektleri almaz. Canlı arka plan göstergesi Windows girişindeki düzeyi gösterir.

- **Gürültü engelleme** sürekli arka plan seslerini azaltır. Azaltma miktarı −10 ile −30 dB arasında seçilebilir. Mikrofon ana ekranındaki anahtar aynı ayarı değiştirir. Satıra tıklayarak ayrıntıları açabilirsiniz.
- **Gürültü kapısı** sinyal eşiği geçtiğinde açılır. 150 ms bekleyip yumuşak biçimde kapanır. Kelimelerin başı kesiliyorsa eşiği düşürün.
- **Otomatik ses dengesi** konuşma seviyesini dengeler. **Kompresör** −12 dBFS üzerindeki tepeleri 4:1 oranında sıkıştırır.
- **Mikrofon yükseltme** açıldığında çubuğun ortası %100, sağ ucu %500 olur. %100’e kadar Windows seviyesi değişir. Üstünde yalnızca yazılım kazancı artar. Yüksek kazanç seste bozulma oluşturabilir. Özelliği kapatınca ek kazanç sıfırlanır.
- **Yankı engelleme** canlı test, mikrofon kaydı veya sanal aktarım sırasında varsayılan çıkışın sesini WASAPI üzerinden referans alır. Bu ses diske yazılmaz. Hoparlörden gelen sesin mikrofondaki etkisini azaltmaya çalışır. Gecikme ve aygıta göre sonuç değişir.

Gürültü engelleme, otomatik dengeleme veya yankı engelleme açıkken konuşma tek kanalda işlenip iki kanala gönderilir. Mikrofon testi için sanal kablo gerekmez.

**Ayarlar → Mikrofon → Ses işleme** altındaki **Ani ses koruması** yükseltme, ekolayzer ve efektlerden sonra her iki kanalın tepe değerini birlikte sınırlar. −1, −3, −6, −9 veya −12 dBFS seçebilirsiniz. Daha düşük değerler tepeleri daha fazla kısar. Kayıt aygıtında zaten bozulmuş sesi geri getiremez.

**Ayarlar → Mikrofon → Efektler ve denetim** bölümünden şu seçeneklere erişebilirsiniz.

- **Mikrofon efekti** için Radyo, Robot, Yankı, Tremolo, Sincap, Dev, Atari ve Mağara seçenekleri vardır. **Efekt şiddeti** %0 iken yalnızca seçili efektin katkısı kalkar, %100 iken tam efekt duyulur. Sincap sesi inceltir, Dev kalınlaştırır. Atari eski oyunların sesini, Mağara ise çoklu yansımaları taklit eder. Yankı, 180 ms gecikmeli tekrar ekler. Ses işleme bölümündeki yankı engelleme hoparlörden gelen sesi azaltır.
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

**Ayarlar → Kısayollar → Genel tuşlar** bölümünde **Kayıt göstergesini aç / kapat** ve **Yüzen düğmeyi aç / kapat** için ayrı tuşlar atayabilirsiniz. Kayıt göstergesini gizlemek kaydı durdurmaz. Yüzen düğmeyi gizlemek ses seviyesini değiştirmez.

Aynı bölümde **Ses çıkışı kaydı**, **Mikrofon kaydı** ve **Kaydı duraklat / sürdür** için tuş atayabilirsiniz. **Yüzen düğme → Küçük düğmeler** bölümünde kayıt komutlarını sol veya sağ küçük düğmeye atayabilirsiniz. İlk basış kaynak seçimini açar. **Kaydı başlat** ile onaylayın. Kayıt sırasında ilgili sekmenin kayıt komutunu kullanınca kayıt biter. Diğer kayıt komutu sürmekte olan kaydı kesmez.

**Bas-konuş / Bas-sustur** satırında soldan modu seçip sağdan tuş atayın. Bas-konuş atanınca seçili mikrofon sessize alınır ve yalnızca tuş tutulduğu sürece açılır. Bas-sustur tuşu bırakıldığında önceki durum geri gelir. Tuş atanmadığında iki mod da devre dışıdır. Atamayı × ile kaldırabilirsiniz. Bas-konuş ataması kaldırıldığında mikrofon kendiliğinden açılmaz. Bu komutlar aynı fiziksel girişi kullanan tüm uygulamalara etki eder.

**Ayarlar → Yüzen düğme → Küçük düğmeler** altında sol veya sağ küçük düğmeye **Mikrofon aç / kapat** atanabilir. Bas-konuş etkinken manuel açma devre dışıdır.

**Ayarlar → Kısayollar → Öndeki uygulama → Uygulama sesi kaydı** için tuş atayabilirsiniz. Kısayola bastığınız sırada önde olan uygulama kayıt kaynaklarına eklenir. **Kaydı başlat** ile onaylayın. Yalnızca o uygulama kaydediliyorsa aynı uygulama öndeyken kısayola yeniden basmak kaydı bitirir.

Kısayollar başlangıçta boştur. SoundBuff çalışırken, pencere gizli olsa da seçtiğiniz tuşlar Windows genelinde çalışır. Çakışma durumunda farklı bir birleşim seçin. Windows kayıt sırasında yeni birleşimi reddederse eski atama korunur.

- Ses açma, kısma ve sessize alma varsayılan ses çıkışını kullanır. Ses adımı ve sınırları **Uygulama → Ses düzeyi** bölümünden ayarlanır.
- Mikrofon kısayolu Mikrofon sekmesinde seçilen aygıtın sessiz durumunu değiştirir. Mikrofon kaydı başlatmaz.
- **Öndeki uygulama** bölümünde sesi artırma, azaltma, sessize alma ve mikrofonu açıp kapama işlemlerine ayrı tuşlar atayabilirsiniz. Kısayol tuşa basıldığında önde bulunan uygulamanın ses oturumlarını kullanır. Eşleşme bulunmazsa genel ses değişmez. Mikrofon kısayolu için bağlantı gerekir.
- Ani ses koruması, etkin çıkışın geçerli profilini kullanır. SoundBuff pasifken ses düzeyi ve koruma kısayolları devre dışıdır.
- SoundBuff’ı etkinleştirme, duraklatma, ana pencereyi ve karıştırıcıyı açma işlemlerine de tuş atayabilirsiniz.

## Yüzen düğme

Önizlemenin altındaki **Genel** sekmesinde görünürlük, konum, soluklaşma ve gizlenme ayarları bulunur. **Küçük düğmeler** sekmesinde görevleri değiştirirken önizleme güncellenir. Önizlemedeki sol veya sağ küçük düğmeye tıklayınca o düğmenin tek tık görev listesi açılır. Mevcut görev çalıştırılmaz.

**Ayarlar → Yüzen düğme → Küçük düğmeler** bölümünde sol ve sağ kısayolların tek tık görevini ve çift tık hedefini ayrı ayrı seçebilirsiniz. Çift tık menüsünden **Yok** seçerseniz pencereye geçiş kapanır. **Otomatik** seçildiğinde aygıt düğmesi Aygıtlar sayfasını, karıştırıcı Uygulamalar sekmesini açar. Sessize alma ve sabitleme varsayılan olarak pencere açmaz. Kısayola özel bir sekme atarsanız uygulamayı kapatma gibi işlemler çift tıklama süresi dolduğunda gerçekleşir.

## Canlı ses göstergesi

Genel ve Mikrofon sekmelerinde ses seviyesi yaklaşık 32 milisaniyede bir okunur. Ortadaki iki sütun son ölçümü gösterir. Diğer sütunlar aynı değeri daha kısa çizer. Ses düştüğünde yalnızca bir önceki seviyenin güncel seviyenin üstünde kalan blokları yarım saniye içinde saydamlaşarak kaybolur. Gösterge yeniden değiştiğinde eski iz hemen silinir.

Gösterge 10 sütun ve 10 sabit sıradan oluşur. Seviyeye göre renklendirme açıkken renkler aşağıdan yukarıya mavi, yeşil, sarı ve kırmızıya geçer. %100’de en yüksek ses 10. sıraya ulaşır. %100 ile %500 arasında bu sınırın üstüne 4 ek sıra çıkabilir. Bu sıralar ses yükseldiğinde giderek daha parlak kırmızı yanar ve boşken görünmez. Normal sıraların yeri ve aralığı değişmez.

Genel sekmesindeki [Windows çıkış ölçeri](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudiometerinformation) ana ses kısılmadan önceki sinyali ölçer. Mikrofon sekmesi seçilen girişin düzeyini izler. İki gösterge de yalnızca seviye bilgisi alır ve ses kaydetmez. Sessize alındığında, pencere küçültüldüğünde veya kart gizlendiğinde ölçüm durur.

**Uygulamalar** sekmesinde ve yüzen karıştırıcıda, ses sürgüsünün altındaki ince çubuk o uygulamanın anlık sesini gösterir. Bir uygulama birden fazla çıkışta çalıyorsa her kopya ayrı ölçülür. Genel çubuk o anda en güçlü olan sinyali izler.

**Ayarlar → Göstergeler** bölümünde Genel ve Mikrofon arka planlarını, Genel ses sürgüsünün altındaki ince çubuğu, uygulama ve yüzen karıştırıcı göstergelerini ayrı ayrı açabilir, renk ve belirginliği değiştirebilirsiniz. İnce çubukların kalınlığı ve düşüş hızı da ayarlanabilir.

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

İlk test geçici ayarlarla çalışır ve başarılı olduğunda result.txt dosyasına OK yazar. Kayıt testleri üretilmiş sinyalle karıştırmayı, sessizliği, boyut sınırını, WAV ve MP3 çıktısını sınar. İkinci test 64 bit Python ile ses işlemcisini bellekte sınar.

## Kaynaklar

- Ses.cs, ui.xaml ve ShellUI.cs ana pencereyi ve sistem tepsisini yönetir.
- Float.cs, float.xaml ve FloatMixer.cs yüzen denetimi oluşturur.
- SettingsTransfer.cs ayar yedeğini ve içe aktarma doğrulamasını yönetir.
- ChromeTabs.cs ve ChromeNativeHost.cs bağlı sekmeleri ve yerel iletişimi yönetir.
- Mixer.cs ve SessionAudio.cs uygulama seslerini yönetir.
- Recording.cs kayıt durumunu, WAV dosyasını ve Windows kayıt penceresini yönetir.
- RecordingMixer.cs WASAPI kaynaklarını karıştırır. RecordingUI.cs kaynak listelerini, ayarları ve uyarıları yönetir.
- RecordingPlan.cs kayıt öncesi kaynak seçimini ve denetimini yönetir.
- RecordingIndicator.cs sağ üstteki kayıt göstergesini, FolderPicker.cs Windows klasör seçicisini yönetir.
- Mp3Export.cs Windows’un yerleşik MP3 kodlayıcısını kullanır.
- MicPanel.cs, Microphone.cs ve MicStream.cs giriş seçimini, sanal mikrofonu ve test akışını yönetir.
- MicBehavior.cs kilit ve bildirimleri, AudioExtras.cs efekt ayarlarını, VoiceFx.cs mikrofon filtrelerini yönetir.
- Dynamics.c ses işlemcisinin kaynağıdır. Derleme betiği SesArtiDynamics.dll dosyasını uygulamaya gömer. DLL dosyasını yeniden derlemek için Zig kurulu bir ortamda `.\derle.ps1 -RebuildDynamics` komutunu çalıştırın.
- SoundBuff-Logo.svg vektör logodur. ses.ico Windows simgelerini içerir.

Önceki sürümlerin ayarlarıyla uyumluluk için bazı iç dosya adlarında SesArti adı korunmuştur.

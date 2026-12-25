# SoundBuff Android 0.1.0

Android 8.0 (API 26) ve üzeri için yerel Android uygulamasıdır. Hedef SDK 35. Windows ve Chrome ile aynı SoundBuff logosunu, koyu temayı ve mint vurguları kullanır.

## Özellikler

- Medya, zil, bildirim, alarm ve arama ses seviyelerini Android AudioManager üzerinden yönetir. Ses tuşları ve Android'in ses panelindeki gerçek medya seviyesi görünümde güncellenir. Android, arka planda fiziksel tuşların hangi ses kanalını değiştirdiğine karar verir.
- Yüzen düğme, kullanıcı üstte gösterme iznini verdiğinde diğer uygulamalar üzerinde medya yüzdesini gösterir. Sürüklenebilir, dokununca ses artırma, azaltma, sessize alma ve uygulamayı açma seçenekleri görünür. Ayarlardan opaklık ayarlanabilir.
- Ses yükseltme %100–500 (+0–20 dB) ve ekolayzır, Android'in sunduğu global ses efektleri üzerinden denenebilir. Bu efektler her telefonda veya her uygulamada çalışmayabilir. Kullanılabilirlik filtre denetimiyle belirlenir. Gerçek akustik sonuç ayrıca cihazda doğrulanmalıdır. Yükseltme ilk açılışta kapalıdır.
- Mikrofonu M4A/AAC, Android 10 ve üzerinde izin verilen medya akışlarını WAV olarak kaydedebilir. Medya kaydı için Android'in ekran/ses paylaşım onayı gerekir. Korunan veya kayda izin vermeyen yayınlar sessiz kalabilir. Kayıt duraklatma, sürdürme, bitirme, dinleme, dışa aktarma ve silme desteklenir. Her kayıt en çok 256 MB.
- Windows bağlantısı için ayarlarda hazırlık durumu gösterilir.

Bağımsız uygulama ses seviyeleri, ayrı uygulama çıkışına yönlendirme, sistem geneline garanti edilen yükseltme ve ani ses koruması standart Android API'lerinde cihazdan bağımsız şekilde sağlanamaz. Windows ile ses seviyesi eşitleme ve çift yönlü ses aktarımı sonraki geliştirme aşamasındadır.

## Derleme

JDK 17, Android SDK platform 35, Android Gradle Plugin 8.7.3 ve Gradle 8.9 gerekir. Android Studio'da bu klasörü açabilir veya Gradle ile derleyebilirsin.

```powershell
.\gradlew.bat assembleDebug
.\gradlew.bat lintDebug
```

APK: `app/build/outputs/apk/debug/app-debug.apk`. Bu APK geliştirme imzası kullanır. Üretim dağıtımı için kalıcı yayın imzası gerekir.

## Telefon üzerinde doğrulama

- Medya oynarken fiziksel ses tuşlarını değiştir, Genel ve yüzen düğme seviyesini karşılaştır.
- Yüzen düğmeyi farklı konumlara sürükle, genişlet ve uygulama açma / sessize alma denetimlerini kontrol et.
- Kısık seste ses efektlerinin gerçekten duyulup duyulmadığını kontrol et.
- Mikrofon ve izinli medya kaydını başlat, duraklat, sürdür, bitir ve dışa aktarılan dosyayı dinle.
- Ayarlar veya bildirim ile hizmeti kapatınca yüzen düğme ve efektlerin kaldırıldığını kontrol et.

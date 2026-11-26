# Fırat Speech

Türkçe veya İngilizce metni sesli okur, mikrofondan gelen konuşmayı ve seçilen WAV dosyasını yerel bir modelle yazıya çevirir.

**YMH219 Nesne Tabanlı Programlama** · Muhammed AHMED · 250541604

## Kullanılan teknolojiler

C#, .NET 10 ve Windows Forms. System.Speech 10.0.0, NAudio 2.2.1, Vosk 0.3.38. Windows masaüstü sesleri veya eSpeak NG seslendirme yapar. Tanıma için Vosk kullanılır.

## Kurulum ve çalıştırma

Windows 10/11 x64 üzerinde Git ve .NET 10 SDK gerekir. SDK kurulumunu `dotnet --list-sdks` ile kontrol edebilirsiniz. [Microsoft .NET 10 indirmeleri](https://dotnet.microsoft.com/download/dotnet/10.0)

```powershell
git clone https://github.com/MuhammedAHMED7/YMH219-SpeechApp.git
cd YMH219-SpeechApp
dotnet restore
dotnet build -c Release
dotnet run -c Release --no-build
```

Visual Studio'da .NET 10 destekli bir sürüm ve **.NET masaüstü geliştirme** iş yüküyle `SpeechApp.csproj` dosyasını açıp F5'e basabilirsiniz.

### Ses ve model kurulumu

**Dikte için** kullanacağınız model klasörlerini aşağıdaki konuma açın. İlk indirme sonrasında uygulama çevrimdışı çalışır. Komutları Windows PowerShell'de çalıştırabilirsiniz. [Vosk model listesi](https://alphacephei.com/vosk/models)

```powershell
$models = Join-Path $env:LOCALAPPDATA 'YMH219\Speech\models'
New-Item -ItemType Directory -Force $models | Out-Null
foreach ($name in 'vosk-model-small-tr-0.3', 'vosk-model-small-en-us-0.15') {
    $zip = Join-Path $env:TEMP "$name.zip"
    Invoke-WebRequest -UseBasicParsing "https://alphacephei.com/vosk/models/$name.zip" -OutFile $zip
    Expand-Archive -LiteralPath $zip -DestinationPath $models -Force
}
```

**Sesli okuma için** seçtiğiniz dilde bir Windows masaüstü SAPI sesi veya eSpeak NG gerekir. Windows Ayarları'ndaki Dil ve Konuşma seçeneklerinden uygun ses paketini kurduktan sonra uygulamayı yeniden açın. Listede ses görünmezse Windows için x64 eSpeak NG kurulumunu kullanın. Uygulama `%ProgramFiles%\eSpeak NG\espeak-ng.exe` yoluna veya `%LOCALAPPDATA%\YMH219\Speech\espeak` altına bakar. Taşınabilir kullanımda `espeak-ng-data` klasörünü yürütülebilir dosyanın yanında tutun. Bu cihazda doğrulanan sürüm 1.51'dir. [eSpeak NG Windows paketi](https://github.com/espeak-ng/espeak-ng/releases/tag/1.51)

**Mikrofon için** Windows Ayarları → Gizlilik ve güvenlik → Mikrofon altında masaüstü uygulamalarına izin verin. Ses ayarlarında varsayılan giriş ve çıkış aygıtlarını seçin.

## Temel özellikler ve kullanım

1. **Dil** alanında Türkçe veya English seçin. Ses listesinde bu dile ait motorlar görünür.
2. Metin girin, sesi seçin ve **Sesli oku** düğmesine basın. **Durdur** aktif işlemi sonlandırır. **Temizle** metin alanını boşaltır.
3. **Mikrofonu başlat** ile dinlemeyi açın. Alt çubukta mikrofonun dinlediği görünür. Kısa aralar vererek konuşun. Tamamlanan sözcükler alana eklenir. **Durdur** kalan sonucu işler.
4. **WAV çözümle** ile bir WAV dosyasını aynı seçili dilde çözümleyebilirsiniz. Yeni sonuç önceki metnin sonuna eklenir.

Mikrofon menüsünden Windows varsayılan girişini veya listelenen bir aygıtı seçin. Giriş seviyesi dinleme sırasında sinyali gösterir. Varsayılan mikrofon Windows’ta sessizdeyse uygulama bunu bildirir. **Windows mikrofon sessizini aç** düğmesi varsayılan girişin sistem genelindeki sessiz durumunu değiştirir. Düşük girişte seçili aygıtı, donanım sessiz düğmesini ve Windows giriş düzeyini kontrol edin.

## Sınıflar ve sorumluluklar

`VoiceStudio` seçili dilin seslerini bulur, metni yerel olarak geçici WAV'a dönüştürür, oynatır ve geçici dosyayı siler. `Dictation` mikrofonu ya da dosyayı 16 kHz tek kanallı PCM olarak Vosk'a verir. `MainForm` aynı anda tek işlem yürütür, durumu gösterir ve iptali yönetir.

## Ekran görüntüleri

![İngilizce WAV dosyasının çözümleme sonucu](docs/ekran-1.png)

![Türkçe insan sesiyle merhaba sonucunun görüntüsü](docs/ekran-2.png)

## Test ve bilinen sınırlamalar

**Sesli okuma.** İngilizcede Microsoft David Desktop, Türkçede eSpeak NG ile ses üretimi ve Windows oynatma işlemi tamamlandı.

**WAV dosyasıyla tanıma.** “one two three four five” İngilizce modelde doğru çözüldü. Türkçe insan sesiyle kaydedilmiş “merhaba” doğru çözüldü. eSpeak NG ile üretilen “bir iki üç dört beş” için model “belki de” döndürdü. Türkçe sentetik sayı dizisi hatalı tanındı. Kullanılan insan sesi yalnız geçici test klasöründe işlendi. [ToprakM, Lingua Libre ses örneği](https://commons.wikimedia.org/wiki/File:LL-Q256_(tur)-ToprakM-merhaba.wav)

**Gerçek mikrofon.** Cihazın giriş aygıtı açılıp dinleme ve durdurma döngüsü tamamlandı. Hoparlörden çalınan “merhaba” mikrofon üzerinden doğrulanamadı. Varsayılan mikrofonun Windows’ta sessiz olduğu durumda uyarının dinlemeden önce göründüğü doğrulandı. Sessizlik ve tam ölçekli PCM örnekleriyle seviye göstergesinin uç değerleri sınandı. Canlı insan konuşmasıyla doğruluk ölçümü yapılmadı. Mikrofon akışı bellekte işlenir.

Eksik mikrofon, okunamayan ses dosyası veya kurulu olmayan dil modeli durum çubuğunda bildirilir. Yaygın PCM WAV dosyalarıyla deneyin. Windows’un kod çözücü desteği diğer biçimleri sınırlayabilir.

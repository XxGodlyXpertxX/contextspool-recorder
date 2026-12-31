<p align="center"><img src="../../../docs/branding/readme-banner.png" alt="ContextSpool" width="900"></p>

<p align="center">
  <a href="../../../README.md">English</a> ·
  <a href="../fa/README.md">فارسی</a> ·
  <a href="../es/README.md">Español</a> ·
  <a href="../zh-Hans/README.md">简体中文</a> ·
  <a href="../ru/README.md">Русский</a> ·
  <a href="../ar/README.md">العربية</a> ·
  <a href="../de/README.md">Deutsch</a> ·
  <a href="../fr/README.md">Français</a> ·
  <a href="../pt-BR/README.md">Português</a> ·
  <a href="../ja/README.md">日本語</a> ·
  <a href="../ko/README.md">한국어</a> ·
  <a href="../tr/README.md">Türkçe</a>
</p>

<p align="center">
  <img src="../../../docs/branding/source-badge.svg" alt="Source">
  <img src="../../../docs/branding/platform-badge.svg" alt="Windows x64">
  <img src="../../../docs/branding/license-badge.svg" alt="Apache-2.0">
</p>

# ContextSpool

Çevrimdışı öncelikli bir uygulama uçuş kaydedicisi. Yapılandırılmış olayları sınırlı bir geçmişte kaydedin, anlık görüntüyü kullanıcıyla inceleyin ve dışa aktarılan paketi Studio’da açın.

## Kurulum

Masaüstü derlemesi Windows x64 içindir. Git ve bu depoya erişim gerekir. Komutları PowerShell’de çalıştırın.

**Kaynağı klonla**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**Depoya gir**

```powershell
cd contextspool-publication
```

**Yerel olarak derle ve kur**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

Kurulum araçları, kaynak karmalarını ve disk alanını denetler. Eksik bağımlılıkları winget ile kurmadan önce ayrı ayrı onay ister. Bağımlılıkları elle kurduysanız aşağıdaki seçeneği kullanın.

**Elle kurulan bağımlılıklar**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>Ön koşullar ve CMD</summary>

Rust 1.89+ ve MSVC x64, Cargo, Visual Studio C++ Build Tools, Windows SDK ve .NET SDK 8 ve 10 gerekir. Python 3.11 isteğe bağlı doğrulamalar içindir. PowerShell yürütme ilkeleri geçerliliğini korur.

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**Derlemeden denetle**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[Kurulum](../../../docs/INSTALLATION.md)

</details>

## Başlatma

Kurulumdan sonra kaynak dizininden çalıştırın. Başlatıcı en son tamamlanan varsayılan kurulumu seçer.

**Studio’yu başlat**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## Örnek kullanımı

Birlikte gelen sentetik raporu Studio’da açın.

**Örneği aç**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## Güncelleme

Depoyu güncelleyin ve ayrı bir kurulum oluşturun. Önceki kurulumlar ve kullanıcı raporları korunur.

**Kaynağı güncelle**

```powershell
git pull --ff-only
```

**Yeni kurulum oluştur**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## Kaldırma

Önce Studio’yu kapatın. Yalnızca karması eşleşen dosyalar silinir; değiştirilen ve eklenen dosyalar korunur. Özel yollar ve kurtarma kurulum kılavuzundadır.

**Kaldırmayı önizle**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**Kurulumu kaldır**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## ContextSpool’u neden oluşturdum

Bir masaüstü uygulaması hata vermeden hemen önce ne olduğunu görebilmek ve kullanıcıya tanılama verilerini paylaşmadan önce inceleme olanağı vermek istedim. Uzun metin günlüklerinde arama yapmak zaman alabilir ve gerekenden fazla veri açığa çıkarabilir.

ContextSpool yapılandırılmış olayların sınırlı bir geçmişini tutar. Kodları, önem düzeylerini ve tam sayı değerlerini uygulama belirler. Studio sıralamayı gösterir, Reporter ise dışa aktarmadan önce anlık görüntüyü incelemeyi sağlar. Ayrıntılı iletiler için metin günlükleri yararlıdır. Etiketler ve değerler hassas olabilir; paylaşmadan önce kontrol edin.

## Kaydın incelenmesine

1. Olayları Rust SDK veya sürümlü C ABI ile kaydedin.
2. Değişmez anlık görüntüyü uygulamada veya Reporter denetiminde inceleyin.
3. Onaydan sonra yeni bir yerel ZIP hedefi seçin.
4. Paketi Studio’da salt okunur açın; karma tutarlılığını ve oturumları denetleyin.

![Mimari](../../../docs/branding/architecture.png)

Gösterim sentetik veri kullanır. [Örnek kullanımı](../../../docs/tutorials/images/contextspool-workflow.gif) · [Örneği aç](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio yerel paketleri salt okunur açar. Genel görünüm olayları, önem düzeylerini ve sayaçları özetler. Olayları görmek için yoğunluk grafiğinde bir aralık seçin.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. Üst çubuk çevrimdışı durumunu ve Open bundle seçeneğini gösterir.
2. Oturum panelini daraltın.
3. Olay, uyarı, hata ve oturum sayılarını görün.
4. Bir aralık seçin; renk en yüksek önem düzeyini gösterir.
5. Uygulama ve rapor metaverilerini denetleyin.

### Olayları inceleme

Olayları arayın, önem düzeyi veya türe göre filtreleyin, alanları ve özgün JSON’u inceleyin.

![Olayları inceleme](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. Arayın ve düzey veya türe göre filtreleyin; Reset filtreleri temizler.
2. Yoğunluk grafiğini ve açıklamayı okuyun.
3. Hatalar arasında gezin veya bağlamı gösterin; seçici kapsamı belirler.
4. İncelemek için bir satır seçin.
5. Details ve Raw JSON arasında geçin.

### Paket içeriği

Ayrıntılar manifesti, karmaları ve veri bildirimlerini gösterir. Eşleşen karmalar tutarlılığı gösterir, gönderenin kimliğini doğrulamaz.

![Paket içeriği](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. Doğrulama sonucunu okuyun.
2. Dosya boyutlarını, karmaları ve durumu inceleyin.
3. Metaverileri ve veri bildirimlerini denetleyin.
4. Manifest, olaylar, zaman çizelgesi ve istatistikler arasında geçin.
5. Önizlemede arayın ve kopyalama denetimlerini kullanın.

## Reporter

Reporter, ana uygulamaya entegre bir inceleme denetimidir. Olay, istatistik ve ham veri görünümleri sunar. Dışa aktarma için yerel hedef ve açık onay gerekir. Otomatik yükleme yapmaz.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. Veri açıklamasını ve rapor özetini okuyun.
2. Sekmeleri ve filtreleri inceleyin.
3. Yeni bir yerel ZIP seçin.
4. Anlık görüntüyü incelediğinizi onaylayın.
5. Onaylanan raporu dışa aktarın veya iptal edin.

<details>
<summary>Açık tema önizlemeleri</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## SDK entegrasyonu

SDK WPF olmadan çalışır. Birlikte çalışma kılavuzunda Rust, C, C++ ve C# örnekleri, yerel kitaplık kurulumu ve tanıtıcı sahipliği anlatılır. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**Yerel SDK paketi**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

Kaynaktan kurulumdan sonra sağlama toplamlarıyla yerel bir NuGet paketi oluşturun. Kullanım için paketleme kılavuzuna bakın. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## Elle derleme

Derleme kılavuzu araç sürümlerini, yerel ve masaüstü derlemelerini ve doğrulamayı açıklar. Doğrulanmamış MSI ve taşınabilir ikililer dağıtılmaz. [BUILD.md](../../../docs/BUILD.md)

## Mimari

Mimari belgeleri sınırlı depolamayı, döndürmeyi ve anlık görüntü sahipliğini açıklar. Raporlar şifrelenmez; paylaşmadan önce etiketleri ve değerleri inceleyin. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

Doğrulama notları önceki sonuçları açık kontrollerden ayırır. Bağımsız inceleme ve korumalı Windows 11 kurulum testleri hâlâ bekleniyor. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## Katkı ve güvenlik

Bakımı GodlyXpert yürütür. Katkı ve güvenlik yönergelerini okuyun; gerçek raporları açık sorunlara eklemeyin. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

ContextSpool’un özgün kaynak kodu Apache-2.0 lisanslıdır. Bağımlılık bildirimlerine bakın. Marka ve görüntüler için sahip onayı gereklidir. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## Çeviriler

<p align="center">
  <a href="../../../README.md">English</a> ·
  <a href="../fa/README.md">فارسی</a> ·
  <a href="../es/README.md">Español</a> ·
  <a href="../zh-Hans/README.md">简体中文</a> ·
  <a href="../ru/README.md">Русский</a> ·
  <a href="../ar/README.md">العربية</a> ·
  <a href="../de/README.md">Deutsch</a> ·
  <a href="../fr/README.md">Français</a> ·
  <a href="../pt-BR/README.md">Português</a> ·
  <a href="../ja/README.md">日本語</a> ·
  <a href="../ko/README.md">한국어</a> ·
  <a href="../tr/README.md">Türkçe</a>
</p>

<p>İngilizce kaynak: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [Çeviri kılavuzu](../../../docs/translations/README.md)</p>


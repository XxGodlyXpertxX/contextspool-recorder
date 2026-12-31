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

<div dir="rtl" align="right">

# ContextSpool

ضبط‌کننده پرواز برنامه با اولویت کار آفلاین. رویدادهای ساخت‌یافته را در محدوده‌ای مشخص ثبت کنید، تصویر لحظه‌ای را با کاربر مرور کنید و بسته خروجی را در Studio ببینید.

## نصب

ساخت دسکتاپ برای Windows x64 است. Git و دسترسی به این مخزن لازم است. فرمان‌ها را در PowerShell اجرا کنید.

**دریافت منبع**

<div dir="ltr" align="left">

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

</div>

**ورود به پوشه**

<div dir="ltr" align="left">

```powershell
cd contextspool-publication
```

</div>

**ساخت و نصب محلی**

<div dir="ltr" align="left">

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

</div>

راه‌انداز ابزارها، هش‌های منبع و فضای دیسک را بررسی می‌کند و برای نصب وابستگی‌های مفقود از طریق winget جداگانه اجازه می‌گیرد. اگر وابستگی‌ها را خودتان نصب کرده‌اید، گزینه زیر را به کار ببرید.

**وابستگی‌های دستی**

<div dir="ltr" align="left">

```powershell
.\scripts\Setup-ContextSpool.ps1
```

</div>

<details>
<summary>پیش‌نیازها و CMD</summary>

Rust 1.89 یا جدیدتر با MSVC x64، Cargo، ابزارهای C++ ویژوال استودیو، Windows SDK و SDKهای .NET 8 و 10 لازم‌اند. Python 3.11 برای اعتبارسنجی اختیاری است. سیاست اجرای PowerShell برقرار می‌ماند.

**CMD**

<div dir="ltr" align="left">

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

</div>

**بررسی بدون ساخت**

<div dir="ltr" align="left">

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

</div>

[نصب](../../../docs/INSTALLATION.md)

</details>

## راه‌اندازی

از پوشه منبع پس از نصب اجرا کنید. راه‌انداز آخرین نصب کامل پیش‌فرض را انتخاب می‌کند.

**اجرای Studio**

<div dir="ltr" align="left">

```powershell
.\scripts\Start-ContextSpool.ps1
```

</div>

## نمونه

گزارش ساختگی همراه پروژه را در Studio باز کنید.

**باز کردن نمونه**

<div dir="ltr" align="left">

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

</div>

## به‌روزرسانی

مخزن را به‌روز کنید و نصب جداگانه‌ای بسازید. نصب‌های قبلی و گزارش‌های کاربر حفظ می‌شوند.

**به‌روزرسانی منبع**

<div dir="ltr" align="left">

```powershell
git pull --ff-only
```

</div>

**ساخت نصب جدید**

<div dir="ltr" align="left">

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

</div>

## حذف نصب

ابتدا Studio را ببندید. حذف فقط فایل‌های مطابق هش را پاک می‌کند؛ فایل‌های تغییرکرده و افزوده حفظ می‌شوند. مسیر سفارشی و بازیابی نصب نیمه‌تمام در راهنمای نصب آمده است.

**پیش‌نمایش حذف**

<div dir="ltr" align="left">

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

</div>

**حذف نصب**

<div dir="ltr" align="left">

```powershell
.\scripts\Remove-ContextSpool.ps1
```

</div>

## دلیل ساخت ContextSpool

می‌خواستم راهی عملی برای دیدن رویدادهای پیش از خرابی یک برنامه دسکتاپ داشته باشم و کاربر بتواند پیش از اشتراک‌گذاری، اطلاعات تشخیصی را مرور کند. جست‌وجو در لاگ‌های متنی طولانی زمان‌بر است و ممکن است داده‌های بیشتری از حد نیاز را آشکار کند.

ContextSpool تاریخچه‌ای محدود از رویدادهای ساخت‌یافته نگه می‌دارد. برنامه کد، شدت و مقدار صحیح را تعیین می‌کند؛ Studio ترتیب رویدادها را نشان می‌دهد و Reporter امکان بازبینی تصویر لحظه‌ای پیش از خروجی را فراهم می‌کند. لاگ متنی همچنان برای پیام‌های دقیق مفید است. برچسب‌ها و مقادیر ممکن است حساس باشند؛ پیش از اشتراک‌گذاری آن‌ها را بررسی کنید.

## از ضبط تا بررسی

1. رویدادها را از SDK Rust یا C ABI ثبت کنید. صف محدود ممکن است رویدادها را رد کند یا از دست بدهد.
2. تصویر تغییرناپذیر را در برنامه یا کنترل Reporter مرور کنید.
3. پس از تأیید همان تصویر، مقصد ZIP محلی جدیدی انتخاب کنید.
4. بسته را فقط خواندنی در Studio باز کنید، سازگاری هش‌ها و نشست‌ها را بررسی کنید.

![معماری](../../../docs/branding/architecture.png)

نمایش گردش کار از داده‌های ساختگی استفاده می‌کند. [نمونه](../../../docs/tutorials/images/contextspool-workflow.gif) · [باز کردن نمونه](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio بسته‌های محلی را فقط خواندنی باز می‌کند. نمای کلی شمار رویدادها، شدت و شمارنده‌ها را نشان می‌دهد. بازه نمودار را برای دیدن رویدادها انتخاب کنید.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. نوار بالا وضعیت آفلاین و Open bundle را نشان می‌دهد.
2. پنل نشست‌ها را جمع کنید.
3. تعداد رویدادها، هشدارها، خطاها و نشست‌ها را ببینید.
4. بازه نمودار تراکم را انتخاب کنید؛ رنگ بالاترین شدت هر بازه است.
5. فراداده برنامه و گزارش را بررسی کنید.

### بررسی رویدادها

رویدادها را جست‌وجو و بر اساس شدت یا نوع فیلتر کنید. بازرس فیلدها و JSON اصلی را نمایش می‌دهد.

![بررسی رویدادها](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. جست‌وجو و فیلتر شدت یا نوع؛ Reset فیلترها را پاک می‌کند.
2. نمودار تراکم و راهنمای شدت را بخوانید.
3. بین خطاها حرکت کنید یا رویدادهای نزدیک را ببینید؛ انتخابگر اندازه زمینه را تعیین می‌کند.
4. برای بازرسی رویداد یک ردیف را انتخاب کنید.
5. بین Details و Raw JSON جابه‌جا شوید.

### محتویات بسته

جزئیات گزارش شامل manifest، هش‌ها و اعلان داده‌هاست. تطابق هش فقط سازگاری را ثابت می‌کند و هویت فرستنده را تأیید نمی‌کند.

![محتویات بسته](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. نتیجه بررسی محتوای بسته را بخوانید.
2. اندازه، هش و وضعیت فایل‌ها را ببینید.
3. فراداده و اعلان داده‌ها را بررسی کنید.
4. بین manifest، رویدادها، timeline و آمار جابه‌جا شوید.
5. پیش‌نمایش را جست‌وجو و از کنترل‌های کپی استفاده کنید.

## Reporter

Reporter کنترل بازبینی درون برنامه میزبان است. نماهای رویداد، آمار و داده خام دارد و پیش از خروجی مقصد محلی و رضایت صریح می‌خواهد. بارگذاری خودکار ندارد.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. اعلان داده‌ها و خلاصه گزارش را بخوانید.
2. زبانه‌ها و فیلترها را بررسی کنید.
3. برای ZIP محلی جدید مقصد انتخاب کنید.
4. بازبینی تصویر را تأیید کنید.
5. گزارش تأییدشده را صادر کنید یا انصراف دهید.

<details>
<summary>پیش‌نمایش روشن</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## یکپارچه‌سازی SDK

SDK مستقل از WPF است. راهنمای interop نمونه‌های Rust، C، C++ و C# و مالکیت handle را توضیح می‌دهد. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

<div dir="ltr" align="left">

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

</div>

**بسته محلی SDK**

<div dir="ltr" align="left">

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

</div>

پس از نصب از منبع، بسته NuGet محلی همراه هش بسازید. راهنمای بسته‌بندی روش مصرف را شرح می‌دهد. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## ساخت دستی

نسخه‌های ابزارها، ساخت بومی و دسکتاپ و فرمان‌های اعتبارسنجی در راهنمای ساخت آمده‌اند. MSI و نسخه قابل حمل تأییدنشده توزیع نمی‌شوند. [BUILD.md](../../../docs/BUILD.md)

## معماری

معماری، ذخیره‌سازی محدود، چرخش و مالکیت تصویر را شرح می‌دهد. گزارش‌ها رمزگذاری نشده‌اند؛ پیش از اشتراک‌گذاری برچسب‌ها و مقادیر را بررسی کنید. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

یادداشت‌های احراز صلاحیت نتایج قبلی را از بررسی‌های باقی‌مانده جدا می‌کنند. بررسی مستقل و آزمون محافظت‌شده نصب در Windows 11 هنوز باز است. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## مشارکت و امنیت

نگهدارنده GodlyXpert است. راهنمای مشارکت و سیاست امنیتی را بخوانید؛ گزارش واقعی را در issue عمومی نگذارید. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

کد منبع اصلی ContextSpool تحت مجوز Apache-2.0 است. اعلان‌های وابستگی را ببینید. برند و تصاویر همچنان به تأیید مالک نیاز دارند. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## ترجمه‌ها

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

<p>منبع انگلیسی: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [راهنمای ترجمه](../../../docs/translations/README.md)</p>

</div>

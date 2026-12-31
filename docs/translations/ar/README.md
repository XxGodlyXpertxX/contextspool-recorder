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

مسجل طيران للتطبيقات يعمل محليًا دون اتصال. سجّل أحداثًا منظمة ضمن سجل محدود، وراجع لقطة مع المستخدم، وافحص الحزمة المصدّرة في Studio.

## التثبيت

بناء سطح المكتب مخصص لـ Windows x64. تحتاج إلى Git والوصول إلى هذا المستودع. نفّذ الأوامر في PowerShell.

**استنساخ المصدر**

<div dir="ltr" align="left">

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

</div>

**الدخول إلى المستودع**

<div dir="ltr" align="left">

```powershell
cd contextspool-publication
```

</div>

**البناء والتثبيت محليًا**

<div dir="ltr" align="left">

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

</div>

يتحقق الإعداد من الأدوات وبصمات المصدر ومساحة القرص، ويطلب موافقتك على كل تبعية مفقودة عبر winget. إذا ثبّت التبعيات يدويًا فاستخدم الخيار التالي.

**استخدام تبعيات يدوية**

<div dir="ltr" align="left">

```powershell
.\scripts\Setup-ContextSpool.ps1
```

</div>

<details>
<summary>المتطلبات و CMD</summary>

يلزم Rust 1.89 أو أحدث مع MSVC x64 وCargo وأدوات Visual Studio C++ وWindows SDK وإصدارات .NET SDK 8 و10. يستخدم Python 3.11 للتحقق الاختياري. تظل سياسات تنفيذ PowerShell سارية.

**CMD**

<div dir="ltr" align="left">

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

</div>

**التحقق دون بناء**

<div dir="ltr" align="left">

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

</div>

[التثبيت](../../../docs/INSTALLATION.md)

</details>

## التشغيل

شغّل من مجلد المصدر بعد التثبيت. يختار المشغّل أحدث تثبيت افتراضي مكتمل.

**تشغيل Studio**

<div dir="ltr" align="left">

```powershell
.\scripts\Start-ContextSpool.ps1
```

</div>

## استخدام المثال

افتح التقرير الاصطناعي المرفق في Studio.

**فتح المثال**

<div dir="ltr" align="left">

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

</div>

## التحديث

حدّث المستودع وأنشئ تثبيتًا منفصلًا. تبقى التثبيتات السابقة وتقارير المستخدم.

**تحديث المصدر**

<div dir="ltr" align="left">

```powershell
git pull --ff-only
```

</div>

**إنشاء تثبيت جديد**

<div dir="ltr" align="left">

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

</div>

## إزالة التثبيت

أغلق Studio أولًا. تحذف الإزالة الملفات المطابقة لبصماتها فقط وتحفظ الملفات المعدلة والمضافة. يشرح دليل التثبيت المسارات والاسترداد.

**معاينة الإزالة**

<div dir="ltr" align="left">

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

</div>

**إزالة التثبيت**

<div dir="ltr" align="left">

```powershell
.\scripts\Remove-ContextSpool.ps1
```

</div>

## لماذا أنشأت ContextSpool

أردت طريقة عملية لمعرفة ما حدث قبل تعطل تطبيق سطح المكتب، مع تمكين المستخدم من مراجعة بيانات التشخيص قبل مشاركتها. قد يستغرق البحث في السجلات النصية الطويلة وقتًا، وقد تتضمن بيانات أكثر مما تحتاجه الحالة.

يحتفظ ContextSpool بسجل محدود من الأحداث المنظمة. يحدد التطبيق الرموز ومستويات الشدة والقيم الصحيحة؛ ويعرض Studio تسلسل الأحداث، بينما يتيح Reporter مراجعة اللقطة قبل تصديرها. تبقى السجلات النصية مفيدة للرسائل التفصيلية. قد تكون التسميات والقيم حساسة، فراجعها قبل المشاركة.

## من التسجيل إلى الفحص

1. سجّل الأحداث باستخدام Rust SDK أو C ABI.
2. راجع لقطة غير قابلة للتغيير في التطبيق أو عنصر Reporter.
3. بعد الموافقة على اللقطة اختر ملف ZIP محليًا جديدًا.
4. افتح الحزمة للقراءة فقط في Studio وتحقق من اتساق البصمات والجلسات.

![البنية](../../../docs/branding/architecture.png)

تستخدم العروض بيانات اصطناعية. [استخدام المثال](../../../docs/tutorials/images/contextspool-workflow.gif) · [فتح المثال](../../../docs/tutorials/sample-synthetic.zip)

## Studio

يفتح Studio الحزم المحلية للقراءة فقط. يعرض الملخص الأحداث والشدة والعدادات. اختر فترة في مخطط الكثافة لاستكشاف أحداثها.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. يعرض الشريط العلوي حالة عدم الاتصال وOpen bundle.
2. اطوِ لوحة الجلسات.
3. راجع أعداد الأحداث والتحذيرات والأخطاء والجلسات.
4. اختر فترة في مخطط الكثافة، ويشير اللون إلى أعلى شدة.
5. تحقق من بيانات التطبيق والتقرير.

### استكشاف الأحداث

ابحث في الأحداث وصفّها حسب الشدة أو النوع وافحص الحقول وJSON الأصلي.

![استكشاف الأحداث](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. ابحث وصفّ حسب المستوى أو النوع، ويمسح Reset المرشحات.
2. اقرأ مخطط الكثافة ودليل الشدة.
3. تنقل بين الإخفاقات أو اعرض السياق ويحدد المحدد حجمه.
4. اختر صفًا لفحص الحدث.
5. بدّل بين Details وRaw JSON.

### محتويات الحزمة

تعرض التفاصيل البيان والبصمات وإقرارات البيانات. تطابق البصمات يثبت الاتساق ولا يوثّق هوية المرسل.

![محتويات الحزمة](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. اقرأ نتيجة التحقق.
2. راجع أحجام الملفات وبصماتها وحالتها.
3. تحقق من البيانات الوصفية وإقرارات البيانات.
4. بدّل بين البيان والأحداث والخط الزمني والإحصاءات.
5. ابحث في المعاينة واستخدم أدوات النسخ.

## Reporter

Reporter عنصر مراجعة مدمج في التطبيق المضيف، يعرض الأحداث والإحصاءات والبيانات الخام. يتطلب وجهة محلية وموافقة صريحة قبل التصدير. لا يرفع البيانات تلقائيًا.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. اقرأ إفصاح البيانات وملخص التقرير.
2. راجع علامات التبويب والمرشحات.
3. اختر ZIP محليًا جديدًا.
4. أكد مراجعة اللقطة.
5. صدّر التقرير المعتمد أو ألغِ.

<details>
<summary>معاينات السمة الفاتحة</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## تكامل SDK

يعمل SDK دون WPF. يشرح دليل التشغيل البيني أمثلة Rust وC وC++ وC# وإعداد المكتبة الأصلية وملكية المقابض. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

<div dir="ltr" align="left">

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

</div>

**حزمة SDK محلية**

<div dir="ltr" align="left">

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

</div>

بعد التثبيت من المصدر أنشئ حزمة NuGet محلية مع بصماتها. يشرح دليل الحزم كيفية استخدامها. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## البناء اليدوي

يوضح دليل البناء إصدارات الأدوات والبناء الأصلي وسطح المكتب والتحقق. لا يتم توزيع MSI أو الملفات المحمولة غير المؤهلة. [BUILD.md](../../../docs/BUILD.md)

## البنية

تشرح البنية التخزين المحدود والتدوير وملكية اللقطة. التقارير غير مشفرة؛ راجع التسميات والقيم قبل المشاركة. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

تفصل ملاحظات التأهيل النتائج السابقة عن الفحوص المفتوحة. لا تزال المراجعة المستقلة واختبارات المثبّت المحمية على Windows 11 معلقة. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## المساهمة والأمان

يتولى GodlyXpert صيانة المشروع. اقرأ إرشادات المساهمة والأمان ولا ترفق تقارير حقيقية بمشكلات عامة. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

يُرخّص الكود المصدري الأصلي لـ ContextSpool بموجب Apache-2.0. راجع إشعارات التبعيات. تظل العلامة والصور خاضعة لموافقة المالك. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## الترجمات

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

<p>المصدر الإنجليزي: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [دليل الترجمة](../../../docs/translations/README.md)</p>

</div>

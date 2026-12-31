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

Автономный регистратор событий приложения. Записывайте структурированные события в ограниченную историю, проверяйте снимок вместе с пользователем и изучайте пакет в Studio.

## Установка

Настольная сборка рассчитана на Windows x64. Нужны Git и доступ к этому репозиторию. Выполните команды в PowerShell.

**Клонировать исходники**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**Перейти в каталог**

```powershell
cd contextspool-publication
```

**Собрать и установить**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

Установка проверяет инструменты, хеши исходников и место на диске. Перед установкой каждой недостающей зависимости через winget запрашивается согласие. Если зависимости установлены вручную, используйте вариант ниже.

**Ручная установка зависимостей**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>Требования и CMD</summary>

Нужны Rust 1.89+ с MSVC x64, Cargo, Visual Studio C++ Build Tools, Windows SDK и .NET SDK 8 и 10. Python 3.11 нужен для необязательных проверок. Политики выполнения PowerShell сохраняются.

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**Проверить без сборки**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[Установка](../../../docs/INSTALLATION.md)

</details>

## Запуск

После установки запускайте из каталога исходников. Лаунчер выбирает последнюю завершённую установку по умолчанию.

**Запустить Studio**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## Пример

Откройте включённый синтетический отчёт в Studio.

**Открыть пример**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## Обновление

Обновите репозиторий и создайте отдельную установку. Старые установки и отчёты пользователя сохраняются.

**Обновить исходники**

```powershell
git pull --ff-only
```

**Создать новую установку**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## Удаление

Сначала закройте Studio. Удаляются только файлы с совпадающими хешами; изменённые и добавленные сохраняются. Пути и восстановление описаны в руководстве.

**Предпросмотр удаления**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**Удалить установку**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## Почему я создал ContextSpool

Мне хотелось видеть, что происходило перед сбоем настольного приложения, и дать пользователю возможность проверить диагностические данные до отправки. Поиск в длинных текстовых журналах занимает время и может раскрыть лишние данные.

ContextSpool хранит ограниченную историю структурированных событий. Приложение задаёт коды, уровни и целочисленные значения; Studio показывает последовательность, а Reporter позволяет проверить снимок перед экспортом. Текстовые журналы по-прежнему полезны для подробных сообщений. Метки и значения могут быть конфиденциальными — проверьте их перед отправкой.

## От записи до проверки

1. Записывайте события через Rust SDK или версионированный C ABI.
2. Просмотрите неизменяемый снимок в приложении или контроле Reporter.
3. После одобрения снимка выберите новый локальный ZIP.
4. Откройте пакет в Studio только для чтения, проверьте хеши и выберите сессии.

![Архитектура](../../../docs/branding/architecture.png)

Демонстрация использует синтетические данные. [Пример](../../../docs/tutorials/images/contextspool-workflow.gif) · [Открыть пример](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio открывает локальные пакеты только для чтения. Обзор показывает события, уровни и счётчики. Выберите интервал диаграммы для просмотра событий.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. Верхняя панель показывает автономный режим и Open bundle.
2. Сверните панель сессий.
3. Посмотрите число событий, предупреждений, ошибок и сессий.
4. Выберите интервал графика; цвет отражает максимальный уровень.
5. Проверьте метаданные приложения и отчёта.

### Просмотр событий

Ищите события, фильтруйте по уровню и типу, изучайте поля и исходный JSON.

![Просмотр событий](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. Ищите и фильтруйте по уровню или типу; Reset сбрасывает фильтры.
2. Изучите график плотности и легенду.
3. Переходите между сбоями или смотрите контекст; размер задаёт селектор.
4. Выберите строку для просмотра события.
5. Переключайтесь между Details и Raw JSON.

### Содержимое пакета

В деталях показаны манифест, хеши и декларации данных. Совпадение хешей подтверждает согласованность, но не личность отправителя.

![Содержимое пакета](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. Прочтите результат проверки.
2. Проверьте размеры, хеши и статус файлов.
3. Изучите метаданные и декларации данных.
4. Переключайте манифест, события, временную шкалу и статистику.
5. Ищите в предпросмотре и копируйте данные.

## Reporter

Reporter — встроенный контрол проверки в приложении. Доступны события, статистика и исходные данные. Для экспорта нужны локальный путь и явное согласие. Автоматической загрузки нет.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. Прочтите сведения о данных и сводку.
2. Проверьте вкладки и фильтры.
3. Выберите новый локальный ZIP.
4. Подтвердите просмотр снимка.
5. Экспортируйте одобренный отчёт или отмените.

<details>
<summary>Светлая тема</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## Интеграция SDK

SDK работает без WPF. Руководство по взаимодействию содержит примеры Rust, C, C++ и C#, настройку нативной библиотеки и владение дескрипторами. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**Локальный пакет SDK**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

После установки из исходников создайте локальный пакет NuGet с контрольными суммами. Руководство описывает его использование. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## Ручная сборка

Руководство по сборке содержит версии инструментов, нативную и настольную сборку и проверки. Непроверенные MSI и переносимые бинарные файлы не распространяются. [BUILD.md](../../../docs/BUILD.md)

## Архитектура

Архитектура описывает ограниченное хранилище, ротацию и владение снимком. Отчёты не зашифрованы; проверяйте метки и значения перед передачей. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

Заметки о квалификации отделяют прежние результаты от открытых проверок. Независимая проверка и защищённые испытания установщика на Windows 11 ещё не завершены. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## Участие и безопасность

Проект поддерживает GodlyXpert. Прочитайте правила участия и безопасности. Не прикладывайте реальные отчёты к публичным задачам. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

Оригинальный исходный код ContextSpool лицензирован по Apache-2.0. См. уведомления о зависимостях. Брендинг и снимки по-прежнему требуют одобрения владельца. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## Переводы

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

<p>Английский источник: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [Руководство по переводу](../../../docs/translations/README.md)</p>


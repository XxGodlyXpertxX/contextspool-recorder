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

오프라인 우선 애플리케이션 비행 기록기입니다. 구조화된 이벤트를 제한된 이력에 기록하고 사용자와 스냅샷을 검토한 뒤 Studio에서 내보낸 번들을 살펴봅니다.

## 설치

데스크톱 빌드 대상은 Windows x64입니다. Git과 이 저장소에 대한 접근 권한이 필요합니다. PowerShell에서 실행하세요.

**소스 복제**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**저장소로 이동**

```powershell
cd contextspool-publication
```

**로컬 빌드 및 설치**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

설정은 도구, 소스 해시, 디스크 공간을 확인합니다. winget으로 누락된 의존성을 설치하기 전에 각각 동의를 요청합니다. 수동 설치를 마쳤다면 아래 대안을 사용하세요.

**수동으로 설치한 의존성**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>사전 요구 사항 및 CMD</summary>

Rust 1.89 이상과 MSVC x64, Cargo, Visual Studio C++ Build Tools, Windows SDK, .NET SDK 8과 10이 필요합니다. Python 3.11은 선택적 검증에 사용됩니다. PowerShell 실행 정책은 유지됩니다.

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**빌드 없이 확인**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[설치](../../../docs/INSTALLATION.md)

</details>

## 실행

설정 후 소스 디렉터리에서 실행하세요. 실행기는 가장 최근에 완료된 기본 설치를 선택합니다.

**Studio 실행**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## 예제 사용

포함된 합성 보고서를 Studio에서 엽니다.

**예제 열기**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## 업데이트

저장소를 업데이트하고 별도 설치를 빌드합니다. 기존 설치와 사용자 보고서는 보존됩니다.

**소스 업데이트**

```powershell
git pull --ff-only
```

**새 설치 빌드**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## 제거

먼저 Studio를 닫으세요. 해시가 일치하는 파일만 제거하며 변경되거나 추가된 파일은 보존합니다. 사용자 지정 경로와 복구는 설치 가이드를 참고하세요.

**제거 미리보기**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**설치 제거**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## ContextSpool을 만든 이유

데스크톱 앱이 실패하기 직전에 무슨 일이 있었는지 확인하고, 사용자가 진단 정보를 공유하기 전에 직접 검토할 수 있는 방법이 필요했습니다. 긴 텍스트 로그를 검색하는 데는 시간이 걸리고 필요 이상의 정보가 드러날 수 있습니다.

ContextSpool은 구조화 이벤트의 제한된 이력을 보관합니다. 앱이 코드, 심각도, 정수 값을 정하며 Studio에서 순서를 살펴보고 Reporter에서 내보내기 전에 스냅샷을 검토할 수 있습니다. 자세한 메시지에는 텍스트 로그도 유용합니다. 레이블과 값에 민감한 정보가 있을 수 있으니 공유 전에 확인하세요.

## 기록에서 검사까지

1. Rust SDK 또는 버전이 지정된 C ABI로 이벤트를 기록합니다.
2. 앱 또는 Reporter에서 변경 불가능한 스냅샷을 검토합니다.
3. 승인 후 새 로컬 ZIP 위치를 선택합니다.
4. Studio에서 번들을 읽기 전용으로 열고 해시 일관성과 세션을 확인합니다.

![아키텍처](../../../docs/branding/architecture.png)

시연에는 합성 데이터를 사용합니다. [예제 사용](../../../docs/tutorials/images/contextspool-workflow.gif) · [예제 열기](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio는 로컬 번들을 읽기 전용으로 엽니다. 개요는 이벤트, 심각도, 카운터를 보여 줍니다. 밀도 차트의 구간을 선택해 이벤트를 살펴보세요.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. 상단 표시줄은 오프라인 상태와 Open bundle을 보여 줍니다.
2. 세션 탐색 패널을 접습니다.
3. 이벤트, 경고, 오류, 세션 수를 확인합니다.
4. 밀도 차트 구간을 선택하세요. 색은 최고 심각도를 나타냅니다.
5. 앱과 보고서 메타데이터를 확인합니다.

### 이벤트 탐색

이벤트를 검색하고 심각도나 종류로 필터링하며 필드와 원본 JSON을 확인하세요.

![이벤트 탐색](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. 검색하고 수준이나 종류로 필터링하세요. Reset은 필터를 지웁니다.
2. 밀도 차트와 범례를 읽습니다.
3. 실패 간 이동 또는 주변 맥락 표시를 선택하세요. 선택기로 범위를 조절합니다.
4. 행을 선택해 이벤트를 검사합니다.
5. Details와 Raw JSON을 전환합니다.

### 번들 내용

상세 화면은 매니페스트, 해시, 데이터 선언을 보여 줍니다. 해시 일치는 일관성을 입증하며 발신자 신원을 인증하지 않습니다.

![번들 내용](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. 검증 결과를 읽습니다.
2. 파일 크기, 해시, 상태를 확인합니다.
3. 메타데이터와 데이터 선언을 확인합니다.
4. 매니페스트, 이벤트, 타임라인, 통계를 전환합니다.
5. 미리보기를 검색하고 복사 기능을 사용합니다.

## Reporter

Reporter는 호스트에 통합되는 검토 컨트롤입니다. 이벤트, 통계, 원시 데이터를 표시하고 내보내기 전 로컬 위치와 명시적 동의를 요구합니다. 자동 업로드는 없습니다.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. 데이터 공개 내용과 보고서 요약을 읽습니다.
2. 탭과 필터를 검토합니다.
3. 새 로컬 ZIP을 선택합니다.
4. 스냅샷 검토를 확인합니다.
5. 승인된 보고서를 내보내거나 취소합니다.

<details>
<summary>라이트 테마 미리보기</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## SDK 통합

SDK는 WPF 없이 작동합니다. 상호 운용 가이드에는 Rust, C, C++, C# 예제와 네이티브 라이브러리 설정, 핸들 소유권이 설명되어 있습니다. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**로컬 SDK 패키지**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

소스 설치 후 체크섬이 포함된 로컬 NuGet 패키지를 만드세요. 패키징 가이드에 사용 방법이 있습니다. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## 수동 빌드

빌드 가이드에는 도구 버전, 네이티브 및 데스크톱 빌드, 검증 명령이 있습니다. 미검증 MSI와 포터블 바이너리는 배포하지 않습니다. [BUILD.md](../../../docs/BUILD.md)

## 아키텍처

아키텍처 문서는 제한된 저장소, 순환, 스냅샷 소유권을 설명합니다. 보고서는 암호화되지 않습니다. 공유 전에 레이블과 값을 검토하세요. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

검증 문서는 기존 결과와 미완료 검사를 구분합니다. 독립 검토와 보호된 Windows 11 설치 프로그램 테스트는 아직 남아 있습니다. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## 기여 및 보안

관리자는 GodlyXpert입니다. 기여 및 보안 지침을 읽고 실제 보고서를 공개 이슈에 첨부하지 마세요. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

ContextSpool 자체 소스 코드는 Apache-2.0으로 라이선스됩니다. 의존성 고지를 확인하세요. 브랜드와 스크린샷에는 소유자 승인이 필요합니다. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## 번역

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

<p>영어 원문: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [번역 가이드](../../../docs/translations/README.md)</p>


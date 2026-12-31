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

面向离线场景的应用程序飞行记录器。记录有界的结构化事件，与用户审阅快照，并在 Studio 中检查导出的数据包。

## 安装

桌面版本面向 Windows x64。需要 Git 和此仓库的访问权限。请在 PowerShell 中运行命令。

**克隆源码**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**进入仓库**

```powershell
cd contextspool-publication
```

**本地构建和安装**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

安装脚本检查工具链、源码哈希和磁盘空间，并在通过 winget 安装缺失依赖前逐项征求同意。已手动安装依赖时可使用以下选项。

**手动安装依赖**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>先决条件与 CMD</summary>

需要 Rust 1.89 或更高版本及 x64 MSVC 工具链、Cargo、Visual Studio C++ Build Tools、Windows SDK 和 .NET 8、10 SDK。Python 3.11 用于可选验证。PowerShell 执行策略仍然有效。

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**仅检查不构建**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[安装](../../../docs/INSTALLATION.md)

</details>

## 启动

安装后从源码仓库运行。启动器会选择最近一次完成的默认安装。

**启动 Studio**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## 示例用法

在 Studio 中打开随附的合成报告。

**打开合成示例**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## 更新

更新仓库并创建独立安装。原有安装和用户报告会保留。

**更新源码**

```powershell
git pull --ff-only
```

**创建新安装**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## 卸载

请先关闭 Studio。卸载只删除哈希仍匹配的文件，保留修改或新增的文件。自定义路径和中断恢复见安装指南。

**预览卸载**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**卸载**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## 我为什么创建 ContextSpool

我希望能看到桌面应用发生故障前的事件，并让用户在分享诊断信息前先审阅内容。搜索很长的文本日志可能耗时，也可能暴露超出排查所需的信息。

ContextSpool 保存有限的结构化事件历史。应用定义代码、严重程度和整数值，Studio 展示事件顺序，Reporter 让用户在导出前检查快照。文本日志仍适合记录详细消息。标签和值可能包含敏感信息，分享前请先检查。

## 从记录到检查

1. 通过 Rust SDK 或版本化 C ABI 记录事件。
2. 在宿主应用或嵌入式 Reporter 控件中审阅不可变快照。
3. 用户批准该快照后，选择新的本地 ZIP 路径。
4. 在 Studio 中以只读方式打开数据包，检查哈希一致性并选择会话。

![架构](../../../docs/branding/architecture.png)

工作流程演示使用合成数据。 [示例用法](../../../docs/tutorials/images/contextspool-workflow.gif) · [打开合成示例](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio 以只读方式打开本地数据包。概览汇总事件、严重程度和计数器。选择密度图中的区间可查看事件。

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. 顶栏显示离线状态并提供 Open bundle。
2. 折叠会话导航面板。
3. 查看事件、警告、错误和会话数量。
4. 选择密度图区间，颜色表示该区间最高严重程度。
5. 检查应用和报告元数据。

### 探索事件

搜索事件，按严重程度和类型筛选，查看字段及原始 JSON。

![探索事件](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. 搜索并按级别或类型筛选，Reset 清除筛选。
2. 查看密度图和严重程度图例。
3. 在故障间导航或查看附近事件，选择器控制上下文大小。
4. 选择一行以检查事件。
5. 切换 Details 和 Raw JSON。

### 查看包内容

报告详情显示清单、哈希和数据声明。哈希匹配仅说明内容一致，无法验证发送者身份。

![查看包内容](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. 读取验证结果。
2. 查看文件大小、哈希和状态。
3. 检查报告元数据和数据声明。
4. 切换清单、事件、时间线和统计。
5. 搜索预览并使用复制控件。

## Reporter

Reporter 是集成在宿主中的审阅控件，提供事件、统计和原始数据视图。导出前需要本地目标和明确同意。不会自动上传。

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. 阅读包含的数据声明和报告摘要。
2. 检查选项卡和事件筛选。
3. 选择新的本地 ZIP 目标。
4. 确认已审阅快照。
5. 导出批准的报告或取消。

<details>
<summary>浅色主题预览</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## SDK 集成

SDK 不依赖 WPF。互操作指南包含 Rust、C、C++ 和 C# 示例、原生库设置及句柄所有权说明。 [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**本地 SDK 包**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

从源码安装后可创建带校验和的本地 NuGet 包。打包指南说明如何使用。 [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## 手动构建

构建指南列出工具版本、原生和桌面构建及验证命令。尚未完成资格验证的 MSI 和便携版不在此分发。 [BUILD.md](../../../docs/BUILD.md)

## 架构

架构文档说明有界存储、轮换和快照所有权。报告未加密，共享前请检查标签和值。 [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

资格验证说明区分已有结果和待完成检查。独立审查及受保护的 Windows 11 安装测试仍未完成。 [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## 贡献与安全

维护者为 GodlyXpert。请阅读贡献和安全政策，勿将真实报告附在公开议题中。 [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

ContextSpool 原始源码采用 Apache-2.0 许可证。请查看依赖声明。品牌和截图仍需所有者批准。 [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## 翻译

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

<p>英文来源: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [翻译指南](../../../docs/translations/README.md)</p>


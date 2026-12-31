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

オフライン優先のアプリケーション用フライトレコーダーです。構造化イベントを有限の履歴に記録し、ユーザーとスナップショットを確認して、書き出したバンドルを Studio で調べます。

## インストール

デスクトップ版のビルド対象は Windows x64 です。Git とこのリポジトリへのアクセスが必要です。PowerShell で実行してください。

**ソースをクローン**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**ディレクトリに移動**

```powershell
cd contextspool-publication
```

**ローカルでビルドしてインストール**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

セットアップはツール、ソースのハッシュ、空き容量を確認します。不足する依存関係を winget で導入する際は個別に同意を求めます。手動で導入済みなら下の方法を使います。

**依存関係を手動で導入**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>前提条件と CMD</summary>

Rust 1.89 以降と MSVC x64、Cargo、Visual Studio C++ Build Tools、Windows SDK、.NET SDK 8 と 10 が必要です。Python 3.11 は任意の検証に使用します。PowerShell の実行ポリシーは維持されます。

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**ビルドせず確認**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[インストール](../../../docs/INSTALLATION.md)

</details>

## 起動

セットアップ後、ソースのディレクトリから実行します。ランチャーは最後に完了した既定のインストールを選択します。

**Studio を起動**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## サンプル

付属の合成レポートを Studio で開きます。

**サンプルを開く**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## 更新

リポジトリを更新し、別のインストールを作成します。既存のインストールとユーザーのレポートは保持されます。

**ソースを更新**

```powershell
git pull --ff-only
```

**新しいインストールを作成**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## アンインストール

先に Studio を閉じてください。ハッシュが一致するファイルだけを削除し、変更・追加されたファイルは保持します。独自のパスや復旧はインストールガイドを参照してください。

**削除内容を確認**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**アンインストール**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## ContextSpool を作った理由

デスクトップアプリが失敗する直前の出来事を確認し、診断情報を共有する前に利用者自身が内容を確認できるようにしたいと考えました。長いテキストログの検索には時間がかかり、調査に不要な情報まで含まれることがあります。

ContextSpool は構造化イベントの履歴を一定の範囲で保持します。コード、重要度、整数値はアプリが指定し、Studio で順序を確認できます。Reporter ではエクスポート前にスナップショットを確認できます。詳細なメッセージにはテキストログも役立ちます。ラベルや値に機密情報が含まれる場合があるため、共有前に確認してください。

## 記録から確認まで

1. Rust SDK またはバージョン付き C ABI でイベントを記録します。
2. 不変のスナップショットをアプリまたは Reporter で確認します。
3. 承認後、新しいローカル ZIP の保存先を選びます。
4. Studio で読み取り専用で開き、ハッシュの整合性とセッションを確認します。

![アーキテクチャ](../../../docs/branding/architecture.png)

デモでは合成データを使用します。 [サンプル](../../../docs/tutorials/images/contextspool-workflow.gif) · [サンプルを開く](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio はローカルバンドルを読み取り専用で開きます。概要にはイベント、重要度、カウンターが表示されます。密度グラフの区間を選ぶとイベントを確認できます。

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. 上部バーはオフライン状態と Open bundle を表示します。
2. セッションのナビゲーションを折りたたみます。
3. イベント、警告、エラー、セッション数を確認します。
4. 密度グラフの区間を選択します。色は区間の最高重要度を示します。
5. アプリとレポートのメタデータを確認します。

### イベントの探索

イベントを検索し、重要度や種類で絞り込み、フィールドと元の JSON を調べます。

![イベントの探索](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. 検索し、レベルや種類で絞り込みます。Reset で解除します。
2. 密度グラフと凡例を読みます。
3. 障害間を移動するか周辺の文脈を表示します。範囲はセレクターで指定します。
4. 行を選んでイベントを調べます。
5. Details と Raw JSON を切り替えます。

### バンドルの内容

詳細にはマニフェスト、ハッシュ、データ宣言が表示されます。ハッシュの一致は整合性を示しますが、送信者の本人確認はできません。

![バンドルの内容](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. 検証結果を読みます。
2. ファイルのサイズ、ハッシュ、状態を確認します。
3. メタデータとデータ宣言を確認します。
4. マニフェスト、イベント、タイムライン、統計を切り替えます。
5. プレビューを検索し、コピー操作を使います。

## Reporter

Reporter はホストに組み込む確認用コントロールです。イベント、統計、生データを表示し、書き出しにはローカル保存先と明示的な同意が必要です。自動アップロードはしません。

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. データの開示とレポート概要を読みます。
2. タブとフィルターを確認します。
3. 新しいローカル ZIP を選びます。
4. スナップショットの確認を承認します。
5. 承認したレポートを書き出すか、キャンセルします。

<details>
<summary>ライトテーマのプレビュー</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## SDK 統合

SDK は WPF なしで利用できます。相互運用ガイドには Rust、C、C++、C# の例、ネイティブライブラリの設定、ハンドル所有権を記載しています。 [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**ローカル SDK パッケージ**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

ソースからの導入後、チェックサム付きのローカル NuGet パッケージを作成します。パッケージガイドを参照してください。 [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## 手動ビルド

ビルドガイドにはツールのバージョン、ネイティブ版とデスクトップ版のビルド、検証手順があります。未認定の MSI とポータブルバイナリは配布しません。 [BUILD.md](../../../docs/BUILD.md)

## アーキテクチャ

アーキテクチャ文書は有限の保存領域、ローテーション、スナップショットの所有権を説明します。レポートは暗号化されません。共有前にラベルと値を確認してください。 [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

認定記録では既存の結果と未完了の検証を区別しています。独立レビューと保護された Windows 11 インストーラーテストは未完了です。 [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## 貢献とセキュリティ

メンテナーは GodlyXpert です。貢献・セキュリティの指針を読み、実際のレポートを公開 issue に添付しないでください。 [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

ContextSpool 独自のソースコードは Apache-2.0 でライセンスされます。依存ライブラリの通知を参照してください。ブランドと画像には引き続き所有者の承認が必要です。 [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## 翻訳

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

<p>英語原文: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [翻訳ガイド](../../../docs/translations/README.md)</p>


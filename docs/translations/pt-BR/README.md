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

Um gravador de voo offline para aplicações. Registre eventos estruturados em um histórico limitado, revise um snapshot com o usuário e examine o pacote exportado no Studio.

## Instalação

A compilação desktop destina-se ao Windows x64. É preciso Git e acesso a este repositório. Execute os comandos no PowerShell.

**Clonar o código**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**Entrar no repositório**

```powershell
cd contextspool-publication
```

**Compilar e instalar localmente**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

A configuração verifica ferramentas, hashes do código e espaço em disco. Solicita consentimento para cada dependência ausente via winget. Se já instalou as dependências manualmente, use a alternativa abaixo.

**Dependências manuais**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>Pré-requisitos e CMD</summary>

São necessários Rust 1.89+ com MSVC x64, Cargo, Visual Studio C++ Build Tools, Windows SDK e .NET SDKs 8 e 10. Python 3.11 é usado em validações opcionais. As políticas de execução do PowerShell continuam ativas.

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**Verificar sem compilar**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[Instalação](../../../docs/INSTALLATION.md)

</details>

## Iniciar

Execute no repositório após a instalação. O iniciador seleciona a última instalação padrão concluída.

**Abrir Studio**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## Exemplo

Abra no Studio o relatório sintético incluído.

**Abrir exemplo**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## Atualização

Atualize o repositório e crie uma instalação separada. Instalações e relatórios existentes são preservados.

**Atualizar o código**

```powershell
git pull --ff-only
```

**Criar nova instalação**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## Desinstalação

Feche o Studio primeiro. Só arquivos com hashes correspondentes são removidos; arquivos alterados ou adicionados são preservados. O guia explica caminhos personalizados e recuperação.

**Prévia da remoção**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**Desinstalar**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## Por que criei o ContextSpool

Eu queria uma forma prática de ver o que aconteceu antes de uma falha em um aplicativo desktop e permitir que o usuário revisasse os dados de diagnóstico antes de compartilhá-los. Procurar em logs de texto longos pode demorar e expor mais dados do que o necessário.

O ContextSpool mantém um histórico limitado de eventos estruturados. O aplicativo define códigos, gravidade e valores inteiros. O Studio mostra a sequência e o Reporter permite revisar um snapshot antes de exportá-lo. Logs de texto continuam úteis para mensagens detalhadas. Rótulos e valores podem ser sensíveis; revise-os antes de compartilhar.

## Da gravação à inspeção

1. Grave eventos pelo SDK Rust ou pela ABI C versionada.
2. Revise o snapshot imutável no aplicativo ou no controle Reporter.
3. Após aprovar o snapshot, escolha um novo ZIP local.
4. Abra o pacote somente para leitura no Studio e confira hashes e sessões.

![Arquitetura](../../../docs/branding/architecture.png)

A demonstração usa dados sintéticos. [Exemplo](../../../docs/tutorials/images/contextspool-workflow.gif) · [Abrir exemplo](../../../docs/tutorials/sample-synthetic.zip)

## Studio

O Studio abre pacotes locais somente para leitura. A visão geral resume eventos, gravidade e contadores. Selecione um intervalo do gráfico para explorar eventos.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. A barra mostra o estado offline e Open bundle.
2. Recolha o painel de sessões.
3. Veja eventos, avisos, erros e sessões.
4. Selecione um intervalo; a cor indica a maior gravidade.
5. Confira os metadados do aplicativo e relatório.

### Explorar eventos

Pesquise eventos, filtre por gravidade ou tipo e examine campos e JSON original.

![Explorar eventos](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. Pesquise e filtre por nível ou tipo; Reset limpa os filtros.
2. Leia o gráfico de densidade e a legenda.
3. Navegue entre falhas ou mostre o contexto; o seletor define seu tamanho.
4. Selecione uma linha para inspecionar.
5. Alterne entre Details e Raw JSON.

### Conteúdo do pacote

Os detalhes mostram manifesto, hashes e declarações de dados. Hashes iguais demonstram consistência e não autenticam o remetente.

![Conteúdo do pacote](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. Leia o resultado da verificação.
2. Confira tamanhos, hashes e status.
3. Confira metadados e declarações de dados.
4. Alterne entre manifesto, eventos, linha do tempo e estatísticas.
5. Pesquise na prévia e use os controles de cópia.

## Reporter

O Reporter é um controle integrado ao aplicativo. Mostra eventos, estatísticas e dados brutos. Exige destino local e consentimento explícito antes da exportação. Não há envio automático.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. Leia o aviso de dados e o resumo.
2. Revise abas e filtros.
3. Escolha um novo ZIP local.
4. Confirme a revisão do snapshot.
5. Exporte o relatório aprovado ou cancele.

<details>
<summary>Prévia do tema claro</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## Integração do SDK

O SDK funciona sem WPF. O guia de interoperabilidade traz exemplos Rust, C, C++ e C#, configuração nativa e propriedade de handles. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**Pacote SDK local**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

Após instalar pelo código, crie um pacote NuGet local com checksums. O guia explica como consumi-lo. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## Compilação manual

O guia de compilação descreve versões, builds nativos e desktop e validações. MSI e binários portáteis não qualificados não são distribuídos. [BUILD.md](../../../docs/BUILD.md)

## Arquitetura

A arquitetura descreve armazenamento limitado, rotação e propriedade do snapshot. Relatórios não são criptografados; revise rótulos e valores antes de compartilhar. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

As notas de qualificação separam resultados anteriores de verificações pendentes. A revisão independente e os testes protegidos do instalador no Windows 11 continuam pendentes. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## Contribuição e segurança

GodlyXpert mantém o projeto. Leia as orientações de contribuição e segurança. Não anexe relatórios reais a issues públicas. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

O código-fonte original do ContextSpool é licenciado sob Apache-2.0. Consulte os avisos de dependências. A marca e as capturas ainda exigem aprovação do proprietário. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## Traduções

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

<p>Fonte em inglês: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [Guia de tradução](../../../docs/translations/README.md)</p>


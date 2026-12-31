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

Un registrador de vuelo para aplicaciones, diseñado para funcionar sin conexión. Capture eventos estructurados en un historial limitado, revise una instantánea con el usuario e inspeccione el paquete en Studio.

## Instalación

La compilación de escritorio es para Windows x64. Necesita Git y acceso a este repositorio. Ejecute los comandos en PowerShell.

**Clonar el código**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**Entrar en el repositorio**

```powershell
cd contextspool-publication
```

**Compilar e instalar localmente**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

La configuración comprueba las herramientas, los hashes del código y el espacio disponible. Ofrece instalar dependencias mediante winget y pide permiso para cada una. Si ya las instaló manualmente, use la opción siguiente.

**Usar dependencias manuales**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>Requisitos y CMD</summary>

Se requieren Rust 1.89 o posterior con MSVC x64, Cargo, Visual Studio C++ Build Tools, Windows SDK y los SDK de .NET 8 y 10. Python 3.11 se usa para validaciones opcionales. Se mantienen las políticas de ejecución de PowerShell.

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**Comprobar sin compilar**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[Instalación](../../../docs/INSTALLATION.md)

</details>

## Inicio

Ejecute desde el repositorio después de la instalación. El lanzador elige la última instalación predeterminada completa.

**Abrir Studio**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## Ejemplo

Abra en Studio el informe sintético incluido.

**Abrir el ejemplo**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## Actualización

Actualice el repositorio y cree una instalación separada. Se conservan las instalaciones anteriores y los informes del usuario.

**Actualizar el código**

```powershell
git pull --ff-only
```

**Crear una instalación nueva**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## Desinstalación

Cierre Studio primero. Solo se eliminan archivos cuyos hashes coinciden; se conservan los modificados y añadidos. La guía explica las rutas personalizadas y la recuperación.

**Previsualizar la eliminación**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**Desinstalar**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## Por qué creé ContextSpool

Quería una forma práctica de ver qué ocurrió justo antes de que fallara una aplicación de escritorio y permitir que el usuario revisara los datos de diagnóstico antes de compartirlos. Buscar en registros de texto largos puede llevar tiempo y exponer más datos de los necesarios.

ContextSpool conserva un historial limitado de eventos estructurados. La aplicación define códigos, gravedad y valores enteros; Studio muestra la secuencia y Reporter permite revisar una instantánea antes de exportarla. Los registros de texto siguen siendo útiles para mensajes detallados. Las etiquetas y los valores pueden ser sensibles: revíselos antes de compartirlos.

## De la captura a la inspección

1. Registre eventos mediante el SDK de Rust o la ABI C.
2. Revise una instantánea inmutable en la aplicación o en el control Reporter.
3. Tras aprobar esa instantánea, elija un ZIP local nuevo.
4. Abra el paquete en modo de solo lectura en Studio y compruebe los hashes y las sesiones.

![Arquitectura](../../../docs/branding/architecture.png)

Las demostraciones usan datos sintéticos. [Ejemplo](../../../docs/tutorials/images/contextspool-workflow.gif) · [Abrir el ejemplo](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio abre paquetes locales en modo de solo lectura. La vista general resume eventos, gravedad y contadores. Seleccione un intervalo del gráfico para explorar sus eventos.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. La barra superior muestra el estado sin conexión y Open bundle.
2. Contraiga el panel de sesiones.
3. Consulte eventos, avisos, errores y sesiones.
4. Seleccione un intervalo del gráfico; el color indica la gravedad máxima.
5. Compruebe los metadatos de la aplicación y del informe.

### Explorar eventos

Busque eventos, filtre por gravedad o tipo e inspeccione sus campos y el JSON original.

![Explorar eventos](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. Busque y filtre por nivel o tipo; Reset borra los filtros.
2. Lea el gráfico de densidad y la leyenda.
3. Navegue entre fallos o muestre el contexto cercano; el selector fija su tamaño.
4. Seleccione una fila para inspeccionarla.
5. Alterne entre Details y Raw JSON.

### Contenido del paquete

Los detalles muestran el manifiesto, hashes y declaraciones de datos. La coincidencia de hashes demuestra coherencia, pero no autentica al remitente.

![Contenido del paquete](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. Lea el resultado de verificación.
2. Revise tamaños, hashes y estado de archivos.
3. Compruebe los metadatos y las declaraciones de datos.
4. Alterne entre manifiesto, eventos, cronología y estadísticas.
5. Busque en la vista previa y use los controles de copia.

## Reporter

Reporter es un control integrado en la aplicación anfitriona. Ofrece vistas de eventos, estadísticas y datos sin procesar. Exige un destino local y consentimiento explícito antes de exportar. No sube datos automáticamente.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. Lea la información de datos incluidos y el resumen.
2. Revise las pestañas y los filtros.
3. Elija un ZIP local nuevo.
4. Confirme que revisó la instantánea.
5. Exporte el informe aprobado o cancele.

<details>
<summary>Vista en tema claro</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## Integración del SDK

El SDK funciona sin WPF. La guía de interoperabilidad incluye ejemplos de Rust, C, C++ y C#, configuración nativa y propiedad de handles. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**Paquete SDK local**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

Tras instalar desde el código, cree un paquete NuGet local con sus hashes. La guía de empaquetado explica cómo consumirlo. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## Compilar manualmente

La guía de compilación incluye versiones, compilación nativa y de escritorio y validación. No se distribuyen el MSI ni los binarios portátiles sin cualificar. [BUILD.md](../../../docs/BUILD.md)

## Arquitectura

La arquitectura explica el almacenamiento limitado, la rotación y la propiedad de instantáneas. Los informes no están cifrados; revise etiquetas y valores antes de compartirlos. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

Las notas de cualificación distinguen resultados previos de comprobaciones pendientes. La revisión independiente y las pruebas protegidas del instalador en Windows 11 siguen pendientes. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## Contribución y seguridad

GodlyXpert mantiene el proyecto. Consulte las pautas de contribución y seguridad. No adjunte informes reales a incidencias públicas. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

El código original de ContextSpool se licencia bajo Apache-2.0. Consulte los avisos de dependencias. La marca y las capturas siguen sujetas a aprobación del propietario. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## Traducciones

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

<p>Fuente inglesa: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [Guía de traducción](../../../docs/translations/README.md)</p>


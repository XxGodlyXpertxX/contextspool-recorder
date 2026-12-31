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

Un enregistreur de vol hors ligne pour applications. Capturez des événements structurés dans un historique borné, révisez un instantané avec l’utilisateur et inspectez le paquet exporté dans Studio.

## Installation

La compilation du bureau cible Windows x64. Git et l’accès à ce dépôt sont nécessaires. Exécutez les commandes dans PowerShell.

**Cloner les sources**

```powershell
git clone https://github.com/XxGodlyXpertxX/contextspool-publication.git
```

**Entrer dans le dépôt**

```powershell
cd contextspool-publication
```

**Compiler et installer localement**

```powershell
.\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

L’installation vérifie les outils, les empreintes des sources et l’espace disque. Elle demande votre accord pour chaque dépendance manquante via winget. Si vous les installez manuellement, utilisez l’option suivante.

**Dépendances installées manuellement**

```powershell
.\scripts\Setup-ContextSpool.ps1
```

<details>
<summary>Prérequis et CMD</summary>

Il faut Rust 1.89+ avec MSVC x64, Cargo, Visual Studio C++ Build Tools, Windows SDK et les SDK .NET 8 et 10. Python 3.11 sert aux validations facultatives. Les stratégies d’exécution PowerShell restent actives.

**CMD**

```bat
powershell -NoProfile -File .\scripts\Setup-ContextSpool.ps1 -InstallMissing
```

**Vérifier sans compiler**

```powershell
.\scripts\Setup-ContextSpool.ps1 -CheckOnly
```

[Installation](../../../docs/INSTALLATION.md)

</details>

## Démarrage

Exécutez les commandes depuis le dépôt après installation. Le lanceur choisit la dernière installation par défaut terminée.

**Lancer Studio**

```powershell
.\scripts\Start-ContextSpool.ps1
```

## Exemple

Ouvrez le rapport synthétique fourni dans Studio.

**Ouvrir l’exemple**

```powershell
.\scripts\Start-ContextSpool.ps1 -OpenSample
```

## Mise à jour

Mettez à jour le dépôt et créez une installation distincte. Les installations et rapports existants sont conservés.

**Mettre à jour les sources**

```powershell
git pull --ff-only
```

**Créer une nouvelle installation**

```powershell
.\scripts\Update-ContextSpool.ps1 -OpenSample
```

## Désinstallation

Fermez Studio avant la suppression. Seuls les fichiers dont les empreintes correspondent sont supprimés. Les fichiers modifiés ou ajoutés sont conservés. Le guide détaille les chemins et la récupération.

**Prévisualiser la suppression**

```powershell
.\scripts\Remove-ContextSpool.ps1 -WhatIf
```

**Désinstaller**

```powershell
.\scripts\Remove-ContextSpool.ps1
```

## Pourquoi j’ai créé ContextSpool

Je voulais pouvoir retrouver ce qui s’était passé juste avant une panne d’une application de bureau et laisser l’utilisateur vérifier les données de diagnostic avant de les partager. Parcourir de longs journaux texte prend du temps et peut exposer plus de données que nécessaire.

ContextSpool conserve un historique limité d’événements structurés. L’application définit les codes, la gravité et les valeurs entières. Studio affiche leur ordre et Reporter permet de vérifier un instantané avant l’export. Les journaux texte restent utiles pour les messages détaillés. Les libellés et les valeurs peuvent être sensibles, vérifiez-les avant tout partage.

## De l’enregistrement à l’inspection

1. Enregistrez les événements avec le SDK Rust ou l’ABI C versionnée.
2. Examinez l’instantané immuable dans l’application ou le contrôle Reporter.
3. Après approbation de cet instantané, choisissez un nouveau ZIP local.
4. Ouvrez le paquet en lecture seule dans Studio et vérifiez les empreintes et sessions.

![Architecture](../../../docs/branding/architecture.png)

La démonstration utilise des données synthétiques. [Exemple](../../../docs/tutorials/images/contextspool-workflow.gif) · [Ouvrir l’exemple](../../../docs/tutorials/sample-synthetic.zip)

## Studio

Studio ouvre les paquets locaux en lecture seule. La vue générale résume événements, gravité et compteurs. Sélectionnez un intervalle du graphique pour explorer ses événements.

![Studio](../../../docs/tutorials/images/studio-overview-dark-annotated.png)

1. La barre indique le mode hors ligne et Open bundle.
2. Repliez le volet des sessions.
3. Consultez événements, avertissements, erreurs et sessions.
4. Sélectionnez un intervalle, coloré selon la gravité maximale.
5. Vérifiez les métadonnées de l’application et du rapport.

### Explorer les événements

Recherchez les événements, filtrez par gravité ou type et inspectez les champs et le JSON original.

![Explorer les événements](../../../docs/tutorials/images/studio-events-dark-annotated.png)

1. Recherchez et filtrez par niveau ou type ; Reset efface les filtres.
2. Lisez le graphique de densité et la légende.
3. Naviguez entre les échecs ou affichez le contexte ; le sélecteur règle sa taille.
4. Sélectionnez une ligne pour inspecter l’événement.
5. Basculez entre Details et Raw JSON.

### Contenu du paquet

Les détails affichent le manifeste, les empreintes et les déclarations de données. Des empreintes concordantes attestent la cohérence, pas l’identité de l’expéditeur.

![Contenu du paquet](../../../docs/tutorials/images/studio-report-details-dark-annotated.png)

1. Lisez le résultat de vérification.
2. Vérifiez tailles, empreintes et état des fichiers.
3. Contrôlez métadonnées et déclarations de données.
4. Basculez entre manifeste, événements, chronologie et statistiques.
5. Recherchez dans l’aperçu et utilisez les commandes de copie.

## Reporter

Reporter est un contrôle intégré à l’application hôte. Il présente événements, statistiques et données brutes. Un choix de destination locale et un consentement explicite sont requis avant export. Aucun envoi automatique.

![Reporter](../../../docs/tutorials/images/reporter-dark-annotated.png)

1. Lisez les informations sur les données et le résumé.
2. Vérifiez les onglets et filtres.
3. Choisissez un nouveau ZIP local.
4. Confirmez la révision de l’instantané.
5. Exportez le rapport approuvé ou annulez.

<details>
<summary>Aperçus du thème clair</summary>

![Studio](../../../docs/screenshots/light/studio-overview-light.png)

![Studio](../../../docs/screenshots/light/studio-events-light.png)

![Reporter](../../../docs/screenshots/light/reporter-light.png)

</details>

## Intégration du SDK

Le SDK fonctionne sans WPF. Le guide d’interopérabilité couvre Rust, C, C++ et C#, la bibliothèque native et la propriété des handles. [INTEROP.md](../../../INTEROP.md) · [SDK.md](../../../docs/tutorials/SDK.md) · [DESKTOP.md](../../../docs/DESKTOP.md)

**Rust**

```powershell
cargo run --locked --example recorder -- "$env:LOCALAPPDATA\ContextSpool-demo-$(New-Guid)"
```

**Paquet SDK local**

```powershell
.\scripts\New-ContextSpoolSdkPackage.ps1
```

Après installation depuis les sources, créez un paquet NuGet local avec ses empreintes. Le guide décrit son utilisation. [SDK-PACKAGING.md](../../../docs/SDK-PACKAGING.md)

## Compilation manuelle

Le guide de compilation détaille les versions, les builds natifs et bureau et les validations. Les binaires MSI et portables non qualifiés ne sont pas distribués. [BUILD.md](../../../docs/BUILD.md)

## Architecture

L’architecture décrit le stockage borné, la rotation et la propriété des instantanés. Les rapports ne sont pas chiffrés. Vérifiez libellés et valeurs avant partage. [ARCHITECTURE.md](../../../ARCHITECTURE.md) · [UI_ARCHITECTURE.md](../../../UI_ARCHITECTURE.md)

Les notes de qualification distinguent les résultats antérieurs des contrôles ouverts. La revue indépendante et les tests protégés de l’installateur Windows 11 restent à faire. [QUALIFICATION.md](../../../docs/QUALIFICATION.md) · [CHANGELOG.md](../../../CHANGELOG.md) · [ROADMAP.md](../../../ROADMAP.md)

## Contribution et sécurité

GodlyXpert maintient le projet. Consultez les règles de contribution et de sécurité. Ne joignez pas de rapports réels aux tickets publics. [CONTRIBUTING.md](../../../CONTRIBUTING.md) · [SECURITY.md](../../../SECURITY.md)

Le code source original de ContextSpool est sous licence Apache-2.0. Consultez les notices des dépendances. La marque et les captures restent soumises à l’approbation du propriétaire. [LICENSE](../../../LICENSE) · [NOTICE.md](../../../NOTICE.md) · [DEPENDENCIES.md](../../../docs/DEPENDENCIES.md)

## Traductions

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

<p>Source anglaise: <a href="https://github.com/XxGodlyXpertxX/contextspool-publication/blob/main/README.md">Git blob 30f1681b4333036ae55fc2dcc05dd02915da8206</a> · [Guide de traduction](../../../docs/translations/README.md)</p>


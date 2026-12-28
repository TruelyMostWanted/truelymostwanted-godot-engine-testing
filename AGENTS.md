# AGENTS.md

Anleitung für KI-Agents (und Menschen), die an diesem Repository arbeiten.

Dieses Repository ist das **Beispielprojekt der eigenen Engine** [truelymostwanted-godot-engine](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine).
Jedes Feature der Engine hat hier ein anschauliches Beispiel in **GDScript und C#**, gestartet mit einem **Mono-Build** der Engine.
Unit-Tests gibt es hier nicht: sie stehen als C++-Tests in der Engine.
Der vollständige Ablauf steht in der Engine unter `truely/FEATURE-WORKFLOW.md`. Dieses Dokument beschreibt nur dieses Repository.

## Repository

| Ordner | Inhalt |
|---|---|
| `.github/` | Issue-Templates (wie in der Engine), CI-Workflow |
| `minimal-test-projects/` | EIN Godot-Projekt mit den Beispielen aller Guides, `minimal-test-projects/<guide>/`, benannt wie der Guide in Kleinbuchstaben mit Bindestrichen (`Audio-Bus-Settings` → `audio-bus-settings/`); C++-Beispiele als GDExtension in `<guide>/native/` |
| `tools/` | `run-checks.ps1`, `run-project.ps1`, `new-feature.ps1`, `use-engine.ps1` (README, Abschnitt "Layout"); Herkunft aller Ordner in `MIGRATION.md` |
| `tools/templates/` | Vorlage `guide/` für `tools/new-feature.ps1` |

- **Engine:** eigener Build von `truely-godot-engine` (Godot 4.8 stable, Mono), C#-SDK `Godot.NET.Sdk/<version der engine>` aus dem lokalen NuGet-Ordner `../nuget-local`
  (`4.8.0` bei stable, `4.8.0-rc.N` bei Vorabversionen). `tools/use-engine.ps1 -Godot <exe>` kopiert die Pakete einer Engine dorthin und setzt die Version in jedem csproj; `run-checks.ps1` ruft es selbst auf.
- **C#:** .NET 11 (`net11.0`), Namespace-Root `TruelyInteractive`. Der Namespace eines Guide-Ordners ist sein Name in PascalCase:
  `audio-bus-settings` → `TruelyInteractive.AudioBusSettings`, Klasse `Example`.
- **Bauen:** `tools/run-checks.ps1` baut das Projekt vor dem Ausführen; das Ergebnis hat 0 Fehler und 0 Warnungen.

## Ein Beispiel anlegen

1. Engine-Feature im Feature-Branch der Engine bauen: Mono-Editor, Glue, C#-Pakete in den lokalen NuGet-Ordner (`FEATURE-WORKFLOW.md`, Abschnitt 3).
2. Ordner anlegen: `./tools/new-feature.ps1 -Name <guide>` (Name des Wiki-Guides, klein mit Bindestrichen; legt `minimal-test-projects/<guide>/` an).
   Ändert ein Issue ein bestehendes Feature, den vorhandenen Ordner nehmen.
3. Beispiel schreiben, in GDScript und C# (beide Sprachen zeigen dasselbe):
   - **Beispiel** (`scripts/gd/Example.gd`, `scripts/cs/Example.cs`): genau die Snippets des Wiki-Guides, in seiner Reihenfolge,
     ein Kommentar mit der Überschrift je Snippet, `print()` des Ergebnisses, keine Asserts, am Ende `get_tree().quit()`.
   - **Stil:** weniger Code ist mehr, jede Zeile mit Grund, KISS, **ein Statement pro Zeile**. Keine Hilfsfunktionen, die nicht
     mindestens dreimal gebraucht werden. Vorbild: `seeds/`.
   - Jede neue Ressourcen-Klasse liegt als Beispiel-Datei (`.tres`, sprechender Name, sinnvolle Werte) in `resources/`,
     damit man sie im Editor anklicken und im Inspector ansehen kann.
4. Ausführen: `./tools/run-checks.ps1 -Godot <pfad zur Mono-Engine> -Feature <guide|branch>`. Ein Beispiel besteht nur ohne `ERROR` in der Ausgabe; jede Szene hat ein Zeitlimit.
5. Ergebnis als Kommentar in das Issue der Engine schreiben. Den Abnahmepunkt „Tested in the test project …“ erst abhaken,
   wenn das Beispiel in beiden Sprachen gelaufen ist.
6. Die Doku des Features (GDScript, C#, GDExtension) kommt ins [Wiki der Engine](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki);
   die Snippets des Guides und `Example` bleiben gleich.

## Regeln

- **Sprache:** Issues, Titel, Commits und Code-Kommentare auf Englisch, die Unterhaltung mit dem Nutzer auf Deutsch.
- **Branches:** wie in der Engine. Pro Feature ein Branch mit demselben Namen wie in der Engine; beliebig oft committen,
  nur bei WIP oder Abschluss pushen, Squash-Merge nach `main`, **den Feature-Branch nie löschen**.
- Ein Guide-Ordner zeigt nur sein Feature.
- Beispiele laufen headless und enden mit Exit-Code 0 (gelaufen) oder 1 (fehlgeschlagen).

# Nova Taskbar

Macht aus deiner Windows-11-Taskleiste schwebende Pillen aus Glas, mit Chromkante, weichem Licht und wandernden Reflexen.

Hinter der Leiste siehst du deinen Hintergrund wie durch Milchglas. Das Licht kommt von oben und läuft langsam über die Kante wie über poliertes Metall. Gehört zur selben Familie wie der [Nova-Browser](https://github.com/nozlx/nova-browser). Mit [Aura](https://github.com/nozlx/aura) holt sie sich die Farben direkt aus deinem Hintergrundbild.

## Was du anpassen kannst

- **Farben:** Nova, Ozean, Feuer, Wald, Schnee oder drei eigene Farben
- **Form:** einzelne Pillen um deine Symbole oder eine lange Pille
- **Rundung, Rand, Leuchten und Durchsichtigkeit** mit Reglern
- **Farben bewegen sich** (abschaltbar)
- **Mit Windows starten** (abschaltbar, am Anfang aus)

## Starten

Du brauchst Windows 11.

1. Klick auf **Code** und dann auf **Download ZIP** und entpacke die Datei.
2. Doppelklick auf `build.bat`. Das baut `NovaTaskbar.exe`.
3. Doppelklick auf `NovaTaskbar.exe`.

Das Programm läuft danach unten rechts neben der Uhr. Ein Doppelklick auf das Symbol öffnet die Einstellungen.

## Wieder normal machen

Klick in den Einstellungen auf **Beenden, alles normal**. Falls das Programm mal abstürzt und die Taskleiste komisch aussieht, starte es neu und beende es so. Ein Neustart vom PC hilft auch.

## Gut zu wissen

- Es ändert keine Systemdateien, geht nicht ins Internet und braucht keine Admin-Rechte.
- Nur „Mit Windows starten“ trägt das Programm in den Autostart ein, und nur, wenn du es einschaltest.
- Im Vollbild verschwindet das Leuchten, damit es in Spielen nicht stört.
- Bei mehreren Bildschirmen ändert es nur die Haupt-Taskleiste.
- Der ganze Code steht in [NovaTaskbar.cs](NovaTaskbar.cs).

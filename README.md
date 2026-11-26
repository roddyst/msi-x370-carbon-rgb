# msirgb: MSI X370 Gaming Pro Carbon (MS-7A32) Onboard-RGB

Protokoll, Zonenkarte und Kalibrierung: [`docs/PROTOCOL.md`](docs/PROTOCOL.md) (Abschnitt 10). Treiber: **PawnIO** (kein WinRing0/NTIOLib/WinIo).

## Voraussetzungen (Windows x64)
1. PawnIO installieren: https://pawnio.eu
2. `SmbusPIIX4.bin` aus https://github.com/namazso/PawnIO.Modules/releases neben `msirgb.exe` legen
   (oder nach `modules\`, oder `--module-dir`).
3. MSI-Software, OpenRGB und HWiNFO beenden, bzw. auf die gemeinsamen Mutexe achten.

## Build (.NET 8 SDK, geht auch unter Linux)
    dotnet publish src/MsiRgb -c Release
    -> src/MsiRgb/bin/Release/net8.0-windows/win-x64/publish/msirgb.exe   (portable Single-File)
`config.default.json` = Standardprofil aus der Messung. Als `config.json` neben die EXE legen. Fehlt die Datei,
erzeugt das Tool dasselbe Profil automatisch.

## Zonen
| Name | Maske 80,81,82,83 | Ort |
|---|---|---|
| links | FF,00,00,00 | unten links |
| rand | 00,7F,00,00 | rechter Rand (7 LEDs) |
| rand1..rand7 | 00,01..40,00,00 | Einzel-LEDs des Rands, von oben |
| logo | 00,80,00,00 | Logo unten rechts |
| io | 00,00,FF,00 | I/O-Blende |
| jrgb | 00,00,00,FF | JRGB-Header (vermutet) |

## Benutzung
    msirgb --probe                                            # nur lesen, zuerst
    msirgb --calc                                             # berechnete Zonenwerte des Profils (keine Hardware)
    msirgb --calc --target 6A00F9                             # was eine SignalRGB-Farbe je Zone ergäbe
    msirgb --apply --i-know-what-im-doing                     # Profil aus config.json schreiben
    msirgb --target 6A00F9 --save --i-know-what-im-doing      # SignalRGB-Farbe kalibriert auf alle Zonen + speichern
    msirgb --zone links --color 0800FF --save --i-know-what-im-doing
    msirgb --zone logo --color AA00C8 --brightness 60 --mode breathing --i-know-what-im-doing
    msirgb --zone rand4 --color FF0000 --i-know-what-im-doing  # einzelne Rand-LED
    msirgb --off --zone jrgb --i-know-what-im-doing
    msirgb --install-autostart --i-know-what-im-doing         # Anmeldung + nach Standby -> --apply
    msirgb --uninstall-autostart
    msirgb                                                    # GUI

GUI: Für jede Zone gibt es Farbe, Hex, „kalibriert“, Helligkeit, Modus, berechnete Ausgabe und Kalibrier-Dialog (Gain/Gamma je Kanal).
Mit „Ich weiß, was ich tue“ und „Schreiben freigeben“ wird die Live-Vorschau aktiv: Änderungen gehen nach 300 ms an die Zone.
„Speichern“ schreibt `config.json`.

Hinweis: Die EXE ist eine Windows-GUI-Anwendung (kein Konsolenfenster beim Autostart). In `cmd` erscheint die
Ausgabe, aber der Prompt kommt sofort zurück. Mit `start /wait msirgb …` wartet `cmd`. In PowerShell geht `msirgb … | Out-Host`.

## SignalRGB-Plugin
[`signalrgb/MSI_X370_Gaming_Pro_Carbon_SMBus.js`](signalrgb/MSI_X370_Gaming_Pro_Carbon_SMBus.js) steuert die Onboard-LEDs direkt aus
SignalRGB (11 LEDs auf dem Canvas, Zonen-Kalibrierung eingebaut). Kein PawnIO-Modul nötig, SignalRGB bringt den SMBus-Zugriff mit.
Datei nach `%userprofile%\Documents\WhirlwindFX\Plugins\` kopieren und SignalRGB neu starten. Vorher
`msirgb --uninstall-autostart`, damit nicht zwei Programme auf den Controller schreiben. Details: [`signalrgb/README.md`](signalrgb/README.md).

## Sicherheitsregeln (fest im Code)
- Write nur auf 7-Bit **0x29**. 0x30–0x37 und 0x50–0x57 (SPD/SPA) werden verweigert.
- Der FCH-SMBus-Port wird nie umgeschaltet. Bei Port ≠ 0 oder Basis ≠ 0xB00 ist Schreiben gesperrt.
- Vor jedem Schreiben läuft die Probe. Geschrieben wird nur bei: Board MS-7A32, 0x29 = ACK, kein SPD-Verdacht.

## Haftungsausschluss
Inoffizielles Community-Projekt, nicht mit MSI verbunden. Direkter Zugriff auf SMBus/Super-I/O kann bei falscher
Hardware Schaden anrichten. Nur für MSI X370 Gaming Pro Carbon (MS-7A32) gedacht. Benutzung auf eigene Gefahr.
Es werden keine MSI-Binärdateien mitgeliefert. Das Protokoll wurde durch statische Analyse zur Herstellung von
Interoperabilität dokumentiert.

## Lizenz
[MIT](LICENSE)

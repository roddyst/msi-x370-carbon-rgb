# SignalRGB-Plugin: MSI X370 Gaming Pro Carbon (MS-7A32)

Steuert die Onboard-LEDs über den Mystic-Light-V2-Controller am FCH-SMBus (PIIX4, Basis 0x0B00, 7-Bit-Adresse 0x29).
Protokoll: [`../docs/PROTOCOL.md`](../docs/PROTOCOL.md).

## Voraussetzungen
- SignalRGB ab **2.4.66**: Das Plugin nutzt das Modul `@SignalRGB/systeminfo` für den Board-Namen.
- Den Autostart des eigenen Tools entfernen: `msirgb --uninstall-autostart`. Die MSI-Software darf nicht laufen,
  sonst schreiben zwei Programme auf den Controller.

## Installation
1. `MSI_SMBus_Motherboard_Controller_0x7A32.js` nach `%userprofile%\Documents\WhirlwindFX\Plugins\` kopieren.
   Eine ältere Plugin-Datei (`MSI_X370_Gaming_Pro_Carbon_SMBus.js`) dort vorher löschen, sonst erscheint das Board doppelt.
2. SignalRGB komplett beenden (auch im Tray) und neu starten.

## LEDs auf dem Canvas (5 × 9)
| LED | Maske 80–83 | Position |
|---|---|---|
| I/O Shroud | 00,00,FF,00 | oben links |
| Edge LEDs (Standard: zusammengefasst) | 00,7F,00,00 | rechts |
| Edge LED 1–7 (einzeln) | 00,01…40,00,00 | rechte Spalte, oben → unten |
| Logo | 00,80,00,00 | unten rechts |
| Lower Left | FF,00,00,00 | unten links |
| JRGB Header | 00,00,00,FF | Mitte (standardmäßig aus, ungetestet) |

## Einstellungen
| Einstellung | Standard | Bedeutung |
|---|---|---|
| Edge LEDs | Combined | `Individual` zeigt die 7 Rand-LEDs einzeln, ist aber doppelt so langsam |
| Enable Per-Zone Color Calibration | aus | R/G/B-Gain je Zone in %, neutral 100 |
| Update Sequence | Optimized | überspringt unveränderte Register; `Standard` = komplette MSI-Sequenz |
| Send Zone-On With Every Color Update | aus | nur nötig, falls Farben nicht mehr wechseln |
| Pause After Commit | 1 ms | der Controller lehnt direkt nach einem Commit gelegentlich einen Write ab |
| Delay After Each SMBus Write | 0 ms | MSI nutzt 30 ms |
| Commit Repeats | 1 | MSI sendet 3× |
| Max Zone Updates Per Frame | 11 | |
| Color Change Threshold | 2 | Zone wird erst ab dieser Änderung neu geschrieben |
| Log Timing Every 5 Seconds | aus | Bus-Zeiten und Fehler ins SignalRGB-Log |

Kalibrierwerte, die bei mir zu den Lüftern (SignalRGB #6A00F9) passen:

| Zone | R | G | B |
|---|---|---|---|
| Logo und I/O | 160 | 100 | 80 |
| Edge | 23 | 100 | 55 |
| Lower Left | 8 | 100 | 102 |

## Erkennung und Sperren
- **Board-Name:** `systeminfo.GetMotherboardInfo().model` muss „7A32“ oder „X370 GAMING PRO CARBON“ enthalten. Das wird vor jedem
  Buszugriff geprüft, und vor dem ersten Write noch einmal.
- **Scan (nur lesend):** AMD-Bus mit Basis 0x0B00 (0x0B20 wird ignoriert), DDR4-SPD an 0x50–0x53, 0x29 antwortet (ACK) und sieht nicht
  wie ein SPD aus.
- **Geschrieben wird nur an 0x29**, jedes Update unter `TransactionLock()`. Gesperrt: 0x30–0x37, 0x39/0x3A (ENE-RAM-RGB), 0x50–0x57.

## Bekannte Einschränkungen
- **Firmware-Fade:** Der Controller blendet Farben selbst über (Rot → Blau über Pink/Lila). Das Board hinkt deshalb schnellen
  Effekten und dem RAM hinterher. In der MSI-Software gibt es kein Register für die Überblendzeit.
- **Nur Byte-Writes:** Der Controller zählt Registeradressen nicht hoch. Word- und Block-Writes gehen nicht.
- **Timing:** etwa 2,1 ms pro SMBus-Write, etwa 37 ms pro Durchgang mit den Standardwerten.

## Fehlersuche
Die Scan-Schritte stehen im SignalRGB-Log mit `MS-7A32:`. Mit „Log Timing Every 5 Seconds“ kommen alle 5 s Zeilen `Timing:` und `Settings:` dazu.

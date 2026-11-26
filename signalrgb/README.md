# SignalRGB-Plugin: MSI X370 Gaming Pro Carbon (MS-7A32)

Steuert die Onboard-LEDs über den Mystic-Light-V2-Controller am FCH-SMBus (7-Bit 0x29), siehe [`../docs/PROTOCOL.md`](../docs/PROTOCOL.md).

## Installation
1. Autostart des eigenen Tools entfernen, damit es nicht dazwischenschreibt:
   `msirgb --uninstall-autostart`. MSI-Software (Gaming APP / Dragon Center) darf ebenfalls nicht laufen.
2. `MSI_X370_Gaming_Pro_Carbon_SMBus.js` nach `%userprofile%\Documents\WhirlwindFX\Plugins\` kopieren.
3. SignalRGB komplett beenden (Tray) und neu starten. Das Board erscheint unter „Geräte“ und kann auf das Layout gezogen werden.

## LEDs auf dem Canvas (5 × 9)
| LED | Maske 80–83 | Position |
|---|---|---|
| I/O-Blende | 00,00,FF,00 | oben links |
| Rand LED 1–7 | 00,01…40,00,00 | rechte Spalte, oben → unten |
| Logo | 00,80,00,00 | unten rechts |
| Unten links | FF,00,00,00 | unten links |
| JRGB | 00,00,00,FF | Mitte (standardmäßig aus) |

## Einstellungen
- **Zonen-Kalibrierung**: rechnet die SignalRGB-Farbe mit den gemessenen Gains in Rohwerte um (#6A00F9 → Logo/IO AA00C8,
  Rand 180088, Unten links 0800FF). Die Werte stehen in `CAL` oben in der Datei. Grün ist ungemessen, „Unten links“ ist vorläufig.
- **Pause nach jedem Write / Commit-Wiederholungen**: Standard wie MSI (30 ms, 3×). Ein Zonen-Update dauert damit ca. 0,3 s.
  Für flüssigere Effekte kann man z. B. 5 ms / 1× versuchen. Das ist auf der Hardware **noch nicht getestet**.
- **Max. Zonen-Updates pro Frame**: begrenzt, wie lange ein Render-Frame blockiert. Geänderte Zonen werden reihum geschrieben.
- **Änderungsschwelle**: Eine Zone wird nur neu geschrieben, wenn sich ein Kanal um mehr als diesen Wert ändert.

## Erkennung und Sperren
- **Scan** (nur lesend): AMD-Bus, Basis **0x0B00** (0x0B20 wird ignoriert), DDR4-SPD an 0x50–0x53 (Byte 2 = 0x0C),
  0x29 antwortet (ACK) und sieht nicht wie ein SPD aus.
- **Board**: In `Initialize()` muss `device.getMotherboardName()` „7A32“ oder „X370 GAMING PRO CARBON“ enthalten (wie im
  offiziellen Asus-SMBus-Plugin). Sonst gibt es keinen einzigen Write. SubVendor/SubDevice werden nicht benutzt, weil
  SignalRGB auf AMD PIIX4 dort 0 liefert.
- **Gesperrt**: 0x30–0x37, 0x39/0x3A (ENE-RAM-RGB), 0x50–0x57. Geschrieben wird nur an 0x29.

## Fehlersuche
Alle Scan-Schritte stehen im SignalRGB-Log mit `MS-7A32 scan:`. Steht dort „Basis nicht lesbar. Bus-API: …“, bitte die
Liste melden. Dann prüft das Plugin die Basis über die richtige Funktion statt über den Busnamen.

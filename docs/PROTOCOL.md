# MSI X370 Gaming Pro Carbon (MS-7A32): Onboard-RGB-Protokoll

Quelle: MSI Gaming APP 6.2.0.99 (`gaming_app_6.zip`), statisch analysiert, nichts ausgeführt.
Relevante Dateien (unter `extracted/gaming_app/inno/app/`):

| Datei | Rolle |
|---|---|
| `MSI_LED.exe` (.NET) | LED-Dienst; wählt je Board die MBAPI-Funktionen |
| `Lib/MBAPI_x86.dll` (nativ x86, MFC) | Board-Logik, Super-I/O- und SMBus-Sequenzen |
| `Lib/SMBus_Engine.dll` (nativ x86) | SMBus-Host-Treiber (Klassen `ATISMBus`, `IntelSMBus`) |
| `Lib/Driver_Engine.dll` + `Lib/NTIOLib*.sys`, `WinRing0*` | Port-I/O-Treiber (wird von uns **nicht** benutzt) |

Adressen unten beziehen sich auf `MBAPI_x86.dll` (ImageBase 0x10000000) bzw. `SMBus_Engine.dll`.

---

## 1. Ergebnis in Kürze

**Beim MS-7A32 läuft Mystic Light nicht über die Super-I/O-RGB-Bank (LDN 0x12, Register 0xF0–0xFF) wie bei msi-rgb/OpenRGB,
sondern über einen RGB-Controller am SMBus: Slave 0x52 (8-Bit) = 0x29 (7-Bit), AMD-FCH-SMBus an Port 0xB00.**

Belege:
- `MSI_LED.exe`, `CControl::TimerControlMB`: Der Boardname `"X370 GAMING PRO CARBON"` / `"... AC"` setzt die Zonenzahl auf 3.
  Danach werden die V2-Exporte aufgerufen (`LEDMysticControlV2(…, 19)`, `SetMysticLEDColorV2(…, 255, 0, 0)` usw.).
- Alle `*V2`-Exporte in MBAPI landen in `0x1001c830`. Dieser Kommando-Sender schreibt ausschließlich SMBus-Bytes an Slave 0x52.
- Board-Init für `"7A32"` (`0x10014309`): baut das Board-Objekt (`0x10010300`) und setzt die Flags `eb0=1`, `eb5=1`, `eae=1`.
- Abgleich: msi-rgb (nagisa) und der OpenRGB-`MSIRGBController` führen **MS-7A32 nicht**. Der Detector-Liste von OpenRGB
  fehlt "7A32". msi-rgb listet nur NCT6795D-Boards, X370 Carbon ist nicht dabei.

Daneben fasst MBAPI beim 7A32 die Super-I/O nur an einer Stelle an: `LEDControl`, Register 0xE4 Bit 0 in LDN 0x12 (siehe 4.).

---

## 2. Transport A: SMBus (Hauptpfad für Mystic Light V2)

### 2.1 Host-Controller (aus `SMBus_Engine.dll`, Klasse `ATISMBus`)

AMD FCH SMBus0, PIIX4-kompatibel, Basis **0xB00** (`0x10003e30: mov eax,0xb00`).

| Port | Name | Nutzung |
|---|---|---|
| 0xB00 | HSTSTS | Status lesen; schreibt 0xFF zum Löschen; wartet auf 0x02 (INTR), 0x04 = Fehler |
| 0xB02 | HSTCNT | `0x48` = START + Protokoll „Byte Data“ |
| 0xB03 | HSTCMD | Register-Nummer des Slaves |
| 0xB04 | HSTADD | `addr8 \| rw` (8-Bit-Format, Read = `+1`) → **0x52 schreiben** |
| 0xB05 | HSTDAT0 | Datenbyte |

Ein Byte-Write ist damit (Adresse im 8-Bit-Format, siehe 7.2): Status löschen → HSTADD=0x52 → HSTCMD=reg → HSTDAT0=val → HSTCNT=0x48 → warten.
MBAPI ruft das als `SMBWrite(0x52, reg, val, retries=0x1E)` auf (vtable `[obj+8]+8`).
Gegenseitiger Ausschluss: Mutex `Global\Access_SMBUS.HTP.Method`.

### 2.2 Register des RGB-Controllers (Slave 0x52)

Jede V2-Funktion ruft `0x1001c830(a1 … a14)` auf. Dabei gilt immer:

```
W 0x70 <- sel0          (V2: 0, Mono/All: Gruppenauswahl)
W 0x71 <- sel1
W 0x80 <- a1            Zonen-Maske Byte 0
W 0x81 <- a2            Zonen-Maske Byte 1
W 0x82 <- a3            Zonen-Maske Byte 2 (nur *_1-Varianten)
W 0x83 <- a4            Zonen-Maske Byte 3
dann je Kommando (a5):
```

| Kommando a5 | zusätzliche Writes | Commit (3× schreiben, je 30 ms Sleep) | Genutzt von |
|---|---|---|---|
| **0x8A Farbe** | `0x88<-R`, `0x89<-G` | `0x8A<-B` | `SetMysticLEDColorV2(m0,m1,R,G,B)` |
| **0x9F Ein/Aus** | `0x88..0x8A <- 0` | `0x9F<-val` | `LEDMysticControlV2`, `LEDAllControlV2` (val 2 = an, 0 = aus) |
| 0x90 Atmen | `0xE0<-a10`, `0xE1<-a11` | `0x90<-a6` | `SetMysticBreathingModeV2(m0,m1,val,speed)`: E0=0, E1=speed |
| 0x91 Blinken | `0xE0..0xE2 <- a10..a12` | `0x91<-a6` | `SetMysticFlashingModeV2(m0,m1,val,p4,p5)`: E1=p4, E2=p5 |
| 0x99 Doppelblinken | `0xE0..0xE3, 0xE5 <- a10..a14` | `0x99<-a6` | `SetMysticDualBlinkingModeV2`: E0=2, E1=p4, E2=p5, E5=p6 |
| 0x95 Regenbogen | `0xE1<-a11` | `0x95<-a6` | `SetMysticRainbowModeV2`: E1=3, val=0 |
| 0x94 Stack | `0xE0,0xE1 <- a10,a11` | `0x94<-a6` | `SetMysticStackV2`: E1=3, val=0 |
| sonst | – | `reg(a5)<-a6` (2×) | Default-Zweig |

Hinweise:
- Bei „Farbe“ ist das Commit-Register 0x8A gleichzeitig das Blau-Register. Blau wird also dreimal geschrieben.
- `LEDMysticControlV2(m0, m1, val, mode)`: `mode==0x13 (19)` sendet 0x9F mit `val`. `mode==0x15 (21)` tut im V2-Pfad nichts.
- Farbformat: **24 Bit RGB, je 1 Byte 0–255** (0x88=R, 0x89=G, 0x8A=B). Keine 4-Bit-Frames wie bei der NCT-Bank.

### 2.3 Unsicher / nicht statisch belegbar
- **Zonen-Masken (0x80–0x83):** Die App übergibt sie aus dem Benutzerprofil (`ExtendParameter1`, Summe der Zeilen),
  sie stehen nicht als Konstanten im Code. **Inzwischen auf der Hardware vermessen, siehe Abschnitt 10.**
- Bedeutung von `val` (a6) bei Atmen/Blinken und genaue Speed-Skala von E1/E2: aus den Aufrufern nicht eindeutig.
- 0x70/0x71: bei Mystic-V2 immer 0. Mono/All übergeben eigene Werte (Gruppe Mono/All?).

---

## 3. Transport B: Super-I/O (NCT679x), Low-Level wie in MBAPI

Implementierung `0x1002ce60` (Enter), `0x1002ce90` (Exit), `0x10031c50` (Read), `0x10031cf0` (Write):

```
Enter : outb(0x4E,0x87); outb(0x4E,0x87)
Read  : Enter; outb(0x4E,0x07); outb(0x4F,LDN); Sleep(10); outb(0x4E,reg); v=inb(0x4F)
Write : Enter; outb(0x4E,0x07); outb(0x4F,LDN); Sleep(10); outb(0x4E,reg); outb(0x4F,val)
Exit  : outb(0x4E,0xAA)
```
Index-Port **0x4E**, Daten-Port **0x4F** (fest kodiert). Mutex: `Global\Access_SUPERIO.HTP.Method` (`0x101fe07c`).

## 4. Super-I/O-Zugriffe beim MS-7A32 (`LEDControl`, `0x1001cf90`, Flag `eb0=1`)

| Aufruf | Aktion |
|---|---|
| `LEDControl(0x13)` | LDN 0x12, Reg 0xE4 = `(E4 & 0xF0) \| 0x01` |
| `LEDControl(0x15)` | LDN 0x12, Reg 0xE4 = `E4 & 0xF0` |

Laut msi-rgb/OpenRGB heißt 0xE4 Bit 0 „RGB-Subsystem der NCT-Bank deaktivieren“. MSI setzt das Bit beim Einschalten von
Mystic Light vermutlich, damit die NCT-Bank dem SMBus-Controller nicht dazwischenfunkt. Das ist **nicht verifiziert**.

## 5. Abgleich mit msi-rgb / OpenRGB `MSIRGBController`

| Punkt | msi-rgb / OpenRGB | MBAPI beim MS-7A32 |
|---|---|---|
| Unlock/Lock | 0x87 0x87 / 0xAA an 0x4E (oder 0x2E) | identisch, nur 0x4E |
| LDN | 0x12 (vorher LDN 0x09 Reg 0x2C Bit 4 setzen) | 0x12 (nur Reg 0xE4) |
| 0xE0 Enable-Maske 0xE0 | ja | nicht benutzt |
| 0xE4 Bit 0 = Disable, Bit 3 = Pulse, Bits 0–2 = Blink | ja | nur Bit 0 (an/aus) |
| 0xF0–0xFB Farben (4-Bit × 8 Frames), 0xFE/0xFF Timing/Invert | ja | **nicht benutzt** |
| Board-Liste | ohne 7A32 | 7A32 → SMBus-Pfad |

Fazit: Das NCT-Protokoll von msi-rgb/OpenRGB ist sauber dokumentiert, aber für dieses Board laut Herstellercode nicht der
LED-Pfad. Das Tool implementiert den **SMBus-Pfad als Standard** und die NCT-Bank als **experimentellen Fallback**
(Modus `--backend sio`), falls Header oder LEDs am Board doch an der NCT-Bank hängen.

## 6. Sequenzen für das Tool

```
Farbe (alle Zonen):  W70=0 W71=0 W80=FF W81=FF W82=FF W83=00 W88=R W89=G W8A=B ×3 (30 ms)
Einschalten:         W70..83 wie oben, W88=W89=W8A=0, W9F=02 ×3
Ausschalten:         Maske wie oben, W88..8A=0, W9F=00 ×3
Atmen:               Maske, WE0=0 WE1=speed, W90=val ×3
Blinken:             Maske, WE0=0 WE1=p4 WE2=p5, W91=val ×3
Regenbogen:          Maske=0, WE1=3, W95=0 ×3
```

---

## 7. Port-Mux, SMBus-Basis und Adressformat (Prüfung vor jedem Write)

### 7.1 Kein Port-Wechsel durch MSI
- In `MBAPI_x86.dll`, `SMBus_Engine.dll`, `Driver_Engine.dll` und `MSI_LED.exe` (IL) gibt es **keinen** Zugriff auf
  PMIO 0xCD6/0xCD7, kein FCH-MMIO 0xFED80xxx und keinen zweiten SMBus-Base (0xB20).
  Geprüft wurden alle Immediates und alle Port-Argumente, die an `WriteIoPortByte`/`ReadIoPortByte` gehen.
  `SMBus_Engine.dll` verwendet ausschließlich die Ports **0xB00–0xB07**.
- Die Basis ist fest kodiert: `ATISMBus::GetBase` (`0x10003e30`) liefert `mov eax,0xb00`.
- Klassenwahl in `SMBus_Engine` (`0x10003ee0`): `PCIConfigRead(0:0.0, Reg 0)`. Ist die Vendor-ID 0x8086, wird `IntelSMBus` genommen,
  sonst `ATISMBus` (Basis 0xB00, vtable `0x10158f1c`). `PCIConfigWrite` wird im LED-/SMBus-Pfad nicht aufgerufen.
- Der 7A32-Zweig ruft `SMBusInitialization(drv, 1)` auf (`0x10014351`). Der Parameter `1` ist **kein Port**:
  Er landet in `[obj+0xC]` und schaltet nur ein `Sleep(retries)` (= 30 ms) nach jeder Transaktion ein (`0x10001364`).
- Fazit: MSI nutzt den FCH-SMBus-Port, den das BIOS eingestellt hat (normal Port 0, Basis 0xB00), und schaltet nicht um.

### 7.2 Adressformat und SPD
- Byte-Write in `ATISMBus` (`0x10001306`ff): `out(0xB04, addr)`, `out(0xB03, reg)`, `out(0xB05, val)`, `out(0xB02, 0x48)`.
  Die Adresse geht **ungeschoben** nach HSTADD. Bei Reads wird `addr+1` geschrieben (`0x100014a1: inc al`).
  Also ist 0x52 die 8-Bit-Form: **7-Bit-Adresse = 0x29, Write**.
- Gegenprobe im selben Treiber: Die SPD-Page-Umschaltung schreibt `0x6C/0x6E` (= 7-Bit 0x36/0x37, DDR4-SPA) nach 0xB04
  (`0x10001415: lea eax,[eax*2+0x6c]`). Auch dort gilt also 8-Bit-Format.
- RAM-SPD liegt bei 7-Bit **0x50–0x57** (8-Bit 0xA0–0xAF). 7-Bit 0x29 ist **kein** SPD-Slot.
- **Gefahr:** PawnIO `SmbusPIIX4` (`ioctl_smbus_xfer`, `in[0]`) erwartet **7-Bit** und schiebt selbst (`addr<<1 | rw`).
  Wer dort 0x52 übergibt, trifft den SPD von DIMM-Slot 2. Im Tool ist die Adresse daher fest **0x29**.
  Ein Guard verweigert jeden Zugriff auf 0x30–0x37 und 0x50–0x57.

### 7.3 Regeln für das Tool
1. Der Port-Mux wird **nie** geändert. Der aktuelle Port wird nur gelesen: `ioctl_piix4_port_sel(-1)` liefert ihn ohne Änderung.
   Schreiben ist nur auf Port 0 (Basis 0xB00) erlaubt, so wie bei MSI.
2. `--probe` ist rein lesend: Identität/Basis, aktueller Port, SPD-Scan 0x50–0x57 (Byte 2 = DRAM-Typ, 0x0C = DDR4),
   Read-Byte-Data von 0x29 auf den Registern 0x70/0x71/0x80–0x83/0x88–0x8A/0x9F.
3. Ein Write auf 0x29 ist nur erlaubt, wenn alle diese Bedingungen gelten:
   - Port 0 ist aktiv.
   - 0x29 antwortet.
   - 0x29 sieht **nicht** wie ein SPD aus (Register 0x02 ≠ 0x0C/0x0B/0x0E/0x12, und kein identischer Dump zu einem der 0x50–0x57-SPDs).
   - Der Aufruf enthält `--i-know-what-im-doing`.
4. Mutex: `Global\Access_SMBUS.HTP.Method` (wie MSI und PawnIO) vor jedem SMBus-Zugriff, beim SIO-Backend
   `Global\Access_SUPERIO.HTP.Method` (MSI) und `Global\Access_ISABUS.HTP.Method` (PawnIO-Konvention).

## 8. Parameterwerte, die MSI_LED.exe tatsächlich übergibt (IL, `CControl`)

| Aufruf | Werte |
|---|---|
| `LEDMysticControlV2(m0,m1,m2, val, 19)` | val = **2** (Zone an) bzw. 0 |
| `SetMysticLEDColorV2(m0,m1,m2, R,G,B)` | z. B. 255,0,0 |
| `SetMysticBreathingModeV2(m0,m1,m2, 2, 13)` | val 2, E1 = **13** |
| `SetMysticFlashingModeV2(m0,m1,m2, 2, 50, 100)` | E1 = 50, E2 = 100 |
| `SetMysticDualBlinkingModeV2(m0,m1,m2, 2, 50, 25, 100)` | E0 = 2, E1 = 50, E2 = 25, E5 = 100 |
| `SetMysticRainbowModeV2()` | vorher `LEDMonoControlV2(…, 21)` (Mono aus) |

Masken: Die App übergibt **3 Bytes** (`list[1][0..2]` → 0x80–0x82). Die Inhalte kommen aus dem Profil (siehe 2.3).
Das Tool arbeitet mit benannten Zonen (Abschnitt 10). Ohne `--zone` wird FF,FF,FF,FF geschrieben (alle Zonen inkl. 0x83).

## 9. ACK/NACK-Erkennung in `--probe`

Messergebnis Nutzer (26.11.2026): 0x50–0x53 DDR4-SPD, 0x29 liefert bei allen Registern 0xFF.

- PawnIO `SmbusPIIX4` gibt SMBHSTSTS (0xB00) nicht roh heraus. `piix4_transaction` wertet den Status selbst aus:
  Bit 2 (DEV_ERR) → `STATUS_NO_SUCH_DEVICE` (0xC000000E), Bit 3/4 → `STATUS_IO_DEVICE_ERROR`, kein INTR in 64 ms →
  `STATUS_IO_TIMEOUT`, Status nicht löschbar → `STATUS_DEVICE_BUSY`.
  Bei einem Fehler wird das Datenregister **nicht** gelesen. Ein gelesener Wert (auch 0xFF) heißt also: kein DEV_ERR, das Gerät hat ACK gegeben.
- Das Tool rechnet den HRESULT von `pawnio_execute` zurück (`HRESULT_FROM_WIN32(RtlNtStatusToDosError(nt))`, zur Laufzeit
  berechnet) und gibt `0x29: ACK` / `0x29: NACK` / `FEHLER (…)` aus. Methode: **Receive Byte** (Read), zweite Meinung mit
  **Quick Read**. Quick Write wird nicht verwendet, weil es auf dem Bus ein Write ist.
- Folgerung aus dem Messwert: 0x29 hat ACK gegeben. Dass überall 0xFF kommt, passt zu einem nur beschreibbaren Controller
  (MSI liest 0x52 nie zurück). Es ist aber kein Beleg für das Registerlayout.
- Bekannte Lücke im Modul: Ein Status mit INTR und reservierten Bits (0x20/0x40/0x80) ohne 0x04/0x08/0x10 gilt als Erfolg.

---

## 10. Hardware-Ergebnisse MS-7A32 (getestet 26.11.2026)

### 10.1 Probe und Schreiben
- 0x50–0x53: DDR4-SPD (4 Riegel), ACK. 0x54–0x57: NACK.
- 0x29: ACK, liest überall 0xFF. Der Controller ist also nur beschreibbar.
- **Schreiben über 7-Bit 0x29 funktioniert**: `--color FF0000` (static) ergibt Rot. Damit ist der in Abschnitt 1–2 abgeleitete Pfad bestätigt.

### 10.2 LED-Karte (Zonen-Masken 0x80–0x83)

| Zone (Tool) | Maske 80,81,82,83 | Sichtbar |
|---|---|---|
| `links` | FF,00,00,00 | Beleuchtung unten links (Bits einzeln **nicht getestet**) |
| `rand` | 00,7F,00,00 | rechter Rand / Hintergrund, 7 LEDs (Bits 01–40) |
| `rand1`…`rand7` | 00,01…40,00,00 | Einzel-LED, von oben nach unten (eine hinter Kabel verdeckt) |
| `logo` | 00,80,00,00 | Logo unten rechts |
| `io` | 00,00,FF,00 | I/O-Blende oben links (Bits einzeln **nicht getestet**) |
| `jrgb` | 00,00,00,FF | nichts sichtbar, vermutlich JRGB-Header (nichts angeschlossen) |

- **Farben pro Zone:** nacheinander mit der jeweiligen Maske schreiben. Zonen, die schon geschrieben sind, behalten ihre Farbe.
  Das Tool schreibt in der Reihenfolge `links, rand, rand1…7, logo, io, jrgb`, Einzel-LEDs überschreiben also `rand`.
- Je Zone: `0x9F←2` (an, ×3) und danach Farbe `0x88/0x89/0x8A` (×3). Aus: `0x9F←0`. Mit 30 ms nach jeder Transaktion sind das ca. 20 Writes, also ca. 0,6 s pro Zone.

### 10.3 Farbabgleich (Ziel: Lüfter in SignalRGB #6A00F9)

| Zone | gefundener Rohwert | Status |
|---|---|---|
| logo | AA00C8 | passt (milchige Abdeckung) |
| io | AA00C8 | passt (milchige Abdeckung) |
| rand | 180088 | passt (direkte LEDs) |
| links | 0800FF | **vorläufig**: Rotkanal sehr stark (4000E8 schon zu pink), 0000FF zu blau, 0800FF–1800FF zu hell, 0C00C0/080090/060060 passen nicht |

Derselbe Hexwert sieht je Zone völlig anders aus. Das liegt an Abdeckung, LED-Typ und vermutlich auch an einer
nichtlinearen Helligkeit oder anderen Kanalgewichtung in `links`.

### 10.4 Kalibrierung (Tool)
Je Zone und Kanal: `out = 255 · clamp(gain · (in/255 · helligkeit)^gamma, 0, 1)`.
Die Standard-Gains sind so abgeleitet, dass **#6A00F9 genau die gefundenen Rohwerte ergibt** (gamma = 1):

| Zone | Gain R | Gain G | Gain B |
|---|---|---|---|
| links | 0.0755 | 1 (ungemessen) | 1.0241 |
| rand (+ rand1…7) | 0.2264 | 1 (ungemessen) | 0.5462 |
| logo, io | 1.6038 | 1 (ungemessen) | 0.8032 |
| jrgb | 1 | 1 | 1 |

Mit nur einem Messpunkt pro Zone (Grün = 0) sind Gamma und Grün-Gain **nicht bestimmbar**. Für andere Zielfarben
sind die Werte daher eine lineare Näherung. Für `links` sollten weitere Messpunkte folgen, z. B. bei halber
Helligkeit, um das Gamma zu bestimmen.

### 10.5 Profil und Autostart
- `config.json` neben der EXE (oder `--config`): `target`, `zones.<name>` mit `enabled/mode/color/brightness/calibrated/speed`
  und `calibration.<name>` mit `gain[3]/gamma[3]/note`. `calibrated=false`: `color` ist der Rohwert.
  `calibrated=true`: `color` ist die SignalRGB-Zielfarbe.
- `--apply` schreibt das Profil (vorher Probe). `--target RRGGBB` setzt alle Hauptzonen kalibriert.
- `--install-autostart` legt die geplante Aufgabe `msirgb-apply` an: Auslöser Anmeldung (+15 s) und
  `Microsoft-Windows-Power-Troubleshooter` Event 1 = Aufwachen aus Standby (+10 s). Läuft mit höchsten Privilegien und
  führt `--apply --config … --log --i-know-what-im-doing` aus. Das Log landet in `msirgb.log` neben der config.

---

## 11. Erkenntnisse aus dem SignalRGB-Plugin (getestet 26.11.2026)

### 11.1 Verhalten des Controllers
- **Übernahme der Farbe:** Nach dem Einschalten (`0x9F ← 2`) werden Farb-Updates über 0x88–0x8A zuverlässig übernommen. Mit den
  Einstellungen in 11.3 wechseln die Farben auch ohne erneutes `0x9F` pro Update. In einer frühen Plugin-Fassung (Header immer
  komplett, 30 ms Pause, Commit 3×) kam ohne `0x9F` vor jeder Farbe nur die erste Farbe an. Die Ursache ist nicht geklärt.
- **Register werden gehalten:** Masken (0x80–0x83) und Auswahl (0x70/0x71) behalten ihren Wert. Unveränderte Register muss man nicht
  neu schreiben. Ein Farb-Update besteht dann aus den geänderten Masken-Bytes, R, G und B (B = Commit), im Mittel 5,3 Writes.
- **Mehrere Zonen, eine Farbe:** Masken lassen sich ODER-verknüpfen. Eine Farbe für mehrere Zonen ist ein einziger Commit.
  Verschiedene Farben brauchen je einen eigenen Commit.
- **Kein Auto-Increment:** Ein SMBus-Word-Write auf 0x88 setzt nur 0x88, das zweite Byte geht nicht nach 0x89. Word- und Block-Writes
  sind daher unbrauchbar, nur Byte-Writes funktionieren. Ein Block-Write würde zusätzlich ein Längenbyte voranstellen.
- **Firmware-Fade:** Farbwechsel werden im Controller weich übergeblendet (Rot → Blau über Pink/Lila). Für statische Farben schreibt
  MSI nur 0x88–0x8A. Ein Register für die Überblendzeit gibt es dort nicht.
- **NAKs nach dem Commit:** Direkt nach einem Commit lehnt der Controller gelegentlich den nächsten Write ab. 1 ms Pause nach dem Commit
  und eine Wiederholung nach 1 ms beheben das vollständig.

### 11.2 Alle Register, die MBAPI an Slave 0x52 schreibt
| Register | Bedeutung |
|---|---|
| 0x70, 0x71 | Auswahl (V2: 0) |
| 0x78 | Mono/All an/aus (`0xFF`, mit 0x70/0x71 als Gruppe) |
| 0x80–0x83 | Zonen-Masken |
| 0x88–0x8A | R, G, B (0x8A = Commit) |
| 0x90, 0x91, 0x92, 0x93, 0x94, 0x95, 0x96, 0x99, 0x9E | Effekte: Atmen, Blinken, Marquee, Meteor, Stack, Regenbogen, Lightning, Doppelblinken, Musik |
| 0x9F | Zone an (2) / aus (0) |
| 0xE0–0xE5 | Effekt-Parameter (Speed usw.), nur zusammen mit den Effekt-Befehlen |
| 0x24, 0x8F, 0xE7–0xFD | nur in den Nicht-V2-/Renesas-Funktionen, beim MS-7A32 nicht benutzt |

`SMBus_Engine.dll` kann Word- (HSTCNT 0x4C) und Block-Writes (0x54). MBAPI benutzt für 0x52 aber nur Byte-Data-Writes (0x48).

### 11.3 Gemessenes Timing in SignalRGB
Einstellungen: Delay 0, Commit 1, Commit-Pause 1 ms, Rand zusammengefasst, 4 Zonen. Ergebnis: 2,1 ms pro Write, ca. 37 ms pro Render,
14 Renders/s, 5,3 Writes pro Update. Alle gelegentlichen NAKs wurden durch die Wiederholung behoben.

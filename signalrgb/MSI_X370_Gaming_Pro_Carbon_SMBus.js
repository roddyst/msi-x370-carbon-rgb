// SignalRGB plugin: MSI X370 Gaming Pro Carbon (MS-7A32) onboard RGB
//
// Mystic Light V2 controller on the AMD FCH SMBus, 7-bit address 0x29
// (MSI writes 8-bit 0x52). Protocol: docs/PROTOCOL.md sections 2, 6 and 10.
//
// Modifying SMBus plugins is dangerous. This plugin writes ONLY to 0x29.
// It never writes to the SPD addresses 0x50-0x57, 0x30-0x37 or the ENE RAM
// controllers 0x39/0x3A. It only reads SPD byte 2 at 0x50-0x53 during the scan.
//
// Install: copy this file to %userprofile%\Documents\WhirlwindFX\Plugins\
// and restart SignalRGB.

/* global shutdownColor:readonly LightingMode:readonly forcedColor:readonly
          calibrationEnabled:readonly globalBrightness:readonly
          txDelay:readonly commitRepeats:readonly maxZonesPerFrame:readonly
          colorThreshold:readonly jrgbEnabled:readonly */

const MYSTIC_ADDR = 0x29;                 // 7-bit. NEVER 0x52 (that is SPD slot 2 in 7-bit form)
const FORBIDDEN = [[0x30, 0x37], [0x39, 0x3A], [0x50, 0x57]];  // 0x39/0x3A = ENE RAM RGB
const MSI_SMBUS_BASE = 0x0B00;

export function Name() { return "MSI X370 Gaming Pro Carbon (SMBus)"; }
export function Publisher() { return "msi-x370-carbon-rgb"; }
export function Type() { return "SMBUS"; }
export function DeviceType() { return "motherboard"; }
export function Size() { return [5, 9]; }
export function DefaultPosition() { return [0, 0]; }
export function DefaultScale() { return 8.0; }
export function ImageUrl() { return "https://marketplace.signalrgb.com/devices/brands/msi/motherboards/motherboard.png"; }

export function ControllableParameters() {
	return [
		{"property":"shutdownColor", "group":"lighting", "label":"Shutdown Color", "min":"0", "max":"360", "type":"color", "default":"#6A00F9"},
		{"property":"LightingMode", "group":"lighting", "label":"Lighting Mode", "type":"combobox", "values":["Canvas", "Forced"], "default":"Canvas"},
		{"property":"forcedColor", "group":"lighting", "label":"Forced Color", "min":"0", "max":"360", "type":"color", "default":"#6A00F9"},
		{"property":"calibrationEnabled", "group":"lighting", "label":"Zonen-Kalibrierung (an SignalRGB-Farben anpassen)", "type":"boolean", "default":"true"},
		{"property":"globalBrightness", "group":"lighting", "label":"Helligkeit %", "step":"1", "type":"number", "min":"0", "max":"100", "default":"100"},
		{"property":"jrgbEnabled", "group":"", "label":"JRGB-Header ansteuern", "type":"boolean", "default":"false"},
		{"property":"txDelay", "group":"", "label":"Pause nach jedem SMBus-Write (ms, MSI: 30)", "step":"1", "type":"number", "min":"0", "max":"30", "default":"30"},
		{"property":"commitRepeats", "group":"", "label":"Commit-Wiederholungen (MSI: 3)", "step":"1", "type":"number", "min":"1", "max":"3", "default":"3"},
		{"property":"maxZonesPerFrame", "group":"", "label":"Max. Zonen-Updates pro Frame", "step":"1", "type":"number", "min":"1", "max":"11", "default":"3"},
		{"property":"colorThreshold", "group":"", "label":"Änderungsschwelle (0-255)", "step":"1", "type":"number", "min":"0", "max":"64", "default":"2"},
	];
}

// ----------------------------------------------------------------- zones
// Mask bytes for registers 0x80..0x83 (measured on the board, PROTOCOL.md 10.2).
// Canvas layout (5 x 9): I/O top left, edge LEDs right side top->bottom,
// logo bottom right, lower left lighting bottom left, JRGB in the middle.
// Gains map a SignalRGB target colour to the raw value the zone needs
// (#6A00F9 -> logo/io AA00C8, rand 180088, links 0800FF). Green unmeasured.
const CAL = {
	links: [0.0755, 1.0, 1.0241],
	rand:  [0.2264, 1.0, 0.5462],
	logo:  [1.6038, 1.0, 0.8032],
	io:    [1.6038, 1.0, 0.8032],
	jrgb:  [1.0, 1.0, 1.0],
};

const ZONES = [
	{ name: "Unten links", mask: [0xFF, 0x00, 0x00, 0x00], pos: [0, 8], cal: "links" },
	...[0, 1, 2, 3, 4, 5, 6].map(i => (
		{ name: `Rand LED ${i + 1}`, mask: [0x00, 1 << i, 0x00, 0x00], pos: [4, i], cal: "rand" })),
	{ name: "Logo", mask: [0x00, 0x80, 0x00, 0x00], pos: [3, 8], cal: "logo" },
	{ name: "I/O-Blende", mask: [0x00, 0x00, 0xFF, 0x00], pos: [0, 0], cal: "io" },
	{ name: "JRGB", mask: [0x00, 0x00, 0x00, 0xFF], pos: [2, 4], cal: "jrgb", jrgb: true },
];

export function LedNames() { return ZONES.map(z => z.name); }
export function LedPositions() { return ZONES.map(z => z.pos); }

// ----------------------------------------------------------------- scan

/** @param {FreeAddressBus} bus */
export function Scan(bus) {
	const found = [];

	// The board itself is checked by name in Initialize() via device.getMotherboardName(),
	// like the official Asus SMBus plugin. SignalRGB reports SubVendor/SubDevice = 0 on AMD PIIX4.
	if (!bus.IsAMDBus()) { return found; }

	// 1. Only the FCH SMBus at base 0x0B00 (MSI's bus). 0x0B20 (aux port) is ignored.
	const base = busBase(bus);
	bus.log(`MS-7A32 scan: Bus-Basis ${base < 0 ? "unbekannt" : "0x" + hex(base, 4)}`, {toFile: true});

	if (base >= 0 && base !== MSI_SMBUS_BASE) {
		bus.log(`MS-7A32 scan: Bus 0x${hex(base, 4)} ist nicht 0x0B00, ignoriert.`, {toFile: true});

		return found;
	}

	// 2. DDR4 SPD must answer at 0x50-0x53 (read-only, SPD byte 2 = 0x0C). Identifies the main bus
	//    the controller sits on, also when the base address could not be read.
	for (let a = 0x50; a <= 0x53; a++) {
		const t = bus.ReadByte(a, 0x02);

		if (t !== 0x0C) {
			bus.log(`MS-7A32 scan: SPD 0x${hex(a, 2)} Byte 2 = ${t}, erwartet 0x0C (DDR4). Abgebrochen.`, {toFile: true});

			return found;
		}
	}

	if (isForbidden(MYSTIC_ADDR)) { return found; }

	// 3. 0x29 must ACK. Read-only check; the controller ACKs reads but returns 0xFF.
	const r = bus.ReadByte(MYSTIC_ADDR, 0x70);
	bus.log(`MS-7A32 scan: ReadByte(0x29, 0x70) = ${r}`, {toFile: true});

	if (r < 0) {
		bus.log("MS-7A32 scan: 0x29 antwortet nicht (NACK).", {toFile: true});

		return found;
	}

	// 4. A real SPD would return a DRAM type here; the Mystic controller returns 0xFF.
	const t29 = bus.ReadByte(MYSTIC_ADDR, 0x02);

	if ([0x0B, 0x0C, 0x0E, 0x12].includes(t29)) {
		bus.log(`MS-7A32 scan: 0x29 Byte 2 = 0x${hex(t29, 2)} sieht wie SPD aus. Abgebrochen.`, {toFile: true});

		return found;
	}

	bus.log("MS-7A32 scan: Controller 0x29 gefunden.", {toFile: true});
	found.push(MYSTIC_ADDR);

	return found;
}

// Base I/O address of a PIIX4 bus. The API name is not documented, so try the likely
// candidates and fall back to parsing the bus name ("AMD PIIX4 Bus - 0x0b00"). -1 = unknown.
function busBase(bus) {
	for (const fn of ["BaseAddress", "Address", "Base", "BusAddress", "GetBaseAddress"]) {
		if (typeof bus[fn] === "function") {
			const v = Number(bus[fn]());

			if (v > 0) { return v; }
		}
	}

	for (const fn of ["Name", "BusName", "GetName"]) {
		if (typeof bus[fn] === "function") {
			const m = /0x([0-9a-f]{3,4})\b/i.exec(String(bus[fn]()));

			if (m) { return parseInt(m[1], 16); }
		}
	}

	const keys = [];

	for (const k in bus) { keys.push(k); }

	bus.log(`MS-7A32 scan: Basis nicht lesbar. Bus-API: ${keys.join(", ")}`, {toFile: true});

	return -1;
}

// ----------------------------------------------------------------- runtime

let lastSent = [];        // last raw colour written per zone (null = unknown)
let nextZone = 0;         // round-robin start index
let boardOk = false;

export function Initialize() {
	const board = typeof device.getMotherboardName === "function" ? String(device.getMotherboardName()) : "";
	device.log(`Mainboard: ${board}`);

	// Fail closed: no writes unless SignalRGB reports this exact board.
	boardOk = /7A32|X370 GAMING PRO CARBON/i.test(board);

	if (!boardOk || (typeof bus.GetAddress === "function" && bus.GetAddress() !== MYSTIC_ADDR)) {
		device.log("Falsches Board oder falsche Adresse, keine Writes.");
		boardOk = false;

		return;
	}

	device.setName("MSI X370 Gaming Pro Carbon");
	lastSent = ZONES.map(() => null);

	// Switch every zone on (0x9F <- 2), like MSI before setting a colour.
	for (const z of activeZones()) {
		zoneControl(z.mask, 2);
	}
}

export function Render() {
	if (!boardOk) { return; }

	sendColors(false);
}

export function Shutdown(SystemSuspending) {
	if (!boardOk) { return; }

	sendColors(true);
}

export function onjrgbEnabledChanged() {
	if (!boardOk) { return; }

	const j = ZONES.findIndex(z => z.jrgb);
	zoneControl(ZONES[j].mask, jrgbEnabled ? 2 : 0);
	lastSent[j] = null;
}

export function oncalibrationEnabledChanged() { lastSent = ZONES.map(() => null); }
export function onglobalBrightnessChanged() { lastSent = ZONES.map(() => null); }

function activeZones() {
	return ZONES.filter(z => !z.jrgb || jrgbEnabled);
}

function sendColors(shutdown) {
	const threshold = shutdown ? -1 : Number(colorThreshold);
	const limit = shutdown ? ZONES.length : Math.max(1, Number(maxZonesPerFrame));
	let written = 0;

	for (let n = 0; n < ZONES.length && written < limit; n++) {
		const i = (nextZone + n) % ZONES.length;
		const z = ZONES[i];

		if (z.jrgb && !jrgbEnabled) { continue; }

		const raw = toRaw(z, zoneColor(z, shutdown));

		if (lastSent[i] && maxDiff(raw, lastSent[i]) <= threshold) { continue; }

		zoneColorWrite(z.mask, raw);
		lastSent[i] = raw;
		written++;

		if (!shutdown) { nextZone = (i + 1) % ZONES.length; }
	}
}

function zoneColor(z, shutdown) {
	if (shutdown) { return hexToRgb(shutdownColor); }

	if (LightingMode === "Forced") { return hexToRgb(forcedColor); }

	return device.color(z.pos[0], z.pos[1]);
}

// out = 255 * clamp(gain * (in/255 * brightness), 0, 1)   (gamma 1, see Calibration.cs)
function toRaw(z, rgb) {
	const b = Math.min(Math.max(Number(globalBrightness) / 100, 0), 1);
	const gain = calibrationEnabled ? CAL[z.cal] : [1, 1, 1];

	return rgb.map((v, c) => Math.round(Math.min(Math.max(gain[c] * (v / 255) * b, 0), 1) * 255));
}

// ----------------------------------------------------------------- protocol

function w(reg, val) {
	if (!boardOk) { return; }

	const res = bus.WriteByte(reg, val & 0xFF);

	if (res !== undefined && res < 0) {
		device.log(`SMBus-Write 0x${hex(reg, 2)} <- 0x${hex(val, 2)} fehlgeschlagen (${res})`);
	}

	const d = Number(txDelay);

	if (d > 0) { device.pause(d); }
}

function header(mask) {
	w(0x70, 0); w(0x71, 0);
	w(0x80, mask[0]); w(0x81, mask[1]); w(0x82, mask[2]); w(0x83, mask[3]);
}

function commit(reg, val) {
	const n = Math.min(Math.max(Number(commitRepeats), 1), 3);

	for (let i = 0; i < n; i++) { w(reg, val); }
}

// 0x9F: 2 = zone on, 0 = off
function zoneControl(mask, val) {
	header(mask);
	w(0x88, 0); w(0x89, 0); w(0x8A, 0);
	commit(0x9F, val);
}

// 0x88 = R, 0x89 = G, 0x8A = B (also the commit register)
function zoneColorWrite(mask, rgb) {
	header(mask);
	w(0x88, rgb[0]); w(0x89, rgb[1]);
	commit(0x8A, rgb[2]);
}

// ----------------------------------------------------------------- helpers

function isForbidden(addr) {
	return FORBIDDEN.some(([lo, hi]) => addr >= lo && addr <= hi);
}

function maxDiff(a, b) {
	return Math.max(Math.abs(a[0] - b[0]), Math.abs(a[1] - b[1]), Math.abs(a[2] - b[2]));
}

function hexToRgb(h) {
	const m = /^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(h);

	return m ? [parseInt(m[1], 16), parseInt(m[2], 16), parseInt(m[3], 16)] : [0, 0, 0];
}

function hex(v, len) {
	return (v >>> 0).toString(16).toUpperCase().padStart(len, "0");
}

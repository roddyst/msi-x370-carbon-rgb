// Modifying SMBUS Plugins is -DANGEROUS- and can -DESTROY- devices.
import systeminfo from "@SignalRGB/systeminfo";

export function Name() { return "MSI X370 Gaming Pro Carbon"; }
export function Publisher() { return "roddyst"; }
export function Documentation(){ return "troubleshooting/msi"; }
export function Type() { return "SMBUS"; }
export function Size() { return [5, 9]; }
export function DefaultPosition(){return [0, 0];}
export function DefaultScale(){return 8.0;}
export function LedNames() { return vLedNames; }
export function LedPositions() { return vLedPositions; }
export function DeviceType() { return "lightingcontroller"; }
export function ImageUrl() { return "https://assets.signalrgb.com/devices/brands/msi/motherboards/motherboard.png"; }
/* global
shutdownColor:readonly
LightingMode:readonly
forcedColor:readonly
brightness:readonly
jrgbEnabled:readonly
calibrationEnabled:readonly
lowerLeftGainR:readonly
lowerLeftGainG:readonly
lowerLeftGainB:readonly
edgeGainR:readonly
edgeGainG:readonly
edgeGainB:readonly
logoGainR:readonly
logoGainG:readonly
logoGainB:readonly
ioGainR:readonly
ioGainG:readonly
ioGainB:readonly
edgeMode:readonly
updateSequence:readonly
zoneOnPerUpdate:readonly
commitPause:readonly
writeDelay:readonly
commitRepeats:readonly
maxZonesPerFrame:readonly
colorThreshold:readonly
performanceLogging:readonly
*/
export function ControllableParameters() {
	return [
		{
			property: "shutdownColor",
			group: "lighting",
			label: "Shutdown Color",
			description: "This color is applied to the device when the System, or SignalRGB is shutting down",
			min: "0",
			max: "360",
			type: "color",
			default: "#009bde",
		},
		{
			property: "LightingMode",
			group: "lighting",
			label: "Lighting Mode",
			description:
				"Determines where the device's RGB comes from. Canvas will pull from the active Effect, " +
				"while Forced will override it to a specific color",
			type: "combobox",
			values: ["Canvas", "Forced"],
			default: "Canvas",
		},
		{
			property: "forcedColor",
			group: "lighting",
			label: "Forced Color",
			description: "The color used when 'Forced' Lighting Mode is enabled",
			min: "0",
			max: "360",
			type: "color",
			default: "#009bde",
		},
		{
			property: "brightness",
			group: "lighting",
			label: "Brightness (%)",
			description: "Scales all colors sent to the motherboard",
			step: "1",
			type: "number",
			min: "0",
			max: "100",
			default: "100",
		},
		{
			property: "edgeMode",
			group: "settings",
			label: "Edge LEDs",
			description: "Combined drives the 7 edge LEDs as one zone (faster). Individual exposes each edge LED on the canvas",
			type: "combobox",
			values: ["Combined", "Individual"],
			default: "Combined",
		},
		{
			property: "jrgbEnabled",
			group: "settings",
			label: "Control JRGB Header",
			description: "Also drive the JRGB header (untested)",
			type: "boolean",
			default: "false",
		},
		{
			property: "calibrationEnabled",
			group: "settings",
			label: "Enable Per-Zone Color Calibration",
			description: "Applies the per-zone gains below, so zones with different diffusers look alike",
			type: "boolean",
			default: "false",
		},
		{
			property: "lowerLeftGainR",
			group: "settings",
			label: "Lower Left Gain Red (%)",
			description: "Red channel gain for the Lower Left zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "lowerLeftGainG",
			group: "settings",
			label: "Lower Left Gain Green (%)",
			description: "Green channel gain for the Lower Left zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "lowerLeftGainB",
			group: "settings",
			label: "Lower Left Gain Blue (%)",
			description: "Blue channel gain for the Lower Left zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "edgeGainR",
			group: "settings",
			label: "Edge LEDs Gain Red (%)",
			description: "Red channel gain for the Edge LEDs zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "edgeGainG",
			group: "settings",
			label: "Edge LEDs Gain Green (%)",
			description: "Green channel gain for the Edge LEDs zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "edgeGainB",
			group: "settings",
			label: "Edge LEDs Gain Blue (%)",
			description: "Blue channel gain for the Edge LEDs zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "logoGainR",
			group: "settings",
			label: "Logo Gain Red (%)",
			description: "Red channel gain for the Logo zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "logoGainG",
			group: "settings",
			label: "Logo Gain Green (%)",
			description: "Green channel gain for the Logo zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "logoGainB",
			group: "settings",
			label: "Logo Gain Blue (%)",
			description: "Blue channel gain for the Logo zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "ioGainR",
			group: "settings",
			label: "I/O Shroud Gain Red (%)",
			description: "Red channel gain for the I/O Shroud zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "ioGainG",
			group: "settings",
			label: "I/O Shroud Gain Green (%)",
			description: "Green channel gain for the I/O Shroud zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "ioGainB",
			group: "settings",
			label: "I/O Shroud Gain Blue (%)",
			description: "Blue channel gain for the I/O Shroud zone when calibration is enabled",
			step: "1",
			type: "number",
			min: "0",
			max: "200",
			default: "100",
		},
		{
			property: "updateSequence",
			group: "settings",
			label: "Update Sequence",
			description: "Optimized skips unchanged registers. Standard sends the full vendor sequence for every update",
			type: "combobox",
			values: ["Optimized", "Standard"],
			default: "Optimized",
		},
		{
			property: "zoneOnPerUpdate",
			group: "settings",
			label: "Send Zone-On With Every Color Update",
			description: "Sends the zone-on command before every color. Only needed if colors stop updating",
			type: "boolean",
			default: "false",
		},
		{
			property: "commitPause",
			group: "settings",
			label: "Pause After Commit (ms)",
			description: "Short pause after each commit write. The controller occasionally NAKs the write right after a commit",
			step: "1",
			type: "number",
			min: "0",
			max: "10",
			default: "1",
		},
		{
			property: "writeDelay",
			group: "settings",
			label: "Delay After Each SMBus Write (ms)",
			description: "Extra delay after every write. The vendor software uses 30 ms",
			step: "1",
			type: "number",
			min: "0",
			max: "30",
			default: "0",
		},
		{
			property: "commitRepeats",
			group: "settings",
			label: "Commit Repeats",
			description: "How often each commit is sent. The vendor software sends it 3 times",
			step: "1",
			type: "number",
			min: "1",
			max: "3",
			default: "1",
		},
		{
			property: "maxZonesPerFrame",
			group: "settings",
			label: "Max Zone Updates Per Frame",
			description: "Limits how many zone updates are sent per frame",
			step: "1",
			type: "number",
			min: "1",
			max: "11",
			default: "11",
		},
		{
			property: "colorThreshold",
			group: "settings",
			label: "Color Change Threshold",
			description: "A zone is only rewritten when a channel changes by more than this value",
			step: "1",
			type: "number",
			min: "0",
			max: "64",
			default: "2",
		},
		{
			property: "performanceLogging",
			group: "settings",
			label: "Log Timing Every 5 Seconds",
			description: "Writes bus timing and error statistics to the log",
			type: "boolean",
			default: "false",
		},
	];
}

// Mystic Light V2 controller of the MSI X370 Gaming Pro Carbon (MS-7A32).
// It sits on the AMD FCH SMBus (PIIX4, base 0x0B00) at 7-bit address 0x29 and is write-only:
// every register reads back as 0xFF.
// Protocol documentation: https://github.com/roddyst/msi-x370-carbon-rgb/blob/main/docs/PROTOCOL.md
//
// Modifying SMBus plugins is -DANGEROUS- and can -DESTROY- devices.
// This plugin only writes to 0x29. During Scan it only reads.

const CONTROLLER_ADDRESS = 0x29;
const SMBUS_BASE = 0x0B00;
const SPD_ADDRESSES = [0x50, 0x51, 0x52, 0x53];
const SPD_DRAM_TYPE_DDR4 = 0x0C;
const SPD_DRAM_TYPES = [0x0B, 0x0C, 0x0E, 0x12]; // DDR3, DDR4, LPDDR4, DDR5
const BLOCKED_ADDRESS_RANGES = [
	[0x30, 0x37], // DDR4 SPD page select / SPA
	[0x39, 0x3A], // ENE RAM RGB controllers
	[0x50, 0x57], // SPD EEPROMs
];
const BOARD_NAME_PATTERN = /7A32|X370 GAMING PRO CARBON/i;

const motherboardInfo = systeminfo.GetMotherboardInfo();
const motherboardName = motherboardInfo.model;

const registers = {
	select0: 0x70,
	select1: 0x71,
	mask0: 0x80,
	mask1: 0x81,
	mask2: 0x82,
	mask3: 0x83,
	red: 0x88,
	green: 0x89,
	blue: 0x8A, // Also the commit register for a color write.
	control: 0x9F, // 0x02 = zone on, 0x00 = zone off.
};

// Zone masks for registers 0x80-0x83, measured on real hardware.
const lowerLeftZone = { name: "Lower Left", mask: [0xFF, 0x00, 0x00, 0x00], position: [0, 8], calibration: "lowerLeft" };
const edgeZones = [0, 1, 2, 3, 4, 5, 6].map(i => {
	return { name: `Edge LED ${i + 1}`, mask: [0x00, 1 << i, 0x00, 0x00], position: [4, i], calibration: "edge" };
});
const combinedEdgeZone = { name: "Edge LEDs", mask: [0x00, 0x7F, 0x00, 0x00], position: [4, 3], calibration: "edge" };
const otherZones = [
	{ name: "Logo", mask: [0x00, 0x80, 0x00, 0x00], position: [3, 8], calibration: "logo" },
	{ name: "I/O Shroud", mask: [0x00, 0x00, 0xFF, 0x00], position: [0, 0], calibration: "io" },
	{ name: "JRGB Header", mask: [0x00, 0x00, 0x00, 0xFF], position: [2, 4], calibration: null, isJrgb: true },
];

let zones = buildZones("Combined");
let vLedNames = zones.map(zone => zone.name);
let vLedPositions = zones.map(zone => zone.position);

let lastSentColors = [];
let nextZoneIndex = 0;
let writesAllowed = false;

/** @param {FreeAddressBus} bus */
export function Scan(bus) {
	const FoundAddresses = [];

	// Skip any non AMD busses and any other board, before touching the bus.
	if (!bus.IsAMDBus() || !BOARD_NAME_PATTERN.test(motherboardName)) {
		return [];
	}

	// Only the main FCH SMBus (0x0B00). The auxiliary bus (0x0B20) is ignored.
	const base = getBusBase(bus);

	if (base >= 0 && base !== SMBUS_BASE) {
		bus.log(`MS-7A32: Ignoring bus 0x${toHex(base, 4)}, expected 0x${toHex(SMBUS_BASE, 4)}.`, {toFile: true});

		return [];
	}

	// The DDR4 SPD EEPROMs must answer at 0x50-0x53. This identifies the main bus even if the base
	// address can't be read from the bus name. Read only.
	for (const address of SPD_ADDRESSES) {
		const dramType = bus.ReadByte(address, 0x02);

		if (dramType !== SPD_DRAM_TYPE_DDR4) {
			bus.log(`MS-7A32: SPD 0x${toHex(address, 2)} returned DRAM type ${dramType}, expected DDR4. Aborting.`, {toFile: true});

			return [];
		}
	}

	if (isBlockedAddress(CONTROLLER_ADDRESS)) {
		return [];
	}

	// The controller must ACK. It is write-only and returns 0xFF on reads.
	const result = bus.ReadByte(CONTROLLER_ADDRESS, registers.select0);

	if (result < 0) {
		bus.log("MS-7A32: Controller 0x29 did not respond.", {toFile: true});

		return [];
	}

	// A real SPD EEPROM would return a DRAM type here.
	const dramType = bus.ReadByte(CONTROLLER_ADDRESS, 0x02);

	if (SPD_DRAM_TYPES.includes(dramType)) {
		bus.log(`MS-7A32: Address 0x29 looks like an SPD EEPROM (type 0x${toHex(dramType, 2)}). Aborting.`, {toFile: true});

		return [];
	}

	bus.log("MS-7A32: Found Mystic Light controller at 0x29.", {toFile: true});
	FoundAddresses.push(CONTROLLER_ADDRESS);

	return FoundAddresses;
}

export function Initialize() {
	// No writes at all unless SignalRGB reports this exact board.
	writesAllowed = BOARD_NAME_PATTERN.test(motherboardName) && bus.GetAddress() === CONTROLLER_ADDRESS;

	if (!writesAllowed) {
		device.log(`Motherboard [${motherboardName}] is not an MSI X370 Gaming Pro Carbon (MS-7A32). Writes disabled.`);

		return;
	}

	device.setName(`${motherboardName} Controller`);
	updateZoneLayout();

	invalidateRegisterCache();

	for (const zone of getActiveZones()) {
		setZoneState(zone.mask, true);
	}
}

export function Render() {
	if (!writesAllowed) {
		return;
	}

	const start = Date.now();

	sendColors(false);
	stats.renders++;
	stats.renderMs += Date.now() - start;
	logStats();
}

const stats = createStats();

function createStats() {
	return {
		since: Date.now(),
		renders: 0,
		renderMs: 0,
		updates: 0,
		zones: 0,
		writes: 0,
		skipped: 0,
		writeMs: 0,
		pauseMs: 0,
		failed: 0,
		failedAfterRetry: 0,
	};
}

function logStats() {
	const elapsed = Date.now() - stats.since;

	if (!performanceLogging || elapsed < 5000) {
		return;
	}

	const perSecond = value => (value * 1000 / elapsed).toFixed(1);
	const average = (value, count) => (count > 0 ? value / count : 0).toFixed(2);

	device.log(`Timing: ${perSecond(stats.renders)} renders/s, ${average(stats.renderMs, stats.renders)} ms/render, ` +
		`${perSecond(stats.updates)} updates/s covering ${perSecond(stats.zones)} zones/s, ` +
		`${average(stats.writes, stats.updates)} writes/update, ${perSecond(stats.writes)} writes/s, ` +
		`${average(stats.writeMs, stats.writes)} ms/write, ${perSecond(stats.skipped)} cached writes skipped/s, ` +
		`${perSecond(stats.failed)} failed writes/s (${stats.failedAfterRetry} failed after retry), pause ${stats.pauseMs} ms`);
	device.log(`Settings: updateSequence=${updateSequence}, zoneOnPerUpdate=${zoneOnPerUpdate}, ` +
		`commitPause=${commitPause}, ` +
		`writeDelay=${writeDelay}, commitRepeats=${commitRepeats}, maxZonesPerFrame=${maxZonesPerFrame}, ` +
		`edgeMode=${edgeMode}, zones=${zones.length}`);

	Object.assign(stats, createStats());
}

export function Shutdown() {
	if (!writesAllowed) {
		return;
	}

	sendColors(true);
}

export function onjrgbEnabledChanged() {
	if (!writesAllowed) {
		return;
	}

	const index = zones.findIndex(zone => zone.isJrgb);

	setZoneState(zones[index].mask, jrgbEnabled);
	lastSentColors[index] = null;
}

export function onedgeModeChanged() {
	updateZoneLayout();
}

// Combining the 7 edge LEDs into one zone cuts the writes per refresh from 11 zones to 5.
function buildZones(mode) {
	const edge = mode === "Combined" ? [combinedEdgeZone] : edgeZones;

	return [lowerLeftZone, ...edge, ...otherZones];
}

function updateZoneLayout() {
	zones = buildZones(edgeMode);
	vLedNames = zones.map(zone => zone.name);
	vLedPositions = zones.map(zone => zone.position);
	device.setControllableLeds(vLedNames, vLedPositions);
	lastSentColors = zones.map(() => null);
	nextZoneIndex = 0;
}

function getActiveZones() {
	return zones.filter(zone => !zone.isJrgb || jrgbEnabled);
}

function sendColors(shutdown) {
	const updateLimit = shutdown ? zones.length : Math.max(1, Number(maxZonesPerFrame));
	const groups = getChangedZoneGroups(shutdown);

	// One update per group: the zone masks are combined (OR), so a solid color is a single update.
	for (const group of groups.slice(0, updateLimit)) {
		const mask = [0, 0, 0, 0];

		for (const index of group.indices) {
			zones[index].mask.forEach((value, i) => { mask[i] |= value; });
		}

		const success = setZoneColor(mask, group.color);

		stats.updates++;
		stats.zones += group.indices.length;

		if (success) {
			for (const index of group.indices) {
				lastSentColors[index] = group.color;
			}
		}

		if (!shutdown) {
			nextZoneIndex = (group.indices[0] + 1) % zones.length;
		}
	}
}

// Collects changed zones, starting round robin, and groups zones that need the same color.
function getChangedZoneGroups(shutdown) {
	const threshold = shutdown ? -1 : Number(colorThreshold);
	const groups = [];

	for (let offset = 0; offset < zones.length; offset++) {
		const index = (nextZoneIndex + offset) % zones.length;
		const zone = zones[index];

		if (zone.isJrgb && !jrgbEnabled) {
			continue;
		}

		const color = getOutputColor(zone, getZoneColor(zone, shutdown));
		const lastColor = lastSentColors[index];

		if (lastColor && getMaxChannelDifference(color, lastColor) <= threshold) {
			continue;
		}

		const group = groups.find(entry => isSameColor(entry.color, color));

		if (group) {
			group.indices.push(index);
		} else {
			groups.push({ color, indices: [index] });
		}
	}

	return groups;
}

function getZoneColor(zone, shutdown) {
	if (shutdown) {
		return hexToRgb(shutdownColor);
	}

	if (LightingMode === "Forced") {
		return hexToRgb(forcedColor);
	}

	return device.color(zone.position[0], zone.position[1]);
}

// output = 255 * clamp(gain * input / 255 * brightness, 0, 1)
function getOutputColor(zone, color) {
	const scale = Math.min(Math.max(brightness / 100, 0), 1);
	const gains = getZoneGains(zone);

	return color.map((value, channel) => {
		return Math.round(Math.min(Math.max(gains[channel] * value / 255 * scale, 0), 1) * 255);
	});
}

function getZoneGains(zone) {
	if (!calibrationEnabled || zone.calibration === null) {
		return [1, 1, 1];
	}

	const gains = {
		lowerLeft: [lowerLeftGainR, lowerLeftGainG, lowerLeftGainB],
		edge: [edgeGainR, edgeGainG, edgeGainB],
		logo: [logoGainR, logoGainG, logoGainB],
		io: [ioGainR, ioGainG, ioGainB],
	};

	return gains[zone.calibration].map(gain => gain / 100);
}

// Last value written to each controller register. The controller can't be read back,
// so this is the only way to skip unchanged mask and select writes.
let registerCache = {};

function invalidateRegisterCache() {
	registerCache = {};
}

// One SMBus write, retried once after 1 ms if it fails. Returns true on success.
function writeRegister(register, value) {
	const byte = value & 0xFF;
	let result = timedWrite(register, byte);

	if (result < 0) {
		stats.failed++;
		pause(1);
		result = timedWrite(register, byte);

		if (result < 0) {
			stats.failedAfterRetry++;

			if (performanceLogging) {
				device.log(`SMBus write 0x${toHex(register, 2)} = 0x${toHex(byte, 2)} failed after retry (${result}).`);
			}
		}
	}

	pause(Number(writeDelay));

	if (result < 0) {
		delete registerCache[register];

		return false;
	}

	registerCache[register] = byte;

	return true;
}

function timedWrite(register, value) {
	const start = Date.now();
	const result = bus.WriteByte(register, value);

	stats.writes++;
	stats.writeMs += Date.now() - start;

	return result;
}

// Skips the write if the register already holds this value.
function writeCachedRegister(register, value) {
	if (registerCache[register] === (value & 0xFF)) {
		stats.skipped++;

		return true;
	}

	return writeRegister(register, value);
}

function pause(duration) {
	if (duration > 0) {
		const start = Date.now();

		device.pause(duration);
		stats.pauseMs += Date.now() - start;
	}
}

function writeZoneHeader(mask, cached) {
	const write = cached ? writeCachedRegister : writeRegister;
	let success = true;

	success = write(registers.select0, 0x00) && success;
	success = write(registers.select1, 0x00) && success;
	success = write(registers.mask0, mask[0]) && success;
	success = write(registers.mask1, mask[1]) && success;
	success = write(registers.mask2, mask[2]) && success;
	success = write(registers.mask3, mask[3]) && success;

	return success;
}

// Commit registers (0x8A, 0x9F) are always written. The controller sometimes NAKs
// the next write right after a commit, so a short pause follows.
function writeCommit(register, value) {
	const repeats = Math.min(Math.max(Number(commitRepeats), 1), 3);
	let success = false;

	for (let i = 0; i < repeats; i++) {
		success = writeRegister(register, value) || success;
	}

	pause(Number(commitPause));

	return success;
}

function setZoneState(mask, enabled) {
	bus.TransactionLock();
	writeZoneHeader(mask, false);
	writeRegister(registers.red, 0x00);
	writeRegister(registers.green, 0x00);
	writeRegister(registers.blue, 0x00);
	writeCommit(registers.control, enabled ? 0x02 : 0x00);
	bus.TransactionUnlock();
}

// The controller only latched a new color right after a zone-on command (0x9F = 0x02) on the tested board.
// Optimized: unchanged select/mask registers are skipped, then zone on (optional), then R, G and B (commit).
//            About 5 writes per update instead of 19.
// Standard:  the full vendor sequence, zone on with its own header, then the color.
function setZoneColor(mask, color) {
	let success = true;

	bus.TransactionLock();

	if (updateSequence === "Standard") {
		success = writeZoneHeader(mask, false) && success;
		writeRegister(registers.red, 0x00);
		writeRegister(registers.green, 0x00);
		writeRegister(registers.blue, 0x00);
		success = writeCommit(registers.control, 0x02) && success;
		success = writeZoneHeader(mask, false) && success;
	} else {
		success = writeZoneHeader(mask, true) && success;

		if (zoneOnPerUpdate) {
			success = writeCommit(registers.control, 0x02) && success;
		}
	}

	success = writeColorRegisters(color) && success;
	bus.TransactionUnlock();

	return success;
}

// R and G, then B, which also commits the color. B must come last.
function writeColorRegisters(color) {
	// The controller doesn't auto-increment register addresses, so word/block writes can't be used.
	let success = true;

	success = writeRegister(registers.red, color[0]) && success;
	success = writeRegister(registers.green, color[1]) && success;

	return writeCommit(registers.blue, color[2]) && success;
}

// Base I/O address from the bus name ("AMD PIIX4 Bus - 0x0b00"). Returns -1 if unknown.
function getBusBase(bus) {
	const match = /0x([0-9a-f]{3,4})\b/i.exec(bus.Name());

	return match ? parseInt(match[1], 16) : -1;
}

function isBlockedAddress(address) {
	return BLOCKED_ADDRESS_RANGES.some(([low, high]) => address >= low && address <= high);
}

function isSameColor(colorA, colorB) {
	return colorA[0] === colorB[0] && colorA[1] === colorB[1] && colorA[2] === colorB[2];
}

function getMaxChannelDifference(colorA, colorB) {
	return Math.max(
		Math.abs(colorA[0] - colorB[0]),
		Math.abs(colorA[1] - colorB[1]),
		Math.abs(colorA[2] - colorB[2])
	);
}

function hexToRgb(hex) {
	const result = /^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(hex);
	const colors = [];

	colors[0] = parseInt(result[1], 16);
	colors[1] = parseInt(result[2], 16);
	colors[2] = parseInt(result[3], 16);

	return colors;
}

function toHex(value, length) {
	return (value >>> 0).toString(16).toUpperCase().padStart(length, "0");
}

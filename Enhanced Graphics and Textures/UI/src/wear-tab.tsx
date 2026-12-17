import React from "react";
import { trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { Tooltip } from "./tooltip";
import { graphicsState$, group } from "./bindings";
import { RoadSlider, SliderControl } from "./road-panel";
import styles from "./road-panel.module.scss";

export type WearKey = "WearTireTracks" | "WearTireRoadDensity" | "WearTireJunctionChance" |
    "WearTireJunctionAmount" | "WearTireJunctionMode" | "WearTireOpacity" | "WearTireDepth" | "WearTireNewRoads" | "WearTireHarborWidth" | "HarborLaneOpacity" | "WearCrackWidth" | "WearColorOpacity" | "GravelWearColorOpacity" | "WearEnabled" | "WearHidden" | "WearOpacity" | "WearDepth" | "WearGloss" | "WearColor" | "WearDamageEnabled" |
    "GravelWearEnabled" | "GravelWearHidden" | "GravelWearOpacity" | "GravelWearDepth" | "GravelWearGloss" | "GravelWearColor" |
    "HarborLaneEnabled" | "HarborLaneDepth" | "HarborLaneGloss" | "HarborLaneColor" | "HarborLaneColorOpacity" |
    "WearTireHarbor" | "WearTireHarborRoadDensity" | "WearTireHarborJunctionChance" | "WearTireHarborJunctionAmount" | "WearTireHarborOpacity" |
    "WearCrackColor" | "WearPotholeColor" | "WearPatchColor" | "WearCrackGloss" | "WearPotholeGloss" | "WearPatchGloss" | "WearCracks" | "WearCrackSize" | "WearCrackStart" | "WearCrackOpacity" | "WearCrackDepth" | "WearCrackAngle" |
    "WearCrackSpread" | "WearCrackRandom" | "WearPotholes" | "WearPotholeSize" | "WearPotholeStart" | "WearPotholeOpacity" |
    "WearPotholeDepth" | "WearPotholeAngle" | "WearPotholeSpread" | "WearPotholeRandom" | "WearPatches" | "WearPatchSize" |
    "WearPatchStart" | "WearPatchOpacity" | "WearPatchDepth" | "WearPatchAngle" | "WearPatchSpread" | "WearPatchRandom";
export type WearState = Record<WearKey, number> & { WearMatches: number; GravelWearMatches: number; HarborLaneMatches: number; HarborLaneAvailable: number; WearLanes: number; WearAverage: number; WearWorn: number; TexturesEnabled: number;
    Debug: number; WearLayoutTest: number; WearTireCustomCount: number };
export const wearInitial: WearState = { WearTireTracks: 0, WearTireRoadDensity: 25, WearTireJunctionChance: 50,
    WearTireJunctionAmount: 2, WearTireJunctionMode: 0, WearTireOpacity: 65, WearTireDepth: 50, WearTireNewRoads: 30, WearTireHarborWidth: 100, HarborLaneOpacity: 100, WearCrackWidth: 100, WearColorOpacity: 100, GravelWearColorOpacity: 100, WearTireCustomCount: 0,
    WearEnabled: 0, WearHidden: 0, WearOpacity: 100, WearDepth: 100, WearGloss: -1, WearColor: 0xffffff,
    GravelWearEnabled: 0, GravelWearHidden: 0, GravelWearOpacity: 100, GravelWearDepth: 100, GravelWearGloss: -1, GravelWearColor: 0xffffff, GravelWearMatches: -1,
    WearTireHarbor: 0, WearTireHarborRoadDensity: 60, WearTireHarborJunctionChance: 80, WearTireHarborJunctionAmount: 3, WearTireHarborOpacity: 80,
    HarborLaneEnabled: 0, HarborLaneDepth: 100, HarborLaneGloss: -1, HarborLaneColor: 0xffffff, HarborLaneColorOpacity: 100, HarborLaneMatches: -1, HarborLaneAvailable: 0,
    WearDamageEnabled: 0, WearCracks: 0, WearCrackSize: 100, WearPatches: 0, WearPotholeSize: 100, WearCrackStart: 20, WearPotholeStart: 40,
    WearCrackOpacity: 100, WearCrackDepth: 100, WearCrackAngle: 0, WearCrackSpread: 30, WearCrackRandom: 50,
    WearPotholes: 0, WearPotholeOpacity: 100, WearPotholeDepth: 100, WearPotholeAngle: 0, WearPotholeSpread: 30, WearPotholeRandom: 40,
    WearPatchSize: 100, WearPatchStart: 30, WearPatchOpacity: 100, WearPatchDepth: 100, WearPatchAngle: 0, WearPatchSpread: 30, WearPatchRandom: 40,
    WearCrackColor: 0xffffff, WearPotholeColor: 0xffffff, WearPatchColor: 0xffffff, WearCrackGloss: -1, WearPotholeGloss: -1, WearPatchGloss: -1, WearMatches: -1, WearLanes: -1, WearAverage: 0, WearWorn: 0, TexturesEnabled: 1,
    Debug: 0, WearLayoutTest: 0 };

const wearControls: (SliderControl & { key: WearKey })[] = [
    { key: "WearOpacity", label: "WearOpacity", min: 0, max: 300, step: 1 },
    { key: "WearDepth", label: "WearDepth", min: 0, max: 100, step: 1 },
    { key: "WearGloss", label: "WearGloss", min: -1, max: 100, step: 1 },
];
// Gravel road lanes reuse the lane wear labels.
const gravelControls: (SliderControl & { key: WearKey; short: string; tip: string })[] = [
    { key: "GravelWearOpacity", label: "WearOpacity", short: "WearOpacity", tip: "WearOpacity", min: 0, max: 300, step: 1 },
    { key: "GravelWearDepth", label: "WearDepth", short: "WearDepth", tip: "GravelWearDepth", min: 0, max: 400, step: 5 },
    { key: "GravelWearGloss", label: "WearGloss", short: "WearGloss", tip: "WearGloss", min: -1, max: 100, step: 1 },
];
// Harbor lanes are a road surface: opacity scales the lane effects, no hiding.
const harborControls: (SliderControl & { key: WearKey; short: string; tip: string })[] = [
    { key: "HarborLaneOpacity", label: "WearOpacity", short: "WearOpacity", tip: "HarborLaneOpacity", min: 0, max: 300, step: 1 },
    { key: "HarborLaneDepth", label: "WearDepth", short: "WearDepth", tip: "HarborLaneDepth", min: 0, max: 400, step: 5 },
    { key: "HarborLaneGloss", label: "WearGloss", short: "WearGloss", tip: "WearGloss", min: -1, max: 100, step: 1 },
];
const tireControls: (SliderControl & { key: WearKey; unit?: string })[] = [
    { key: "WearTireRoadDensity", label: "Road density", min: 0, max: 300, step: 1 },
    { key: "WearTireJunctionChance", label: "Junction chance", min: 0, max: 100, step: 5 },
    { key: "WearTireJunctionAmount", label: "Max. tracks per junction", min: 1, max: 8, step: 1, unit: "" },
    { key: "WearTireOpacity", label: "Track opacity", min: 0, max: 200, step: 5 },
    { key: "WearTireDepth", label: "Track depth", min: 0, max: 400, step: 10 },
    { key: "WearTireNewRoads", label: "Opacity on new roads", min: 0, max: 100, step: 5 },
];
// Same labels and tips as the general tire track sliders.
const harborTireControls: (SliderControl & { key: WearKey; short: string; tip: string; unit?: string })[] = [
    { key: "WearTireHarborRoadDensity", short: "WearTireRoadDensity", tip: "WearTireRoadDensity", label: "Road density", min: 0, max: 300, step: 1 },
    { key: "WearTireHarborJunctionChance", short: "WearTireJunctionChance", tip: "WearTireJunctionChance", label: "Junction chance", min: 0, max: 100, step: 5 },
    { key: "WearTireHarborJunctionAmount", short: "WearTireJunctionAmount", tip: "WearTireJunctionAmount", label: "Max. tracks per junction", min: 1, max: 8, step: 1, unit: "" },
    { key: "WearTireHarborOpacity", short: "WearTireOpacity", tip: "WearTireOpacity", label: "Track opacity", min: 0, max: 200, step: 5 },
    { key: "WearTireHarborWidth", short: "WearTireHarborWidth", tip: "WearTireHarborWidth", label: "Track width", min: 50, max: 250, step: 5 },
];
const tireModes = [["TireBoth", "Both"], ["TireStraight", "Straight"], ["TireCurved", "Curves"]];

type DamageControl = SliderControl & { key: WearKey; short: string; unit: string };
// Same nine sliders per kind; the amount switches the rest on.
const kindControls = (prefix: "Crack" | "Pothole" | "Patch", amount: WearKey): DamageControl[] => [
    { key: amount, label: amount, short: "WearShortAmount", unit: "%", min: 0, max: prefix === "Crack" ? 600 : 300, step: 10 },
    { key: `Wear${prefix}Size` as WearKey, label: `Wear${prefix}Size`, short: "WearShortSize", unit: "%", min: 25, max: 400, step: prefix === "Crack" ? 1 : 5 },
    ...(prefix === "Crack" ? [{ key: "WearCrackWidth" as WearKey, label: "WearCrackWidth", short: "WearShortWidth", unit: "%", min: 25, max: 400, step: 5 }] : []),
    { key: `Wear${prefix}Start` as WearKey, label: `Wear${prefix}Start`, short: "WearShortStart", unit: "%", min: 0, max: 100, step: 5 },
    { key: `Wear${prefix}Opacity` as WearKey, label: `Wear${prefix}Opacity`, short: "WearShortOpacity", unit: "%", min: 0, max: 100, step: 5 },
    { key: `Wear${prefix}Depth` as WearKey, label: `Wear${prefix}Depth`, short: "WearShortDepth", unit: "%", min: 0, max: prefix === "Pothole" ? 400 : 600, step: 10 },
    { key: `Wear${prefix}Gloss` as WearKey, label: `Wear${prefix}Gloss`, short: "WearShortGloss", unit: "%", min: -1, max: 100, step: 1 },
    { key: `Wear${prefix}Angle` as WearKey, label: `Wear${prefix}Angle`, short: "WearShortAngle", unit: "°", min: 0, max: 90, step: 5 },
    { key: `Wear${prefix}Spread` as WearKey, label: `Wear${prefix}Spread`, short: "WearShortSpread", unit: "%", min: 0, max: 100, step: 5 },
    { key: `Wear${prefix}Random` as WearKey, label: `Wear${prefix}Random`, short: "WearShortRandom", unit: "%", min: 0, max: 100, step: 5 },
];
const crackControls = kindControls("Crack", "WearCracks");
const potholeControls = kindControls("Pothole", "WearPotholes");
const patchControls = kindControls("Patch", "WearPatches");

export function useWearState() {
    const raw = useValue(graphicsState$);
    return React.useMemo(() => {
        try { return { ...wearInitial, ...JSON.parse(raw) } as WearState; }
        catch { return wearInitial; }
    }, [raw]);
}

export const setWearSetting = (key: WearKey | "reset", value: number | string) =>
    trigger(group, "setGraphicsSetting", `${key}:${value}`);

const colorHex = (rgb: number) => "#" + (rgb & 0xffffff).toString(16).padStart(6, "0").toUpperCase();

// Road wear of the game's lane decals: recolouring, relief and extra damage.
export type WearColorKind = "wear" | "gravel" | "harbor" | "crack" | "pothole" | "patch";
export const damageColorKeys: Record<Exclude<WearColorKind, "wear" | "gravel" | "harbor">, WearKey> = { crack: "WearCrackColor", pothole: "WearPotholeColor", patch: "WearPatchColor" };

const resetKeys = { crack: "ResetCrack", pothole: "ResetPothole", patch: "ResetPatch" };
const resetFallbacks = { crack: "Reset cracks", pothole: "Reset potholes", patch: "Reset patches" };

export function WearTab({ onOpenColor }: { onOpenColor: (kind: WearColorKind) => void }) {
    const value = useWearState();
    const { translate } = useLocalization();
    const text = (key: string, fallback: string) => translate(`AdvancedGraphics.UI.Graphics.${key}`, fallback) ?? fallback;
    const [draft, setDraft] = React.useState<WearState>(value);
    const edits = React.useRef<Partial<Record<WearKey, number>>>({});
    const pending = React.useRef<{ key: WearKey; value: number } | null>(null);
    const timer = React.useRef<ReturnType<typeof setTimeout> | null>(null);
    const flush = React.useCallback(() => {
        if (timer.current !== null) clearTimeout(timer.current);
        timer.current = null;
        if (!pending.current) return;
        const change = pending.current;
        pending.current = null;
        setWearSetting(change.key, change.value);
    }, []);
    React.useEffect(() => {
        for (const key of Object.keys(edits.current) as WearKey[])
            if (Math.abs(value[key] - edits.current[key]!) < 0.0001) delete edits.current[key];
        setDraft({ ...value, ...edits.current });
    }, [value]);
    React.useEffect(() => () => flush(), [flush]);
    const set = (key: WearKey, next: number) => {
        if (pending.current && pending.current.key !== key) flush();
        edits.current[key] = next;
        setDraft(previous => ({ ...previous, [key]: next }));
        pending.current = { key, value: next };
        if (timer.current === null) timer.current = setTimeout(flush, 80);
    };
    const toggle = (key: WearKey, next: number) => { set(key, next); flush(); };
    const reset = (target: WearKey | "wear" | "gravelWear" | "harborLane" | "harborTire" | Exclude<WearColorKind, "wear" | "gravel" | "harbor">) => {
        flush();
        if (target === "wear") for (const key of ["WearEnabled", "WearHidden", ...wearControls.map(c => c.key), "WearColor"] as WearKey[]) delete edits.current[key];
        else if (target === "gravelWear") for (const key of ["GravelWearEnabled", "GravelWearHidden", ...gravelControls.map(c => c.key), "GravelWearColor"] as WearKey[]) delete edits.current[key];
        else if (target === "harborTire") {
            for (const key of ["WearTireHarbor", ...harborTireControls.map(c => c.key)] as WearKey[]) delete edits.current[key];
            setWearSetting("reset", "WearTireHarbor");
            return;
        }
        else if (target === "harborLane") for (const key of ["HarborLaneEnabled", ...harborControls.map(c => c.key), "HarborLaneColor", "HarborLaneColorOpacity"] as WearKey[]) delete edits.current[key];
        else if (target === "crack" || target === "pothole" || target === "patch") {
            const controls = target === "crack" ? crackControls : target === "pothole" ? potholeControls : patchControls;
            for (const key of [...controls.map(c => c.key), damageColorKeys[target]]) delete edits.current[key];
        }
        else delete edits.current[target];
        setWearSetting("reset", target);
    };
    const slider = (control: SliderControl & { key: WearKey; short?: string; tip?: string; unit?: string }) => <RoadSlider key={control.key} control={control}
        label={text(control.short ?? control.key, control.label) + (control.unit === "" ? "" : ` (${control.unit ?? "%"})`)}
        description={text(`Tip${control.tip ?? control.key}`, control.label) + (control.key === "WearGloss" || control.key === "GravelWearGloss" || control.key === "HarborLaneGloss" ? " (−1 = " + text("GameDefault", "Game default") + ")" : "")}
        value={draft[control.key]} onChange={next => set(control.key, next)} onCommit={flush}
        onReset={() => reset(control.key)} resetLabel={`${text("Reset", "Reset")} – ${text(control.key, control.label)}`} />;
    const tireTracksOn = draft.WearTireTracks !== 0;
    const damageOn = draft.WearDamageEnabled !== 0;
    const damageGroup = (kind: Exclude<WearColorKind, "wear" | "gravel" | "harbor">, title: string, fallback: string, amount: number, controls: DamageControl[]) => <React.Fragment key={kind}>
        <div className={styles.damageGroup}>
            <span>{text(title, fallback)}</span>
            <button type="button" className={`${styles.reset} ${styles.wearColorButton}`} onClick={() => { flush(); onOpenColor(kind); }}>
                <span className={styles.colorSwatch} style={{ backgroundColor: draft[damageColorKeys[kind]] !== 0xffffff ? colorHex(draft[damageColorKeys[kind]]) : "transparent" }} />
                {text("WearShortColor", "Colour")}
            </button>
        </div>
        {(amount > 0 ? controls : controls.slice(0, 1)).map(slider)}
        <div className={`${styles.textureActions} ${styles.compactActions}`}>
            <button type="button" className={styles.reset} onClick={() => reset(kind)}>{text(resetKeys[kind], resetFallbacks[kind])}</button>
        </div>
    </React.Fragment>;
    return <>
        <div className={styles.source}>
            {["GameDefault", "WearEnabled"].map((key, mode) =>
                <button type="button" key={key} aria-pressed={draft.WearEnabled === mode}
                    className={draft.WearEnabled === mode ? styles.selected : ""}
                    onClick={() => toggle("WearEnabled", mode)}>
                    {text(key, mode === 0 ? "Game default" : "Custom settings")}
                </button>)}
            <Tooltip tooltip={text("TipWearDamageEnabled", "Switches the extra cracks, potholes and patches on or off.")}>
                <button type="button" aria-pressed={damageOn} className={`${styles.damageToggle} ${damageOn ? styles.selected : ""}`}
                    onClick={() => toggle("WearDamageEnabled", damageOn ? 0 : 1)}>
                    {damageOn ? text("WearDamageOff", "Disable damage") : text("WearDamageOn", "Enable damage")}
                </button>
            </Tooltip>
        </div>
        {value.WearMatches >= 0 && <p className={styles.textureHint}>{text("WearMaterials", "Matched lane materials")} · {value.WearMatches}</p>}
        {value.Debug !== 0 && <Tooltip tooltip={text("TipWearLayoutTest", "Debug: test pattern in the lane wear texture.")}><button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={value.WearLayoutTest !== 0}
            onClick={() => setWearSetting("WearLayoutTest" as WearKey, value.WearLayoutTest ? 0 : 1)}>
            <span aria-hidden="true" className={`${styles.toggleBox} ${value.WearLayoutTest ? styles.toggleOn : ""}`}>{value.WearLayoutTest ? "✓" : ""}</span>
            {text("WearLayoutTest", "Test pattern (debug)")}
        </button></Tooltip>}
        {value.WearLanes >= 0 && <p className={styles.textureHint}>
            {text("WearData", "Lane wear in the city")}: Ø {Math.round(value.WearAverage)} % · {Math.round(value.WearWorn)} % {text("WearOver50", "at 50 % or more")} · {value.WearLanes} {text("WearLanes", "lanes")}
        </p>}
        {draft.WearEnabled !== 0 && <>
            <div className={styles.separator} />
            <button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={draft.WearHidden !== 0}
                onClick={() => toggle("WearHidden", draft.WearHidden ? 0 : 1)}>
                <span aria-hidden="true" className={`${styles.toggleBox} ${draft.WearHidden ? styles.toggleOn : ""}`}>{draft.WearHidden ? "✓" : ""}</span>
                {text("WearHidden", "Hide road wear")}
            </button>
            <div className={`${styles.textureActions} ${styles.startActions}`}>
                <button type="button" className={`${styles.reset} ${styles.wearColorButton}`} onClick={() => { flush(); onOpenColor("wear"); }}>
                    <span className={styles.colorSwatch} style={{ backgroundColor: draft.WearColor !== 0xffffff ? colorHex(draft.WearColor) : "transparent" }} />
                    {text("WearColorTitle", "Lane wear colour")}
                </button>
            </div>
            {wearControls.map(slider)}
            <div className={`${styles.textureActions} ${styles.compactActions}`}>
                <button type="button" className={styles.reset} onClick={() => reset("wear")}>{text("ResetWear", "Reset road wear")}</button>
            </div>
        </>}
        <div className={styles.separator} />
        <div className={styles.damageGroup}><span>{text("GravelWear", "Gravel road lanes")}</span></div>
        <div className={styles.source}>
            {["GameDefault", "WearEnabled"].map((key, mode) =>
                <button type="button" key={key} aria-pressed={draft.GravelWearEnabled === mode}
                    className={draft.GravelWearEnabled === mode ? styles.selected : ""}
                    onClick={() => toggle("GravelWearEnabled", mode)}>
                    {text(key, mode === 0 ? "Game default" : "Custom settings")}
                </button>)}
        </div>
        {value.GravelWearMatches >= 0 && <p className={styles.textureHint}>{text("GravelWearMaterials", "Matched gravel lane materials")} · {value.GravelWearMatches}</p>}
        {draft.GravelWearEnabled !== 0 && <>
            <button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={draft.GravelWearHidden !== 0}
                onClick={() => toggle("GravelWearHidden", draft.GravelWearHidden ? 0 : 1)}>
                <span aria-hidden="true" className={`${styles.toggleBox} ${draft.GravelWearHidden ? styles.toggleOn : ""}`}>{draft.GravelWearHidden ? "✓" : ""}</span>
                {text("GravelWearHidden", "Hide gravel road lanes")}
            </button>
            <div className={`${styles.textureActions} ${styles.startActions}`}>
                <button type="button" className={`${styles.reset} ${styles.wearColorButton}`} onClick={() => { flush(); onOpenColor("gravel"); }}>
                    <span className={styles.colorSwatch} style={{ backgroundColor: draft.GravelWearColor !== 0xffffff ? colorHex(draft.GravelWearColor) : "transparent" }} />
                    {text("GravelWearColor", "Gravel lane colour")}
                </button>
            </div>
            {gravelControls.map(slider)}
            <div className={`${styles.textureActions} ${styles.compactActions}`}>
                <button type="button" className={styles.reset} onClick={() => reset("gravelWear")}>{text("ResetGravelWear", "Reset gravel road lanes")}</button>
            </div>
        </>}
        {value.HarborLaneAvailable !== 0 && <>
            <div className={styles.separator} />
            <div className={styles.damageGroup}><span>{text("HarborLane", "Harbor road lanes")}</span></div>
            <div className={styles.source}>
                {["GameDefault", "WearEnabled"].map((key, mode) =>
                    <button type="button" key={key} aria-pressed={draft.HarborLaneEnabled === mode}
                        className={draft.HarborLaneEnabled === mode ? styles.selected : ""}
                        onClick={() => toggle("HarborLaneEnabled", mode)}>
                        {text(key, mode === 0 ? "Game default" : "Custom settings")}
                    </button>)}
            </div>
            <p className={styles.textureHint}>{text("HarborLaneWearHint", "Changes the lanes in the harbor road surface. The dark wear stripes on the lanes come from the road wear section above and apply to all roads.")}</p>
            {draft.HarborLaneEnabled !== 0 && <>
                {value.HarborLaneMatches >= 0 && <p className={styles.textureHint}>{text("HarborLaneMaterials", "Harbor materials with adjusted atlas")} · {value.HarborLaneMatches}</p>}
                <div className={`${styles.textureActions} ${styles.startActions}`}>
                    <button type="button" className={`${styles.reset} ${styles.wearColorButton}`} onClick={() => { flush(); onOpenColor("harbor"); }}>
                        <span className={styles.colorSwatch} style={{ backgroundColor: draft.HarborLaneColor !== 0xffffff ? colorHex(draft.HarborLaneColor) : "transparent" }} />
                        {text("HarborLaneColor", "Harbor lane colour")}
                    </button>
                </div>
                {harborControls.map(slider)}
                <div className={`${styles.textureActions} ${styles.compactActions}`}>
                    <button type="button" className={styles.reset} onClick={() => reset("harborLane")}>{text("ResetHarborLane", "Reset harbor road lanes")}</button>
                </div>
            </>}
        </>}
        <div className={styles.separator} />
        <Tooltip tooltip={text("TipWearTireTracks", "Scatter tire tracks along traffic lanes.")}>
            <button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={tireTracksOn}
                onClick={() => toggle("WearTireTracks", tireTracksOn ? 0 : 1)}>
                <span aria-hidden="true" className={`${styles.toggleBox} ${tireTracksOn ? styles.toggleOn : ""}`}>{tireTracksOn ? "✓" : ""}</span>
                {text("WearTireTracks", "Tire tracks")}
            </button>
        </Tooltip>
        {tireTracksOn && <>
            {tireControls.map(slider)}
            <div className={styles.source} role="group" aria-label={text("WearTireJunctionMode", "Junction lane types")}>
                <span>{text("WearTireJunctionMode", "Junction lane types")}</span>
                {tireModes.map(([key, fallback], mode) =>
                    <button type="button" key={key} aria-pressed={draft.WearTireJunctionMode === mode}
                        className={draft.WearTireJunctionMode === mode ? styles.selected : ""}
                        onClick={() => toggle("WearTireJunctionMode", mode)}>
                        {text(key, fallback)}
                    </button>)}
            </div>
            {value.HarborLaneAvailable !== 0 && <>
                <div className={styles.damageGroup}><span>{text("HarborTireTracks", "Tire tracks on harbor roads")}</span></div>
                <div className={styles.source}>
                    {["HarborTireSame", "WearEnabled"].map((key, mode) =>
                        <button type="button" key={key} aria-pressed={draft.WearTireHarbor === mode}
                            className={draft.WearTireHarbor === mode ? styles.selected : ""}
                            onClick={() => toggle("WearTireHarbor", mode)}>
                            {text(key, mode === 0 ? "Like other roads" : "Custom settings")}
                        </button>)}
                </div>
                {draft.WearTireHarbor !== 0 && <>
                    <p className={styles.textureHint}>{text("TipHarborTireTracks", "Applies to harbor roads and to junctions with at least one harbor road.")}</p>
                    {harborTireControls.map(slider)}
                    <div className={`${styles.textureActions} ${styles.compactActions}`}>
                        <button type="button" className={styles.reset} onClick={() => reset("harborTire")}>{text("ResetHarborTireTracks", "Reset harbor tire tracks")}</button>
                    </div>
                </>}
            </>}
            <div className={styles.textureActions}>
                <button type="button" className={styles.reset} onClick={() => trigger(group, "setGraphicsSetting", "OpenTireTrackFolder:1")}>
                    {text("OpenTireTrackFolder", "Open PNG folder")}
                </button>
                <button type="button" className={styles.reset} onClick={() => trigger(group, "setGraphicsSetting", "ReloadTireTracks:1")}>
                    {text("ReloadTireTracks", "Reload decals")}
                </button>
            </div>
            <p className={styles.textureHint}>{text("TipOpenTireTrackFolder", "Add up to eight transparent PNGs with tracks running horizontally, then reload.")}</p>
            <p className={styles.textureHint}>{text("TireLoaded", "Custom decals loaded")} · {value.WearTireCustomCount}</p>
        </>}
        {damageOn && <>
            <div className={styles.separator} />
            {damageGroup("crack", "WearCrackGroup", "Cracks", draft.WearCracks, crackControls)}
            {damageGroup("pothole", "WearPotholeGroup", "Potholes", draft.WearPotholes, potholeControls)}
            {damageGroup("patch", "WearPatchGroup", "Patches", draft.WearPatches, patchControls)}
            <p className={styles.textureHint}>{text("WearDamageHint", "Each lane gets its own damage, more of it as the lane wears.")}</p>
        </>}
    </>;
}

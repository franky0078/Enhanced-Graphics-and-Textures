import React from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import { useLocalization } from "cs2/l10n";
import { Scrollable } from "cs2/ui";
import { Tooltip } from "./tooltip";
import styles from "./road-panel.module.scss";
import { WearTab, WearColorKind, WearKey, damageColorKeys, setWearSetting, useWearState } from "./wear-tab";
import { ProfileBar, ProfileMode, ProfileTitle, useProfileState } from "./profile-bar";

const group = "Advanced_Graphics";
const normalMapFlags$ = bindValue<string>(group, "normalMapFlags", "0,0,0,0,0,0,0");
const state$ = bindValue<string>(group, "roadSettings", "{}");
const grassState$ = bindValue<string>(group, "grassSettings", "{}");
const footpathState$ = bindValue<string>(group, "footpathSettings", "{}");
const harborState$ = bindValue<string>(group, "harborSettings", "{}");
const harborSidewalkState$ = bindValue<string>(group, "harborSidewalkSettings", "{}");
const sidewalkState$ = bindValue<string>(group, "sidewalkSettings", "{}");
const alleySidewalkState$ = bindValue<string>(group, "alleySidewalkSettings", "{}");
const railState$ = bindValue<string>(group, "railSettings", "{}");
const gravelState$ = bindValue<string>(group, "gravelSettings", "{}");
const colorWindowPosition$ = bindValue<string>(group, "colorWindowPosition", "{}");
const textureGeneralWindowPosition$ = bindValue<string>(group, "textureGeneralWindowPosition", "{}");
const shoulderState$ = bindValue<string>(group, "shoulderSettings", "{}");
type Surface = "curb" | "road" | "sidewalk" | "alley" | "rail" | "gravel" | "shoulder" | "grass" | "footpath" | "harbor" | "harborSidewalk";
const triggers: Record<Surface, string> = { curb: "setSidewalkSetting", footpath: "setFootpathSetting", harbor: "setHarborSetting", harborSidewalk: "setHarborSidewalkSetting", grass: "setGrassSetting", road: "setRoadSetting", sidewalk: "setSidewalkSetting", alley: "setAlleySidewalkSetting", rail: "setRailSetting", gravel: "setGravelSetting", shoulder: "setShoulderSetting" };
const prefixes: Record<Surface, string> = { curb: "Curb", footpath: "Footpath", harbor: "Harbor", harborSidewalk: "HarborSidewalk", grass: "Grass", road: "", sidewalk: "Sidewalk", alley: "AlleySidewalk", rail: "RailGravel", gravel: "RoadGravel", shoulder: "GravelShoulder" };
type Key = "largeEndcapU" | "largeEndcapV" | "roadEndU" | "roadEndV" | "alleyEndcapU" | "alleyEndcapV" | "parkingEndcapU" | "parkingEndcapV" | "endcapU" | "endcapV" | "detail" | "uv" | "depth" | "tiling" | "parkingScale" | "parkingDepth" | "parkingSidewalkU" | "parkingSidewalkV" | "shiftU" | "shiftV" | "mipBias" | "straighten" | "offsetX" | "offsetY" |
    "rotation" | "cracks" | "crackSize" | "crackWidth" | "crackOpacity" | "crackDepth" | "crackRotation" | "crackOffsetX" | "crackOffsetY" | "randomness" |
    "curbJointOpacity" | "curbJointSpacing" | "curbSize" | "curbDepth" | "curbRotation" | "curbOffsetX" | "curbOffsetY" | "curbMode" | "crossingMode" | "crossingDepth" | "crossingGloss" | "crossingUv" | "crossingOffsetX" | "crossingOffsetY" | "crossingRotation";
type State = Record<Key, number> & { show: boolean; enabled: boolean; filterColor: number; filterOpacity: number; curbColor: number; curbOpacity: number; crossingColor: number; crossingOpacity: number; probe?: boolean; customCracks?: boolean; crackStatus?: number; legacy?: boolean; cracksOn?: boolean; yellow?: boolean; curb?: HarborCurb };
const initial: State = { show: true, enabled: false, filterColor: 0xffffff, filterOpacity: 100, detail: 0, uv: 100, depth: 0,
    curbJointSpacing: 0, curbJointOpacity: 100, curbSize: 100, curbDepth: 100, curbRotation: 0, curbOffsetX: 0, curbOffsetY: 0, curbColor: 0xffffff, curbOpacity: 100, curbMode: 0, crossingMode: 1, crossingDepth: 100, crossingGloss: 10, crossingUv: 100, crossingOffsetX: 0, crossingOffsetY: 0, crossingRotation: 0, crossingColor: 0xffffff, crossingOpacity: 100,
    largeEndcapU: 1, largeEndcapV: 1, roadEndU: 1, roadEndV: 1, alleyEndcapU: 1, alleyEndcapV: 1, parkingEndcapU: 1, parkingEndcapV: 1, endcapU: 1, endcapV: 1, tiling: 1, parkingScale: 1, parkingDepth: 1, parkingSidewalkU: 1, parkingSidewalkV: 1, shiftU: 0, shiftV: 0, mipBias: 0, straighten: 0, offsetX: 0, offsetY: 0, rotation: 0, cracks: 0, crackSize: 100, crackWidth: 100, crackOpacity: 100, crackDepth: 100, crackRotation: 0, crackOffsetX: 0, crackOffsetY: 0, randomness: 50 };

const sidewalkCrackKeys: Key[] = ["cracks", "crackSize", "crackWidth", "crackOffsetX", "crackOffsetY", "crackRotation", "crackDepth", "crackOpacity", "randomness"];

const controls: { key: Key; label: string; min: number; max: number; step: number }[] = [
    { key: "detail", label: "Detail", min: 0, max: 2, step: 1 },
    { key: "uv", label: "Uv", min: 10, max: 3000, step: 5 },
    { key: "parkingScale", label: "ParkingScale", min: 0.1, max: 8, step: 0.05 },
    { key: "depth", label: "Depth", min: 0, max: 3000, step: 25 },
    { key: "parkingDepth", label: "ParkingDepth", min: 0, max: 8, step: 0.1 },
    { key: "offsetX", label: "OffsetX", min: 0, max: 300, step: 5 },
    { key: "offsetY", label: "OffsetY", min: 0, max: 300, step: 5 },
    { key: "rotation", label: "Rotation", min: 0, max: 360, step: 1 },
    { key: "cracks", label: "Cracks", min: 0, max: 400, step: 10 },
    { key: "crackSize", label: "CrackSize", min: 25, max: 600, step: 25 },
    { key: "crackWidth", label: "CrackWidth", min: 25, max: 400, step: 25 },
    { key: "crackOffsetX", label: "CrackOffsetX", min: 0, max: 300, step: 1 },
    { key: "crackOffsetY", label: "CrackOffsetY", min: 0, max: 300, step: 1 },
    { key: "crackRotation", label: "CrackRotation", min: 0, max: 360, step: 1 },
    { key: "crackDepth", label: "CrackDepth", min: 0, max: 3000, step: 25 },
    { key: "crackOpacity", label: "CrackOpacity", min: 0, max: 200, step: 10 },
    { key: "randomness", label: "Randomness", min: 0, max: 100, step: 10 },
    { key: "tiling", label: "Tiling", min: 0.1, max: 8, step: 0.05 },
    { key: "parkingSidewalkU", label: "ParkingSidewalkU", min: 0.1, max: 8, step: 0.05 },
    { key: "parkingSidewalkV", label: "ParkingSidewalkV", min: 0.1, max: 8, step: 0.05 },
    { key: "shiftU", label: "ShiftU", min: 0, max: 100, step: 1 },
    { key: "shiftV", label: "ShiftV", min: 0, max: 100, step: 1 },
];

const curbControls: { key: Key; label: string; min: number; max: number; step: number }[] = [
    { key: "curbSize", label: "Uv", min: 10, max: 3000, step: 5 },
    { key: "curbJointSpacing", label: "CurbJointSpacing", min: 0, max: 500, step: 10 },
    { key: "curbJointOpacity", label: "CurbJointOpacity", min: 0, max: 100, step: 1 },
    { key: "curbDepth", label: "Depth", min: 0, max: 3000, step: 25 },
    { key: "curbRotation", label: "Rotation", min: 0, max: 360, step: 1 },
    { key: "curbOffsetX", label: "OffsetX", min: -100, max: 100, step: 1 },
    { key: "curbOffsetY", label: "OffsetY", min: -100, max: 100, step: 1 },
];

// Harbor curbs: like road curbs or own settings (curb tab, game 1.7).
type HarborCurb = { own: number; mode: number; size: number; jointSpacing: number; jointOpacity: number; depth: number; rotation: number; offsetX: number; offsetY: number; color: number; opacity: number; normal: number; yellow: number };
type HarborCurbKey = Exclude<keyof HarborCurb, "color" | "opacity">;
const harborCurbInitial: HarborCurb = { own: 0, mode: 0, size: 100, jointSpacing: 0, jointOpacity: 100, depth: 100, rotation: 0, offsetX: 0, offsetY: 0, color: 0xffffff, opacity: 100, normal: 0, yellow: 0 };
const harborCurbControls: { key: HarborCurbKey; label: string; min: number; max: number; step: number }[] = [
    { key: "size", label: "Uv", min: 10, max: 3000, step: 5 },
    { key: "jointSpacing", label: "CurbJointSpacing", min: 0, max: 500, step: 10 },
    { key: "jointOpacity", label: "CurbJointOpacity", min: 0, max: 100, step: 1 },
    { key: "depth", label: "Depth", min: 0, max: 3000, step: 25 },
    { key: "rotation", label: "Rotation", min: 0, max: 360, step: 1 },
    { key: "offsetX", label: "OffsetX", min: -100, max: 100, step: 1 },
    { key: "offsetY", label: "OffsetY", min: -100, max: 100, step: 1 },
];

const crossingControls: { key: Key; label: string; min: number; max: number; step: number }[] = [
    { key: "crossingDepth", label: "Depth", min: 0, max: 3000, step: 25 },
    { key: "crossingGloss", label: "RailCrossingGloss", min: 0, max: 100, step: 1 },
    { key: "crossingUv", label: "Uv", min: 10, max: 3000, step: 5 },
    { key: "crossingOffsetX", label: "OffsetX", min: 0, max: 300, step: 5 },
    { key: "crossingOffsetY", label: "OffsetY", min: 0, max: 300, step: 5 },
    { key: "crossingRotation", label: "Rotation", min: 0, max: 360, step: 1 },
];

export type SliderControl = { key: string; label: string; min: number; max: number; step: number };
type Control = SliderControl;

export function RoadSlider({ control, label, description, value, displayValue, onChange, onCommit, onReset, resetLabel }: {
    control: Control; label: string; description: string; value: number; displayValue?: string;
    onChange: (value: number, dragging?: boolean) => void; onCommit: () => void;
    onReset?: () => void; resetLabel?: string;
}) {
    const precision = Math.max(0, -Math.floor(Math.log10(control.step)));
    const track = React.useRef<HTMLDivElement>(null);
    const dragging = React.useRef(false);
    const onChangeRef = React.useRef(onChange);
    const onCommitRef = React.useRef(onCommit);
    onChangeRef.current = onChange;
    onCommitRef.current = onCommit;
    const [numberText, setNumberText] = React.useState(String(value));
    const numberFocused = React.useRef(false);
    const numberCancelled = React.useRef(false);
    React.useEffect(() => { if (!numberFocused.current) setNumberText(String(value)); }, [value]);
    const update = React.useCallback((clientX: number) => {
        const rect = track.current?.getBoundingClientRect();
        if (!rect || rect.width <= 0) return;
        // Keep the entire thumb inside the interactive track at both ends.
        const inset = 11 * (rect.height / 31);
        const fraction = Math.max(0, Math.min(1, (clientX - rect.left - inset) / Math.max(1, rect.width - inset * 2)));
        const steps = Math.round(fraction * (control.max - control.min) / control.step);
        onChangeRef.current(Number(Math.min(control.max, control.min + steps * control.step).toFixed(precision)), true);
    }, [control.min, control.max, control.step, precision]);
    const mouseMove = React.useCallback((event: MouseEvent) => {
        if (!dragging.current) return;
        event.preventDefault();
        update(event.clientX);
    }, [update]);
    const mouseUp = React.useCallback(() => {
        if (!dragging.current) return;
        dragging.current = false;
        window.removeEventListener("mousemove", mouseMove);
        window.removeEventListener("mouseup", mouseUp);
        onCommitRef.current();
    }, [mouseMove]);
    React.useEffect(() => () => {
        window.removeEventListener("mousemove", mouseMove);
        window.removeEventListener("mouseup", mouseUp);
    }, [mouseMove, mouseUp]);
    const commitNumber = () => {
        numberFocused.current = false;
        if (numberCancelled.current) { numberCancelled.current = false; setNumberText(String(value)); return; }
        const parsed = Number(numberText.trim().replace(",", "."));
        if (!numberText.trim() || !Number.isFinite(parsed)) { setNumberText(String(value)); return; }
        const clamped = Math.max(control.min, Math.min(control.max, parsed));
        const next = Number(clamped.toFixed(precision));
        setNumberText(String(next));
        onChange(next);
        onCommit();
    };
    const percent = 100 * (value - control.min) / (control.max - control.min);
    return <div className={styles.row}>
        <Tooltip title={label} tooltip={description}>
            <span className={label.length > 18 ? `${styles.rowLabel} ${styles.longLabel}` : styles.rowLabel}>{label}</span>
        </Tooltip>
        <div ref={track} className={styles.slider} role="slider" tabIndex={0}
            aria-label={label} aria-valuemin={control.min} aria-valuemax={control.max} aria-valuenow={value} aria-valuetext={displayValue}
            onMouseDown={event => {
                if (event.button !== 0) return;
                event.preventDefault(); event.stopPropagation();
                dragging.current = true;
                window.addEventListener("mousemove", mouseMove);
                window.addEventListener("mouseup", mouseUp);
                update(event.clientX);
            }}
            onKeyDown={event => {
                let next = value;
                if (event.key === "ArrowLeft" || event.key === "ArrowDown") next -= control.step;
                else if (event.key === "ArrowRight" || event.key === "ArrowUp") next += control.step;
                else if (event.key === "Home") next = control.min;
                else if (event.key === "End") next = control.max;
                else return;
                event.preventDefault();
                onChange(Number(Math.max(control.min, Math.min(control.max, next)).toFixed(precision)));
            }}>
            <div className={styles.sliderTrack}>
                <div className={styles.sliderFill} style={{ width: `${percent}%` }} />
                <div className={styles.sliderThumb} style={{ left: `${percent}%` }} />
            </div>
        </div>
        {displayValue !== undefined ? <output>{displayValue}</output> :
            <input className={styles.numberInput} type="text" inputMode="decimal" value={numberText}
                aria-label={`${label}: ${control.min}–${control.max}`}
                onPointerDown={event => event.stopPropagation()}
                onFocus={() => { numberFocused.current = true; numberCancelled.current = false; }}
                onChange={event => setNumberText(event.target.value)}
                onKeyDown={event => {
                    event.stopPropagation();
                    if (event.key === "Enter") event.currentTarget.blur();
                    if (event.key === "Escape") { numberCancelled.current = true; event.currentTarget.blur(); }
                }}
                onBlur={commitNumber} />}
        {onReset && <Tooltip tooltip={resetLabel}><button type="button" className={`${styles.reset} ${styles.rowReset}`} aria-label={resetLabel}
            onClick={onReset}>↺</button></Tooltip>}
    </div>;
}

export function RoadPanel({ panelClass, nativeLauncherClass }: { panelClass: string; nativeLauncherClass: string }) {
    const raw = useValue(state$);
    const grassRaw = useValue(grassState$);
    const footpathRaw = useValue(footpathState$);
    const harborRaw = useValue(harborState$);
    const harborSidewalkRaw = useValue(harborSidewalkState$);
    const sidewalkRaw = useValue(sidewalkState$);
    const alleyRaw = useValue(alleySidewalkState$);
    const railRaw = useValue(railState$);
    const gravelRaw = useValue(gravelState$);
    const shoulderRaw = useValue(shoulderState$);
    const normalFlags = useValue(normalMapFlags$).split(",");

    const colorWindowRaw = useValue(colorWindowPosition$);
    const colorWindowPosition = React.useMemo(() => {
        try { return JSON.parse(colorWindowRaw) as { x?: number; y?: number }; }
        catch { return {}; }
    }, [colorWindowRaw]);
    const generalWindowRaw = useValue(textureGeneralWindowPosition$);
    const generalWindowPosition = React.useMemo(() => {
        try { return JSON.parse(generalWindowRaw) as { x?: number; y?: number }; }
        catch { return {}; }
    }, [generalWindowRaw]);
    const [generalOpen, setGeneralOpen] = React.useState(false);
    const [generalStart, setGeneralStart] = React.useState({ x: 650, y: 100 });
    const mainPanelRef = React.useRef<HTMLDivElement>(null);
    const [colorStart, setColorStart] = React.useState({ x: 650, y: 100 });
    const { translate } = useLocalization();
    const [open, setOpen] = React.useState(false);
    const [colorOpen, setColorOpen] = React.useState<"surface" | "crossing" | "harborCurb" | WearColorKind | null>(null);
    const [wearTab, setWearTab] = React.useState(false);
    const [profileMode, setProfileMode] = React.useState<ProfileMode | null>(null);
    const profileState = useProfileState();
    const wear = useWearState();
    const wearVisible = wear.TexturesEnabled !== 0;
    const [surface, setSurface] = React.useState<Surface>("road");
    const [position, setPosition] = React.useState({ x: 86, y: 100 });
    const [draft, setDraft] = React.useState<State>(initial);
    const drag = React.useRef<{ x: number; y: number; left: number; top: number } | null>(null);
    const edits = React.useRef<Partial<Record<Surface, Partial<State>>>>({});
    const pendingChange = React.useRef<{ surface: Surface; key: Key; next: number } | null>(null);
    const pendingTimer = React.useRef<ReturnType<typeof setTimeout> | null>(null);
    const roadValue = React.useMemo(() => {
        try { return { ...initial, ...JSON.parse(raw) } as State; }
        catch { return initial; }
    }, [raw]);
    const sidewalkValue = React.useMemo(() => {
        try { return { ...initial, ...JSON.parse(sidewalkRaw) } as State; }
        catch { return initial; }
    }, [sidewalkRaw]);
    const alleyValue = React.useMemo(() => {
        try { return { ...initial, ...JSON.parse(alleyRaw) } as State; }
        catch { return initial; }
    }, [alleyRaw]);
    const railValue = React.useMemo(() => {
        try { return { ...initial, ...JSON.parse(railRaw) } as State; }
        catch { return { ...initial, show: false }; }
    }, [railRaw]);
    const gravelValue = React.useMemo(() => {
        try { return { ...initial, show: false, ...JSON.parse(gravelRaw) } as State; }
        catch { return { ...initial, show: false }; }
    }, [gravelRaw]);
    const shoulderValue = React.useMemo(() => {
        try { return { ...initial, show: false, ...JSON.parse(shoulderRaw) } as State; }
        catch { return { ...initial, show: false }; }
    }, [shoulderRaw]);
    const grassValue = React.useMemo(() => {
        try { return { ...initial, ...JSON.parse(grassRaw) } as State; }
        catch { return initial; }
    }, [grassRaw]);
    const footpathValue = React.useMemo(() => {
        try { return { ...initial, ...JSON.parse(footpathRaw) } as State; }
        catch { return initial; }
    }, [footpathRaw]);
    const harborValue = React.useMemo(() => {
        try { return { ...initial, show: false, ...JSON.parse(harborRaw) } as State; }
        catch { return { ...initial, show: false }; }
    }, [harborRaw]);
    const harborSidewalkValue = React.useMemo(() => {
        try { return { ...initial, show: false, ...JSON.parse(harborSidewalkRaw) } as State; }
        catch { return { ...initial, show: false }; }
    }, [harborSidewalkRaw]);
    const curbValue = React.useMemo(() => ({ ...sidewalkValue, detail: sidewalkValue.curbMode,
        filterColor: sidewalkValue.curbColor, filterOpacity: sidewalkValue.curbOpacity }), [sidewalkValue]);
    const harborCurb = { ...harborCurbInitial, ...harborSidewalkValue.curb };
    const railVisible = railValue.show;
    const values: Record<Surface, State> = { curb: curbValue, footpath: footpathValue, harbor: harborValue, harborSidewalk: harborSidewalkValue, grass: grassValue, road: roadValue, sidewalk: sidewalkValue, alley: alleyValue, rail: railValue, gravel: gravelValue, shoulder: shoulderValue };
    // Tab order: roads, lanes (wear tab), sidewalks, footpath, curb, rail.
    const tabOrder: (Surface | "wear")[] = ["road", "harbor", "gravel", "wear", "sidewalk", "harborSidewalk", "alley", "shoulder", "grass", "footpath", "curb", "rail"];
    const surfaces = tabOrder.filter((key): key is Surface => key !== "wear");
    const value = values[surface];
    React.useEffect(() => {
        if (!values[surface].show) setSurface(surfaces.find(key => values[key].show) ?? "road");
    }, [surface, footpathValue.show, harborValue.show, harborSidewalkValue.show, grassValue.show, roadValue.show, sidewalkValue.show, alleyValue.show, railVisible, gravelValue.show, shoulderValue.show]);
    React.useEffect(() => {
        const local = edits.current[surface] ?? {};
        for (const key of Object.keys(local) as Key[])
            if (local[key] === value[key]) delete local[key];
        setDraft({ ...value, ...local });
    }, [surface, value]);
    const text = (key: string, fallback: string) => translate(`AdvancedGraphics.UI.${key}`, fallback) ?? fallback;

    React.useEffect(() => {
        const move = (event: MouseEvent) => {
            if (!drag.current) return;
            setPosition({
                x: Math.max(8, Math.min(window.innerWidth - (mainPanelRef.current?.getBoundingClientRect().width || 410) - 8, drag.current.left + event.clientX - drag.current.x)),
                y: Math.max(8, Math.min(window.innerHeight - (mainPanelRef.current?.getBoundingClientRect().height || 120) - 8, drag.current.top + event.clientY - drag.current.y)),
            });
        };
        const up = () => { drag.current = null; };
        window.addEventListener("mousemove", move);
        window.addEventListener("mouseup", up);
        return () => { window.removeEventListener("mousemove", move); window.removeEventListener("mouseup", up); };
    }, []);

    const flushPending = () => {
        if (pendingTimer.current !== null) clearTimeout(pendingTimer.current);
        pendingTimer.current = null;
        const pending = pendingChange.current;
        pendingChange.current = null;
        if (pending) trigger(group, triggers[pending.surface], `${pending.key}:${pending.next}`);
    };
    React.useEffect(() => () => {
        if (pendingTimer.current !== null) clearTimeout(pendingTimer.current);
    }, []);
    const set = (key: Key, next: number, dragging = false) => {
        const target = surface;
        edits.current[target] = { ...edits.current[target], [key]: next };
        setDraft(prev => ({ ...prev, [key]: next }));
        if (pendingChange.current && (pendingChange.current.key !== key || pendingChange.current.surface !== target)) flushPending();
        pendingChange.current = { surface: target, key, next };
        if (pendingTimer.current !== null) clearTimeout(pendingTimer.current);
        pendingTimer.current = dragging ? null : setTimeout(flushPending, 120);
    };
    if (!surfaces.some(key => values[key].show)) return null;
    const titles: Record<Surface, string> = { curb: text("Curb", "Curb"), footpath: text("FootpathTitle", "Footpath"), harbor: text("HarborTitle", "Harbor road"), harborSidewalk: text("HarborSidewalkTitle", "Harbor sidewalk"), grass: text("GrassTitle", "Sidewalk grass"), road: text("Title", "Road"), sidewalk: text("Sidewalk", "Sidewalk"), alley: text("AlleySidewalk", "Small-road sidewalk"), rail: text("Rail", "Rail"), gravel: text("RoadGravelTitle", "Gravel road"), shoulder: text("GravelShoulderTitle", "Gravel sidewalk") };
    const wearTitle = translate("AdvancedGraphics.UI.Graphics.RoadWear", "Road wear") ?? "Road wear";
    const showWear = wearTab && wearVisible;
    const tabTitle = showWear ? wearTitle : titles[surface];
    const openColorWindow = (kind: "surface" | "crossing" | "harborCurb" | WearColorKind) => {
        const rect = mainPanelRef.current?.getBoundingClientRect();
        setColorStart({ x: rect ? rect.right + 24 : position.x + 584, y: rect?.top ?? position.y });
        setColorOpen(kind);
    };
    const crossingModes = [text("RailCrossingThrough", "Road and sidewalk"), text("RailCrossingCover", "Cover"), text("Custom", "Custom texture")];
    const launcherTitle = text("OpenTextureEditor", "Enhanced Graphics and Textures – open texture editor");
    const prefix = prefixes[surface];
    return <>
        <Tooltip tooltip={launcherTitle} direction="down">
        <button className={`${styles.launcher} ${open ? styles.active : ""} ${nativeLauncherClass}`} data-franky-native-launcher={nativeLauncherClass || undefined}
            onClick={() => setOpen(!open)}
            aria-label={launcherTitle}>
            <svg viewBox="0 0 28 28" width="25" height="25" aria-hidden="true">
                <path d="M8 3h12l5 22H3L8 3Z" fill="none" stroke="currentColor" strokeWidth="2" />
                <path d="M14 5v4m0 4v4m0 4v3" stroke="currentColor" strokeWidth="2" />
            </svg>
        </button>
        </Tooltip>
        {open && <div ref={mainPanelRef} className={`${panelClass} ${styles.panel} ${styles.texturePanel}`}
            style={{ left: `${position.x}px`, top: `${position.y}px` }}>
            <div className={styles.header} onMouseDown={event => {
                if ((event.target as HTMLElement).closest("button")) return;
                drag.current = { x: event.clientX, y: event.clientY, left: position.x, top: position.y };
                event.preventDefault();
            }}>
                <strong>{tabTitle}</strong>
                <div className={styles.profileHeader}>
                    <ProfileTitle state={profileState} text={text} />
                    {(["select", "new"] as const).map(mode => <button key={mode} type="button" className={`${styles.reset} ${styles.profileButton}`}
                        aria-pressed={profileMode === mode} onClick={() => { flushPending(); setProfileMode(previous => previous === mode ? null : mode); }}>
                        {mode === "select" ? text("Profiles", "Profiles") : text("NewProfile", "New profile")}</button>)}
                </div>
                <div className={styles.headerActions}>
                    <Tooltip tooltip={text("TextureGeneralTitle", "General texture settings")}>
                        <button type="button" className={`${styles.close} ${styles.settingsButton}`} aria-label={text("TextureGeneralTitle", "General texture settings")}
                            aria-pressed={generalOpen} onClick={() => {
                                flushPending();
                                const rect = mainPanelRef.current?.getBoundingClientRect();
                                setGeneralStart({ x: rect ? rect.right + 24 : position.x + 564, y: rect?.top ?? position.y });
                                setGeneralOpen(previous => !previous);
                            }}>
                            <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 3h6l.6 2.5 2.2 1.3 2.5-.7 3 5.2-1.9 1.8v2.6l1.9 1.8-3 5.2-2.5-.7-2.2 1.3L15 25H9l-.6-2.5-2.2-1.3-2.5.7-3-5.2 1.9-1.8v-2.6L.7 10.5l3-5.2 2.5.7 2.2-1.3L9 3Z" transform="translate(1 0) scale(.85)" fill="none" stroke="currentColor" strokeWidth="2"/><circle cx="11.2" cy="11.9" r="3.3" fill="none" stroke="currentColor" strokeWidth="1.8"/></svg>
                        </button>
                    </Tooltip>
                    <Tooltip tooltip={text("Close", "Close")}><button className={styles.close} onClick={() => setOpen(false)}>×</button></Tooltip>
                </div>
            </div>
            <div className={styles.textureTabs}>
                {profileMode && <ProfileBar mode={profileMode} state={profileState} text={text}
                    beforeAction={() => { flushPending(); edits.current = {}; }} />}
                <div className={styles.surfaceTabs}>
                    {tabOrder.map(key => key === "wear" ? (wearVisible && <div key="wear" className={styles.tabGroup}>
                        <button className={showWear ? styles.selectedTab : ""} onClick={() => { flushPending(); setWearTab(true); }}>{wearTitle}</button>
                        <Tooltip tooltip={`${translate("AdvancedGraphics.UI.Graphics.WearColorTitle", "Lane wear colour") ?? "Lane wear colour"}`}>
                            <button className={styles.colorButton} aria-label={`${text("ChooseColor", "Choose color")} – ${wearTitle}`}
                                onClick={() => { flushPending(); setWearTab(true); openColorWindow("wear"); }}>
                                <span className={styles.colorSwatch} style={{ backgroundColor: wear.WearEnabled !== 0 && wear.WearColor !== 0xffffff ? colorHex(wear.WearColor) : "transparent" }} />
                            </button>
                        </Tooltip>
                    </div>) : values[key].show && <div key={key} className={styles.tabGroup}>
                        <button className={[!showWear && surface === key && styles.selectedTab, titles[key].length > 13 && styles.longLabel].filter(Boolean).join(" ")} onClick={() => { flushPending(); setWearTab(false); setDraft(values[key]); setSurface(key); }}>{titles[key]}</button>
                        <Tooltip tooltip={`${text("ColorFilter", "Color filter")} – ${titles[key]}`}>
                            <button className={styles.colorButton} aria-label={`${text("ChooseColor", "Choose color")} – ${titles[key]}`}
                                onClick={() => {
                                    flushPending(); setWearTab(false); setSurface(key); setDraft(values[key]);
                                    openColorWindow("surface");
                                }}>
                                <span className={styles.colorSwatch} style={{ backgroundColor: values[key].filterOpacity > 0 && values[key].filterColor !== 0xffffff ? colorHex(values[key].filterColor) : "transparent" }} />
                            </button>
                        </Tooltip>
                    </div>)}
                </div>
            </div>
            <Scrollable key={showWear ? "wear" : surface} className={styles.textureScroll} vertical horizontal={false} trackVisibility="scrollable">
                <div className={styles.textureContent}>
                {showWear && <WearTab onOpenColor={kind => openColorWindow(kind)} />}
                {!showWear && surface !== "curb" && <>
                <Tooltip tooltip={text(`${prefix}TipEnabled`, "Enable surface adjustments")}><button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={draft.enabled}
                    onClick={() => {
                        flushPending();
                        const enabled = !draft.enabled;
                        setDraft(prev => ({ ...prev, enabled }));
                        trigger(group, triggers[surface], `enabled:${enabled ? 1 : 0}`);
                    }}>
                    <span className={`${styles.toggleBox} ${draft.enabled ? styles.toggleOn : ""}`} aria-hidden="true">
                        {draft.enabled ? "✓" : ""}
                    </span>
                    <span>{text(`${prefix}Enabled`, "Enable surface adjustments")}</span>
                </button></Tooltip>
                {controls.filter(control => (control.key === "crackDepth" || control.key === "crackRotation" || control.key === "crackOffsetX" || control.key === "crackOffsetY") ? (surface === "road" || surface === "sidewalk" || surface === "alley") : (control.key === "parkingScale" || control.key === "parkingDepth") ? surface === "road" && roadValue.legacy !== false :
                    (control.key === "parkingSidewalkU" || control.key === "parkingSidewalkV" || control.key === "shiftU" || control.key === "shiftV") ? surface === "sidewalk" :
                    (surface === "footpath" || surface === "harbor" || surface === "harborSidewalk" || surface === "grass" || surface === "shoulder" || surface === "rail" || surface === "gravel") ? ["detail", "uv", "depth", "offsetX", "offsetY", "rotation"].includes(control.key) : true).map(control => (surface === "footpath" || surface === "harbor" || surface === "harborSidewalk" || surface === "sidewalk") && control.key === "uv" ? { ...control, min: 10, step: 5 } : surface === "road" ? { ...control, max: ({ cracks: 1200, crackSize: 1800, crackWidth: 1200, crackOpacity: 600 } as Partial<Record<Key, number>>)[control.key] ?? control.max } : control).map((control, index) => <React.Fragment key={`${surface}:${control.key}`}>
                    {(index === 1 || control.key === "cracks" || control.key === "parkingSidewalkU") && <div className={styles.separator} />}
                    {surface === "sidewalk" && control.key === "cracks" &&
                        <button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={draft.cracksOn !== false}
                            onClick={() => { flushPending(); const enabled = draft.cracksOn === false; setDraft(prev => ({ ...prev, cracksOn: enabled })); trigger(group, triggers[surface], `cracksOn:${enabled ? 1 : 0}`); }}>
                            <span className={`${styles.toggleBox} ${draft.cracksOn !== false ? styles.toggleOn : ""}`} aria-hidden="true">{draft.cracksOn !== false ? "✓" : ""}</span>
                            <span>{text("SidewalkCracksEnabled", "Show cracks")}</span>
                        </button>}
                    {surface === "road" && control.key === "cracks" && <>
                        <Tooltip tooltip={text("CustomCracksHint", "Copy Road_Cracks.png to the crack folder. Dark cracks on white or transparent background. Relief is generated automatically.")}><button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={!!draft.customCracks}
                            onClick={() => { flushPending(); const enabled = !draft.customCracks; setDraft(prev => ({ ...prev, customCracks: enabled })); trigger(group, "setRoadSetting", `customCracks:${enabled ? 1 : 0}`); }}>
                            <span className={`${styles.toggleBox} ${draft.customCracks ? styles.toggleOn : ""}`} aria-hidden="true">{draft.customCracks ? "✓" : ""}</span>
                            <span>{text("CustomCracks", "Custom crack texture")}</span>
                        </button></Tooltip>
                        {draft.customCracks && <>
                            <p className={styles.textureHint}>{text("CracksNormalInfo", "Road_Cracks.png + optional Road_Cracks_Normal.png. Matching dimensions; automatic relief without a normal map.")}</p>
                            <p className={styles.textureHint}>{text(["CustomCracksPending", "CustomCracksLoaded", "CustomCracksMissing", "CustomCracksInvalid"][draft.crackStatus ?? 0], "")}</p>
                        </>}
                    </>}
                    {!(surface === "sidewalk" && draft.cracksOn === false && sidewalkCrackKeys.includes(control.key)) && <RoadSlider control={control}
                    label={text(`${prefix}${control.label}`, control.label)} value={draft[control.key]}
                    displayValue={control.key === "detail" ? [text("Original", "Original"), text("Generated", "Generated"), text("Custom", "Custom texture")][Math.max(0, Math.min(2, draft.detail))] : undefined}
                    description={text(`${prefix}Tip${control.label}`, "Adjust the surface appearance.")}
                    onChange={(next, dragging) => set(control.key, next, dragging)} onCommit={flushPending} />}
                </React.Fragment>)}
                {draft.detail === 2 && <p className={styles.textureHint}>{text(`CustomFiles_${surface}`, "")}</p>}
                <div className={styles.textureActions}>
                    <Tooltip tooltip={text("ReloadSurfaceTextureHint", "Reload this tab's texture and optional normal map without changing its settings.")}><button type="button" className={styles.reset}
                        onClick={() => { flushPending(); trigger(group, "reloadSurfaceTexture", surface); }}>
                        {text("ReloadSurfaceTexture", "Reload texture")}
                    </button></Tooltip>
                    <Tooltip tooltip={text("OpenSurfaceTextureFolderHint", "Open this tab's texture folder.")}><button type="button" className={styles.reset}
                        onClick={() => { flushPending(); trigger(group, "openSurfaceTextureFolder", surface); }}>
                        {text("OpenSurfaceTextureFolder", "Open folder")}
                    </button></Tooltip>
                </div>
                {surface === "shoulder" && <p className={styles.textureHint}>{text("GravelShoulderHint", "Adjusts the original gravel road edge atlas.")}</p>}
                <Tooltip tooltip={text(`${prefix}TipReset`, "Restore surface defaults.")}><button className={styles.reset}
                    onClick={() => { flushPending(); edits.current[surface] = {}; trigger(group, triggers[surface], "reset"); }}>{text("Reset", "Reset")}</button></Tooltip>
                </>}
                {!showWear && surface === "curb" && <>
                    <RoadSlider control={{ key: "curbMode", label: "Curb", min: 0, max: 2, step: 1 }}
                        label={text("Curb", "Curb")} description={text("CurbModes", "Original / Concrete / Custom")}
                        value={draft.curbMode} displayValue={[text("Original", "Original"), text("ConcreteCurb", "Concrete curb"), text("Custom", "Custom texture")][draft.curbMode]}
                        onChange={(next, dragging) => {
                            if (next !== draft.curbMode) {
                                flushPending();
                                edits.current.curb = {};
                                setColorOpen(null);
                            }
                            set("curbMode", next, dragging);
                        }} onCommit={flushPending} />
                    {curbControls.map(control => <RoadSlider key={control.key} control={control}
                        label={text(control.label, control.label)} description={text(control.label, control.label)}
                        value={draft[control.key]} onChange={(next, dragging) => set(control.key, next, dragging)}
                        onCommit={flushPending} />)}
                    <div className={styles.textureActions}>
                        <button className={styles.reset} onClick={() => {
                            flushPending();
                            for (const key of [...curbControls.map(c => c.key), "curbMode"] as Key[]) delete edits.current.curb?.[key];
                            trigger(group, "setSidewalkSetting", "curbReset:1");
                        }}>{text("Reset", "Reset")} · {text("Curb", "Curb")}</button>
                    </div>
                    {draft.curbMode === 2 && <>
                        <p className={styles.textureHint}>{text("CurbFiles", "Curb_BaseColor.png and optional Curb_Normal.png. Without a valid color texture, the original curb is used.")}</p>
                        <div className={styles.colorActions}>
                            <button className={styles.reset} onClick={() => { flushPending(); trigger(group, "reloadSurfaceTexture", "curb"); }}>{text("ReloadSurfaceTexture", "Reload texture")}</button>
                            <button className={styles.reset} onClick={() => trigger(group, "openSurfaceTextureFolder", "curb")}>{text("OpenSurfaceTextureFolder", "Open folder")}</button>
                        </div>
                    </>}
                    {harborSidewalkValue.show && <HarborCurbSection value={harborCurb} text={text}
                        onOpenColor={() => { flushPending(); openColorWindow("harborCurb"); }} />}
                </>}
                {!showWear && surface === "rail" && <>
                    <div className={styles.separator} />
                    <RoadSlider control={{ key: "crossingMode", label: "RailCrossing", min: 0, max: 2, step: 1 }}
                        label={text("RailCrossing", "Level crossing")} value={draft.crossingMode}
                        description={crossingModes.join(" / ")} displayValue={crossingModes[Math.max(0, Math.min(2, draft.crossingMode))]}
                        onChange={(next, dragging) => {
                            if (next === 0 && colorOpen === "crossing") setColorOpen(null);
                            set("crossingMode", next, dragging);
                        }} onCommit={flushPending} />
                    {draft.crossingMode === 0 ? <p className={styles.textureHint}>
                        {text("RailCrossingThroughHint", "Makes the cover transparent so the road and sidewalk below show through.")}
                    </p> : <>
                        {crossingControls.map(control => <RoadSlider key={control.key} control={control}
                            label={text(control.label, control.label)} value={draft[control.key]}
                            description={control.key === "crossingUv" ? text("TipCrossingUv", "Size of the crossing pattern.") : text(`Tip${control.label}`, "Adjust the crossing cover.")}
                            onChange={(next, dragging) => set(control.key, next, dragging)} onCommit={flushPending} />)}
                    </>}
                    {draft.crossingMode === 2 && <>
                        <p className={styles.textureHint}>{text("RailCrossingFiles", "RailCrossing_BaseColor.png and optional RailCrossing_Normal.png. Uses the built-in cover if the color PNG is missing.")}</p>
                        <div className={styles.textureActions}>
                            <button type="button" className={styles.reset} onClick={() => { flushPending(); trigger(group, "reloadSurfaceTexture", "railCrossing"); }}>{text("ReloadSurfaceTexture", "Reload texture")}</button>
                            <button type="button" className={styles.reset} onClick={() => trigger(group, "openSurfaceTextureFolder", "railCrossing")}>{text("OpenSurfaceTextureFolder", "Open folder")}</button>
                        </div>
                    </>}
                    <div className={styles.textureActions}>
                        <button type="button" className={styles.reset} disabled={draft.crossingMode === 0} onClick={() => {
                            flushPending();
                            openColorWindow("crossing");
                        }}>{text("ColorFilter", "Color filter")}</button>
                        <button type="button" className={styles.reset} onClick={() => {
                            flushPending();
                            for (const key of [...crossingControls.map(control => control.key), "crossingMode"] as Key[]) delete edits.current.rail?.[key];
                            trigger(group, "setRailSetting", "crossingReset");
                        }}>{text("RailCrossingReset", "Reset crossing")}</button>
                    </div>
                </>}
                </div>
            </Scrollable>
        </div>}
        {open && generalOpen && <TextureGeneralWindow endcapValues={roadValue} endcapKind={surface === "alley" ? "alley" : surface === "road" ? "parking" : "sidewalk"} normalEnabled={surface === "curb" && draft.curbMode !== 2 ? undefined : normalFlags[["road", "sidewalk", "alley", "gravel", "shoulder", "rail", "grass", "footpath", "curb", "harbor", "harborSidewalk"].indexOf(surface)] === "1"} surfaceTitle={titles[surface]}
            onNormalChange={enabled => { flushPending(); trigger(group, "setNormalMapEnabled", `${surface}:${enabled ? 1 : 0}`); }} mipBias={roadValue.mipBias} text={text} panelClass={panelClass}
            savedPosition={generalWindowPosition} initialPosition={generalStart}
            onSavePosition={next => trigger(group, "setTextureGeneralWindowPosition", `${next.x.toFixed(1)}:${next.y.toFixed(1)}`)}
            onClose={() => setGeneralOpen(false)}
            onApply={next => { flushPending(); trigger(group, "setRoadSetting", `mipBias:${next}`); }}
            onStraighten={next => { flushPending(); trigger(group, "setRoadSetting", `straighten:${Math.round(next)}`); }} />}
        {open && colorOpen === "harborCurb" && harborSidewalkValue.show &&
            <ColorFilterWindow surface="curb" mode={harborCurb.mode} title={text("HarborCurbTitle", "Harbor curbs")}
            color={harborCurb.color} opacity={harborCurb.opacity} text={text}
            panelClass={panelClass} savedPosition={colorWindowPosition} initialPosition={colorStart}
            onSavePosition={position => trigger(group, "setColorWindowPosition", `${position.x.toFixed(1)}:${position.y.toFixed(1)}`)}
            onClose={() => setColorOpen(null)}
            onApply={(color, opacity) => { flushPending(); trigger(group, "setSurfaceFilterColor", `harborCurb:${color}:${opacity}:${harborCurb.mode}`); }} />}
        {open && colorOpen !== null && colorOpen !== "surface" && colorOpen !== "crossing" && colorOpen !== "harborCurb" && wearVisible && (() => {
            const kind = colorOpen;
            const lane = kind === "wear" || kind === "gravel" || kind === "harbor";
            const key: WearKey = kind === "wear" ? "WearColor" : kind === "gravel" ? "GravelWearColor" : kind === "harbor" ? "HarborLaneColor" : damageColorKeys[kind];
            const groupTitle = { wear: "", gravel: text("Graphics.GravelWear", "Gravel road lanes"), harbor: text("Graphics.HarborLane", "Harbor road lanes"), crack: text("Graphics.WearCrackGroup", "Cracks"), pothole: text("Graphics.WearPotholeGroup", "Potholes"), patch: text("Graphics.WearPatchGroup", "Patches") }[kind];
            const opacityKey: WearKey | null = kind === "wear" ? "WearColorOpacity" : kind === "gravel" ? "GravelWearColorOpacity" : kind === "harbor" ? "HarborLaneColorOpacity" : null;
            return <ColorFilterWindow surface="road" mode={lane ? 0 : 1} showOpacity={lane}
            noneValue={0xffffff}
            presets={[0x191918, 0x30302e, 0x454542, 0x5d5c58, 0x797872, 0x96948c, 0x483e34, 0x615242, 0x786754, 0x93816b, 0xac9b84, 0xc4b7a3]}
            title={kind === "wear" ? wearTitle : groupTitle}
            hint={lane ? text("Graphics.TipWearColor", "Colour of the lane wear.") : text("Graphics.TipWearDamageColor", "Colour of this damage; shading and relief stay.")}
            color={wear[key]} opacity={opacityKey ? wear[opacityKey] : 100} text={text}
            panelClass={panelClass} savedPosition={colorWindowPosition} initialPosition={colorStart}
            onSavePosition={position => trigger(group, "setColorWindowPosition", `${position.x.toFixed(1)}:${position.y.toFixed(1)}`)}
            onClose={() => setColorOpen(null)}
            onApply={(color, opacity) => { setWearSetting(key, color); if (opacityKey) setWearSetting(opacityKey, opacity); }}
            onReset={() => setWearSetting("reset", key)} />;
        })()}
        {open && (colorOpen === "surface" || colorOpen === "crossing") && values[surface].show && (colorOpen === "surface" || (colorOpen === "crossing" && surface === "rail" && draft.crossingMode !== 0)) &&
            <ColorFilterWindow surface={surface} mode={colorOpen === "crossing" ? draft.crossingMode : values[surface].detail}
            title={colorOpen === "crossing" ? text("RailCrossing", "Level crossing") : titles[surface]}
            color={colorOpen === "crossing" ? railValue.crossingColor : values[surface].filterColor}
            opacity={colorOpen === "crossing" ? railValue.crossingOpacity : values[surface].filterOpacity} text={text}
            panelClass={panelClass} savedPosition={colorWindowPosition} initialPosition={colorStart}
            onSavePosition={position => trigger(group, "setColorWindowPosition", `${position.x.toFixed(1)}:${position.y.toFixed(1)}`)}
            onClose={() => setColorOpen(null)}
            onApply={(color, opacity) => {
                flushPending();
                trigger(group, "setSurfaceFilterColor", colorOpen === "crossing" ? `railCrossing:${color}:${opacity}` : `${surface}:${color}:${opacity}:${values[surface].detail}`);
            }} />}
    </>;
}



function HarborCurbSection({ value, text, onOpenColor }: { value: HarborCurb; text: (key: string, fallback: string) => string; onOpenColor: () => void }) {
    const [draft, setDraft] = React.useState<HarborCurb>(value);
    const edits = React.useRef<Partial<HarborCurb>>({});
    const pending = React.useRef<{ key: HarborCurbKey; next: number } | null>(null);
    const timer = React.useRef<ReturnType<typeof setTimeout> | null>(null);
    const flush = React.useCallback(() => {
        if (timer.current !== null) clearTimeout(timer.current);
        timer.current = null;
        const change = pending.current;
        pending.current = null;
        if (change) trigger(group, "setHarborSidewalkSetting", `curb${change.key[0].toUpperCase()}${change.key.slice(1)}:${change.next}`);
    }, []);
    React.useEffect(() => {
        for (const key of Object.keys(edits.current) as HarborCurbKey[])
            if (edits.current[key] === value[key]) delete edits.current[key];
        setDraft({ ...value, ...edits.current });
    }, [value.own, value.mode, value.size, value.jointSpacing, value.jointOpacity, value.depth, value.rotation, value.offsetX, value.offsetY, value.color, value.opacity, value.normal, value.yellow]);
    React.useEffect(() => () => flush(), [flush]);
    const set = (key: HarborCurbKey, next: number, dragging = false) => {
        if (pending.current && pending.current.key !== key) flush();
        edits.current[key] = next;
        setDraft(previous => ({ ...previous, [key]: next }));
        pending.current = { key, next };
        if (timer.current !== null) clearTimeout(timer.current);
        timer.current = dragging ? null : setTimeout(flush, 120);
    };
    const toggle = (key: HarborCurbKey, next: number) => { set(key, next); flush(); };
    return <>
        <div className={styles.separator} />
        <div className={styles.damageGroup}><span>{text("HarborCurbTitle", "Harbor curbs")}</span></div>
        <Tooltip tooltip={text("HarborYellowCurbTip", "Off: the yellow line on the harbor curb becomes grey concrete. On: original line.")}>
            <button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={draft.yellow !== 0}
                onClick={() => toggle("yellow", draft.yellow !== 0 ? 0 : 1)}>
                <span className={`${styles.toggleBox} ${draft.yellow !== 0 ? styles.toggleOn : ""}`} aria-hidden="true">{draft.yellow !== 0 ? "✓" : ""}</span>
                <span>{text("HarborYellowCurb", "Show yellow curb line")}</span>
            </button>
        </Tooltip>
        <div className={styles.source}>
            {["HarborCurbSame", "HarborCurbOwn"].map((key, mode) =>
                <button type="button" key={key} aria-pressed={draft.own === mode}
                    className={draft.own === mode ? styles.selected : ""} onClick={() => toggle("own", mode)}>
                    {text(key, mode === 0 ? "Like other curbs" : "Custom settings")}
                </button>)}
        </div>
        <p className={styles.textureHint}>{text("HarborCurbHint", "Like other curbs: uses the settings above.")}</p>
        {draft.own !== 0 && <>
            <div className={`${styles.textureActions} ${styles.startActions}`}>
                <button type="button" className={`${styles.reset} ${styles.wearColorButton}`} onClick={() => { flush(); onOpenColor(); }}>
                    <span className={styles.colorSwatch} style={{ backgroundColor: draft.opacity > 0 && draft.color !== 0xffffff ? colorHex(draft.color) : "transparent" }} />
                    {text("HarborCurbColor", "Harbor curb colour")}
                </button>
            </div>
            <RoadSlider control={{ key: "mode", label: "Curb", min: 0, max: 2, step: 1 }}
                label={text("Curb", "Curb")} description={text("CurbModes", "Original / Concrete / Custom")}
                value={draft.mode} displayValue={[text("Original", "Original"), text("ConcreteCurb", "Concrete curb"), text("Custom", "Custom texture")][Math.max(0, Math.min(2, draft.mode))]}
                onChange={(next, dragging) => set("mode", next, dragging)} onCommit={flush} />
            {harborCurbControls.map(control => <RoadSlider key={control.key} control={control}
                label={text(control.label, control.label)} description={text(control.label, control.label)}
                value={draft[control.key]} onChange={(next, dragging) => set(control.key, next, dragging)} onCommit={flush} />)}
            {draft.mode === 2 && <>
                <p className={styles.textureHint}>{text("HarborCurbFiles", "Curb_BaseColor.png and optional Curb_Normal.png in the HarborSidewalk/Curb folder. Without a valid color texture, the original curb is used.")}</p>
                <Tooltip tooltip={text("UseCustomNormalHint", "Off: automatic relief. On: use optional custom normals when available.")}>
                    <button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={draft.normal !== 0}
                        onClick={() => toggle("normal", draft.normal !== 0 ? 0 : 1)}>
                        <span className={`${styles.toggleBox} ${draft.normal !== 0 ? styles.toggleOn : ""}`} aria-hidden="true">{draft.normal !== 0 ? "✓" : ""}</span>
                        <span>{text("UseCustomNormal", "Use custom normal map")}</span>
                    </button>
                </Tooltip>
                <div className={styles.colorActions}>
                    <button className={styles.reset} onClick={() => { flush(); trigger(group, "reloadSurfaceTexture", "harborCurb"); }}>{text("ReloadSurfaceTexture", "Reload texture")}</button>
                    <button className={styles.reset} onClick={() => trigger(group, "openSurfaceTextureFolder", "harborCurb")}>{text("OpenSurfaceTextureFolder", "Open folder")}</button>
                </div>
            </>}
            <div className={`${styles.textureActions} ${styles.compactActions}`}>
                <button type="button" className={styles.reset} onClick={() => {
                    flush();
                    edits.current = {};
                    trigger(group, "setHarborSidewalkSetting", "curbReset:1");
                }}>{text("ResetHarborCurb", "Reset harbor curbs")}</button>
            </div>
        </>}
    </>;
}

function TextureGeneralWindow({ endcapValues, endcapKind, normalEnabled, surfaceTitle, onNormalChange, mipBias, text, panelClass, savedPosition, initialPosition, onSavePosition, onClose, onApply, onStraighten }: {
    endcapValues: State; endcapKind: EndcapKind;
    normalEnabled?: boolean; surfaceTitle: string; onNormalChange: (enabled: boolean) => void;
    mipBias: number; text: (key: string, fallback: string) => string; panelClass: string;
    savedPosition: { x?: number; y?: number }; initialPosition: { x: number; y: number };
    onSavePosition: (position: { x: number; y: number }) => void;
    onClose: () => void; onApply: (value: number) => void; onStraighten: (value: number) => void;
}) {
    const [draft, setDraft] = React.useState(mipBias);
    const [straighten, setStraighten] = React.useState(endcapValues.straighten ?? 0);
    const straightenTimer = React.useRef<ReturnType<typeof setTimeout> | null>(null);
    const straightenPending = React.useRef<number | null>(null);
    const commitStraighten = () => {
        if (straightenTimer.current !== null) clearTimeout(straightenTimer.current);
        straightenTimer.current = null;
        if (straightenPending.current === null) return;
        const next = straightenPending.current; straightenPending.current = null; onStraighten(next);
    };
    React.useEffect(() => { if (straightenPending.current === null) setStraighten(endcapValues.straighten ?? 0); }, [endcapValues.straighten]);
    const [position, setPosition] = React.useState(initialPosition);
    const panelRef = React.useRef<HTMLDivElement>(null);
    const positionRef = React.useRef(position);
    const saveRef = React.useRef(onSavePosition);
    const applyRef = React.useRef(onApply);
    saveRef.current = onSavePosition; applyRef.current = onApply;
    const pending = React.useRef<number | null>(null);
    const timer = React.useRef<ReturnType<typeof setTimeout> | null>(null);
    const drag = React.useRef<{ x: number; y: number; left: number; top: number } | null>(null);
    const clampPosition = (next: { x: number; y: number }) => {
        const rect = panelRef.current?.getBoundingClientRect();
        return { x: Math.max(8, Math.min(Math.max(8, window.innerWidth - (rect?.width || 420) - 8), next.x)),
            y: Math.max(8, Math.min(Math.max(8, window.innerHeight - (rect?.height || 220) - 8), next.y)) };
    };
    const commit = () => {
        if (timer.current !== null) clearTimeout(timer.current);
        timer.current = null;
        if (pending.current === null) return;
        const next = pending.current; pending.current = null; applyRef.current(next);
    };
    React.useEffect(() => { if (pending.current === null) setDraft(mipBias); }, [mipBias]);
    React.useLayoutEffect(() => {
        const saved = Number.isFinite(savedPosition.x) && Number.isFinite(savedPosition.y) &&
            (savedPosition.x ?? -1) >= 0 && (savedPosition.y ?? -1) >= 0;
        const next = clampPosition(saved ? { x: savedPosition.x!, y: savedPosition.y! } : initialPosition);
        positionRef.current = next; setPosition(next);
    }, []);
    React.useEffect(() => {
        const move = (event: MouseEvent) => {
            if (!drag.current) return;
            const next = clampPosition({ x: drag.current.left + event.clientX - drag.current.x,
                y: drag.current.top + event.clientY - drag.current.y });
            positionRef.current = next; setPosition(next);
        };
        const up = () => {
            if (!drag.current) return;
            drag.current = null; saveRef.current(positionRef.current);
        };
        const resize = () => {
            const next = clampPosition(positionRef.current);
            positionRef.current = next; setPosition(next);
        };
        window.addEventListener("mousemove", move); window.addEventListener("mouseup", up); window.addEventListener("resize", resize);
        return () => {
            window.removeEventListener("mousemove", move); window.removeEventListener("mouseup", up); window.removeEventListener("resize", resize);
            if (drag.current) saveRef.current(positionRef.current);
            commit();
            commitStraighten();
        };
    }, []);
    return <div ref={panelRef} className={`${panelClass} ${styles.panel} ${styles.generalWindow}`}
        style={{ left: `${position.x}px`, top: `${position.y}px` }}>
        <div className={styles.header} onMouseDown={event => {
            if (event.button !== 0 || (event.target as HTMLElement).closest("button")) return;
            drag.current = { x: event.clientX, y: event.clientY, left: position.x, top: position.y };
            event.preventDefault();
        }}>
            <strong>{text("TextureGeneralTitle", "General texture settings")}</strong>
            <Tooltip tooltip={text("Close", "Close")}><button className={styles.close} onClick={() => { commit(); commitStraighten(); onClose(); }}>×</button></Tooltip>
        </div>
        <div className={styles.body}>
            {normalEnabled !== undefined && <Tooltip tooltip={text("UseCustomNormalHint", "Off: automatic relief. On: use optional custom normals when available.")}><button type="button" className={styles.moduleToggle} role="checkbox" aria-checked={normalEnabled}
                onClick={() => onNormalChange(!normalEnabled)}>
                <span className={`${styles.toggleBox} ${normalEnabled ? styles.toggleOn : ""}`} aria-hidden="true">{normalEnabled ? "✓" : ""}</span>
                <span>{text("UseCustomNormal", "Use custom normal map")} – {surfaceTitle}</span>
            </button></Tooltip>}
            <EndcapSliders values={endcapValues} initialKind={endcapKind} text={text} />
            <RoadSlider control={{ key: "straighten", label: "JunctionStraighten", min: -100, max: 100, step: 5 }}
                label={text("JunctionStraighten", "Straighten junction corners")}
                description={text("TipJunctionStraighten", "Aligns the slab joints in junction corners. 0 = as before.")}
                value={straighten} onChange={(next, dragging) => {
                    setStraighten(next); straightenPending.current = next;
                    if (straightenTimer.current !== null) clearTimeout(straightenTimer.current);
                    straightenTimer.current = dragging ? null : setTimeout(commitStraighten, 300);
                }} onCommit={commitStraighten}
                onReset={() => { straightenPending.current = 0; setStraighten(0); commitStraighten(); }} resetLabel={text("Reset", "Reset")} />
            <p className={styles.textureHint}>{text("TextureGeneralHint", "Applies to all surfaces edited by this mod.")}</p>
            <RoadSlider control={{ key: "mipBias", label: "SurfaceMipBias", min: -1, max: 1, step: 0.1 }}
                label={text("SurfaceMipBias", "Texture mip bias")} description={text("TipSurfaceMipBias", "Adjust distant texture detail.")}
                value={draft} onChange={(next, dragging) => {
                    setDraft(next); pending.current = next;
                    if (timer.current !== null) clearTimeout(timer.current);
                    timer.current = dragging ? null : setTimeout(commit, 120);
                }} onCommit={commit} />
            <p className={styles.textureHint}>{text("TextureFiltering16", "Anisotropic filtering: 16×")}</p>
            <div className={styles.generalActions}>
                <Tooltip tooltip={text("ReloadAllCustomTexturesHint", "Reloads all custom color and normal maps, including the road crack mask.")}><button className={styles.reset}
                    onClick={() => { commit(); trigger(group, "reloadAllCustomTextures", "reload"); }}>{text("ReloadAllCustomTextures", "Reload all custom textures")}</button></Tooltip>
                <button className={styles.reset} onClick={() => { pending.current = 0; setDraft(0); commit(); }}>{text("Reset", "Reset")}</button>
            </div>
        </div>
    </div>;
}

function colorHex(value: number) {
    return `#${(value & 0xffffff).toString(16).padStart(6, "0").toUpperCase()}`;
}

function ColorFilterWindow({ surface, mode, title, color, opacity, text, panelClass, savedPosition, initialPosition, onSavePosition, onClose, onApply,
    showOpacity = true, noneValue, presets: customPresets, hint, onReset }: {
    surface: Surface; mode: number; title: string; color: number; opacity: number; text: (key: string, fallback: string) => string; panelClass: string;
    savedPosition: { x?: number; y?: number }; initialPosition: { x: number; y: number };
    onSavePosition: (position: { x: number; y: number }) => void;
    onClose: () => void; onApply: (color: number, opacity: number) => void;
    showOpacity?: boolean; noneValue?: number; presets?: number[]; hint?: string; onReset?: () => void;
}) {
    const [draft, setDraft] = React.useState(color);
    const [draftOpacity, setDraftOpacity] = React.useState(opacity);
    const [hex, setHex] = React.useState(colorHex(color));
    const [position, setPosition] = React.useState(initialPosition);
    const panelRef = React.useRef<HTMLDivElement>(null);
    const positionRef = React.useRef(position);
    const saveRef = React.useRef(onSavePosition);
    saveRef.current = onSavePosition;
    const drag = React.useRef<{ x: number; y: number; left: number; top: number } | null>(null);
    const clampPosition = (next: { x: number; y: number }) => {
        const rect = panelRef.current?.getBoundingClientRect();
        return { x: Math.max(8, Math.min(Math.max(8, window.innerWidth - (rect?.width || 420) - 8), next.x)),
            y: Math.max(8, Math.min(Math.max(8, window.innerHeight - (rect?.height || 420) - 8), next.y)) };
    };
    React.useLayoutEffect(() => {
        const saved = Number.isFinite(savedPosition.x) && Number.isFinite(savedPosition.y) &&
            (savedPosition.x ?? -1) >= 0 && (savedPosition.y ?? -1) >= 0;
        const next = clampPosition(saved ? { x: savedPosition.x!, y: savedPosition.y! } : initialPosition);
        positionRef.current = next; setPosition(next);
    }, []);
    React.useEffect(() => { setDraft(color); setDraftOpacity(opacity); setHex(colorHex(color)); }, [surface, mode, color, opacity]);
    React.useEffect(() => {
        const move = (event: MouseEvent) => {
            if (!drag.current) return;
            const next = clampPosition({ x: drag.current.left + event.clientX - drag.current.x,
                y: drag.current.top + event.clientY - drag.current.y });
            positionRef.current = next; setPosition(next);
        };
        const up = () => {
            if (!drag.current) return;
            drag.current = null; saveRef.current(positionRef.current);
        };
        const resize = () => {
            const next = clampPosition(positionRef.current);
            positionRef.current = next; setPosition(next);
        };
        window.addEventListener("mousemove", move); window.addEventListener("mouseup", up); window.addEventListener("resize", resize);
        return () => {
            window.removeEventListener("mousemove", move); window.removeEventListener("mouseup", up); window.removeEventListener("resize", resize);
            if (drag.current) saveRef.current(positionRef.current);
        };
    }, []);
    const choose = (value: number) => {
        setDraft(value); setHex(colorHex(value));
        // A new RGB selection reactivates a filter that was reset.
        setDraftOpacity(previous => previous === 0 ? 100 : previous);
    };
    const parsedHex = () => /^#?[0-9a-f]{6}$/i.test(hex.trim()) ? parseInt(hex.trim().replace("#", ""), 16) : draft;
    const commitHex = () => {
        const next = parsedHex();
        if (next !== draft) choose(next); else setHex(colorHex(draft));
    };
    const presets = customPresets ?? [0xffffff, 0xd6d3cc, 0xb5b1a8, 0x8c8982, 0x66645f, 0x45443f,
        0xd9c9aa, 0xb8a17d, 0x967b59, 0x795f48, 0x8b7566, 0x72745a];
    const isNone = showOpacity ? draftOpacity === 0 || draft === 0xffffff : draft === noneValue;
    return <div ref={panelRef} className={`${panelClass} ${styles.panel} ${styles.colorWindow}`} role="dialog" aria-label={`${text("ColorFilter", "Color filter")} – ${title}`}
        style={{ left: `${position.x}px`, top: `${position.y}px` }}>
        <div className={styles.header} onMouseDown={event => {
            if (event.button !== 0 || (event.target as HTMLElement).closest("button")) return;
            drag.current = { x: event.clientX, y: event.clientY, left: positionRef.current.x, top: positionRef.current.y }; event.preventDefault();
        }}>
            <strong>{text("ColorFilter", "Color filter")} – {title}</strong>
            <button className={styles.close} onClick={onClose} aria-label={text("Close", "Close")}>×</button>
        </div>
        <div className={styles.body}>
            <div className={styles.colorPreview}><span style={{ backgroundColor: colorHex(draft) }} />
                <strong>{isNone ? text("NoColorFilter", "No color filter") : colorHex(draft)}</strong></div>
            <p className={styles.textureHint}>{hint ?? text("ColorFilterTip", "Transparency 100% disables the color filter.")}</p>
            <div className={styles.colorPresets} aria-label={text("ColorPresets", "Presets")}>
                {presets.map(value => <button key={value} style={{ backgroundColor: colorHex(value) }}
                    aria-label={`${text("ChooseColor", "Choose color")} ${colorHex(value)}`} aria-pressed={draft === value}
                    onClick={() => choose(value)} />)}
            </div>
            {[["ColorRed", "Red", 16], ["ColorGreen", "Green", 8], ["ColorBlue", "Blue", 0]].map(([key, fallback, shift]) => {
                const bits = shift as number;
                return <RoadSlider key={key} control={{ key: "detail", label: key as string, min: 0, max: 255, step: 1 }}
                    label={text(key as string, fallback as string)} description={text(key as string, fallback as string)}
                    value={(draft >> bits) & 255} onCommit={() => {}}
                    onChange={value => choose((draft & ~(255 << bits)) | (value << bits))} />;
            })}
            {showOpacity && <RoadSlider control={{ key: "detail", label: "FilterTransparency", min: 0, max: 100, step: 1 }}
                label={text("FilterTransparency", "Transparency")} description={text("FilterTransparencyTip", "0% = full filter; 100% = no filter.")}
                value={100 - draftOpacity} onChange={value => setDraftOpacity(100 - value)} onCommit={() => {}} />}
            <div className={styles.row}><label className={styles.rowLabel} htmlFor="egt-filter-hex">{text("ColorHex", "Hex value")}</label>
                <input id="egt-filter-hex" className={styles.numberInput} type="text" value={hex} maxLength={7}
                    onChange={event => setHex(event.target.value)} onBlur={commitHex}
                    onKeyDown={event => { event.stopPropagation(); if (event.key === "Enter") event.currentTarget.blur(); }} /></div>
            <div className={styles.colorActions}>
                <button className={styles.reset} onClick={() => { const next = parsedHex(); setDraft(next); setHex(colorHex(next)); onApply(next, draftOpacity); }}>{text("ApplyColor", "Apply")}</button>
                <button className={styles.reset} onClick={() => {
                    if (onReset) { onReset(); return; }
                    setDraft(0xffffff); setHex("#FFFFFF"); setDraftOpacity(0); onApply(0xffffff, 0);
                }}>{text("ResetColor", "Reset color")}</button>
            </div>
        </div>
    </div>;
}





type EndcapKind = "sidewalk" | "alley" | "parking" | "roadend" | "large";
function EndcapSliders({ values, initialKind, text }: { values: State; initialKind: EndcapKind; text: (key: string, fallback: string) => string }) {
    // Game 1.7: alley and parking end tiling have no effect.
    const hidden = (item: EndcapKind) => values.legacy === false && (item === "alley" || item === "parking");
    const startKind: EndcapKind = hidden(initialKind) ? "sidewalk" : initialKind;
    const [kind, setKind] = React.useState<EndcapKind>(startKind);
    const u = kind === "large" ? values.largeEndcapU : kind === "alley" ? values.alleyEndcapU : kind === "parking" ? values.parkingEndcapU : kind === "roadend" ? values.roadEndU : values.endcapU;
    const v = kind === "large" ? values.largeEndcapV : kind === "alley" ? values.alleyEndcapV : kind === "parking" ? values.parkingEndcapV : kind === "roadend" ? values.roadEndV : values.endcapV;
    const [draft, setDraft] = React.useState({ endcapU: u, endcapV: v });
    React.useEffect(() => setKind(startKind), [startKind]);
    React.useEffect(() => setDraft({ endcapU: u, endcapV: v }), [kind, u, v]);
    const labels: Record<EndcapKind, string> = {
        sidewalk: text("EndcapNormal", "Normal roads"),
        large: text("EndcapLarge", "Large roads (32 m+)"),
        alley: text("EndcapAlley", "Small-road sidewalks"),
        parking: text("EndcapParking", "Parking roads"),
        roadend: text("EndcapRoadEnd", "Normal roads: round ends (< 32 m)")
    };
    return <>
        <p className={styles.textureHint}>{text("EndcapHint", "Choose a road type. Edits take effect only when you click Apply. Higher values repeat the texture more often.")}</p>
        <div className={styles.endcapKinds}>
            {(["sidewalk", "large", "alley", "parking", "roadend"] as const).filter(item => !hidden(item)).map(item => <button key={item} className={styles.reset}
                aria-pressed={kind === item} onClick={() => setKind(item)}>{kind === item ? "✓ " : ""}{labels[item]}</button>)}
        </div>
        {(["endcapU", "endcapV"] as const).map(key => <RoadSlider key={key}
            control={{ key, label: key, min: 0.1, max: 8, step: 0.05 }}
            label={text(key, key === "endcapU" ? "End tiling U" : "End tiling V")}
            description={text("EndcapHint", "Edits take effect only when you click Apply.")}
            value={draft[key]} onChange={next => setDraft(previous => ({ ...previous, [key]: next }))}
            onCommit={() => {}} />)}
        <div className={styles.colorActions}>
            <button className={styles.reset} onClick={() =>
                trigger(group, "applyEndcap", `${kind}:${draft.endcapU}:${draft.endcapV}`)}>{text("ApplyColor", "Apply")}</button>
            <button className={styles.reset} onClick={() => setDraft({ endcapU: 1, endcapV: 1 })}>
                {text("ResetEndcaps", "Reset end tiling")}</button>
        </div>
    </>;
}



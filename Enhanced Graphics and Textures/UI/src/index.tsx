import type { ModRegistrar } from "cs2/modding";
import { RoadPanel } from "./road-panel";
import { GraphicsPanel } from "./graphics-panel";
import { DebugPanel } from "./debug-panel";
// import { registerSelectedInfoFontFix } from "./selected-info-font-fix";

const register: ModRegistrar = registry => {
    // registerSelectedInfoFontFix(registry);
    let panelClass = "";
    try {
        panelClass = (registry as any).registry.get(
            "game-ui/game/components/tool-options/tool-options-panel.module.scss"
        )?.classes?.toolOptionsPanel ?? "";
    } catch (error) {
        console.warn("[Enhanced Graphics and Textures] Game panel theme unavailable", error);
    }
    let nativeLauncherClass = "";
    try {
        const path = "game-ui/common/input/button/floating-icon-button.module.scss";
        const classes = registry.registry?.get(path)?.classes ?? registry.get(path, "classes");
        nativeLauncherClass = typeof classes?.button === "string" ? classes.button.trim() : "";
    } catch { }
    registry.append("GameTopLeft", () => <>
        <RoadPanel panelClass={panelClass} nativeLauncherClass={nativeLauncherClass} />
        <GraphicsPanel panelClass={panelClass} nativeLauncherClass={nativeLauncherClass} />
        <DebugPanel panelClass={panelClass} nativeLauncherClass={nativeLauncherClass} />
    </>);
};

export default register;






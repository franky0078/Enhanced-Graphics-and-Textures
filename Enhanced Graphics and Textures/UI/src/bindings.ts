import { bindValue } from "cs2/api";

export const group = "Advanced_Graphics";
// Shared by the graphics window and the road wear tab of the texture editor.
export const graphicsState$ = bindValue<string>(group, "graphicsSettings", "{}");

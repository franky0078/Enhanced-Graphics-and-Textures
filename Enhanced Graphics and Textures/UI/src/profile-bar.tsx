import React from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import styles from "./road-panel.module.scss";
import { Tooltip } from "./tooltip";

const group = "Advanced_Graphics";
const profiles$ = bindValue<string>(group, "textureProfiles", "{}");

export type ProfileMode = "select" | "new";
type ProfileState = { active: string; dirty: boolean; names: string[]; message: string; messageName: string; messageId: number };
const emptyState: ProfileState = { active: "", dirty: false, names: [], message: "", messageName: "", messageId: 0 };
type Text = (key: string, fallback: string) => string;

export function useProfileState(): ProfileState {
    const raw = useValue(profiles$);
    return React.useMemo(() => {
        try { return { ...emptyState, ...JSON.parse(raw) } as ProfileState; }
        catch { return emptyState; }
    }, [raw]);
}

// Profile name and unsaved-changes marker in the panel header.
export function ProfileTitle({ state, text }: { state: ProfileState; text: Text }) {
    const name = state.active || text("ProfileNone", "No profile");
    const title = `${text("ProfileLabel", "Profile")}: ${name}${state.dirty ? ` – ${text("ProfileUnsaved", "Unsaved changes")}` : ""}`;
    return <Tooltip tooltip={title}><span className={`${styles.profileTitle} ${state.active ? "" : styles.profileTitleNone}`}>
        {name}{state.dirty ? " *" : ""}
    </span></Tooltip>;
}

// Opens between the header and the surface tabs.
export function ProfileBar({ mode, state, text, beforeAction }: { mode: ProfileMode; state: ProfileState; text: Text; beforeAction: () => void }) {
    const [listOpen, setListOpen] = React.useState(false);
    const [confirmDelete, setConfirmDelete] = React.useState(false);
    const [name, setName] = React.useState("");
    // Only messages of actions started while the bar is open are shown.
    const firstMessage = React.useRef(state.messageId);
    const confirmTimer = React.useRef<ReturnType<typeof setTimeout> | null>(null);
    React.useEffect(() => { setListOpen(false); setConfirmDelete(false); }, [mode]);
    React.useEffect(() => {
        if (state.message === "created" && state.messageId !== firstMessage.current) setName("");
    }, [state.messageId]);
    React.useEffect(() => () => { if (confirmTimer.current !== null) clearTimeout(confirmTimer.current); }, []);

    const select = (profile: string) => {
        setListOpen(false);
        setConfirmDelete(false);
        beforeAction();
        trigger(group, "loadTextureProfile", profile);
    };
    const create = () => {
        const trimmed = name.trim();
        if (!trimmed) return;
        beforeAction();
        trigger(group, "createTextureProfile", trimmed);
    };
    const remove = () => {
        if (!state.active) return;
        if (!confirmDelete) {
            setConfirmDelete(true);
            if (confirmTimer.current !== null) clearTimeout(confirmTimer.current);
            confirmTimer.current = setTimeout(() => setConfirmDelete(false), 4000);
            return;
        }
        setConfirmDelete(false);
        trigger(group, "deleteTextureProfile", state.active);
    };
    const message = state.message && state.messageId !== firstMessage.current
        ? text(`ProfileMsg_${state.message}`, "").replace("{0}", state.messageName) : "";

    return <div className={styles.profileBar}>
        {mode === "select" ? <>
            <div className={styles.profileRow}>
                <button type="button" className={styles.profileSelect} aria-expanded={listOpen} onClick={() => setListOpen(previous => !previous)}>
                    <span className={styles.profileSelectText}>{state.active || text("ProfileSelect", "Select profile")}{state.dirty ? " *" : ""}</span>
                    <svg className={`${styles.profileChevron} ${listOpen ? styles.profileChevronOpen : ""}`} viewBox="0 0 12 8" aria-hidden="true">
                        <path d="M1 1.5l5 5 5-5" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                </button>
                <div className={styles.profileActions}>
                    <button type="button" className={styles.reset} disabled={!state.active}
                        onClick={() => { beforeAction(); trigger(group, "saveTextureProfile", state.active); }}>{text("ProfileUpdate", "Update profile")}</button>
                    <Tooltip tooltip={text("ProfileRevert", "Discard changes and reload the saved profile")}><button type="button" className={`${styles.reset} ${styles.profileIcon}`} disabled={!state.active || !state.dirty}
                        aria-label={text("ProfileRevert", "Discard changes and reload the saved profile")}
                        onClick={() => { setConfirmDelete(false); beforeAction(); trigger(group, "revertTextureProfile", state.active); }}>↺</button></Tooltip>
                    <Tooltip tooltip={text("ProfileDelete", "Delete profile")}><button type="button" className={`${styles.reset} ${confirmDelete ? styles.profileConfirm : styles.profileIcon}`} disabled={!state.active}
                        aria-label={text("ProfileDelete", "Delete profile")} onClick={remove}>
                        {confirmDelete ? text("ProfileDeleteConfirm", "Really delete?") : "×"}
                    </button></Tooltip>
                </div>
            </div>
            {listOpen && <div className={styles.profileList} role="listbox">
                <button type="button" role="option" aria-selected={!state.active} onClick={() => select("")}>
                    {!state.active ? "✓ " : ""}{text("ProfileNone", "No profile")}</button>
                {state.names.map(profile => <button type="button" key={profile} role="option" aria-selected={profile === state.active}
                    onClick={() => select(profile)}>{profile === state.active ? "✓ " : ""}{profile}</button>)}
            </div>}
        </> : <>
            <div className={styles.profileRow}>
                <input className={styles.profileInput} type="text" value={name} maxLength={40}
                    placeholder={text("ProfileName", "Profile name")} aria-label={text("ProfileName", "Profile name")}
                    onChange={event => setName(event.target.value)}
                    onKeyDown={event => { event.stopPropagation(); if (event.key === "Enter") create(); }} />
                <div className={styles.profileActions}>
                    <button type="button" className={styles.reset} disabled={!name.trim()} onClick={create}>{text("ProfileSave", "Save profile")}</button>
                </div>
            </div>
            <p className={styles.textureHint}>{text("ProfileHint", "")}</p>
        </>}
        {message && <p className={styles.profileMessage}>{message}</p>}
    </div>;
}

import React, { cloneElement, useCallback, useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import styles from "./tooltip.module.scss";

// Tooltip in the style of Frankys Asset Menu: dark card next to the mouse pointer, one at a time.
type Props = {
    tooltip: React.ReactNode;
    title?: string;
    direction?: string;
    children: JSX.Element;
};

const showDelayMs = 65;
let dismissActive: (() => void) | null = null;

function tooltipPosition(x: number, y: number): React.CSSProperties | null {
    if (typeof window === "undefined" || !Number.isFinite(x) || !Number.isFinite(y)) return null;
    const edge = 8;
    const gap = 24;
    const alignRight = x > window.innerWidth / 2;
    const inset = Math.max(edge, alignRight ? window.innerWidth - x : x);
    const above = y > window.innerHeight / 2;
    return {
        ...(alignRight ? { right: inset } : { left: inset }),
        ...(above ? { bottom: window.innerHeight - y + gap } : { top: y + gap }),
        maxWidth: Math.max(1, window.innerWidth - inset - edge),
        maxHeight: Math.max(1, (above ? y : window.innerHeight - y) - gap - edge),
    };
}

export function Tooltip({ tooltip, title, children }: Props) {
    const [position, setPosition] = useState<React.CSSProperties | null>(null);
    const timer = useRef<ReturnType<typeof setTimeout> | null>(null);

    const dismiss = useCallback(function dismissTooltip() {
        if (timer.current !== null) clearTimeout(timer.current);
        timer.current = null;
        if (dismissActive === dismissTooltip) dismissActive = null;
        setPosition(null);
    }, []);

    useEffect(() => () => dismiss(), [dismiss]);

    useEffect(() => {
        if (!position) return;
        window.addEventListener("resize", dismiss);
        window.addEventListener("blur", dismiss);
        document.addEventListener("scroll", dismiss, true);
        return () => {
            window.removeEventListener("resize", dismiss);
            window.removeEventListener("blur", dismiss);
            document.removeEventListener("scroll", dismiss, true);
        };
    }, [position, dismiss]);

    const show = (x: number, y: number) => {
        if (dismissActive !== dismiss) dismissActive?.();
        dismissActive = dismiss;
        if (timer.current !== null) clearTimeout(timer.current);
        timer.current = setTimeout(() => {
            timer.current = null;
            if (dismissActive === dismiss) setPosition(tooltipPosition(x, y));
        }, showDelayMs);
    };

    const empty = tooltip === null || tooltip === undefined || tooltip === "";
    const props = children.props as Record<string, any>;
    const target = cloneElement(children, {
        onMouseEnter: (event: React.MouseEvent) => { props.onMouseEnter?.(event); if (!empty) show(event.clientX, event.clientY); },
        onMouseLeave: (event: React.MouseEvent) => { props.onMouseLeave?.(event); dismiss(); },
        onMouseDown: (event: React.MouseEvent) => { props.onMouseDown?.(event); dismiss(); },
        onBlur: (event: React.FocusEvent) => { props.onBlur?.(event); dismiss(); },
    });

    const short = !title && typeof tooltip === "string";
    const card = position && !empty ? (
        <div className={`${styles.tooltip} ${short ? styles.short : ""}`} role="tooltip" style={position}>
            {title && <div className={styles.title}>{title}</div>}
            {short ? <span className={styles.title}>{tooltip}</span> : <div className={styles.text}>{tooltip}</div>}
        </div>
    ) : null;

    return <>
        {target}
        {card && (typeof document !== "undefined" && document.body ? createPortal(card, document.body) : card)}
    </>;
}

import { useEffect } from 'react';
import { Project } from '../../entities/Project';
import { fetchProjectBySlug } from '../../utils/projectsService';

// Include editors opened locally or from the navbar, outside modalStore.
export const EDITOR_SELECTOR =
    '[data-testid="task-modal"], [data-testid="project-modal"], [data-testid="note-title-input"]';

export function hasProjectDraftOrFocus(): boolean {
    const active = document.activeElement;
    if (
        active?.matches('input, textarea') ||
        active?.closest('[contenteditable]:not([contenteditable="false"])')
    ) {
        return true;
    }
    return Array.from(
        document.querySelectorAll<HTMLInputElement>('[data-next-action-draft]')
    ).some((input) => input.value.length > 0);
}

export function useClaudeProjectRefresh(
    enabled: boolean,
    uidSlug: string | undefined,
    isEditing: boolean,
    applyProjectData: (project: Project) => void
): void {
    useEffect(() => {
        if (!enabled || !uidSlug || isEditing) return;
        let cancelled = false;
        let inFlight = false;
        let editVersion = 0;
        let interval: ReturnType<typeof setInterval> | undefined;
        const canRefresh = () =>
            !cancelled &&
            !document.hidden &&
            !document.querySelector(EDITOR_SELECTOR) &&
            !hasProjectDraftOrFocus();
        const refresh = async () => {
            if (inFlight || !canRefresh()) return;
            inFlight = true;
            const requestVersion = editVersion;
            try {
                const projectData = await fetchProjectBySlug(uidSlug);
                if (canRefresh() && requestVersion === editVersion) {
                    applyProjectData(projectData);
                }
            } catch {
                // Background refresh failures leave existing data visible.
            } finally {
                inFlight = false;
            }
        };
        const recordEdit = () => {
            editVersion += 1;
        };
        const updateVisibility = () => {
            recordEdit();
            if (interval !== undefined) clearInterval(interval);
            interval = undefined;
            if (!document.hidden) interval = setInterval(refresh, 10000);
        };
        updateVisibility();
        document.addEventListener('visibilitychange', updateVisibility);
        document.addEventListener('focusin', recordEdit);
        document.addEventListener('input', recordEdit);
        return () => {
            cancelled = true;
            if (interval !== undefined) clearInterval(interval);
            document.removeEventListener('visibilitychange', updateVisibility);
            document.removeEventListener('focusin', recordEdit);
            document.removeEventListener('input', recordEdit);
        };
    }, [enabled, uidSlug, isEditing, applyProjectData]);
}

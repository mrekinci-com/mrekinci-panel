import React, { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { getApiPath, getBasePath } from '../../config/paths';
import { useClaudeTerminalBridge } from './useClaudeTerminalBridge';
import ClaudeTerminalUploadControl from './ClaudeTerminalUploadControl';
import ClaudeTouchTerminal from './ClaudeTouchTerminal';
import { useTerminalDevice } from './useMobileTerminalLayout';

interface DefaultProject {
    uid: string;
    name: string;
}

type PageState =
    | { kind: 'loading' }
    | { kind: 'disabled' }
    | { kind: 'noProject' }
    | { kind: 'ready'; url: string; uploadEnabled: boolean };

// Full-page Claude chat reached from the sidebar. It opens the terminal of the
// user's oldest own project; a workspace with a shared session maps every
// project to the same conversation, so this is the workspace-wide chat.
const ClaudePage: React.FC = () => {
    const { t } = useTranslation();
    const [state, setState] = useState<PageState>({ kind: 'loading' });
    const device = useTerminalDevice();
    const bridge = useClaudeTerminalBridge(
        state.kind === 'ready',
        state.kind === 'ready' ? state.url : '',
        state.kind === 'ready' && state.uploadEnabled
    );

    useEffect(() => {
        const controller = new AbortController();
        const load = async () => {
            try {
                const response = await fetch(
                    getApiPath('claude-terminal/config'),
                    { credentials: 'include', signal: controller.signal }
                );
                if (!response.ok) {
                    setState({ kind: 'disabled' });
                    return;
                }
                const config = await response.json();
                if (controller.signal.aborted) return;
                if (
                    config.enabled !== true ||
                    typeof config.base_url !== 'string'
                ) {
                    setState({ kind: 'disabled' });
                    return;
                }
                const project: DefaultProject | null = config.default_project;
                if (!project || typeof project.uid !== 'string') {
                    setState({ kind: 'noProject' });
                    return;
                }
                const base =
                    config.base_url === '/claude-terminal/'
                        ? `${getBasePath()}${config.base_url}`
                        : config.base_url;
                setState({
                    kind: 'ready',
                    url: `${base}?arg=${encodeURIComponent(project.uid)}`,
                    uploadEnabled: config.upload_enabled === true,
                });
            } catch {
                if (!controller.signal.aborted) setState({ kind: 'disabled' });
            }
        };
        load();
        return () => controller.abort();
    }, []);

    if (state.kind !== 'ready') {
        const message =
            state.kind === 'loading'
                ? t('claudePage.loading', 'Loading Claude…')
                : state.kind === 'noProject'
                  ? t(
                        'claudePage.noProject',
                        'Create a project first to start a Claude chat.'
                    )
                  : t(
                        'claudePage.disabled',
                        'Claude is not enabled for this account.'
                    );
        return (
            <div className="flex justify-center px-4 lg:px-2">
                <div className="w-full max-w-5xl py-10 text-gray-600 dark:text-gray-300">
                    {message}
                </div>
            </div>
        );
    }

    // Phones and tablets: key strip, text box, touch scrolling (2026-12-13).
    if (device.touch) {
        return (
            <div className={device.phone ? '' : 'w-full px-2 sm:px-4'}>
                <ClaudeTouchTerminal
                    bridge={bridge}
                    url={state.url}
                    title={t('sidebar.claude', 'Claude')}
                    uploadEnabled={state.uploadEnabled}
                    phone={device.phone}
                />
            </div>
        );
    }

    return (
        <section
            ref={bridge.dropZoneRef}
            className="flex flex-col w-full px-2 sm:px-4 h-[calc(100vh-6rem)]"
        >
            <div className="flex flex-wrap items-center gap-2 px-3 py-2 bg-white dark:bg-gray-900 border border-gray-200 dark:border-gray-800 rounded-t-lg">
                <span className="text-sm font-medium text-gray-900 dark:text-gray-100">
                    {t('sidebar.claude', 'Claude')}
                </span>
                <ClaudeTerminalUploadControl
                    enabled={state.uploadEnabled}
                    isUploading={bridge.isUploading}
                    status={bridge.status}
                    uploadFiles={bridge.uploadFiles}
                />
                <a
                    href={state.url}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="ml-auto text-xs text-blue-600 dark:text-blue-400 hover:underline"
                >
                    {t(
                        'projects.claudeTerminal.openInNewWindow',
                        'Open in new window'
                    )}
                </a>
            </div>
            <iframe
                ref={bridge.iframeRef}
                onLoad={bridge.onLoad}
                referrerPolicy="no-referrer"
                title={t('sidebar.claude', 'Claude')}
                src={state.url}
                className="flex-1 w-full bg-black border border-t-0 border-gray-200 dark:border-gray-800 rounded-b-lg"
                allow="clipboard-read; clipboard-write"
            />
        </section>
    );
};

export default ClaudePage;

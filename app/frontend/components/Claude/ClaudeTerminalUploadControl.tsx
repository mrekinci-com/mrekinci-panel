import React, { useRef } from 'react';
import { useTranslation } from 'react-i18next';

interface Props {
    enabled: boolean;
    isUploading: boolean;
    status: string;
    uploadFiles: (files: File[]) => void;
}

const ClaudeTerminalUploadControl: React.FC<Props> = ({
    enabled,
    isUploading,
    status,
    uploadFiles,
}) => {
    const { t } = useTranslation();
    const inputRef = useRef<HTMLInputElement>(null);
    const fileInputRef = useRef<HTMLInputElement>(null);
    if (!enabled) return null;
    return (
        <>
            <input
                ref={inputRef}
                type="file"
                accept="image/*"
                multiple
                hidden
                aria-label={t(
                    'projects.claudeTerminal.selectImages',
                    'Select images'
                )}
                onChange={(event) => {
                    uploadFiles(Array.from(event.currentTarget.files || []));
                    event.currentTarget.value = '';
                }}
            />
            <button
                type="button"
                disabled={isUploading}
                onClick={() => inputRef.current?.click()}
                className="text-xs text-blue-600 dark:text-blue-400 hover:underline disabled:opacity-50"
            >
                {t('projects.claudeTerminal.addImage', 'Add image')}
            </button>
            <input
                ref={fileInputRef}
                type="file"
                accept=".zip,application/zip,application/x-zip-compressed,.md,.markdown,text/markdown,.html,.htm,text/html"
                multiple
                hidden
                aria-label={t('projects.claudeTerminal.selectFiles', 'Select ZIP or Markdown files')}
                onChange={(event) => {
                    uploadFiles(Array.from(event.currentTarget.files || []));
                    event.currentTarget.value = '';
                }}
            />
            <button
                type="button"
                disabled={isUploading}
                onClick={() => fileInputRef.current?.click()}
                title={t('projects.claudeTerminal.addFileHint', 'ZIP (up to 50 MB), Markdown .md (up to 5 MB) or HTML .html (up to 20 MB)')}
                className="text-xs text-blue-600 dark:text-blue-400 hover:underline disabled:opacity-50"
            >
                {t('projects.claudeTerminal.addFile', 'Add file')}
            </button>
            {status && (
                <span
                    role="status"
                    aria-live="polite"
                    className="text-xs text-gray-600 dark:text-gray-300"
                >
                    {status}
                </span>
            )}
        </>
    );
};

export default ClaudeTerminalUploadControl;
